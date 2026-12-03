using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// 모든 순간이동/씬 전환에 검은색 페이드 효과를 적용합니다.
/// DontDestroyOnLoad로 씬 전환 후에도 유지됩니다.
/// </summary>
public class TransitionManager : MonoBehaviour
{
    public static TransitionManager Instance
    {
        get
        {
            if (!_instance)
            {
                var go = new GameObject("TransitionManager [Auto]");
                _instance = go.AddComponent<TransitionManager>();
            }
            return _instance;
        }
    }
    private static TransitionManager _instance;

    [Header("오버레이")]
    [Tooltip("검은색 Image를 가진 Canvas의 CanvasGroup을 연결하세요.")]
    [SerializeField] private CanvasGroup fadeOverlay;

    [Header("설정")]
    [SerializeField] private float defaultFadeDuration = 0.3f;

    private TMP_Text _loadingText;

    // 씬 로드 시 검은 화면에서 시작해야 하는지 여부 (DoSceneTransition 이후)
    public static bool IsFadedIn { get; private set; } = false;

    private bool _isTransitioning = false;
    /// <summary>페이드 전환(방 · 씬) 진행 중인가. 검은 화면 뒤에서 옮긴 자리는 카메라를 보간하지 않는 데 쓴다(RoomTransfer).</summary>
    public bool IsTransitioning => _isTransitioning;
    private ClearSky.SimplePlayerController _ctrl;
    private Rigidbody2D _playerRb;

    private static readonly WaitForSecondsRealtime _wait02 = new WaitForSecondsRealtime(0.2f);

    /// <summary>이 시간(초) 넘게 로딩이 걸릴 때만 "로딩 중..." 을 띄운다. 가벼운 씬에선 안 보인다.</summary>
    private const float LoadingTextDelay = 0.5f;

    // ─────────────────────────────────────────────
    //  라이프사이클
    // ─────────────────────────────────────────────
    void Awake()
    {
        if (_instance == null)
        {
            _instance = this;
            DontDestroyOnLoad(gameObject);
        }
        else
        {
            Destroy(gameObject);
            return;
        }

        SceneManager.sceneLoaded += OnSceneLoaded;

        if (!fadeOverlay)
            fadeOverlay = CreateFadeOverlay();

        if (!IsFadedIn)
        {
            fadeOverlay.alpha = 0f;
            fadeOverlay.blocksRaycasts = false;
            fadeOverlay.gameObject.SetActive(false);
        }
    }

    CanvasGroup CreateFadeOverlay()
    {
        var canvasGo = new GameObject("FadeOverlay [Auto]");
        DontDestroyOnLoad(canvasGo);

        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 999;

        UiCanvasScale.Add(canvasGo);   // 640x360 Expand — 단일 출처
        canvasGo.AddComponent<GraphicRaycaster>();

        var imageGo = new GameObject("BlackImage");
        imageGo.transform.SetParent(canvasGo.transform, false);

        var image = imageGo.AddComponent<Image>();
        image.color = Color.black;

        var rect = imageGo.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        var cg = imageGo.AddComponent<CanvasGroup>();

        // 로딩 진행 텍스트 — 우하단에 조용히 표시 (LoadingTextDelay 이상 걸릴 때만)
        var loadingGo = new GameObject("LoadingText");
        loadingGo.transform.SetParent(canvasGo.transform, false);
        var loadingTxt = loadingGo.AddComponent<TextMeshProUGUI>();
        loadingTxt.text      = "";
        loadingTxt.fontSize  = 24;
        loadingTxt.color     = new Color(0.8f, 0.8f, 0.8f, 1f);
        loadingTxt.alignment = TextAlignmentOptions.BottomRight;
        var lr = loadingGo.GetComponent<RectTransform>();
        lr.anchorMin = lr.anchorMax = new Vector2(1f, 0f);   // 우하단 기준
        lr.pivot            = new Vector2(1f, 0f);
        lr.sizeDelta        = new Vector2(420f, 40f);
        lr.anchoredPosition = new Vector2(-48f, 36f);        // 화면 가장자리에서 안쪽으로
        loadingGo.SetActive(false);
        _loadingText = loadingTxt;

        return cg;
    }

    void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    // ─────────────────────────────────────────────
    //  씬 로드 콜백: 씬 전환 후 페이드 인
    // ─────────────────────────────────────────────
    void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        _ctrl = null;
        _playerRb = null;

        if (!IsFadedIn) return;

        if (fadeOverlay)
        {
            fadeOverlay.gameObject.SetActive(true);
            fadeOverlay.alpha = 1f;
            fadeOverlay.blocksRaycasts = true;
        }

        IsFadedIn = false;
        LockPlayer();
        StartCoroutine(FadeRoutine(0f, defaultFadeDuration, UnlockPlayer));
    }

    // ─────────────────────────────────────────────
    //  공개 API
    // ─────────────────────────────────────────────
    /// <summary>
    /// 검은 화면으로 페이드 아웃 → onBlack 실행 (이동 등) → 페이드 인.
    /// fadeDuration이 -1이면 기본값 사용.
    /// </summary>
    public void DoTransition(Action onBlack, float fadeDuration = -1f)
    {
        if (_isTransitioning) return;
        float dur = fadeDuration < 0f ? defaultFadeDuration : fadeDuration;
        StartCoroutine(TransitionRoutine(onBlack, dur));
    }

    /// <summary>
    /// 검은 화면으로 페이드 아웃만 수행합니다.
    /// 페이드 인은 FadeFromBlack() 으로 별도 호출하세요.
    /// </summary>
    public IEnumerator FadeToBlack(float fadeDuration = -1f)
    {
        float dur = fadeDuration < 0f ? defaultFadeDuration : fadeDuration;
        yield return StartCoroutine(FadeRoutine(1f, dur, null));
    }

    /// <summary>
    /// 검은 화면에서 페이드 인만 수행합니다.
    /// FadeToBlack() 이후에 호출하세요.
    /// </summary>
    public IEnumerator FadeFromBlack(float fadeDuration = -1f)
    {
        float dur = fadeDuration < 0f ? defaultFadeDuration : fadeDuration;
        yield return StartCoroutine(FadeRoutine(0f, dur, null));
    }

    /// <summary>
    /// 우편함 47 — 검정 페이드를 그 프레임에 걷는다(전환 연출 없음). 처음 켠 타이틀과 같은 상태로 둔다 —
    /// 알파 0 · 입력 막지 않음 · 오브젝트 꺼짐. <see cref="FadeToBlack"/> 만 하고 씬을 넘긴 쪽(데모 종료 화면)이 다음 씬 첫 프레임에 부른다.
    /// </summary>
    public void ClearFadeNow()
    {
        if (!fadeOverlay) return;
        fadeOverlay.alpha = 0f;
        fadeOverlay.blocksRaycasts = false;
        fadeOverlay.gameObject.SetActive(false);
    }

    /// <summary>
    /// 검은 화면으로 페이드 아웃 → 씬 로드 → 새 씬에서 페이드 인.
    /// </summary>
    public void DoSceneTransition(string sceneName, float fadeDuration = -1f)
    {
        if (_isTransitioning) return;
        float dur = fadeDuration < 0f ? defaultFadeDuration : fadeDuration;
        StartCoroutine(SceneTransitionRoutine(sceneName, dur));
    }

    // ─────────────────────────────────────────────
    //  코루틴
    // ─────────────────────────────────────────────
    IEnumerator TransitionRoutine(Action onBlack, float fadeDuration)
    {
        _isTransitioning = true;
        LockPlayer();

        yield return StartCoroutine(FadeRoutine(1f, fadeDuration, null, eased: true));

        onBlack?.Invoke();
        Physics2D.SyncTransforms();

        // 검은 화면에서 잠깐 머문다 — 예전엔 옮긴 그 프레임에 밝아지기 시작해 방이 바뀌는 순간이 급했다.
        //   카메라 스냅 · 물리 보간이 자리 잡을 틈도 된다. 문 · 순간이동 · 밤 시퀀스 끝(DoTransition)만이다 —
        //   씬 전환 페이드(인트로 · S#01 첫 화면 · 보호 구역 §1 · §3)는 그대로다.
        float hold = 0f;
        while (hold < RoomBlackHold) { hold += Time.unscaledDeltaTime; yield return null; }

        yield return StartCoroutine(FadeRoutine(0f, fadeDuration, null, eased: true));

        UnlockPlayer();
        _isTransitioning = false;
    }

    IEnumerator SceneTransitionRoutine(string sceneName, float fadeDuration)
    {
        _isTransitioning = true;
        LockPlayer();

        yield return StartCoroutine(FadeRoutine(1f, fadeDuration, null));

        // 로딩 텍스트는 처음부터 띄우지 않는다.
        // 가벼운 씬은 즉시 로드돼서, 예전엔 "로딩 중... 100%"가 0.2초 번쩍이고 사라져
        // 연출만 끊어먹었다. LoadingTextDelay 를 넘겨 실제로 기다리게 될 때만 보여준다.
        float loadStarted = Time.realtimeSinceStartup;
        bool  textShown   = false;

        var op = SceneManager.LoadSceneAsync(sceneName);
        if (op != null)
        {
            op.allowSceneActivation = false;
            while (op.progress < 0.9f)
            {
                if (!textShown && Time.realtimeSinceStartup - loadStarted >= LoadingTextDelay)
                {
                    textShown = true;
                    if (_loadingText != null) _loadingText.gameObject.SetActive(true);
                }
                if (textShown && _loadingText != null)
                    _loadingText.text = $"로딩 중... {(int)(op.progress / 0.9f * 100f)}%";
                yield return null;
            }

            // 텍스트를 한 번도 안 띄웠으면 100%도 보여주지 않는다 (그게 번쩍임의 정체였다)
            if (textShown && _loadingText != null) _loadingText.text = "로딩 중... 100%";
            if (textShown) yield return _wait02;
        }

        if (textShown && _loadingText != null)
        {
            _loadingText.text = "";
            _loadingText.gameObject.SetActive(false);
        }

        IsFadedIn = true;
        _isTransitioning = false;

        if (op != null)
            op.allowSceneActivation = true;
        else
            SceneManager.LoadScene(sceneName);
    }

    const float RoomBlackHold = 0.08f;

    /// <param name="eased">true 면 부드러운 곡선(smoothstep) — 방 전환(DoTransition)만 쓴다. 씬 전환 · FadeToBlack 은 예전처럼 직선.</param>
    IEnumerator FadeRoutine(float targetAlpha, float duration, Action onComplete, bool eased = false)
    {
        if (!fadeOverlay)
            fadeOverlay = CreateFadeOverlay();

        float startAlpha = fadeOverlay.alpha;
        float elapsed = 0f;

        if (targetAlpha > 0f)
        {
            fadeOverlay.gameObject.SetActive(true);
            fadeOverlay.blocksRaycasts = true;
        }

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float u = Mathf.Clamp01(elapsed / duration);
            fadeOverlay.alpha = Mathf.Lerp(startAlpha, targetAlpha, eased ? u * u * (3f - 2f * u) : u);
            yield return null;
        }

        fadeOverlay.alpha = targetAlpha;

        if (targetAlpha == 0f)
        {
            fadeOverlay.blocksRaycasts = false;
            fadeOverlay.gameObject.SetActive(false);
        }

        onComplete?.Invoke();
    }

    // ─────────────────────────────────────────────
    //  플레이어 이동 잠금
    // ─────────────────────────────────────────────
    //  잠금은 PlayerInputLock 의 계수를 거친다. 예전엔 컨트롤러를 직접 잠그고 풀어서,
    //  대사 · 컷씬이 잠가 둔 동안 페이드가 끝나면 조작이 풀렸다(반대로 대사가 페이드 중에 끝나면 검은 화면에서 풀렸다).
    //  페이드 하나가 잠금 하나만 쥔다(_holdsLock) — 씬 전환은 옛 씬에서 잡은 것을 새 씬 페이드 인 끝에 놓는다.
    bool _holdsLock;

    void LockPlayer()
    {
        if (!_ctrl)
        {
            _ctrl = FindAnyObjectByType<ClearSky.SimplePlayerController>();
            if (_ctrl != null) _playerRb = _ctrl.GetComponent<Rigidbody2D>();
        }
        if (!_holdsLock)
        {
            _holdsLock = true;
            PlayerInputLock.Instance.Lock();
        }
        // 씬이 바뀌면 잠금 계수는 그대로인데 컨트롤러는 새것이다 — 새 컨트롤러도 직접 잠가 둔다(풀 때는 계수가 0 이 될 때 PlayerInputLock 이 푼다).
        if (_ctrl) _ctrl.Lock();
        if (_playerRb != null) _playerRb.linearVelocity = Vector2.zero;
    }

    void UnlockPlayer()
    {
        if (!_holdsLock) return;
        _holdsLock = false;
        PlayerInputLock.Instance.Unlock();
    }
}
