using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class InteractionManager : MonoBehaviour
{
    public static InteractionManager Instance
    {
        get
        {
            if (_isQuitting || !Application.isPlaying) return null;
            if (!_instance)
            {
                var go = new GameObject("InteractionManager [Auto]");
                _instance = go.AddComponent<InteractionManager>();
            }
            return _instance;
        }
    }
    /// <summary>
    /// 이미 있을 때만 돌려줍니다. 없으면 <b>만들지 않습니다</b> — 정리 경로 전용.
    /// </summary>
    /// <remarks>
    /// ⚠ <see cref="Instance"/> 는 없으면 그 자리에서 GameObject 를 만든다.
    /// 그래서 씬이 닫히는 중에 부르면 <b>죽어가는 씬 안에</b> 새 오브젝트가 생기고,
    /// 유니티가 "Some objects were not cleaned up when closing the scene" 으로 잡는다
    /// (2026-08-23 실측 — <see cref="InteractionTrigger"/> 의 OnDisable 이 그 경로였다).
    /// 등록 취소는 매니저가 없으면 할 일도 없으므로 이쪽을 쓴다.
    ///
    /// <c>_instance != null</c> 은 유니티의 == 오버로드를 타므로 파괴된 객체(가짜 null)를
    /// 진짜 null 로 바꿔 준다. <c>?.</c> 는 이 변환을 하지 않으므로 이 한 겹이 반드시 필요하다.
    /// </remarks>
    public static InteractionManager InstanceIfExists => _instance != null ? _instance : null;

    private static InteractionManager _instance;
    private static bool _isQuitting = false;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        _instance   = null;
        _isQuitting = false;
    }

    // 인스턴스가 없어도 종료 플래그를 세팅하기 위해 정적 이벤트 사용
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void RegisterQuitHandler()
    {
        Application.quitting += () => _isQuitting = true;
    }

    private readonly List<InteractionTrigger> _triggers = new List<InteractionTrigger>();
    private InteractionTrigger _active;
    private Transform          _playerTransform;
    private InteractionTextUI  _ui;

    private float _cooldown     = 0f;
    private float _calcTimer    = 0f;
    private const float CalcInterval = 0.1f; // 거리 계산 주기

    void Awake()
    {
        if (_instance == null)
        {
            _instance = this;
            DontDestroyOnLoad(gameObject);
        }
        else if (_instance != this)
        {
            SingletonGuard.DestroyDuplicate(this);
        }
    }

    void OnApplicationQuit() => _isQuitting = true;

    void Start()
    {
        _ui = InteractionTextUI.Instance;
        TryFindPlayer();
    }

    void Update()
    {
        if (_playerTransform == null) TryFindPlayer();
        if (_playerTransform == null) return;

        // 쿨타임 감소
        if (_cooldown > 0f) _cooldown -= Time.deltaTime;

        // 거리 계산 (매 CalcInterval 마다)
        _calcTimer += Time.deltaTime;
        if (_calcTimer >= CalcInterval)
        {
            _calcTimer = 0f;
            RefreshClosest();
        }

        // 읽는 물건이 떠 있는 동안은 상호작용하지 않는다 (F-8-9). 닫는 키가 상호작용 키와 같아서
        // 여기서 막지 않으면 쪽지를 닫는 프레임에 근처 물건이 함께 조사된다.
        if (ReadableOverlay.IsOpen) return;
        // 오버레이 컷도 같다 — 조사로 연 오버레이는 확인 키로 닫는다(F-3-9).
        if (OverlayCut.IsOpen) return;

        // 입력 감지 (리바인딩 가능 키)
        KeyCode interactKey = SettingsManager.Instance?.keyInteract ?? KeyCode.E;
        if (KeyInput.GetKeyDown(interactKey))
        {
            // 대화 · 조작 잠금 중에는 받지 않는다(조사 쪽 InspectableObjectManager 와 같은 기준).
            //   예전엔 대사 중 E 연타가 문 손잡이 소리 같은 진행 트리거를 다시 일으켰다.
            if (YarnDialogue.IsRunning) return;
            if (PlayerInputLock.Instance != null && PlayerInputLock.Instance.IsLocked) return;

            // 누른 프레임에 대상을 바로 다시 고른다 — 0.1초 주기 갱신을 기다리면 범위에 막 들어온 첫 누름이 빈 대상에 걸렸다.
            RefreshClosest();
            InspectableObjectManager.InstanceIfExists?.RefreshNow();
            // 표시 없는 진행 트리거보다 조사 물건이 더 가까우면 이번 누름은 조사 쪽이 받는다.
            if (InspectableObjectManager.InspectWinsOverTrigger()) return;

            if (_cooldown <= 0f && _active != null)
            {
                _active.Interact();
                _cooldown = 0.5f;
            }
            else if (_active != null)
                // 2026-11-01 진단 — 「첫 누름에 반응하지 않았다」의 원인을 남긴다(에디터 · 개발 빌드만).
                Dbg.Log($"[상호작용] {interactKey} 무시 — 쿨타임 {_cooldown:F2}초 ({_active.name})");
        }
    }

    // ─────────────────────────────────────────────
    //  트리거 등록 / 해제
    // ─────────────────────────────────────────────
    public void RegisterTrigger(InteractionTrigger trigger)
    {
        if (!_triggers.Contains(trigger))
            _triggers.Add(trigger);
    }

    public void UnregisterTrigger(InteractionTrigger trigger)
    {
        _triggers.Remove(trigger);
        if (_active == trigger)
        {
            _active = null;
            UpdateUI();
        }
    }

    // ─────────────────────────────────────────────
    //  가장 가까운 트리거 갱신
    // ─────────────────────────────────────────────
    void RefreshClosest()
    {
        if (_triggers.Count == 0)
        {
            if (_active != null) { _active = null; UpdateUI(); }
            return;
        }

        InteractionTrigger closest  = null;
        float              minSqDist = float.MaxValue;
        Vector3            playerPos = _playerTransform.position;

        for (int i = _triggers.Count - 1; i >= 0; i--)
        {
            var t = _triggers[i];
            if (t == null) { _triggers.RemoveAt(i); continue; }
            if (!t.isActiveAndEnabled) continue;   // 꺼 둔 진행 트리거는 대상이 아니다(2026-10-25 — 예전에는 GameObject 만 봤다)
            if (t.IsEmptyOnInspectable) continue;  // 조사 물건에 남은 빈 트리거 — 조사를 막지 않게(2026-11-01 (2) 냉장고 · 부엌 마시멜로)

            float d = (t.transform.position - playerPos).sqrMagnitude;
            if (d < minSqDist) { minSqDist = d; closest = t; }
        }

        if (closest != _active)
        {
            _active = closest;
            UpdateUI();
        }
    }

    // ─────────────────────────────────────────────
    //  UI
    // ─────────────────────────────────────────────
    void UpdateUI()
    {
        if (_ui == null) _ui = InteractionTextUI.Instance;
        if (_ui == null) return;

        if (_active == null) { _ui.Hide(); return; }

        // 접근 표시는 세이브 포인트와 솔에만 붙는다 (C-16-8 · F-8-6).
        // 무엇이 중요한지를 게임이 먼저 알려주면 D-S#07 의 헛수고 설계와 충돌한다.
        if (!_active.showPrompt) { _ui.Hide(); return; }

        if (_active.hideTextAfterFirstView && _active.hasShownText)
            _ui.Hide();
        else
        {
            HintManager.ShowHint("interact_key",
                $"[{SettingsPanelUI.KeyLabel(SettingsManager.Instance?.keyInteract ?? KeyCode.E)}] 키로 상호작용할 수 있습니다.");
            _ui.Show(_active.message);
            _active.hasShownText = true;
        }
    }

    // ─────────────────────────────────────────────
    //  유틸
    // ─────────────────────────────────────────────
    public void SetCooldown(float time) => _cooldown = time;
    public bool IsCoolingDown           => _cooldown > 0f;
    public bool HasActiveTarget         => _active != null;
    /// <summary>지금 대상 트리거(없으면 null).</summary>
    public InteractionTrigger ActiveTarget => _active;
    /// <summary>대상을 지금 다시 고른다(키를 누른 프레임에 쓴다).</summary>
    public void RefreshNow() { if (_playerTransform != null) RefreshClosest(); }

    void TryFindPlayer()
    {
        if (PlayerStats.Instance != null)
            _playerTransform = PlayerStats.Instance.transform;
        else
        {
            var p = GameObject.FindGameObjectWithTag("Player");
            if (p != null) _playerTransform = p.transform;
        }
    }
}