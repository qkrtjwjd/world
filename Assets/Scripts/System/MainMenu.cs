using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class MainMenu : MonoBehaviour
{
    [Header("불러오기 슬롯 패널 (Inspector 연결)")]
    [Tooltip("SaveSlotUI 컴포넌트가 붙은 슬롯들이 들어 있는 패널. 연결하면 불러오기 클릭 시 이 패널을 표시합니다.")]
    public GameObject loadPanel;

    void Start() => AddContinueButton();

    /// <summary>
    /// 중단 저장이 있으면 타이틀에 「이어하기」를 띄운다(F-5-5 「불러오기 — 타이틀의 이어하기」 · 표시 = 위치 · 플레이 시간).
    /// 슬롯 3개와 섞지 않는다. 씬의 불러오기 버튼은 슬롯 패널을 곧장 켜서 <see cref="OnClickLoad"/> 를 지나지 않는다 —
    /// 2026-11-06: 그래서 중단 저장을 불러올 길이 없었다. 불러오기 버튼을 복제해 바로 위에 놓는다.
    /// </summary>
    void AddContinueButton()
    {
        var sm = SaveManager.Instance;
        if (sm == null || !sm.HasSuspendSave) return;

        Button load = null;
        foreach (var b in FindObjectsByType<Button>(FindObjectsInactive.Exclude))
            if (b.name == "LoadButton" && b.GetComponent<SaveSlotUI>() == null) { load = b; break; }
        if (load == null) { Debug.LogWarning("[MainMenu] 불러오기 버튼을 찾지 못해 이어하기를 띄우지 못했습니다."); return; }

        var cont = Instantiate(load, load.transform.parent);
        cont.name = "ContinueButton";
        cont.onClick = new Button.ButtonClickedEvent();   // 복제된 패널 열기 호출을 버린다
        cont.onClick.AddListener(() => SaveManager.Instance?.LoadSuspend());

        var rt = (RectTransform)cont.transform;
        rt.anchoredPosition += Vector2.up * (rt.rect.height + 16f);

        var label = cont.GetComponentInChildren<TMP_Text>(true);
        SaveData data = sm.GetSuspendData();
        if (label != null && data != null)
        {
            int total = (int)data.playTime;
            string time = total >= 3600 ? $"{total / 3600}시간 {total % 3600 / 60}분" : $"{total / 60}분";
            label.fontSize = Mathf.Min(label.fontSize, 18f);   // 두 줄이 버튼 높이 43 안에 들어가야 한다
            label.text = $"이어하기\n<size=60%>{SceneNames.DisplayName(data.sceneName)} · {time}</size>";
        }
    }

    public void OnClickStart()
    {
        // 이름을 정한 뒤에 인트로로 넘어간다. 확정 콜백에서 기존 전환 로직을 그대로 탄다.
        NameEntryUI.Show(StartIntro);
    }

    static void StartIntro()
    {
        // 이전 진행을 걷는다 — 게임 안에서 타이틀로 왔다 새로 시작하면 플래그 · 인형화 · 아이템이 남아 있었다(2026-10-01).
        //   이름은 방금 정했으므로 그대로 둔다.
        NewGameReset.Apply();

        if (TransitionManager.Instance != null)
            TransitionManager.Instance.DoSceneTransition(SceneNames.Intro);
        else
            SceneManager.LoadScene(SceneNames.Intro);
    }

    public void OnClickLoad()
    {
        // 중단 저장(F-5-5)이 있으면 그쪽이 우선이다. 슬롯 3개 목록에 섞지 않는다.
        // LoadSuspend() 가 불러오는 즉시 저장본을 지우므로 다음 번엔 평소 흐름으로 돌아간다.
        if (SaveManager.Instance != null && SaveManager.Instance.HasSuspendSave)
        {
            SaveManager.Instance.LoadSuspend();
            return;
        }

        if (loadPanel != null)
        {
            loadPanel.SetActive(true);
        }
        else
        {
            // loadPanel 미연결 시 가장 최근 슬롯 직접 로드
            int slot = FindMostRecentSlot();
            if (SaveManager.Instance != null)
                SaveManager.Instance.LoadGame(slot);
            else
                Debug.LogWarning("[MainMenu] SaveManager 인스턴스를 찾을 수 없습니다.");
        }
    }

    public void OnClickCloseLoadPanel()
    {
        if (loadPanel != null) loadPanel.SetActive(false);
    }

    public void OnClickExit()
    {
        Application.Quit();
    }

    static int FindMostRecentSlot()
    {
        int bestSlot = 0;
        System.DateTime bestDate = System.DateTime.MinValue;
        for (int i = 0; i < 3; i++)
        {
            SaveData data = SaveManager.Instance?.LoadSaveData(i);
            if (data == null) continue;
            if (System.DateTime.TryParse(data.saveDate, out System.DateTime date) && date > bestDate)
            {
                bestDate = date;
                bestSlot = i;
            }
        }
        return bestSlot;
    }
}