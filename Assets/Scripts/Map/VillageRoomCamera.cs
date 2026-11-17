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
///       세라가 루의 방에 들어오는 프레임에 꺼진다. 입구마다 Point Light 2D 하나 — 전역 조명 · 화면 색 효과 · 머티리얼 · 정렬 레이어는 건드리지 않는다.
///       발각 판정과 무관하다.</item>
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
    Color _lightColor;
    bool _enabledValue;

    // 상태
    Rect _village;
    int _cur = -1;
    Transform _lu;

    class Entrance { public int a, b; public Vector2 p; public Light2D light; public float now; }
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
        _lightRadius = Mathf.Max(0.1f, V("길입구빛_반경", 3f));
        _lightFade   = Mathf.Max(0.01f, V("길입구빛_켜짐꺼짐_초", 0.3f));
        _lightColor  = new Color(V("길입구빛_색_R", 0.98f), V("길입구빛_색_G", 0.85f), V("길입구빛_색_B", 0.45f), 1f);
        Dbg.Log($"[마을방] 켬 — 돌담 {_village} · 방 20개 · 넘김 {_scrollSeconds}초 · 여유 {_hysteresis}");
    }

    void OnDestroy() { if (Instance == this) Instance = null; }

    static string RoomName(int g) => $"{(char)('A' + g / 5)}{g % 5 + 1}";
    Rect RoomRect(int g) { int r = g / 5, c = g % 5; return Rect.MinMaxRect(_xs[c], _ys[r + 1], _xs[c + 1], _ys[r]); }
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
        if (!Tracking()) { passThrough = true; return false; }
        room = RoomRect(_cur);
        return true;
    }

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
        Light2D template = SeraPatrol.Instance != null ? SeraPatrol.Instance.GetComponentInChildren<Light2D>(true) : null;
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
                    e.light = MakeLight(e.p, template, $"길 입구 빛 {RoomName(a)}-{RoomName(b)}");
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

    static readonly FieldInfo SortingLayersField = typeof(Light2D).GetField("m_ApplyToSortingLayers", BindingFlags.Instance | BindingFlags.NonPublic);

    Light2D MakeLight(Vector2 p, Light2D template, string lightName)
    {
        var go = new GameObject(lightName);
        go.transform.SetParent(transform, false);
        go.transform.position = new Vector3(p.x, p.y, 0f);
        go.SetActive(false);
        var l = go.AddComponent<Light2D>();
        l.lightType = Light2D.LightType.Point;
        if (template != null)
        {
            l.blendStyleIndex = template.blendStyleIndex;
            l.falloffIntensity = template.falloffIntensity;
            if (SortingLayersField != null) SortingLayersField.SetValue(l, template.targetSortingLayers.Clone());
        }
        l.pointLightInnerRadius = 0f;
        l.pointLightOuterRadius = _lightRadius;
        l.pointLightInnerAngle = 360f;
        l.pointLightOuterAngle = 360f;
        l.color = _lightColor;
        l.intensity = 0f;
        l.shadowsEnabled = false;
        l.enabled = false;
        go.SetActive(true);
        return l;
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
            if (seraRoom == _cur) e.now = 0f;   // 세라가 루의 방에 들어오는 프레임에 꺼진다
            else e.now = Mathf.MoveTowards(e.now, want, rate * Time.deltaTime);
            e.light.intensity = e.now;
            bool on = e.now > 0.0001f;
            if (e.light.enabled != on) e.light.enabled = on;
        }
    }
}
