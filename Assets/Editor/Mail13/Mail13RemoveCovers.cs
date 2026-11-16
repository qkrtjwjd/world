using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>우편함 13번 3절(임시): MapScene 의 「엄폐물」 루트를 지우고 저장한다.</summary>
public static class Mail13RemoveCovers
{
    public static void Run()
    {
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/MapScene.unity", OpenSceneMode.Single);
        var roots = scene.GetRootGameObjects().Where(g => g.name == "엄폐물").ToList();
        int covers = roots.Sum(r => r.GetComponentsInChildren<Transform>(true).Length - 1);
        foreach (var r in roots) Object.DestroyImmediate(r);
        EditorSceneManager.MarkSceneDirty(scene);
        bool ok = EditorSceneManager.SaveScene(scene);
        Debug.Log($"[Mail13RemoveCovers] 루트 {roots.Count}개 · 자식 {covers}개 삭제 · 저장 {ok}");
    }
}
