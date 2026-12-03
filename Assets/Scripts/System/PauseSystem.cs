using UnityEngine;

public class PauseSystem : MonoBehaviour
{
    [Header("패널 연결")]
    public GameObject inventoryPanel;
    public GameObject journalPanel;
    public GameObject savePanel;
    public GameObject loadPanel;

    [Header("스탯 바 (인벤토리에서만 표시)")]
    public GameObject hpBar;
    public GameObject mentalBar;

    void Start()
    {
        CloseAll();
    }

    // 열려있는 서브 패널이 있는지
    private bool IsSubPanelOpen =>
        IsActive(inventoryPanel) ||
        IsActive(journalPanel)   ||
        IsActive(savePanel)      ||
        IsActive(loadPanel)      ||
        SettingsPanelUI.IsOpen   ||
        DialogueLogUI.IsOpen     ||
        JournalUI.IsOpen;

    static bool IsActive(GameObject go) => go != null && go.activeSelf;

    void Update()
    {
        // 입력은 지금 화면을 맡은 HUD 의 PauseSystem 하나만 받는다(HudCanvas). GameManager 에도 PauseSystem 이 있고
        // 씬마다 HUD 가 겹쳐 남아, 여럿이 같은 인벤토리 패널을 한 프레임에 열었다 닫았다(2026-10-05 실측 — I 키가 듣지 않음).
        if (HudCanvas.CurrentPause != this) return;

        // 키 리바인딩 중(또는 직후 프레임)에는 취소용 ESC·새로 바인딩된 키를 여기서 처리하지 않음
        if (SettingsPanelUI.IsRebinding) return;

        // 솔 거래창이 열려 있으면 취소 키를 거래창이 직접 처리한다 (일시정지 메뉴가 겹쳐 열리지 않게)
        if (SolTradeUI.IsOpen) return;

        // ESC 메뉴(F-8-1)가 열려 있으면 키 입력은 MainMenuUI 가 직접 처리한다
        if (MainMenuUI.IsOpen) return;

        // 리바인딩 가능 키
        KeyCode inventoryKey = SettingsManager.Instance?.keyInventory ?? KeyCode.I;
        KeyCode pauseKey     = SettingsManager.Instance?.keyPause     ?? KeyCode.Escape;

        if (Input.GetKeyDown(inventoryKey))
        {
            if (!YarnDialogue.IsRunning && HudCanvas.CurrentShown)   // 컷신으로 HUD 가 숨은 동안에는 열지 않는다(예전엔 HUD 루트가 꺼져 있었다)
                if (!DialogueLogUI.IsOpen)
                    ToggleInventory();
            return;
        }

        bool pausePressed = Input.GetKeyDown(pauseKey) || Input.GetKeyDown(KeyCode.Backspace);
        if (!pausePressed) return;
        if (QuitConfirmDialog.IsOpen) return;   // 창 닫기 확인창이 ESC 를 받는다(취소)

        // 설정 패널이 열려 있으면 먼저 닫기
        if (SettingsPanelUI.IsOpen)
        {
            SettingsPanelUI.Hide();
            return;
        }

        // 대화 로그가 열려 있으면 먼저 닫기 (일시정지 메뉴가 같은 프레임에 열리지 않게)
        if (DialogueLogUI.IsOpen)
        {
            DialogueLogUI.Hide();
            return;
        }

        // 저널(자동 생성 UI)이 열려 있으면 먼저 닫기
        if (JournalUI.IsOpen)
        {
            JournalUI.Hide();
            return;
        }

        if (IsSubPanelOpen)
        {
            ResumeGame();
        }
        else if (Input.GetKeyDown(pauseKey))
        {
            // ESC 메뉴는 MainMenuUI(아이템 · 쪽지 · 설정 · 그만두기)다. 진입 가드는 MainMenuUI.CanOpen() 이 판정한다.
            MainMenuUI.Show();
        }
    }

    // ─────────────────────────────────────────────
    //  기본 동작
    // ─────────────────────────────────────────────
    public void ResumeGame()
    {
        CloseAll();
        Time.timeScale = 1f;

        // 대화 중이 아닐 때 플레이어 이동 잠금 해제 (도메인 리로드 대비)
        if (!YarnDialogue.IsRunning)
        {
            var ctrl = Object.FindAnyObjectByType<ClearSky.SimplePlayerController>();
            ctrl?.Unlock();
        }
    }

    // ─────────────────────────────────────────────
    //  패널 전환 (인스펙터 버튼 / 코드 양쪽에서 호출 가능)
    // ─────────────────────────────────────────────
    /// <summary>
    /// 서브 패널의 X(「BackToMenuButton」)가 부른다. 게임으로 돌아간다 — 취소 키와 같다.
    /// D-4-1 「슬롯 선택에서 취소하면 저장 없이 같은 마무리 동작으로 끝난다」. 옛 일시정지 메뉴는 2026-11-06 걷어냈다.
    /// </summary>
    public void OpenMainMenu() => ResumeGame();

    public void OpenInventory()
    {
        Time.timeScale = 1f;
        SetOnly(inventoryPanel);
    }

    /// <summary>가방 버튼용: 일시정지 없이 인벤토리를 토글합니다.</summary>
    public void ToggleInventory()
    {
        if (IsActive(inventoryPanel))
            ResumeGame();
        else
            OpenInventory();
    }

    public void OpenJournal()
    {
        // 씬에 저널 패널이 배선돼 있으면 그 패널, 없으면 코드 생성 JournalUI 폴백
        if (journalPanel != null) SetOnly(journalPanel);
        else                      { SetOnly(null); JournalUI.Show(); }
    }
    public void OpenSave()       => SetOnly(savePanel);
    public void OpenLoad()       => SetOnly(loadPanel);
    public void OpenSettings()   { SetOnly(null); SettingsPanelUI.Show(); }

    // ─────────────────────────────────────────────
    //  헬퍼
    // ─────────────────────────────────────────────

    /// <summary>target 만 켜고 나머지는 모두 끕니다.</summary>
    void SetOnly(GameObject target)
    {
        SetActive(inventoryPanel, inventoryPanel == target);
        SetActive(journalPanel,   journalPanel   == target);
        SetActive(savePanel,      savePanel      == target);
        SetActive(loadPanel,      loadPanel      == target);

        bool showStats = target == inventoryPanel;
        SetActive(hpBar,     showStats);
        SetActive(mentalBar, showStats);

        // 저장 · 불러오기 패널의 X 가 목표 상자와 겹친다(2026-11-06). 패널이 떠 있는 동안만 가린다.
        ObjectiveManager.Instance?.SetCoveredByPanel(target != null && (target == savePanel || target == loadPanel));
    }

    void CloseAll()
    {
        SetActive(inventoryPanel, false);
        SetActive(journalPanel,   false);
        SetActive(savePanel,      false);
        SetActive(loadPanel,      false);
        SettingsPanelUI.Hide();
        JournalUI.Hide();
        SetActive(hpBar,     false);
        SetActive(mentalBar, false);
        ItemDetailUI.Instance?.Hide();
        ObjectiveManager.Instance?.SetCoveredByPanel(false);
    }

    static void SetActive(GameObject go, bool active)
    {
        if (go != null) go.SetActive(active);
    }
}