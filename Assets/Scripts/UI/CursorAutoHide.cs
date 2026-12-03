using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 마우스 커서 자동 숨김. 키보드로 하는 게임인데 운영체제 커서가 화면 위에 늘 떠 있었다.
/// 마우스가 <see cref="IdleSeconds"/> 초 동안 움직이지 않으면 숨기고, 움직이거나 누르면 바로 다시 보인다.
/// 타이틀 · 메뉴 · 설정 · 거래 · 기록 · 이름 정하기 · 턴제 전투 중에는 숨기지 않는다(마우스로 고르는 자리).
/// 씬 배선 없이 스스로 생긴다(QuickSaveController 와 같은 방식).
/// </summary>
public class CursorAutoHide : MonoBehaviour
{
    const float IdleSeconds = 2f;

    static CursorAutoHide _instance;
    Vector3 _lastPos;
    float _idle;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => _instance = null;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        if (_instance != null || Application.isBatchMode) return;
        var go = new GameObject("CursorAutoHide [Auto]");
        DontDestroyOnLoad(go);
        _instance = go.AddComponent<CursorAutoHide>();
    }

    void Update()
    {
        Vector3 pos = Input.mousePosition;
        bool active = (pos - _lastPos).sqrMagnitude > 0.01f
                      || Input.GetMouseButton(0) || Input.GetMouseButton(1)
                      || Mathf.Abs(Input.mouseScrollDelta.y) > 0f;
        _lastPos = pos;
        _idle = active ? 0f : _idle + Time.unscaledDeltaTime;

        bool mouseWanted = MainMenuUI.IsOpen || SettingsPanelUI.IsOpen || SolTradeUI.IsOpen || QuitConfirmDialog.IsOpen
                           || DialogueLogUI.IsOpen || NameEntryUI.IsOpen || JournalUI.IsOpen
                           || BattleSystem.IsActive || HackSlashCombatManager.IsActive   // 액션 전투는 마우스로 조준한다
                           || SceneManager.GetActiveScene().name == SceneNames.Title;
        bool show = mouseWanted || _idle < IdleSeconds;
        if (Cursor.visible != show) Cursor.visible = show;
    }

    void OnDisable() => Cursor.visible = true;
}
