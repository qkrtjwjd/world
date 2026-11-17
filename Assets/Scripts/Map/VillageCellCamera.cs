using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 마을 칸 카메라(우편함 25 · E-85 · F-3-9 마을 예외 · 보호 구역 §2 사용자 승인 2026-11-17).
/// 마을을 5×4 칸(마을 평면도 정리 v1.1)으로 나누고, 마을 조작 구간에서는 카메라를 루가 있는 칸 하나에 묶는다.
///
/// <list type="bullet">
/// <item>칸 판정은 루의 위치 · 경계값은 <c>Resources/동선값.asset</c> 의 「마을칸_*」(고치면 다음 실행부터).</item>
/// <item>칸이 화면보다 작은 축은 칸 가운데 고정, 큰 축은 칸 안에서만 따라간다 — <see cref="CameraFollow"/> 가 이 칸 사각형으로 제한한다.</item>
/// <item>칸 경계를 넘으면 「마을칸_넘김_초」 동안 옆 칸으로 스크롤한다. 조작 · 순찰 · 시간은 멈추지 않는다. 경계 위 왕복은 「마을칸_여유」로 막는다.</item>
/// <item>추적(<see cref="CameraDirector.Mode.Track"/>) 중에만 칸에 묶는다. 컷신 고정 · 스크롤은 예전대로 두고, 추적으로 돌아오면 칸으로 돌아온다.</item>
/// <item>옆 칸 가림은 하지 않는다(사용자 취소 2026-11-17).</item>
/// <item>세라가 길로 이어진 옆 칸에 있으면 세라의 기존 빛(F-3-8)의 등장 축(<see cref="SeraLightDirector.presence"/>)만 올린다 — 가까울수록 밝다.
/// 새 빛 · 스프라이트 · 셰이더를 만들지 않고 반경 · 색은 그대로라, 세라가 화면 가장자리 가까이 왔을 때만 그 빛이 화면에 새어 들어온다(E-85-2).
/// 지금 칸에 들어오면 등장 축은 원래 값으로 돌아간다. 발각 판정과 무관하다.</item>
/// </list>
///
/// 씬 파일에는 없다 — MapScene 에 「마을 카메라 경계」 구역이 있으면 씬 로드 때 스스로 생긴다.
/// </summary>
[DefaultExecutionOrder(1001)]
public class VillageCellCamera : MonoBehaviour
{
    public static VillageCellCamera Instance { get; private set; }

    /// <summary>마을 돌담 안쪽을 덮는 카메라 구역 이름(MapScene).</summary>
    public const string VillageZoneName = "마을 카메라 경계";

    // ─── 값(동선값.asset) ──────────────────────────────────────────────
    static float V(string n, float d) => MoveValues.Get(n, d);

    float[] _xs;   // 열 경계 6개(왼 → 오른)
    float[] _ys;   // 행 경계 5개(위 → 아래) — A 행이 위
    float _hysteresis, _scrollSeconds, _presenceMax, _lightDistance;
    bool _mergePlaza, _enabledValue;

    // ─── 상태 ─────────────────────────────────────────────────────────
    Rect _village;
    int _cur = -1;                 // 지금 칸 묶음 번호
    int[] _groupOf;                // (행 * 5 + 열) → 묶음 번호
    readonly List<Rect> _groups = new List<Rect>();
    readonly List<string> _groupNames = new List<string>();
    HashSet<long> _links;          // 길로 이어진 묶음 쌍
    Transform _lu;

    SeraLightDirector _seraLight;
    float _basePresence = -1f;     // 처음 본 등장 축 값 — 지금 칸 · 먼 칸이면 이 값으로 돌아간다
    float _presenceNow = -1f;

    /// <summary>지금 칸 이름(A1 · C3+C4 …). 시험 · 기록용.</summary>
    public string CurrentCellName => _cur >= 0 ? _groupNames[_cur] : "-";
    public float ScrollSeconds => _scrollSeconds;
    /// <summary>세라 빛의 지금 등장 축 값(1 = 평소). 시험 · 기록용.</summary>
    public float SeraPresenceNow => _seraLight != null ? _seraLight.presence : -1f;

    // ─── 생성 ─────────────────────────────────────────────────────────
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Hook()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (Instance != null) return;
        foreach (var z in FindObjectsByType<CameraBoundZone>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (z.name != VillageZoneName || z.gameObject.scene != scene) continue;
            var go = new GameObject("마을 칸 카메라 [Auto]");
            SceneManager.MoveGameObjectToScene(go, scene);
            var v = go.AddComponent<VillageCellCamera>();
            v.Init(z.GetComponent<BoxCollider2D>());
            return;
        }
    }

    void Init(BoxCollider2D zone)
    {
        Instance = this;
        var b = zone.bounds;   // 켜진 트리거 · 회전 없음(실측 x −24.19~16.87 · y −32.06~6.76)
        _village = Rect.MinMaxRect(b.min.x, b.min.y, b.max.x, b.max.y);
        LoadValues();
        BuildGroups();
        Dbg.Log($"[마을칸] 켬 — 돌담 {_village} · 칸 {_groups.Count}개 · 광장 묶음 {_mergePlaza} · 넘김 {_scrollSeconds}초 · 여유 {_hysteresis}");
    }

    void OnDestroy() { if (Instance == this) Instance = null; }

    void LoadValues()
    {
        _enabledValue = V("마을칸_사용", 1f) >= 0.5f;
        _xs = new[]
        {
            V("마을칸_열경계_0", _village.xMin), V("마을칸_열경계_1", -16.0f), V("마을칸_열경계_2", -7.8f),
            V("마을칸_열경계_3", 0.45f), V("마을칸_열경계_4", 8.7f), V("마을칸_열경계_5", _village.xMax),
        };
        _ys = new[]
        {
            V("마을칸_행경계_0", _village.yMax), V("마을칸_행경계_1", -2.95f), V("마을칸_행경계_2", -12.65f),
            V("마을칸_행경계_3", -22.35f), V("마을칸_행경계_4", _village.yMin),
        };
        _hysteresis    = Mathf.Max(0f, V("마을칸_여유", 0.25f));
        _scrollSeconds = Mathf.Max(0.01f, V("마을칸_넘김_초", 0.3f));
        _mergePlaza    = V("마을칸_광장묶음", 1f) >= 0.5f;
        _presenceMax   = Mathf.Max(1f, V("마을칸_세라빛_등장최대", 4f));
        _lightDistance = Mathf.Max(0.1f, V("마을칸_세라빛_거리", 8.21f));
    }

    void BuildGroups()
    {
        _groupOf = new int[20];
        for (int r = 0; r < 4; r++)
            for (int c = 0; c < 5; c++)
            {
                int i = r * 5 + c;
                // 광장(솔 · 분수)이 3 · 4열 경계에 걸린다 — C3 · C4 를 한 칸으로(명령 25 · 3절 임시안)
                if (_mergePlaza && r == 2 && c == 3) { _groupOf[i] = _groupOf[i - 1]; _groups[_groupOf[i]] = Union(_groups[_groupOf[i]], CellRect(r, c)); _groupNames[_groupOf[i]] += "+C4"; continue; }
                _groupOf[i] = _groups.Count;
                _groups.Add(CellRect(r, c));
                _groupNames.Add($"{(char)('A' + r)}{c + 1}");
            }
    }

    Rect CellRect(int r, int c) => Rect.MinMaxRect(_xs[c], _ys[r + 1], _xs[c + 1], _ys[r]);
    static Rect Union(Rect a, Rect b) => Rect.MinMaxRect(Mathf.Min(a.xMin, b.xMin), Mathf.Min(a.yMin, b.yMin), Mathf.Max(a.xMax, b.xMax), Mathf.Max(a.yMax, b.yMax));

    int RawGroupAt(Vector2 p)
    {
        int c = 0, r = 0;
        while (c < 4 && p.x >= _xs[c + 1]) c++;
        while (r < 3 && p.y < _ys[r + 1]) r++;
        return _groupOf[r * 5 + c];
    }

    Transform Lu
    {
        get
        {
            if (_lu == null)
            {
                if (PlayerStats.Instance != null) _lu = PlayerStats.Instance.transform;
                else { var p = GameObject.FindWithTag("Player"); if (p != null) _lu = p.transform; }
            }
            return _lu;
        }
    }

    /// <summary>루의 지금 칸을 갱신한다(여유 포함). 컷신 중에도 돈다 — 추적으로 돌아올 때 맞는 칸으로 간다.</summary>
    void UpdateCell(Vector2 lu)
    {
        int raw = RawGroupAt(lu);
        if (_cur < 0) { _cur = raw; return; }
        if (raw == _cur) return;
        Rect cur = _groups[_cur];
        Rect wide = Rect.MinMaxRect(cur.xMin - _hysteresis, cur.yMin - _hysteresis, cur.xMax + _hysteresis, cur.yMax + _hysteresis);
        if (wide.Contains(lu)) return;   // 경계 위 왕복 — 아직 넘어가지 않는다
        Dbg.Log($"[마을칸] {_groupNames[_cur]} → {_groupNames[raw]} (루 {lu.x:0.00}, {lu.y:0.00})");
        _cur = raw;
    }

    /// <summary>루가 돌담 안에 있는가.</summary>
    public bool LuInVillage => Lu != null && _village.Contains((Vector2)Lu.position);

    /// <summary>
    /// <see cref="CameraFollow"/> 가 매 프레임 묻는다. 추적 중 · 루가 마을 안이면 지금 칸 사각형을 준다.
    /// <paramref name="passThrough"/> 는 루가 마을 안인데 컷신(고정 · 스크롤) 중일 때 — 카메라를 제한하지 않고 그 자리에 둔다
    /// (칸 가운데에서 고정한 뒤 마을 경계로 튀지 않게. 스크롤 목표는 <see cref="CameraDirector"/> 가 이미 경계 안으로 자른다).
    /// </summary>
    public bool TryGetCell(out Rect cell, out bool passThrough)
    {
        cell = default; passThrough = false;
        if (!_enabledValue || Lu == null) return false;
        Vector2 lu = Lu.position;
        if (!_village.Contains(lu)) return false;
        UpdateCell(lu);
        var cd = CameraDirector.Instance;
        bool tracking = cd == null || cd.CurrentMode == CameraDirector.Mode.Track;
        var cf = CameraFollow.Instance;
        if (cf != null && cf.target != null && cf.target != Lu) tracking = false;   // 앵커 · 다른 대상을 보는 중
        if (!tracking) { passThrough = true; return false; }
        cell = _groups[_cur];
        return true;
    }

    // ─── 세라 빛 ──────────────────────────────────────────────────────

    long Key(int a, int b) => a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;

    /// <summary>
    /// 길로 이어진 칸 쌍 — 이웃한 두 칸의 맞닿은 선을 따라 루 크기 상자가 설 빈자리가 있으면 이어진 것으로 본다.
    /// 마을 블록 · 돌담 · 건물(Wall)이 막는다. 처음 한 번 잰다.
    /// </summary>
    void BuildLinks()
    {
        _links = new HashSet<long>();
        if (Lu == null) return;
        int mask = Physics2D.GetLayerCollisionMask(Lu.gameObject.layer);
        var box = new Vector2(0.64f, 0.51f);
        bool Free(Vector2 p)
        {
            foreach (var c in Physics2D.OverlapBoxAll(p, box, 0f, mask))
                if (!c.isTrigger && !c.transform.IsChildOf(Lu)) return false;
            return true;
        }
        for (int r = 0; r < 4; r++)
            for (int c = 0; c < 5; c++)
            {
                int g = _groupOf[r * 5 + c];
                if (c < 4)
                {
                    int h = _groupOf[r * 5 + c + 1];
                    if (h != g) for (float y = _ys[r + 1] + 0.3f; y < _ys[r] - 0.3f; y += 0.25f) if (Free(new Vector2(_xs[c + 1], y))) { _links.Add(Key(g, h)); break; }
                }
                if (r < 3)
                {
                    int h = _groupOf[(r + 1) * 5 + c];
                    if (h != g) for (float x = _xs[c] + 0.3f; x < _xs[c + 1] - 0.3f; x += 0.25f) if (Free(new Vector2(x, _ys[r + 1]))) { _links.Add(Key(g, h)); break; }
                }
            }
        var names = new List<string>();
        foreach (var k in _links) names.Add(_groupNames[(int)(k >> 32)] + "-" + _groupNames[(int)(k & 0xffffffff)]);
        Dbg.Log($"[마을칸] 길로 이어진 칸 {_links.Count}쌍: {string.Join(" ", names)}");
    }

    /// <summary>두 칸 묶음이 맞닿아 있고 길로 이어졌는가(위 · 아래 · 왼쪽 · 오른쪽).</summary>
    public bool Linked(int a, int b)
    {
        if (a == b || a < 0 || b < 0) return false;
        if (_links == null) BuildLinks();
        return _links.Contains(Key(a, b));
    }

    void LateUpdate()
    {
        var patrol = SeraPatrol.Instance;
        if (patrol == null) return;
        if (_seraLight == null)
        {
            _seraLight = patrol.GetComponentInChildren<SeraLightDirector>();
            if (_seraLight == null) return;
        }
        if (_basePresence < 0f) { _basePresence = _seraLight.presence; _presenceNow = _basePresence; }

        float want = _basePresence;
        if (_enabledValue && patrol.isActiveAndEnabled && Lu != null && LuInVillage && _cur >= 0)
        {
            Vector2 s = patrol.transform.position;
            int sg = _village.Contains(s) ? RawGroupAt(s) : -1;
            if (Linked(_cur, sg))
            {
                // 지금 칸 경계까지의 거리 — 가까울수록 밝다
                Rect c = _groups[_cur];
                float dx = Mathf.Max(c.xMin - s.x, 0f, s.x - c.xMax);
                float dy = Mathf.Max(c.yMin - s.y, 0f, s.y - c.yMax);
                float k = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy) / _lightDistance);
                want = Mathf.Lerp(_basePresence, _basePresence * _presenceMax, k);
            }
        }
        // 0.3초쯤에 걸쳐 부드럽게(칸 넘김과 같은 박자)
        float rate = Mathf.Max(0.01f, _basePresence * (_presenceMax - 1f)) / Mathf.Max(0.01f, _scrollSeconds);
        _presenceNow = Mathf.MoveTowards(_presenceNow, want, rate * Time.deltaTime);
        if (!Mathf.Approximately(_seraLight.presence, _presenceNow)) _seraLight.SetPresence(_presenceNow);
    }

    void OnDisable()
    {
        if (_seraLight != null && _basePresence >= 0f) _seraLight.SetPresence(_basePresence);
    }
}
