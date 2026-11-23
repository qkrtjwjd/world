using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 우편함 47 — 데모 종료 뒤 타이틀(E-80 · D-S#21C [UI] · 연출 강화 10 항목 7).
///
/// <para><b>표시</b> — 데모 종료 화면 「인형화 00%」가 뜬 프레임에 PlayerPrefs <see cref="SeenKey"/> = 1 을 저장한다.
/// 저장 슬롯과 별개다(SaveManager 의 슬롯 · 체크포인트 · 되감기 키와 이름이 다르고, 새 게임 · 슬롯 지우기가 지우지 않는다).</para>
///
/// <para><b>타이틀</b> — 표시가 있으면 타이틀 화면을 열 때마다 처음부터(전환 연출 없이) 채도 0 으로 그리고
/// 소리를 내지 않는다(AudioListener.pause). 메뉴 조작 · 글자는 그대로다. 남은 게이지에 기대지 않는다 — 표시로만 정한다.
/// 타이틀을 떠나면 둘 다 되돌린다.</para>
///
/// <para><b>검정 걷기</b> — 종료 화면은 <see cref="TransitionManager.FadeToBlack"/> 만 하고 씬을 넘기므로
/// 검정 페이드가 타이틀 위에 남았다(요청 83 · 84). 다음 씬 첫 프레임에 그 자리에서 걷는다 — 처음 켠 타이틀과 같은 상태.</para>
/// </summary>
public static class DemoEndTitle
{
    /// <summary>시험 뒤 지우려면 이 키를 지운다(에디터: 레지스트리 이름 뒤에 _h숫자가 붙는다).</summary>
    public const string SeenKey = "Demo.EndSeen";

    public static bool HasSeenEnd => PlayerPrefs.GetInt(SeenKey, 0) == 1;

    static bool _clearFadeOnNextLoad;
    static bool _pausedByTitle;

    /// <summary>종료 화면 「인형화 00%」가 뜬 프레임에 부른다.</summary>
    public static void MarkSeen()
    {
        PlayerPrefs.SetInt(SeenKey, 1);
        PlayerPrefs.Save();
        Dbg.Log($"[타이틀] 데모 종료 표시 저장 — {SeenKey} = 1 · 프레임 {Time.frameCount}");
    }

    /// <summary>씬을 넘기기 직전에 부른다 — 다음 씬 첫 프레임에 남은 검정 페이드를 걷는다.</summary>
    public static void ClearFadeOnNextLoad() => _clearFadeOnNextLoad = true;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Init()
    {
        _clearFadeOnNextLoad = false;
        _pausedByTitle = false;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    /// <summary>
    /// 첫 씬(게임을 켜자마자 열리는 타이틀) — 에디터에서 열린 씬으로 재생을 시작하면 sceneLoaded 가 오지 않을 수 있다
    /// (사본 실측: 껐다 켠 타이틀에서 적용 안 됨). 첫 씬이 열린 직후 한 번 더 같은 판정을 한다.
    /// </summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void ApplyToFirstScene() => OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single) return;

        if (_clearFadeOnNextLoad)
        {
            _clearFadeOnNextLoad = false;
            TransitionManager.Instance?.ClearFadeNow();
            Dbg.Log($"[타이틀] 남은 검정 페이드 걷음 — {scene.name} 첫 프레임 {Time.frameCount}");
        }

        bool title = scene.name == SceneNames.Title;
        bool gray = title && HasSeenEnd;
        RealityGradeRenderPass.ForceGray = gray;

        if (gray)
        {
            AudioManager.Instance?.StopAllBGM();
            AudioManager.Instance?.StopAllLoops();
            AudioListener.pause = true;
            _pausedByTitle = true;
        }
        else if (_pausedByTitle)
        {
            AudioListener.pause = false;
            _pausedByTitle = false;
        }
        if (title) Dbg.Log($"[타이틀] 열림 — 데모 종료 표시 {HasSeenEnd} → 채도 0 {gray} · 소리 멈춤 {gray}");
    }
}
