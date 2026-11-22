using UnityEditor;
using UnityEditor.SceneManagement;

/// <summary>
/// 에디터 메뉴 「무채색 낙원 ▸ 장면 다시 보기」(우편함 18 · 항목 9). 재생 중이면 바로 그 장면으로 가고,
/// 재생 중이 아니면 타이틀부터 재생을 시작한 뒤 그 장면으로 간다(열린 씬 · 씬 파일은 바뀌지 않는다).
/// </summary>
public static class SceneReplayMenu
{
    const string Root = "무채색 낙원/장면 다시 보기/";

    static void Go(string id)
    {
        if (EditorApplication.isPlaying) { SceneReplay.Play(id); return; }
        SessionState.SetString("SceneReplay.Pending", id);
        EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>("Assets/Scenes/TitleScene.unity");
        EditorApplication.playModeStateChanged -= ClearStart;
        EditorApplication.playModeStateChanged += ClearStart;
        EditorApplication.EnterPlaymode();
    }

    static void ClearStart(PlayModeStateChange s)
    {
        if (s != PlayModeStateChange.EnteredEditMode) return;
        EditorSceneManager.playModeStartScene = null;
        EditorApplication.playModeStateChanged -= ClearStart;
    }

    [MenuItem(Root + "S01 집 밤 처음부터")]        static void S01()  => Go("S01");
    [MenuItem(Root + "S02 세라 개입")]             static void S02()  => Go("S02");
    [MenuItem(Root + "S04A 세 개의 접시")]          static void S04A() => Go("S04A");
    [MenuItem(Root + "S04B 초인종")]               static void S04B() => Go("S04B");
    [MenuItem(Root + "S04C 엿듣기")]               static void S04C() => Go("S04C");
    [MenuItem(Root + "S04D 쪽지")]                 static void S04D() => Go("S04D");
    [MenuItem(Root + "S04E 질문과 부정")]           static void S04E() => Go("S04E");
    [MenuItem(Root + "S04F 마당의 각설탕")]          static void S04F() => Go("S04F");
    [MenuItem(Root + "S04G 마당인데요")]            static void S04G() => Go("S04G");
    [MenuItem(Root + "S04H 한번만 더 와요")]         static void S04H() => Go("S04H");
    [MenuItem(Root + "S06 현관 손잡이")]            static void S06()  => Go("S06");
    [MenuItem(Root + "BE01 집 배드 엔딩")]          static void BE01() => Go("BE01");
    [MenuItem(Root + "S14 마을 진입")]              static void S14()  => Go("S14");
    [MenuItem(Root + "S16 쿠루 재회")]              static void S16()  => Go("S16");
    [MenuItem(Root + "S17D 쿠루 앞장")]             static void S17D() => Go("S17D");
    [MenuItem(Root + "S19D 쿠루 퇴장")]             static void S19D() => Go("S19D");
    [MenuItem(Root + "S17E 루 앞장 · 쿠루 멈춤")]    static void S17E() => Go("S17E");
    [MenuItem(Root + "S19E 놓아준 뒤")]            static void S19E() => Go("S19E");
    [MenuItem(Root + "S21 결계 데모 끝")]           static void S21()  => Go("S21");
}
