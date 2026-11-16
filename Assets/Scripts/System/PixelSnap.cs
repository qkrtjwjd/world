using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// 자동 이동 중인 인물을 그릴 때만 1px(1/32 유닛)에 맞춘다(우편함 18 · 항목 2).
/// 논리 위치(물리 · 코루틴이 읽는 transform)는 그대로 두고, 카메라가 그리기 직전에 맞췄다가 다 그린 뒤 되돌린다.
/// 걷기를 시작할 때 <see cref="Begin"/>, 끝날 때 <see cref="End"/> 를 부른다(겹쳐 불러도 된다 — 횟수를 센다).
/// </summary>
public static class PixelSnap
{
    /// <summary>1px = 1/32 유닛(PPU 32 · CLAUDE.md §11).</summary>
    public const float UnitsPerPixel = 1f / 32f;

    static readonly Dictionary<Transform, int> _count = new Dictionary<Transform, int>();
    static readonly List<Transform> _active = new List<Transform>();
    static readonly List<Vector3> _true = new List<Vector3>();
    static readonly List<Vector3> _snapped = new List<Vector3>();
    static bool _hooked;

    public static void Begin(Transform t)
    {
        if (t == null) return;
        _count.TryGetValue(t, out int n);
        _count[t] = n + 1;
        Hook();
    }

    public static void End(Transform t)
    {
        if (t == null || !_count.TryGetValue(t, out int n)) return;
        if (n <= 1) _count.Remove(t); else _count[t] = n - 1;
    }

    /// <summary>센 횟수와 상관없이 끝낸다 — 코루틴을 멈춰 End 가 불리지 못했을 때.</summary>
    public static void EndAll(Transform t) { if (t != null) _count.Remove(t); }

    /// <summary>지금 맞추는 중인가(시험 로그용).</summary>
    public static bool IsSnapping(Transform t) => t != null && _count.ContainsKey(t);

    public static Vector3 Snap(Vector3 p) =>
        new Vector3(Mathf.Round(p.x / UnitsPerPixel) * UnitsPerPixel, Mathf.Round(p.y / UnitsPerPixel) * UnitsPerPixel, p.z);

    static void Hook()
    {
        if (_hooked) return;
        _hooked = true;
        RenderPipelineManager.beginContextRendering += OnBegin;
        RenderPipelineManager.endContextRendering   += OnEnd;
    }

    static void OnBegin(ScriptableRenderContext ctx, List<Camera> cams)
    {
        _active.Clear(); _true.Clear(); _snapped.Clear();
        if (_count.Count == 0) return;
        List<Transform> dead = null;
        foreach (var kv in _count)
        {
            var t = kv.Key;
            if (t == null) { (dead ??= new List<Transform>()).Add(t); continue; }
            Vector3 p = t.position, s = Snap(p);
            _active.Add(t); _true.Add(p); _snapped.Add(s);
            if (s != p) t.position = s;
        }
        if (dead != null) foreach (var t in dead) _count.Remove(t);
    }

    static void OnEnd(ScriptableRenderContext ctx, List<Camera> cams)
    {
        for (int i = 0; i < _active.Count; i++)
        {
            var t = _active[i];
            if (t != null && t.position == _snapped[i]) t.position = _true[i];   // 그리는 사이 누가 옮겼으면 그 값을 둔다
        }
        _active.Clear(); _true.Clear(); _snapped.Clear();
    }
}
