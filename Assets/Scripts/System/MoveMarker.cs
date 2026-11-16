using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 자동 이동의 출발 · 경유 · 도착 표식(우편함 18 · F-3-9). 씬의 「동선」 아래 빈 오브젝트에 붙인다.
/// 이름 규칙: 동선_씬번호_누구_어디 (예: 동선_S02_세라_창가). 씬 화면에서 이름이 글자로 보이고, 끌어 옮기면 그 자리로 간다.
///
/// 코드는 <see cref="Pos"/> 로 이름을 찾아 자리를 읽는다. 표식이 없으면 코드 · 씬에 원래 있던 값을 그대로 쓴다(전과 같은 동작).
/// 어느 표식을 누가 언제 쓰는지는 우편함 동선표.md 에 있다.
/// </summary>
[DisallowMultipleComponent]
public class MoveMarker : MonoBehaviour
{
    [Tooltip("이 자리로 걸어올 때 세로 구간을 먼저 걷는다. 끄면 가로 먼저 → 세로(기본).")]
    public bool verticalFirst = false;

    [Tooltip("메모 — 누가 언제 쓰는지(동선표와 같은 말). 동작에는 쓰지 않는다.")]
    [TextArea(1, 3)] public string note = "";

    static readonly Dictionary<string, MoveMarker> _byName = new Dictionary<string, MoveMarker>();

    void OnEnable()  { _byName[name] = this; }
    void OnDisable() { if (_byName.TryGetValue(name, out var m) && m == this) _byName.Remove(name); }

    /// <summary>이름으로 표식을 찾는다. 꺼진 것까지 찾는다. 없으면 null.</summary>
    public static MoveMarker Find(string markerName)
    {
        if (string.IsNullOrEmpty(markerName)) return null;
        if (_byName.TryGetValue(markerName, out var m) && m != null) return m;
        foreach (var c in Object.FindObjectsByType<MoveMarker>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (c.name == markerName) { _byName[markerName] = c; return c; }
        return null;
    }

    /// <summary>표식 자리. 없으면 fallback(원래 값).</summary>
    public static Vector2 Pos(string markerName, Vector2 fallback)
    {
        var m = Find(markerName);
        return m != null ? (Vector2)m.transform.position : fallback;
    }

    /// <summary>그 표식으로 올 때 세로 먼저인가. 표식이 없으면 false(가로 먼저).</summary>
    public static bool VerticalFirst(string markerName)
    {
        var m = Find(markerName);
        return m != null && m.verticalFirst;
    }

#if UNITY_EDITOR
    void OnDrawGizmos()
    {
        Vector3 p = transform.position;
        Gizmos.color = verticalFirst ? new Color(0.4f, 0.8f, 1f) : new Color(1f, 0.75f, 0.2f);
        const float r = 0.12f;
        Gizmos.DrawLine(p + new Vector3(-r, 0f), p + new Vector3(r, 0f));
        Gizmos.DrawLine(p + new Vector3(0f, -r), p + new Vector3(0f, r));
        Gizmos.DrawWireSphere(p, r);
        var style = new GUIStyle(UnityEditor.EditorStyles.miniBoldLabel);
        style.normal.textColor = Gizmos.color;
        UnityEditor.Handles.Label(p + new Vector3(0.14f, 0.14f), verticalFirst ? name + " (세로 먼저)" : name, style);
    }
#endif
}
