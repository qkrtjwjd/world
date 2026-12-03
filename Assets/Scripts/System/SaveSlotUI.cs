using UnityEngine;
using TMPro;

public class SaveSlotUI : MonoBehaviour
{
    [Header("설정")]
    public int  slotIndex;
    public TMP_Text slotInfoText;

    private void OnEnable() => UpdateSlotInfo();

    public void UpdateSlotInfo()
    {
        // ⚠ 2026-11-06: 슬롯 9개(Canvas.prefab 6 · TitleScene 3) 모두 slotInfoText 가 비어 있어 여기서 빠져나갔고,
        //   저장은 되는데 글자는 프리팹의 「빈 슬롯」 그대로였다. 비어 있으면 버튼 안의 글자를 쓴다.
        if (slotInfoText == null) slotInfoText = GetComponentInChildren<TMP_Text>(true);
        if (SaveManager.Instance == null || slotInfoText == null) return;

        SaveData data = SaveManager.Instance.LoadSaveData(slotIndex);
        slotInfoText.text = data != null ? FormatSlotInfo(data) : "빈 슬롯";
    }

    static string FormatSlotInfo(SaveData data)
    {
        int total   = (int)data.playTime;
        int hours   = total / 3600;
        int minutes = (total % 3600) / 60;

        string time = hours > 0 ? $"{hours}시간 {minutes}분" : $"{minutes}분";
        // v6 이하 세이브는 playerName이 비어 있으므로 기본 이름으로 표시
        string name = string.IsNullOrWhiteSpace(data.playerName) ? PlayerIdentity.DefaultName : data.playerName;
        // 슬롯 버튼 높이가 40 이라 두 줄까지만 들어간다(네 줄이면 위아래로 넘친다).
        return $"{name}  Lv.{data.playerLevel} · {SceneNames.DisplayName(data.sceneName)} · {time}\n{data.saveDate}";
    }

    public void OnClickSave()
    {
        SaveManager.Instance?.SaveGame(slotIndex);
        UpdateSlotInfo();
    }

    public void OnClickLoad()
    {
        SaveManager.Instance?.LoadGame(slotIndex);
    }
}