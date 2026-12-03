using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 튜토리얼 힌트 표시 매니저 (DontDestroyOnLoad 자동 생성).
///
/// 사용처:
///   - 조작법 안내 힌트 → <see cref="ShowHint(string, string, float)"/>
///   - 같은 id는 게임 통산 1회만 표시 (PlayerPrefs "Hint_Shown_{id}" 기록)
///   - 설정: showTutorialHints = false 이면 표시하지 않음 (기록도 하지 않음)
///
/// Inspector 배치 불필요. 씬에서 <c>HintManager.ShowHint("interact_key", "...")</c> 로 호출.
/// </summary>
public class HintManager : MonoBehaviour
{
    // ── 싱글톤 ──────────────────────────────────────────────────────────────
    public static HintManager Instance
    {
        get
        {
            if (_instance == null) CreateInstance();
            return _instance;
        }
    }
    static HintManager _instance;

    const string PrefsPrefix = "Hint_Shown_";

    static readonly Color PanelBg = new Color(0.10f, 0.10f, 0.12f, 0.85f);
    static readonly Color IconCol = new Color(1.00f, 0.85f, 0.40f);

    // ── 내부 상태 ────────────────────────────────────────────────────────────
    CanvasGroup   _group;
    TMP_Text      _bodyText;
    Coroutine     _activeCoroutine;
    RectTransform _panelRt;
    RectTransform _bodyRt;
    Image         _bg;
    GameObject    _iconGo;

    // 작은 힌트(ShowSmallHint) — 첫 조작 씬의 이동 안내처럼 「방해가 되지 않는 선에서」 띄우는 것 (D S#01 문단 30).
    static readonly Vector2 PanelSize      = new Vector2(420f, 64f);
    static readonly Vector2 SmallPanelSize = new Vector2(132f, 18f);
    const float BodyFontSize      = 15f;
    const float SmallBodyFontSize = 9f;
    const float SmallBgAlpha      = 0.45f;

    // ── 자동 생성 ────────────────────────────────────────────────────────────
    static void CreateInstance()
    {
        var root = new GameObject("HintManager [Auto]");
        DontDestroyOnLoad(root);

        var canvas = root.AddComponent<Canvas>();
        canvas.renderMode   = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 94;   // 게임 UI 위, 테두리 효과(95) 아래
        UiCanvasScale.Add(root);   // 640x360 Expand — 단일 출처

        _instance = root.AddComponent<HintManager>();
        _instance.BuildUI(root.transform);
        SettingsManager.OnShowTutorialHintsChanged += _instance.OnSettingChanged;
    }

    void BuildUI(Transform parent)
    {
        // 좌하단 힌트 패널 (우상단=목표 UI, 하단 중앙=대화 패널과 충돌 회피)
        var panel = new GameObject("HintPanel");
        panel.transform.SetParent(parent, false);
        var bg = panel.AddComponent<Image>();
        bg.color = PanelBg;
        bg.raycastTarget = false;
        _bg = bg;

        var rt = panel.GetComponent<RectTransform>();
        _panelRt = rt;
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 0f);
        rt.pivot     = new Vector2(0f, 0f);
        rt.anchoredPosition = new Vector2(24f, 24f);
        rt.sizeDelta = PanelSize;

        _group = panel.AddComponent<CanvasGroup>();
        _group.alpha = 0f;
        _group.blocksRaycasts = false;

        // 💡 아이콘
        var iconGo = new GameObject("Icon");
        _iconGo = iconGo;
        iconGo.transform.SetParent(panel.transform, false);
        var icon = iconGo.AddComponent<TextMeshProUGUI>();
        icon.text      = "!";
        icon.fontSize  = 26f;
        icon.fontStyle = FontStyles.Bold;
        icon.color     = IconCol;
        icon.alignment = TextAlignmentOptions.Center;
        icon.raycastTarget = false;
        var iconRt = iconGo.GetComponent<RectTransform>();
        iconRt.anchorMin = new Vector2(0f, 0f);
        iconRt.anchorMax = new Vector2(0f, 1f);
        iconRt.pivot     = new Vector2(0f, 0.5f);
        iconRt.anchoredPosition = new Vector2(8f, 0f);
        iconRt.sizeDelta = new Vector2(36f, 0f);

        // 본문
        var textGo = new GameObject("Body");
        textGo.transform.SetParent(panel.transform, false);
        _bodyText = textGo.AddComponent<TextMeshProUGUI>();
        _bodyText.fontSize  = BodyFontSize;
        _bodyText.color     = Color.white;
        _bodyText.alignment = TextAlignmentOptions.MidlineLeft;
        _bodyText.raycastTarget = false;
        var textRt = textGo.GetComponent<RectTransform>();
        _bodyRt = textRt;
        textRt.anchorMin = new Vector2(0f, 0f);
        textRt.anchorMax = new Vector2(1f, 1f);
        textRt.offsetMin = new Vector2(48f, 6f);
        textRt.offsetMax = new Vector2(-12f, -6f);
    }

    void OnDestroy()
    {
        if (_instance == this)
        {
            SettingsManager.OnShowTutorialHintsChanged -= OnSettingChanged;
            _instance = null;
        }
    }

    void OnSettingChanged(bool isEnabled)
    {
        if (!isEnabled) HideCurrent();
    }

    // ── 퍼블릭 API ──────────────────────────────────────────────────────────

    /// <summary>
    /// 튜토리얼 힌트를 표시한다. 같은 id는 게임 통산 1회만 표시.
    /// 설정 OFF 상태에서는 표시하지 않으며 기록도 남기지 않는다(나중에 켜면 다시 볼 수 있음).
    /// </summary>
    public static void ShowHint(string id, string text, float duration = 4f)
    {
        if (!(SettingsManager.Instance?.showTutorialHints ?? true)) return;
        if (HasShown(id)) return;

        PlayerPrefs.SetInt(PrefsPrefix + id, 1);
        Instance.Play(text, duration, small: false);
    }

    /// <summary>
    /// 작은 힌트 — 아이콘 없이 한 줄, 반투명 바탕. 규칙(통산 1회 · 설정 OFF 시 미표시)은 <see cref="ShowHint"/> 와 같다.
    /// </summary>
    public static void ShowSmallHint(string id, string text, float duration = 4f)
    {
        if (!(SettingsManager.Instance?.showTutorialHints ?? true)) return;
        if (HasShown(id)) return;

        PlayerPrefs.SetInt(PrefsPrefix + id, 1);
        Instance.Play(text, duration, small: true);
    }

    /// <summary>
    /// 글자만 있는 힌트(우편함 41 · D E-81) — 바탕 판 · 아이콘 없이 문장만 작은 글자로, 지금 힌트 자리에.
    /// <paramref name="duration"/> 초가 지나거나 <paramref name="dismissKey"/> 를 누르면(먼저 오는 쪽) 지운다. 진행은 막지 않는다.
    /// 규칙(통산 1회 · 설정 OFF 시 미표시)은 <see cref="ShowHint"/> 와 같다.
    /// </summary>
    public static void ShowPlainHint(string id, string text, float duration, float fontSize, KeyCode dismissKey)
    {
        if (!(SettingsManager.Instance?.showTutorialHints ?? true)) return;
        if (HasShown(id)) return;

        PlayerPrefs.SetInt(PrefsPrefix + id, 1);
        var m = Instance;
        m.ApplySize(false);                       // 자리 · 글자 칸은 지금 힌트 그대로
        m._iconGo.SetActive(false);               // 아이콘 없음
        var c = PanelBg; c.a = 0f; m._bg.color = c;   // 바탕 판 없음(다음 ShowHint 의 ApplySize 가 되돌린다)
        m._bodyText.fontSize = fontSize;
        m._bodyText.text = text;
        if (m._activeCoroutine != null) m.StopCoroutine(m._activeCoroutine);
        m._activeCoroutine = m.StartCoroutine(m.PlainHintRoutine(duration, dismissKey));
        Dbg.Log($"[힌트] 글자만 힌트 시작 — {id} · 유지 {duration:0.0}초 · 글자 {fontSize:0} · 프레임 {Time.frameCount} · 시각 {Time.unscaledTime:0.00}");
    }

    IEnumerator PlainHintRoutine(float duration, KeyCode dismissKey)
    {
        // 나타남 · 사라짐 시간은 HintRoutine 과 같은 0.3초 · 키를 누르면 그때부터 사라진다.
        const float fade = 0.3f;
        float t = 0f;
        bool dismissed = false;
        while (t < fade && !dismissed)
        {
            if (KeyInput.GetKeyDown(dismissKey)) dismissed = true;
            t += Time.unscaledDeltaTime;
            _group.alpha = Mathf.Clamp01(t / fade);
            yield return null;
        }
        if (!dismissed) _group.alpha = 1f;

        t = 0f;
        while (t < duration && !dismissed)
        {
            if (KeyInput.GetKeyDown(dismissKey)) dismissed = true;
            if (!MenuCovering) t += Time.unscaledDeltaTime;   // 메뉴에 가려진 동안은 시간을 세지 않는다
            yield return null;
        }
        Dbg.Log($"[힌트] 글자만 힌트 사라짐 시작 — {(dismissed ? "키" : "시간")} · 시각 {Time.unscaledTime:0.00}");

        float from = _group.alpha;
        t = 0f;
        while (t < fade)
        {
            t += Time.unscaledDeltaTime;
            _group.alpha = from * (1f - Mathf.Clamp01(t / fade));
            yield return null;
        }
        _group.alpha = 0f;
        _activeCoroutine = null;
    }

    /// <summary>
    /// 메뉴 · 설정이 힌트를 덮고 있는가. 힌트 캔버스(94)가 메뉴(96) 아래라, 예전엔 메뉴를 연 사이 힌트가 가려진 채 시간이 다 가서
    /// 통산 1회 힌트를 영영 못 봤다 — 덮인 동안은 유지 시간을 세지 않는다.
    /// </summary>
    static bool MenuCovering => MainMenuUI.IsOpen || SettingsPanelUI.IsOpen;

    /// <summary>표시 중인 힌트를 즉시 숨긴다.</summary>
    public static void HideCurrent()
    {
        if (_instance == null) return;
        if (_instance._activeCoroutine != null)
        {
            _instance.StopCoroutine(_instance._activeCoroutine);
            _instance._activeCoroutine = null;
        }
        if (_instance._group != null) _instance._group.alpha = 0f;
    }

    /// <summary>해당 id의 힌트가 이미 표시된 적 있는지.</summary>
    public static bool HasShown(string id) =>
        PlayerPrefs.GetInt(PrefsPrefix + id, 0) == 1;

    // ── 내부 ────────────────────────────────────────────────────────────────
    void Play(string text, float duration, bool small)
    {
        ApplySize(small);
        _bodyText.text = text;
        if (_activeCoroutine != null) StopCoroutine(_activeCoroutine);
        _activeCoroutine = StartCoroutine(HintRoutine(duration));
    }

    void ApplySize(bool small)
    {
        _panelRt.sizeDelta = small ? SmallPanelSize : PanelSize;
        _panelRt.anchoredPosition = small ? new Vector2(12f, 12f) : new Vector2(24f, 24f);
        _iconGo.SetActive(!small);
        _bodyText.fontSize = small ? SmallBodyFontSize : BodyFontSize;
        _bodyText.alignment = small ? TextAlignmentOptions.Center : TextAlignmentOptions.MidlineLeft;
        _bodyRt.offsetMin = small ? new Vector2(4f, 1f)  : new Vector2(48f, 6f);
        _bodyRt.offsetMax = small ? new Vector2(-4f, -1f) : new Vector2(-12f, -6f);
        var c = PanelBg;
        if (small) c.a = SmallBgAlpha;
        _bg.color = c;
    }

    IEnumerator HintRoutine(float duration)
    {
        // 페이드 인 → 유지 → 페이드 아웃 (timeScale 0 상황 대비 unscaled)
        const float fade = 0.3f;

        float t = 0f;
        while (t < fade)
        {
            t += Time.unscaledDeltaTime;
            _group.alpha = Mathf.Clamp01(t / fade);
            yield return null;
        }
        _group.alpha = 1f;

        t = 0f;
        while (t < duration)
        {
            if (!MenuCovering) t += Time.unscaledDeltaTime;   // 메뉴에 가려진 동안은 시간을 세지 않는다
            yield return null;
        }

        t = 0f;
        while (t < fade)
        {
            t += Time.unscaledDeltaTime;
            _group.alpha = 1f - Mathf.Clamp01(t / fade);
            yield return null;
        }
        _group.alpha = 0f;
        _activeCoroutine = null;
    }
}
