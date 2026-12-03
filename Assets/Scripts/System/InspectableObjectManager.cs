using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 조사 오브젝트의 입력을 한 곳에서 받는다. <see cref="InteractionManager"/> 와 같은 구조이지만
/// 대상이 다르다 — 이쪽은 <see cref="InspectableObject"/> 전용이고 <b>표시를 띄우지 않는다</b>
/// (C-16-8 · F-8-6).
///
/// 매니저를 따로 두는 이유는 가장 가까운 하나만 반응시키기 위해서다. 오브젝트마다 입력을 읽으면
/// 두 물건이 겹칠 때 둘 다 발동한다.
/// </summary>
public class InspectableObjectManager : MonoBehaviour
{
    public static InspectableObjectManager Instance
    {
        get
        {
            if (_isQuitting || !Application.isPlaying) return null;
            if (!_instance)
            {
                var go = new GameObject("InspectableObjectManager [Auto]");
                _instance = go.AddComponent<InspectableObjectManager>();
            }
            return _instance;
        }
    }

    /// <summary>
    /// 이미 있을 때만 돌려준다. 없으면 <b>만들지 않는다</b> — 정리 경로 전용.
    /// </summary>
    /// <remarks>
    /// ⚠ <see cref="Instance"/> 는 없으면 그 자리에서 GameObject 를 만든다. 씬이 닫히는 중에
    /// 부르면 죽어가는 씬 안에 오브젝트가 생기고 유니티가 "Some objects were not cleaned up
    /// when closing the scene" 으로 잡는다 (InteractionManager 에서 2026-08-23 실측된 경로다).
    /// </remarks>
    public static InspectableObjectManager InstanceIfExists =>
        _instance != null ? _instance : null;

    private static InspectableObjectManager _instance;
    private static bool _isQuitting = false;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        _instance   = null;
        _isQuitting = false;
        _pending.Clear();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void RegisterQuitHandler()
    {
        Application.quitting += () => _isQuitting = true;
    }

    // 매니저가 아직 없는 동안 OnEnable 이 도는 오브젝트를 받아 둔다.
    private static readonly List<InspectableObject> _pending = new List<InspectableObject>();

    private readonly List<InspectableObject> _objects = new List<InspectableObject>();
    private Transform _playerTransform;
    private float     _cooldown;

    private const float CalcInterval = 0.1f;
    private float _calcTimer;
    private InspectableObject _closest;

    // ─────────────────────────────────────────────
    public static void Register(InspectableObject obj)
    {
        // 씬 로드 중에는 매니저를 만들지 않고 대기열에 넣는다.
        var m = Instance;
        if (m == null) { if (!_pending.Contains(obj)) _pending.Add(obj); return; }
        if (!m._objects.Contains(obj)) m._objects.Add(obj);
    }

    public static void Unregister(InspectableObject obj)
    {
        _pending.Remove(obj);
        var m = InstanceIfExists;
        if (m == null) return;
        m._objects.Remove(obj);
        if (m._closest == obj) m._closest = null;
    }

    // ─────────────────────────────────────────────
    void Awake()
    {
        if (_instance != null && _instance != this)
        {
            // ⚠ Destroy(gameObject) 가 아니다. 같은 GameObject 에 다른 매니저가 붙어 있으면
            //   그것까지 통째로 날아간다 (SingletonGuard 의 근거와 같다).
            Destroy(this);
            return;
        }
        _instance = this;

        if (_pending.Count > 0)
        {
            foreach (var o in _pending)
                if (o != null && !_objects.Contains(o)) _objects.Add(o);
            _pending.Clear();
        }
    }

    void OnDestroy()
    {
        if (_instance == this) _instance = null;
    }

    void Update()
    {
        if (_objects.Count == 0) return;

        if (_playerTransform == null)
        {
            TryFindPlayer();
            if (_playerTransform == null) return;
        }

        if (_cooldown > 0f) _cooldown -= Time.deltaTime;

        _calcTimer += Time.deltaTime;
        if (_calcTimer >= CalcInterval)
        {
            _calcTimer = 0f;
            RefreshClosest();
        }

        KeyCode key = SettingsManager.Instance?.keyInteract ?? KeyCode.E;
        bool pressed = KeyInput.GetKeyDown(key);

        // 누른 프레임에 대상을 바로 다시 고른다 — 0.1초 주기 갱신을 기다리면 범위에 막 들어온 첫 누름이 「대상 없음」에 걸렸다.
        if (pressed)
        {
            RefreshClosest();
            InteractionManager.InstanceIfExists?.RefreshNow();
        }

        // 2026-11-01: 「첫 누름에 반응하지 않았다」(사용자 직접 플레이 · 밑서랍 3 · 다락방 상자 · 마당 각설탕)의 원인을 남긴다.
        //   배치 실측에서는 판정 범위 · 트리거 등록이 멈춘 뒤 1초 내내 유지돼 재현되지 않았다. 에디터 · 개발 빌드에서만 찍힌다.
        if (_closest == null || _cooldown > 0f)
        {
            if (pressed && InteractionManager.InstanceIfExists?.HasActiveTarget != true)
                Dbg.Log($"[조사] {key} 무시 — {(_cooldown > 0f ? $"쿨타임 {_cooldown:F2}초" : "범위 안 대상 없음 · " + NearestInfo())}");
            return;
        }

        // 대화 중에는 받지 않는다. 조사 결과가 다른 대사를 덮어쓰지 않게.
        if (YarnDialogue.IsRunning) { if (pressed) Dbg.Log($"[조사] {key} 무시 — 대화 진행 중 ({_closest.name})"); return; }
        if (PlayerInputLock.Instance != null && PlayerInputLock.Instance.IsLocked) { if (pressed) Dbg.Log($"[조사] {key} 무시 — 조작 잠김 ({_closest.name})"); return; }

        // 진행 오브젝트(문·상자 등)가 사정거리에 있으면 대개 그쪽이 우선이다. 단 표시 없는 진행 트리거보다
        // 조사 물건이 루에게 더 가까우면 조사가 받는다(InspectWinsOverTrigger) — 예전엔 보이지 않는 문 트리거 안에
        // 서 있으면 눈앞의 선반 · 식탁이 조사되지 않았다.
        if (InteractionManager.InstanceIfExists?.HasActiveTarget == true && !InspectWinsOverTrigger()) return;

        if (!pressed) return;

        // 조사하는 물건 쪽을 본다 — 예전엔 등진 채 물건을 조사하고 대사도 등진 채였다.
        //   물건마다 따로 방향을 정하는 연출(소파 앉기 등)은 Inspect 안에서 다시 돌리므로 그쪽이 이긴다.
        LuPose.Face(_playerTransform, (Vector2)_closest.InspectPoint - (Vector2)_playerTransform.position);
        _closest.Inspect();
        _cooldown = 0.5f;
        // 같은 입력으로 진행 오브젝트가 뒤이어 발동하지 않도록 그쪽 쿨타임도 함께 건다.
        InteractionManager.InstanceIfExists?.SetCooldown(0.5f);
    }

    /// <summary>
    /// 라디오 키(Q)가 반응할 물건 — 조사 범위 안의 라디오 대상 중 가장 가까운 것. 없으면 null(잡음).
    /// 매니저가 없으면(조사 물건이 없는 곳) 언제나 null 이다. 여기서 매니저를 만들지 않는다.
    /// </summary>
    public static InspectableObject FindRadioTarget(Vector2 from)
    {
        var m = InstanceIfExists;
        if (m == null) return null;
        InspectableObject best = null;
        float bestD = float.MaxValue;
        foreach (var o in m._objects)
        {
            if (o == null || !o.isActiveAndEnabled || !o.IsRadioTarget) continue;
            float d = Vector2.Distance(o.transform.position, from);
            if (d > o.Range || d >= bestD) continue;
            if (!SameArea(o, from)) continue;
            bestD = d;
            best = o;
        }
        return best;
    }

    /// <summary>진단용 — 범위 밖이라도 가장 가까운 조사 물건과 그 거리 · 범위 · 조사 가능 여부.</summary>
    string NearestInfo()
    {
        InspectableObject best = null; float bd = float.MaxValue;
        foreach (var o in _objects)
        {
            if (o == null || !o.isActiveAndEnabled) continue;
            float d = Vector2.Distance(o.transform.position, _playerTransform.position);
            if (d < bd) { bd = d; best = o; }
        }
        return best == null ? "물건 없음" : $"가장 가까운 {best.name} 거리 {bd:F2} / 범위 {best.Range:F2} · 조사 가능 {best.CanInspect}";
    }

    private void TryFindPlayer()
    {
        if (PlayerStats.Instance != null)
        {
            _playerTransform = PlayerStats.Instance.transform;
            return;
        }
        var p = GameObject.FindWithTag("Player");
        if (p != null) _playerTransform = p.transform;
    }

    /// <summary>대상을 지금 다시 고른다(키를 누른 프레임에 쓴다).</summary>
    public void RefreshNow()
    {
        if (_playerTransform == null) TryFindPlayer();
        if (_playerTransform != null) RefreshClosest();
    }

    /// <summary>
    /// 같은 E 누름을 진행 트리거와 조사 물건이 같이 노릴 때 조사 쪽이 받는가. 두 매니저가 같은 값을 보고 정한다.
    /// 조사 물건이 더 가깝고, 트리거가 문구를 띄우지 않는 것(showPrompt 꺼짐)일 때만 true. 그 밖에는 예전처럼 트리거가 우선이다.
    /// </summary>
    public static bool InspectWinsOverTrigger()
    {
        var m = InstanceIfExists;
        var im = InteractionManager.InstanceIfExists;
        if (m == null || im == null || m._closest == null || m._playerTransform == null) return false;
        var t = im.ActiveTarget;
        if (t == null || t.showPrompt) return false;
        Vector2 lu = m._playerTransform.position;
        float inspectD  = Vector2.Distance(m._closest.InspectPoint, lu);
        float triggerD  = Vector2.Distance(t.transform.position, lu);
        return inspectD < triggerD;
    }

    private void RefreshClosest()
    {
        _closest = null;
        float best = float.MaxValue;

        for (int i = _objects.Count - 1; i >= 0; i--)
        {
            var o = _objects[i];
            if (o == null) { _objects.RemoveAt(i); continue; }

            if (!o.isActiveAndEnabled || !o.CanInspect) continue;   // 세라 외출 전 잠금 · 조사 진행 중
            // 우편함 60 — 기준점(InspectPoint). 오프셋이 (0, 0)인 물건은 예전과 같다(transform.position).
            float d = Vector2.Distance(o.InspectPoint, _playerTransform.position);
            if (d > o.Range || d >= best) continue;
            if (!SameArea(o, _playerTransform.position)) continue;
            best = d;
            _closest = o;
        }
    }

    /// <summary>
    /// 물건과 루가 벽 너머 다른 구역이면 false. 2026-11-01 (2) 직접 플레이 — 복도 아래쪽에서 부엌 냉장고가 거리 0.90 / 범위 1.00 으로
    /// 잡혀 「가져간다」 선택지까지 떴다(책장도 같다 · 배치 실측). 구역은 <see cref="RoomMaskController.AreaAt"/> — 방 경계 · 이벤트 구역.
    /// 어느 한쪽이라도 구역이 없으면(마당 · 구역 밖) 거리만 본다.
    /// </summary>
    static bool SameArea(InspectableObject o, Vector2 lu)
    {
        string a = RoomMaskController.AreaAt(o.transform.position);
        if (a == null) return true;
        string b = RoomMaskController.AreaAt(lu);
        return b == null || a == b;
    }
}
