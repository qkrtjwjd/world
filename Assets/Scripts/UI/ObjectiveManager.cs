using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Objective Panel 중앙 관리 싱글턴.
/// 목표 문구는 늘 띄워 두지 않는다(E-81-1 · F-5-3). 바뀔 때 패널을 0.3초에 나타내 3초 보인 뒤
/// 0.3초에 지운다. 접힌 HUD(hudPanel)로 남기지 않는다 — hudPanel 은 배선 호환으로만 두고 늘 꺼 둔다.
/// 현재 목표 문자열은 <see cref="CurrentBody"/> 와 JournalManager 에 남아 다시 볼 수 있다.
/// 마을(MapScene)에 들어서면 현재 목표를 비운다(E-81-1 문단 1867).
/// </summary>
public class ObjectiveManager : MonoBehaviour
{
    public static ObjectiveManager Instance { get; private set; }

    [Header("전체 목표 패널 (5초 후 자동 숨김)")]
    public GameObject objectivePanel;
    public TMP_Text objectiveHeaderText;
    public TMP_Text objectiveBodyText;

    [Header("화면 우상단 HUD")]
    public GameObject hudPanel;
    public TMP_Text hudText;

    [Header("표시 시간 (F-5-3: 나타남 0.3초 · 3초 · 사라짐 0.3초)")]
    public float fadeInSeconds  = 0.3f;
    public float holdSeconds    = 3f;
    public float fadeOutSeconds = 0.3f;

    private Coroutine _autoHideCoroutine;
    private string _currentBody;
    private string _currentHeader;

    /// <summary>지금 목표(화면에서 지운 뒤에도 남는다). 없으면 빈 문자열.</summary>
    public string CurrentBody   => _currentBody ?? string.Empty;
    public string CurrentHeader => _currentHeader ?? string.Empty;
    private int _hudSuppressCount = 0;

    // ── 대사 중 목표 패널 억제 (2026-08-08) ──────────────────────────
    // 목표 패널은 대사창 위에 그려져 대사를 통째로 가린다.
    // yarn 의 <<show_objective>> 는 대사 재생 도중에 실행되므로, 대사가 끝날 때까지
    // 표시를 미뤘다가 종료 시점에 띄운다.
    private bool   _dialogueRunning;
    private bool   _hasPendingObjective;
    private string _pendingHeader;
    private string _pendingBody;

    // 설정 메뉴 "목표 UI 표시" 상태 (false면 모든 ShowObjective를 무시)
    bool _objectiveUIEnabled = true;

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        DialogueEvents.OnDialogueStarted += OnDialogueStarted;
        DialogueEvents.OnDialogueEnded   += OnDialogueEnded;
        SettingsManager.OnShowObjectiveUIChanged += SetObjectiveUIEnabled;
        SceneManager.sceneLoaded += OnSceneLoaded;
        _objectiveUIEnabled = SettingsManager.Instance?.showObjectiveUI ?? true;
    }

    /// <summary>
    /// 씬을 통째로 바꾸면 HUD 숨김을 처음부터 센다. 컷신 · 대화의 숨김은 씬을 넘어 이어지지 않는다 —
    /// 넘어가서도 숨겨야 하는 연출(BE#02 집 파트)은 새 씬에서 다시 HideHUD 를 부른다.
    /// 세지 않으면 S#21 데모 끝이 HUD 를 숨긴 채 타이틀로 가서, 새 게임에서 대화가 끝나도 HUD 가 돌아오지 않았다(2026-10-05).
    /// </summary>
    void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (Instance != this || mode != LoadSceneMode.Single) return;
        _hudSuppressCount = 0;
        _dialogueRunning  = false;
        HudCanvas.SetSuppressed(false);

        // 타이틀에는 목표가 없다. 그만두기로 돌아오면 HUD 가 남아 상자가 그대로 보였다(2026-11-06).
        if (scene.name == SceneNames.Title) ResetCutscene();

        // 마을 · 숲에는 원고에 목표가 없다 — 집에서 들고 온 목표를 비운다(E-81-1 문단 1867).
        //   JournalManager 기록 · 저장 데이터는 건드리지 않는다(완료 처리하면 체크포인트 저장이 돈다).
        if (scene.name == SceneNames.Map) ClearObjective();
    }

    /// <summary>현재 목표를 비우고 패널을 바로 내린다. 대사 중에 밀어 둔 목표도 버린다.</summary>
    public void ClearObjective()
    {
        if (_autoHideCoroutine != null) { StopCoroutine(_autoHideCoroutine); _autoHideCoroutine = null; }
        if (objectivePanel != null) objectivePanel.SetActive(false);
        if (hudPanel != null) hudPanel.SetActive(false);
        _currentBody         = string.Empty;
        _currentHeader       = string.Empty;
        _hasPendingObjective = false;
    }

    bool _coveredByPanel;

    /// <summary>저장 · 불러오기 패널이 떠 있는 동안 목표 상자를 가린다. 접힌 HUD 를 두지 않으므로 닫아도 되살리지 않는다.</summary>
    public void SetCoveredByPanel(bool covered)
    {
        if (_coveredByPanel == covered) return;
        _coveredByPanel = covered;
        if (hudPanel != null) hudPanel.SetActive(false);
    }

    void OnDestroy()
    {
        DialogueEvents.OnDialogueStarted -= OnDialogueStarted;
        DialogueEvents.OnDialogueEnded   -= OnDialogueEnded;
        SettingsManager.OnShowObjectiveUIChanged -= SetObjectiveUIEnabled;
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    // ── 대사 시작/종료 ───────────────────────────────────────────────
    void OnDialogueStarted()
    {
        _dialogueRunning = true;

        // 이미 떠 있던 목표 패널도 대사창을 가린다. 접어 둔다.
        if (_autoHideCoroutine != null) { StopCoroutine(_autoHideCoroutine); _autoHideCoroutine = null; }
        if (objectivePanel != null) objectivePanel.SetActive(false);

        HideHUD();
    }

    void OnDialogueEnded()
    {
        _dialogueRunning = false;
        RestoreHUD();

        // 대사 중에 밀어 둔 목표가 있으면 이제 띄운다.
        if (!_hasPendingObjective) return;
        _hasPendingObjective = false;
        ShowObjectiveNow(_pendingHeader, _pendingBody);
    }

    void SetObjectiveUIEnabled(bool enabled)
    {
        _objectiveUIEnabled = enabled;
        if (!enabled)
        {
            if (objectivePanel != null) objectivePanel.SetActive(false);
            if (hudPanel       != null) hudPanel.SetActive(false);
        }
        // 다시 켜도 지난 목표를 되살려 띄우지 않는다 — 목표는 바뀔 때만 뜬다(E-81-1).
    }

    /// <summary>
    /// 전체 패널을 표시하고 잠시 뒤 자동으로 HUD로 전환한다.
    /// 대사가 재생 중이면 대사가 끝날 때까지 표시를 미룬다 — 목표 패널이 대사창을 덮기 때문이다.
    /// </summary>
    public void ShowObjective(string header, string body)
    {
        // 저널 기록은 UI 표시 설정·대사 진행과 무관하게 항상 즉시 남긴다
        JournalManager.Add(header, body);
        if (!_objectiveUIEnabled) return;

        if (_dialogueRunning)
        {
            _pendingHeader       = header;
            _pendingBody         = body;
            _hasPendingObjective = true;
            return;
        }

        ShowObjectiveNow(header, body);
    }

    /// <summary>실제 표시. 저널 기록은 하지 않는다(ShowObjective 가 이미 남겼다).</summary>
    void ShowObjectiveNow(string header, string body)
    {
        _currentBody   = body;
        _currentHeader = header;
        UISfx.Objective();   // 실제로 패널이 뜨는 순간 — 대사 중이라 미뤄졌으면 대사가 끝난 뒤에 난다
        if (objectiveHeaderText != null) objectiveHeaderText.text = header;
        if (objectiveBodyText   != null) objectiveBodyText.text   = body;
        if (hudPanel != null) hudPanel.SetActive(false);

        if (_autoHideCoroutine != null) StopCoroutine(_autoHideCoroutine);
        if (objectivePanel == null) { _autoHideCoroutine = null; return; }
        objectivePanel.SetActive(true);
        _autoHideCoroutine = StartCoroutine(ShowThenHide());
    }

    /// <summary>패널을 바로 내린다. 현재 목표 문자열은 남긴다.</summary>
    public void HideObjective()
    {
        if (_autoHideCoroutine != null)
        {
            StopCoroutine(_autoHideCoroutine);
            _autoHideCoroutine = null;
        }
        if (objectivePanel != null) objectivePanel.SetActive(false);
    }

    CanvasGroup PanelGroup()
    {
        var cg = objectivePanel.GetComponent<CanvasGroup>();
        if (cg == null) cg = objectivePanel.AddComponent<CanvasGroup>();
        return cg;
    }

    /// <summary>나타남 → 보임 → 사라짐 뒤 패널을 끈다. 게임 시간 기준(일시정지 중에는 멈춘다).</summary>
    IEnumerator ShowThenHide()
    {
        var cg = PanelGroup();

        for (float t = 0f; t < fadeInSeconds; t += Time.deltaTime)
        {
            cg.alpha = Mathf.Clamp01(t / fadeInSeconds);
            yield return null;
        }
        cg.alpha = 1f;

        yield return new WaitForSeconds(holdSeconds);

        for (float t = 0f; t < fadeOutSeconds; t += Time.deltaTime)
        {
            cg.alpha = 1f - Mathf.Clamp01(t / fadeOutSeconds);
            yield return null;
        }

        objectivePanel.SetActive(false);
        cg.alpha = 1f;   // 다음에 켤 때 다른 경로(SetActive 만 하는 곳)에서도 보이도록 되돌린다
        _autoHideCoroutine = null;
    }

    /// <summary>HUD 패널을 숨긴다. 중첩 호출을 카운트하여 모든 suppress가 해제돼야 복원된다.</summary>
    public void HideHUD()
    {
        _hudSuppressCount++;
        if (hudPanel != null) hudPanel.SetActive(false);
        HudCanvas.SetSuppressed(true);   // HUD 루트를 끄지 않는다 — 거기 붙은 GaugeManager 가 멈춘다(HudCanvas)
        if (InteractionTextUI.Instance != null) InteractionTextUI.Instance.gameObject.SetActive(false);
    }

    /// <summary>suppress 카운터를 하나 줄이고, 0이 되면 HUD 패널을 복원한다.</summary>
    public void RestoreHUD()
    {
        _hudSuppressCount = Mathf.Max(0, _hudSuppressCount - 1);
        if (_hudSuppressCount > 0) return;

        // 접힌 목표 HUD 는 되살리지 않는다(E-81-1).
        HudCanvas.SetSuppressed(false);
        if (InteractionTextUI.Instance != null) InteractionTextUI.Instance.gameObject.SetActive(true);
    }

    /// <summary>컷씬 종료 시 호출 — Objective 상태를 초기화하고 일반 HUD만 복원한다.</summary>
    public void ResetCutscene()
    {
        if (_autoHideCoroutine != null) { StopCoroutine(_autoHideCoroutine); _autoHideCoroutine = null; }
        if (objectivePanel != null) objectivePanel.SetActive(false);
        if (hudPanel != null) hudPanel.SetActive(false);
        _currentBody = string.Empty;
        _hudSuppressCount = 0;
        HudCanvas.SetSuppressed(false);
        if (InteractionTextUI.Instance != null) InteractionTextUI.Instance.gameObject.SetActive(true);
    }

    /// <summary>퀘스트 완료 시 호출 — 전체 패널 + HUD 패널 모두 숨긴다.</summary>
    public void CompleteObjective()
    {
        JournalManager.CompleteCurrent();
        if (_autoHideCoroutine != null)
        {
            StopCoroutine(_autoHideCoroutine);
            _autoHideCoroutine = null;
        }
        if (objectivePanel != null) objectivePanel.SetActive(false);
        if (hudPanel != null) hudPanel.SetActive(false);
        _currentBody = string.Empty;
        _hudSuppressCount = 0;
    }
}
