using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>
/// 마을 방 카메라와 길 입구 빛(우편함 26 · E-85 · F-3-8 일곱 번째 자리 · F-3-9 마을 예외 · 보호 구역 §2 사용자 승인 2026-11-18).
///
/// <list type="bullet">
/// <item>마을은 방 5 × 4(마을 평면도 정리 1 · 11절). 방 경계는 <c>Resources/동선값.asset</c> 의 「마을방_*」.</item>
/// <item>마을 조작 구간(추적 중 · 루가 돌담 안)에서 <see cref="CameraFollow"/> 는 루를 따라가되 루가 있는 방 경계에서 멈춘다 —
///       옆 방은 화면에 들어오지 않는다. 가리는 막 · 오버레이는 없다.</item>
/// <item>방 경계를 넘으면 「마을방_넘김_초」 동안 옆 방으로 스크롤한다. 조작 · 순찰 · 시간은 멈추지 않는다. 경계 위 왕복은 「마을방_여유」로 막는다.</item>
/// <item>컷신(고정 · 스크롤)은 예전대로 두고, 추적으로 돌아오는 프레임에 방 카메라로 돌아온다.</item>
/// <item>세라가 루의 방과 길로 이어진 옆 방에 있으면 그 방으로 통하는 길 입구(방 경계 위)의 빛이 세라와 그 입구 사이 거리로만 밝아진다.
///       세라가 루의 방에 들어오면 「길입구빛_켜짐꺼짐_초」에 걸쳐 사라진다. 발각 판정과 무관하다.
///       우편함 27(사용자 결정 2026-11-22): 2D 빛 대신 입구마다 반투명 빛 그림(SpriteRenderer) 하나 — 가운데가 진하고 가장자리로 투명해지는
///       단색 그라데이션(코드로 만든 투명도 텍스처 · 집 세라 빛무리와 같은 방식)에 황금색을 곱하고 밝기는 알파로 낸다.
///       머티리얼은 프로젝트에 이미 있는 URP 「Sprite-Unlit-Default」(Resources/Items/apple 이 쓰는 것)를 그대로 빌린다 — 새 머티리얼 · 셰이더 없음.
///       전역 조명 · 화면 색 효과 · 정렬 레이어는 건드리지 않는다(같은 정렬 레이어 안 순서 값만).</item>
/// <item>우편함 27: S#14 처럼 루가 아닌 다른 방을 보여 줘야 하는 컷신은 <see cref="ShowRoomOf"/> 로 그 방으로 넘어가고
///       <see cref="ClearShowRoom"/> 로 루의 방에 돌아온다(넘김과 같은 방식 · 같은 시간).</item>
/// <item>우편함 27: 「마을발각_같은방만」이 1이면 세라 시야는 루와 같은 방일 때만 쌓인다(<see cref="BlocksSight"/>).</item>
/// </list>
/// 씬 파일에는 없다 — MapScene 에 「마을 카메라 경계」 구역이 있으면 씬 로드 때 스스로 생긴다.
/// </summary>
[DefaultExecutionOrder(1001)]
public class VillageRoomCamera : MonoBehaviour
{
    public static VillageRoomCamera Instance { get; private set; }
    public const string VillageZoneName = "마을 카메라 경계";

    static float V(string n, float d) => MoveValues.Get(n, d);

    // 값
    float[] _xs, _ys;   // 열 경계 6(왼 → 오른) · 행 경계 5(위 → 아래, A 가 위)
    float _hysteresis, _scrollSeconds;
    float _lightMax, _lightFar, _lightRadius, _lightFade;
    float _glowSize; int _glowOrder;
    Color _lightColor;
    bool _enabledValue;
    bool _sameRoomOnly;

    // 상태
    Rect _village;
    int _cur = -1;
    int _shown = -1;   // ShowRoomOf 로 보여 주는 방(없으면 −1)
    Transform _lu;

    class Entrance { public int a, b; public Vector2 p; public SpriteRenderer glow; public float now; }
    readonly List<Entrance> _entrances = new List<Entrance>();
    bool _entrancesBuilt;

    public string CurrentRoomName => _cur >= 0 ? RoomName(_cur) : "-";
    public float ScrollSeconds => _scrollSeconds;
    public int EntranceCount => _entrances.Count;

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
            var go = new GameObject("마을 방 카메라 [Auto]");
            SceneManager.MoveGameObjectToScene(go, scene);
            go.AddComponent<VillageRoomCamera>().Init(z.GetComponent<BoxCollider2D>());
            return;
        }
    }

    void Init(BoxCollider2D zone)
    {
        Instance = this;
        var b = zone.bounds;
        _village = Rect.MinMaxRect(b.min.x, b.min.y, b.max.x, b.max.y);
        _enabledValue  = V("마을방_사용", 1f) >= 0.5f;
        _xs = new[] { V("마을방_열경계_0", -53.75f), V("마을방_열경계_1", -33.75f), V("마을방_열경계_2", -13.75f), V("마을방_열경계_3", 6.25f), V("마을방_열경계_4", 26.25f), V("마을방_열경계_5", 46.25f) };
        _ys = new[] { V("마을방_행경계_0", 12.9375f), V("마을방_행경계_1", 1.6875f), V("마을방_행경계_2", -9.5625f), V("마을방_행경계_3", -20.8125f), V("마을방_행경계_4", -32.0625f) };
        _hysteresis    = Mathf.Max(0f, V("마을방_여유", 0.25f));
        _scrollSeconds = Mathf.Max(0.01f, V("마을방_넘김_초", 0.3f));
        _lightMax    = Mathf.Max(0f, V("길입구빛_최대세기", 0.7f));
        _lightFar    = Mathf.Max(0.01f, V("길입구빛_0되는거리", 20f));
        _lightRadius = Mathf.Max(0.1f, V("길입구빛_반경", 3f));   // 우편함 27 부터 사용 안 함(2D 빛을 그림으로 바꿈)
        _lightFade   = Mathf.Max(0.01f, V("길입구빛_켜짐꺼짐_초", 0.3f));
        _lightColor  = new Color(V("길입구빛_색_R", 0.98f), V("길입구빛_색_G", 0.85f), V("길입구빛_색_B", 0.45f), 1f);
        _glowSize    = Mathf.Max(0.1f, V("길입구빛_그림크기", 3f));
        _glowOrder   = Mathf.RoundToInt(V("길입구빛_정렬순서", 1f));
        _sameRoomOnly = V("마을발각_같은방만", 1f) >= 0.5f;
        Dbg.Log($"[마을방] 켬 — 돌담 {_village} · 방 20개 · 넘김 {_scrollSeconds}초 · 여유 {_hysteresis} · 같은 방만 발각 {_sameRoomOnly}");
    }

    void OnDestroy() { if (Instance == this) Instance = null; }

    static string RoomName(int g) => $"{(char)('A' + g / 5)}{g % 5 + 1}";
    Rect RoomRect(int g) { int r = g / 5, c = g % 5; return Rect.MinMaxRect(_xs[c], _ys[r + 1], _xs[c + 1], _ys[r]); }

    // ─── 우편함 30 — 읽기용(솔의 출구 길 멈춤 · 반짝임이 쓴다) ─────────────────────

    /// <summary>그 점이 든 방의 사각형(돌담 밖이면 빈 사각형).</summary>
    public Rect RoomRectOf(Vector2 p) { int g = RoomOf(p); return g >= 0 ? RoomRect(g) : default; }

    /// <summary>두 점이 든 두 방 사이 길 입구(첫 번째). 입구를 아직 안 쟀으면 지금 잰다(루가 있을 때만).</summary>
    public bool TryGetEntrance(Vector2 inA, Vector2 inB, out Vector2 at)
    {
        at = default;
        int a = RoomOf(inA), b = RoomOf(inB);
        if (a < 0 || b < 0 || a == b) return false;
        if (!_entrancesBuilt && Lu != null) BuildEntrances();
        foreach (var e in _entrances)
            if ((e.a == a && e.b == b) || (e.a == b && e.b == a)) { at = e.p; return true; }
        return false;
    }

    static Sprite _sharedGlow;
    /// <summary>길 입구 빛과 같은 코드 투명도 그라데이션(흰색 · 1유닛). 한 장을 같이 쓴다.</summary>
    public static Sprite SharedGlowSprite() => _sharedGlow != null ? _sharedGlow : (_sharedGlow = MakeGlowSprite());

    /// <summary>길 입구 빛과 같은 기존 Unlit 스프라이트 머티리얼(새로 만들지 않음 · 없으면 null).</summary>
    public static Material SharedUnlitMaterial() => FindUnlitSpriteMaterial();
    int RoomAt(Vector2 p)
    {
        int c = 0, r = 0;
        while (c < 4 && p.x >= _xs[c + 1]) c++;
        while (r < 3 && p.y < _ys[r + 1]) r++;
        return r * 5 + c;
    }
    /// <summary>그 점이 든 방(돌담 밖이면 −1).</summary>
    public int RoomOf(Vector2 p) => _village.Contains(p) ? RoomAt(p) : -1;
    public string RoomNameOf(Vector2 p) { int g = RoomOf(p); return g >= 0 ? RoomName(g) : "-"; }
    public Rect CurrentRoomRect => _cur >= 0 ? RoomRect(_cur) : default;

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

    /// <summary>
    /// 우편함 37 — 지금 방(루의 방으로 보는 방)을 그 점이 든 방으로 정한다. 그다음부터는 평소 규칙(경계 + 「마을방_여유」)대로 바뀐다.
    /// S#14 가 끝난 뒤 루가 C3 · C4 경계에 서 있어도 C4(솔의 방)로 돌아가게 쓴다. 마을 밖 점이면 아무것도 안 한다.
    /// </summary>
    public void SetCurrentRoomOf(Vector2 p)
    {
        int g = RoomOf(p);
        if (g < 0 || g == _cur) return;
        Dbg.Log($"[마을방] 지금 방을 {RoomName(g)} 로 정함(이전 {(_cur >= 0 ? RoomName(_cur) : "-")})");
        _cur = g;
    }

    void UpdateRoom(Vector2 lu)
    {
        int raw = RoomAt(lu);
        if (_cur < 0) { _cur = raw; return; }
        if (raw == _cur) return;
        Rect cur = RoomRect(_cur);
        Rect wide = Rect.MinMaxRect(cur.xMin - _hysteresis, cur.yMin - _hysteresis, cur.xMax + _hysteresis, cur.yMax + _hysteresis);
        if (wide.Contains(lu)) return;
        Dbg.Log($"[마을방] {RoomName(_cur)} → {RoomName(raw)} (루 {lu.x:0.00}, {lu.y:0.00})");
        _cur = raw;
    }

    public bool LuInVillage => Lu != null && _village.Contains((Vector2)Lu.position);

    /// <summary>
    /// <see cref="CameraFollow"/> 가 매 프레임 묻는다. 추적 중 · 루가 마을 안이면 지금 방 사각형.
    /// <paramref name="passThrough"/> — 루가 마을 안인데 컷신(고정 · 스크롤) 중: 카메라를 자르지 않고 그 자리에 둔다.
    /// </summary>
    public bool TryGetRoom(out Rect room, out bool passThrough)
    {
        room = default; passThrough = false;
        if (!_enabledValue || Lu == null) return false;
        Vector2 lu = Lu.position;
        if (!_village.Contains(lu)) return false;
        UpdateRoom(lu);
        if (_shown >= 0) { room = RoomRect(_shown); return true; }   // 우편함 27 — 컷신이 보여 달라는 방(넘김 방식 그대로)
        if (!Tracking()) { passThrough = true; return false; }
        room = RoomRect(_cur);
        return true;
    }

    /// <summary>
    /// 우편함 27 · S#14 — 그 점이 든 방이 루의 방과 다르면 그 방으로 넘어가 보여 준다(넘김과 같은 방식 · 「마을방_넘김_초」).
    /// 같은 방이거나 마을 밖이면 아무것도 하지 않는다(카메라를 움직이지 않는다). 넘어갔으면 true.
    /// </summary>
    public bool ShowRoomOf(Vector2 p)
    {
        if (!_enabledValue || Lu == null) return false;
        Vector2 lu = Lu.position;
        if (!_village.Contains(lu)) return false;
        UpdateRoom(lu);
        int g = RoomOf(p);
        if (g < 0 || g == _cur) return false;
        _shown = g;
        Dbg.Log($"[마을방] 컷신 — {RoomName(_cur)} 에서 {RoomName(g)} 를 보여 줌");
        return true;
    }

    /// <summary>우편함 27 — <see cref="ShowRoomOf"/> 를 풀어 루의 방으로 돌아온다(넘김과 같은 방식).</summary>
    public void ClearShowRoom()
    {
        if (_shown < 0) return;
        Dbg.Log($"[마을방] 컷신 끝 — {RoomName(_shown)} 에서 루의 방 {CurrentRoomName} 로");
        _shown = -1;
    }

    public string ShownRoomName => _shown >= 0 ? RoomName(_shown) : "-";

    /// <summary>
    /// 우편함 28 — <see cref="ShowRoomOf"/> 로 넘어간 화면이 그 방 안에 다 들어왔으면(넘김이 끝났으면) true.
    /// 보여 주는 방이 없으면 true. 읽기만 한다.
    /// </summary>
    public bool ShownRoomInView
    {
        get
        {
            if (_shown < 0) return true;
            var cam = Camera.main;
            if (cam == null) return true;
            float h = cam.orthographicSize, w = h * cam.aspect;
            Vector2 c = cam.transform.position;
            Rect r = RoomRect(_shown);
            const float eps = 0.02f;
            return c.x - w >= r.xMin - eps && c.x + w <= r.xMax + eps && c.y - h >= r.yMin - eps && c.y + h <= r.yMax + eps;
        }
    }

    /// <summary>
    /// 우편함 27 · E-85-4 — 세라 시야를 막아야 하면 true: 「마을발각_같은방만」 1 · 방 카메라 추적 중 ·
    /// 세라와 루가 둘 다 마을 안 · 서로 다른 방(각자 발 위치로 판정). 컷신 중(추적이 아닐 때)과
    /// <paramref name="luInException"/>(S#14 트리거 안)은 지금 처리 그대로(false).
    /// </summary>
    public bool BlocksSight(Vector2 sera, Vector2 lu, bool luInException)
    {
        if (!_sameRoomOnly || !_enabledValue || luInException) return false;
        if (_shown >= 0 || !Tracking()) return false;
        int rs = RoomOf(sera), rl = RoomOf(lu);
        return rs >= 0 && rl >= 0 && rs != rl;
    }

    /// <summary>시험용 — 스위치를 바꾼다(값 에셋은 그대로).</summary>
    public bool SameRoomOnly { get => _sameRoomOnly; set => _sameRoomOnly = value; }

    bool Tracking()
    {
        var cd = CameraDirector.Instance;
        bool tracking = cd == null || cd.CurrentMode == CameraDirector.Mode.Track;
        var cf = CameraFollow.Instance;
        if (cf != null && cf.target != null && cf.target != Lu) tracking = false;
        return tracking;
    }

    // ─── 길 입구 빛 ───────────────────────────────────────────────────

    /// <summary>
    /// 길 입구 = 이웃한 두 방의 맞닿은 선 위에서 루 크기 상자가 설 수 있는 빈자리 구간의 가운데.
    /// 마을 블록 · 돌담 · 건물(단단한 콜라이더)이 막는다. 처음 한 번 잰다.
    /// </summary>
    void BuildEntrances()
    {
        _entrancesBuilt = true;
        if (Lu == null) return;
        int mask = Physics2D.GetLayerCollisionMask(Lu.gameObject.layer);
        var box = new Vector2(0.64f, 0.51f);
        bool Free(Vector2 p)
        {
            foreach (var c in Physics2D.OverlapBoxAll(p, box, 0f, mask))
                if (!c.isTrigger && !c.transform.IsChildOf(Lu)) return false;
            return true;
        }
        Sprite glowSprite = MakeGlowSprite();
        Material unlit = FindUnlitSpriteMaterial();
        if (unlit == null) Debug.LogWarning("[마을방] Sprite-Unlit-Default 머티리얼을 못 찾음(Resources/Items/apple) — 길 입구 빛 그림은 기본 머티리얼로 그린다");
        void Scan(int a, int b, Vector2 from, Vector2 to)
        {
            const float step = 0.25f;
            float len = Vector2.Distance(from, to);
            Vector2 dir = (to - from).normalized;
            float runStart = -1f;
            for (float s = 0.3f; s <= len - 0.3f + 1e-4f; s += step)
            {
                bool free = Free(from + dir * s);
                if (free && runStart < 0f) runStart = s;
                bool last = s + step > len - 0.3f + 1e-4f;
                if (runStart >= 0f && (!free || last))
                {
                    float end = free ? s : s - step;
                    var e = new Entrance { a = a, b = b, p = from + dir * ((runStart + end) * 0.5f) };
                    e.glow = MakeGlow(e.p, glowSprite, unlit, $"길 입구 빛 {RoomName(a)}-{RoomName(b)}");
                    _entrances.Add(e);
                    runStart = -1f;
                }
            }
        }
        for (int r = 0; r < 4; r++)
            for (int c = 0; c < 5; c++)
            {
                int g = r * 5 + c;
                if (c < 4) Scan(g, g + 1, new Vector2(_xs[c + 1], _ys[r + 1]), new Vector2(_xs[c + 1], _ys[r]));
                if (r < 3) Scan(g, g + 5, new Vector2(_xs[c], _ys[r + 1]), new Vector2(_xs[c + 1], _ys[r + 1]));
            }
        var names = new List<string>();
        foreach (var e in _entrances) names.Add($"{RoomName(e.a)}-{RoomName(e.b)}({e.p.x:0.0},{e.p.y:0.0})");
        Dbg.Log($"[마을방] 길 입구 {_entrances.Count}곳: {string.Join(" ", names)}");
    }

    /// <summary>
    /// 가운데가 진하고 가장자리로 갈수록 투명해지는 흰 원 — 투명도 그라데이션 한 장(명령 27 이 이것만 허용).
    /// 집 세라 빛무리(<c>SeraLightDirector.CreateFloorGlow</c>)와 같은 식(알파 = (1 − r)²).
    /// </summary>
    static Sprite MakeGlowSprite()
    {
        const int size = 64;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "길 입구 빛 [Auto]" };
        var px = new Color32[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f) / size * 2f - 1f, dy = (y + 0.5f) / size * 2f - 1f;
                float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                px[y * size + x] = new Color32(255, 255, 255, (byte)(a * a * 255f));
            }
        tex.SetPixels32(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);   // 1유닛 크기 — 크기는 localScale
    }

    /// <summary>프로젝트에 이미 있는 빛을 받지 않는 스프라이트 머티리얼(URP Sprite-Unlit-Default). 새로 만들지 않는다.</summary>
    static Material FindUnlitSpriteMaterial()
    {
        var prefab = Resources.Load<GameObject>("Items/apple");
        var sr = prefab != null ? prefab.GetComponentInChildren<SpriteRenderer>(true) : null;
        var m = sr != null ? sr.sharedMaterial : null;
        return m != null && m.shader != null && m.shader.name == "Universal Render Pipeline/2D/Sprite-Unlit-Default" ? m : null;
    }

    SpriteRenderer MakeGlow(Vector2 p, Sprite sprite, Material unlit, string glowName)
    {
        var go = new GameObject(glowName);
        go.transform.SetParent(transform, false);
        go.transform.position = new Vector3(p.x, p.y, 0f);
        go.transform.localScale = new Vector3(_glowSize, _glowSize, 1f);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        if (unlit != null) sr.sharedMaterial = unlit;
        sr.sortingLayerID = 0;          // 마을 길 · 블록 · 건물과 같은 Default 레이어
        sr.sortingOrder = _glowOrder;   // 길 · 블록(0 · −1) 위 · 인물(60) 아래
        var c = _lightColor; c.a = 0f;
        sr.color = c;
        sr.enabled = false;
        return sr;
    }

    /// <summary>입구 빛의 지금 세기 중 가장 큰 값과 그 자리. 시험 · 기록용.</summary>
    public float BrightestEntrance(out Vector2 at, out string pair)
    {
        float best = 0f; at = Vector2.zero; pair = "-";
        foreach (var e in _entrances) if (e.now > best) { best = e.now; at = e.p; pair = RoomName(e.a) + "-" + RoomName(e.b); }
        return best;
    }

    void LateUpdate()
    {
        if (!_entrancesBuilt) BuildEntrances();
        if (_entrances.Count == 0) return;

        int seraRoom = -1; Vector2 s = default;
        var patrol = SeraPatrol.Instance;
        bool active = _enabledValue && Lu != null && LuInVillage && _cur >= 0 && Tracking();
        if (active && patrol != null && patrol.isActiveAndEnabled)
        {
            s = patrol.transform.position;
            seraRoom = RoomOf(s);
        }
        float rate = _lightMax / _lightFade;
        foreach (var e in _entrances)
        {
            float want = 0f;
            bool here = seraRoom >= 0 && seraRoom != _cur && ((e.a == _cur && e.b == seraRoom) || (e.b == _cur && e.a == seraRoom));
            if (here) want = _lightMax * Mathf.Clamp01(1f - Vector2.Distance(s, e.p) / _lightFar);
            // 우편함 27 — 세라가 루의 방에 들어오면 want 0 으로 「길입구빛_켜짐꺼짐_초」에 걸쳐 사라진다(전에는 그 프레임에 바로 0).
            e.now = Mathf.MoveTowards(e.now, want, rate * Time.deltaTime);
            var c = _lightColor; c.a = Mathf.Clamp01(e.now);   // 밝기 = 알파(황금색 × 알파)
            e.glow.color = c;
            bool on = e.now > 0.0001f;
            if (e.glow.enabled != on) e.glow.enabled = on;
        }
    }
}
