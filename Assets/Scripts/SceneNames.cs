/// <summary>
/// 씬 이름 상수 모음.
/// 씬 이름을 바꿀 때 이 파일 한 곳만 수정하면 됩니다.
/// </summary>
public static class SceneNames
{
    public const string Title       = "TitleScene";
    public const string Intro       = "IntroScene";
    public const string Home        = "Home";
    public const string Map         = "MapScene";
    public const string Battle      = "BattleScene";
    public const string Shelter     = "Shelter";
    public const string BadEnding   = "BadEndingScene";
    public const string Credits     = "CreditsScene";

    /// <summary>
    /// 화면에 보이는 장소 이름(이어하기 · 저장 슬롯 · 그만두기 안내). 예전엔 「MapScene」「Home」 같은 씬 이름이 그대로 나왔다.
    /// MapScene 은 마을과 숲이 한 씬이라 둘을 함께 적는다. 표에 없는 씬은 씬 이름 그대로.
    /// </summary>
    public static string DisplayName(string sceneName) => sceneName switch
    {
        Home      => "집",
        Map       => "마을 · 숲",
        Shelter   => "쉼터",
        Intro     => "처음",
        BadEnding => "끝",
        _         => sceneName,
    };

    // 현실/환상은 씬이 아니라 한 씬 안에서 F키로 오간다.
    // 상태는 DaggerFilterController.IsRealityView 를 볼 것. (2026-08-27 DarkReality 씬 폐기)
}
