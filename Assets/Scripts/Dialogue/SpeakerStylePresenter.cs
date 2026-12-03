using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using Yarn.Unity;

/// <summary>
/// 화자 ID 기준으로 이름창 표시명과 대사 서식을 런타임에 입힌다 (F-4-4 · CLAUDE.md §5).
///
/// <para><b>왜 이 형태인가.</b> 변환기는 대사 본문만 출력하고 서식 태그를 넣지 않는다 —
/// 넣으면 다음 변환 때 사라지고 <c>#</c> 이스케이프 문제가 따라온다. 그래서 서식은
/// Dialogue Runner 쪽에서 붙여야 하는데, Yarn 의 <see cref="LinePresenter"/> 는
/// <c>sealed</c> 라 상속할 수 없다.</para>
///
/// <para><b>동작 근거.</b> <see cref="DialogueRunner"/> 는 presenter 들의
/// <c>RunLineAsync</c> 를 순서대로 시작한 뒤 <c>WhenAll</c> 로 기다린다. 각 presenter 는
/// 첫 <c>await</c> 까지 동기로 실행되고, <c>LinePresenter</c> 는 이름창 대입을
/// <b>첫 await 이전</b>에 끝낸다. 따라서 이 presenter 가 목록에서 <b>LinePresenter 뒤</b>에
/// 있으면 그 값을 덮어쓸 수 있다. 순서는 <see cref="OnDialogueStartedAsync"/> 에서 검사한다.</para>
///
/// <para><b>서식을 문자열이 아니라 TMP 속성으로 거는 이유.</b> 본문 글자는 타이프라이터가
/// await 이후에 쓰므로 <c>lineText.text</c> 를 건드려도 덮어써진다. 반면
/// <c>fontStyle</c> · <c>color</c> 는 문자열과 무관한 컴포넌트 속성이라 그대로 남는다.</para>
///
/// <para>매핑 데이터는 <c>Assets/Resources/Dialogue/SpeakerStyle.json</c> 이며
/// <c>Scenario/node_map.json</c> 에서 생성된다. 손으로 고치지 말 것 —
/// 메뉴 <c>무채색낙원/화자 스타일 갱신</c> 을 쓴다.</para>
/// </summary>
[RequireComponent(typeof(LinePresenter))]
public class SpeakerStylePresenter : DialoguePresenterBase
{
    const string StylePath = "Dialogue/SpeakerStyle";

    // 화자 없는 줄의 매핑 키. yarn 에서 화자 없이 나가는 줄은 [자막] 나레이션뿐이다 (F-8-9).
    // 이름창은 LinePresenter 가 이미 끄므로 여기서는 서식(이탤릭)을 입히는 것이 목적이다.
    const string NarrationStyleId = "나레이션";

    [Tooltip("이름창·본문을 소유한 LinePresenter. 비우면 같은 오브젝트에서 찾는다.")]
    [SerializeField] LinePresenter linePresenter;

    [Tooltip("이름창의 배경 상자. 비우면 배경은 건드리지 않는다. " +
             "⚠ LinePresenter 의 characterNameContainer 가 이름 '텍스트' 만 가리키고 있어서 " +
             "필요하다. 배경과 텍스트가 형제라 텍스트만 꺼지면 빈 상자가 남는다.")]
    [SerializeField] GameObject nameBackground;

    [Tooltip("끄면 매핑을 적용하지 않는다. 원인 격리용.")]
    [SerializeField] bool applyStyles = true;

    /// <summary>
    /// 이름 배경 상자를 켜고 끈다.
    ///
    /// <para>이름 텍스트와 배경이 <b>형제</b>라서 따로 꺼야 한다. Yarn 의
    /// <c>characterNameContainer</c> 는 텍스트만 가리키고 있어, 그것만 끄면
    /// 빈 상자가 화면에 남는다 — 세라의 목소리(S#21C)처럼 이름을 띄우지 않는 줄에서
    /// 「대사창에 문장만 뜬다」(E-62-4)가 성립하지 않는다.</para>
    /// </summary>
    void SetNameBackground(bool on)
    {
        if (nameBackground != null) nameBackground.SetActive(on);
    }

    // 프리팹 기본값. 매핑이 없는 화자에서 여기로 되돌린다.
    FontStyles _baseFontStyle;
    Color      _baseColor;
    bool       _baseCached;

    static Dictionary<string, Entry> _styles;

    // ── 데이터 ────────────────────────────────────────────────────────
    [System.Serializable]
    class Entry
    {
        public string id;
        public string display;
        public bool   italic;
        public string color;      // "#d4c97a" 또는 빈 문자열
        public float  cps;        // 우편함 46 — 글자 속도(자/초). 0 이면 설정값 그대로(예전과 같음)
    }

    [System.Serializable]
    class Table { public Entry[] entries; }

    static Dictionary<string, Entry> Styles
    {
        get
        {
            if (_styles == null) Build();
            return _styles;
        }
    }

    static void Build()
    {
        _styles = new Dictionary<string, Entry>();

        var json = Resources.Load<TextAsset>(StylePath);
        if (json == null)
        {
            Debug.LogWarning($"[SpeakerStylePresenter] 매핑 파일이 없습니다: Resources/{StylePath}. " +
                             "메뉴 [무채색낙원/화자 스타일 갱신] 을 실행하세요.");
            return;
        }

        Table table;
        try { table = JsonUtility.FromJson<Table>(json.text); }
        catch (System.Exception e)
        {
            Debug.LogError($"[SpeakerStylePresenter] 매핑 파일을 읽지 못했습니다: {e.Message}");
            return;
        }

        if (table?.entries == null) return;
        foreach (var e in table.entries)
            if (!string.IsNullOrEmpty(e.id)) _styles[e.id] = e;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Reset() { _styles = null; CurrentSpeakerId = null; _nextLineScale = 1f; }

    // ── 한 줄만 작게 ──────────────────────────────────────────────────
    // D S#04H 문단 281 「이 대사는 자막 크기를 평소보다 작게 표시한다」. 대사 문구에 태그를 붙이지 않고
    // 바로 앞 커맨드로 건다 — 문구가 바뀌면 정본 대조(diff_vs_current)에 걸린다.
    // 글자 크기 설정(YarnCommandBridge.ApplyTextSize)이 정한 크기에 배율만 곱하고, 다음 줄에서 되돌린다.
    const float SmallLineScale = 0.8f;
    static float _nextLineScale = 1f;

    bool  _sizeScaled;
    float _sizeBefore;
    float _sizeScaledTo;

    // <<small_line>> — 바로 다음 대사 한 줄만 글자를 작게 띄운다.
    [YarnCommand("small_line")]
    public static void SmallNextLine() => _nextLineScale = SmallLineScale;

    void ApplyLineScale()
    {
        RestoreLineScale();
        float scale = _nextLineScale;
        _nextLineScale = 1f;
        var body = linePresenter != null ? linePresenter.lineText : null;
        if (body == null || Mathf.Approximately(scale, 1f)) return;

        _sizeBefore   = body.fontSize;
        _sizeScaledTo = _sizeBefore * scale;
        body.fontSize = _sizeScaledTo;
        _sizeScaled   = true;
    }

    void RestoreLineScale()
    {
        if (!_sizeScaled) return;
        _sizeScaled = false;
        var body = linePresenter != null ? linePresenter.lineText : null;
        // 그 사이 글자 크기 설정이 바뀌어 다시 쓰였으면 그 값을 존중한다.
        if (body != null && Mathf.Approximately(body.fontSize, _sizeScaledTo))
            body.fontSize = _sizeBefore;
    }

    /// <summary>
    /// 지금 표시 중인 줄의 화자 ID(<c>LocalizedLine.CharacterName</c>). 화자 없는 줄은 null.
    /// 대사 글자 소리(<see cref="DialogueBlipHandler"/>)가 같은 판정을 쓰려고 읽는다.
    /// </summary>
    public static string CurrentSpeakerId { get; private set; }

    /// <summary>매핑 표에 있는 화자인지. 표에 없는 화자는 루({$이름})다.</summary>
    public static bool IsMappedSpeaker(string id) => !string.IsNullOrEmpty(id) && Styles.ContainsKey(id);

    // ── Presenter ─────────────────────────────────────────────────────
    void Awake()
    {
        if (linePresenter == null) linePresenter = GetComponent<LinePresenter>();
    }

    public override YarnTask OnDialogueStartedAsync()
    {
        CacheBaseline();
        WarnIfOrderedBeforeLinePresenter();
        return YarnTask.CompletedTask;
    }

    public override YarnTask RunLineAsync(LocalizedLine line, LineCancellationToken token)
    {
        // 동기 프롤로그에서만 처리한다. await 를 두면 LinePresenter 의 대입 순서를 놓친다.
        CurrentSpeakerId = line?.CharacterName;
        if (applyStyles && linePresenter != null) Apply(line);
        ApplyLineScale();
        return YarnTask.CompletedTask;
    }

    public override YarnTask OnDialogueCompleteAsync()
    {
        RestoreBaseline();
        RestoreSpeed();
        RestoreLineScale();
        _nextLineScale = 1f;
        return YarnTask.CompletedTask;
    }

    // ── 적용 ──────────────────────────────────────────────────────────
    void Apply(LocalizedLine line)
    {
        CacheBaseline();

        string id = line?.CharacterName;
        // LinePresenter 와 같은 판정(IsNullOrWhiteSpace)이어야 이름창을 끈 줄과 어긋나지 않는다.
        if (string.IsNullOrWhiteSpace(id)) id = NarrationStyleId;
        Styles.TryGetValue(id, out Entry style);
        ApplySpeed(style);

        var body = linePresenter.lineText;
        var nameText = linePresenter.characterNameText;
        var nameBox = linePresenter.characterNameContainer != null
            ? linePresenter.characterNameContainer
            : (nameText != null ? nameText.gameObject : null);

        if (style == null)
        {
            // 매핑에 없는 화자(루 등). 이름은 LinePresenter 가 쓴 그대로 두고 서식만 되돌린다.
            RestoreBaseline();
            // ⚠ 배경은 되돌려 준다. 앞 줄이 이름 없는 화자였으면 꺼진 채로 남아,
            //   이름만 배경 없이 뜨는 그림이 된다.
            SetNameBackground(!string.IsNullOrWhiteSpace(line?.CharacterName));
            return;
        }

        // 표시명 — 빈 문자열이면 이름창 자체를 띄우지 않는다.
        // 루독백이 여기 해당한다. 루의 이름은 {$이름} 변수라 고정 문자열이 뜨면
        // 이름 커스터마이즈와 충돌한다 (CLAUDE.md §5).
        if (string.IsNullOrEmpty(style.display))
        {
            if (nameBox != null) nameBox.SetActive(false);
            SetNameBackground(false);
        }
        else if (nameText != null)
        {
            if (nameBox != null) nameBox.SetActive(true);
            SetNameBackground(true);
            nameText.text = style.display;
        }

        if (body == null) return;

        body.fontStyle = style.italic
            ? _baseFontStyle | FontStyles.Italic
            : _baseFontStyle;

        body.color = (!string.IsNullOrEmpty(style.color) &&
                      ColorUtility.TryParseHtmlString(style.color, out var c))
            ? c
            : _baseColor;
    }

    // ── 우편함 46 — 화자별 글자 속도(「금방 갈게」 36자/초) ─────────────
    // cps 가 있는 화자의 줄에서만 타자기 속도를 바꾸고, 다음 줄 · 대화 끝에서 설정값(lettersPerSecond)으로 되돌린다.
    // cps 가 없는 화자만 나오는 대화에서는 아무것도 하지 않는다(예전과 같음).
    bool _speedOverridden;

    void ApplySpeed(Entry style)
    {
        if (style != null && style.cps > 0f)
        {
            if (linePresenter != null && linePresenter.Typewriter is LetterTypewriter lt)
            {
                // 설정의 대사 속도 배율도 곱한다 — 예전엔 이 화자 줄만 「빠르게」를 골라도 36자/초 그대로였다.
                float mul = SettingsManager.Instance != null && SettingsManager.Instance.dialogueSpeed > 0f
                    ? SettingsManager.Instance.dialogueSpeed : 1f;
                lt.CharactersPerSecond = Mathf.Max(1, Mathf.RoundToInt(style.cps * mul));
                _speedOverridden = true;
            }
            return;
        }
        RestoreSpeed();
    }

    void RestoreSpeed()
    {
        if (!_speedOverridden) return;
        _speedOverridden = false;
        if (linePresenter != null && linePresenter.Typewriter is LetterTypewriter lt)
            lt.CharactersPerSecond = Mathf.Max(1, linePresenter.lettersPerSecond);
    }

    void CacheBaseline()
    {
        if (_baseCached || linePresenter == null || linePresenter.lineText == null) return;
        _baseFontStyle = linePresenter.lineText.fontStyle;
        _baseColor     = linePresenter.lineText.color;
        _baseCached    = true;
    }

    void RestoreBaseline()
    {
        if (!_baseCached || linePresenter == null || linePresenter.lineText == null) return;
        linePresenter.lineText.fontStyle = _baseFontStyle;
        linePresenter.lineText.color     = _baseColor;
    }

    /// <summary>
    /// 목록 순서가 뒤집혀 있으면 이름창이 원래 ID 로 되돌아간다. 조용히 실패하지 않게 짚는다.
    /// </summary>
    void WarnIfOrderedBeforeLinePresenter()
    {
        var runner = DialogueRunner.FindRunner(this);
        if (runner == null) return;

        var list = runner.DialoguePresenters.ToList();
        int mine = list.IndexOf(this);
        int theirs = list.IndexOf(linePresenter);

        if (mine < 0)
        {
            Debug.LogWarning("[SpeakerStylePresenter] DialogueRunner 의 Dialogue Presenters 목록에 " +
                             "등록돼 있지 않습니다. 이름창 표시명과 서식이 적용되지 않습니다.", this);
        }
        else if (theirs >= 0 && mine < theirs)
        {
            Debug.LogWarning("[SpeakerStylePresenter] 목록에서 LinePresenter 보다 앞에 있습니다 " +
                             $"({mine} < {theirs}). LinePresenter 가 이름창을 나중에 덮어쓰므로 " +
                             "표시명이 화자 ID 그대로 보입니다. 순서를 뒤로 옮기세요.", this);
        }
    }
}
