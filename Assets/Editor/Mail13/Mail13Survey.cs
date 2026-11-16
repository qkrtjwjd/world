using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>우편함 13번 조사용(임시). MapScene 계층 · 위치 · 콜라이더 · 컴포넌트를 파일로 뽑는다. 씬을 저장하지 않는다.</summary>
public static class Mail13Survey
{
    public static void Dump()
    {
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/MapScene.unity", OpenSceneMode.Single);
        var sb = new StringBuilder();
        foreach (var root in scene.GetRootGameObjects())
            Walk(root.transform, 0, sb);
        var outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Claude outputs", "우편함", "13"));
        Directory.CreateDirectory(outDir);
        File.WriteAllText(Path.Combine(outDir, "MapScene_계층.txt"), sb.ToString(), new UTF8Encoding(false));
        Debug.Log("[Mail13Survey] done");
    }

    static void Walk(Transform t, int depth, StringBuilder sb)
    {
        var go = t.gameObject;
        var comps = go.GetComponents<Component>().Where(c => c != null && !(c is Transform))
            .Select(c => c.GetType().Name).ToList();
        string col = "";
        foreach (var c in go.GetComponents<Collider2D>())
        {
            // 꺼진 오브젝트는 bounds 가 0 이라 꼭짓점을 직접 변환한다
            if (c is BoxCollider2D b)
            {
                var m = t.localToWorldMatrix;
                Vector2 h = b.size * 0.5f;
                var pts = new[] { new Vector2(-h.x, -h.y), new Vector2(h.x, -h.y), new Vector2(h.x, h.y), new Vector2(-h.x, h.y) }
                    .Select(p => (Vector2)m.MultiplyPoint3x4(p + b.offset)).ToArray();
                col += $" [Box{(b.isTrigger ? "T" : "")} x {pts.Min(p => p.x):0.##}~{pts.Max(p => p.x):0.##} y {pts.Min(p => p.y):0.##}~{pts.Max(p => p.y):0.##}]";
            }
            else col += $" [{c.GetType().Name}{(c.isTrigger ? "T" : "")} {c.bounds.min:0.##}~{c.bounds.max:0.##}]";
        }
        var sr = go.GetComponent<SpriteRenderer>();
        string spr = sr != null ? $" spr={(sr.sprite != null ? sr.sprite.name : "-")} ord={sr.sortingOrder}" : "";
        sb.AppendLine($"{new string(' ', depth * 2)}{go.name}{(go.activeSelf ? "" : " (꺼짐)")} @({t.position.x:0.##},{t.position.y:0.##}) {string.Join(",", comps)}{spr}{col}");
        if (depth < 6)
            foreach (Transform ch in t) Walk(ch, depth + 1, sb);
        else if (t.childCount > 0) sb.AppendLine($"{new string(' ', depth * 2 + 2)}… 자식 {t.childCount}");
    }
}
