using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// 창 닫기(X · Alt+F4) 확인창. 예전엔 바로 꺼져 마지막 토끼 이후 진행이 사라졌다(중단 저장은 메뉴 「그만두기」로만 · F-5-5).
/// 2026-12-04 사용자 결정 — 닫을 때 묻는다.
///   · 중단 저장이 되는 자리(메뉴를 열 수 있는 자리 = <see cref="MainMenuUI.CanOpen"/>): 「저장하고 끝내기」 · 「저장 없이 끝내기」 · 「취소」
///   · 전투 · 집 90초 · 대화 · 컷씬 중: 저장하지 않는다(F-5-5 ※ 막는 자리 그대로) — 「끝내기」 · 「취소」
///   · 타이틀 등 게임 밖 씬: 묻지 않고 끝낸다.
/// 묻는 동안 시간을 멈추고, 취소하면 원래 배속으로 되돌린다. ESC = 취소.
/// 에디터 재생 중지에는 걸리지 않는다(Application.wantsToQuit 은 빌드에서만 불린다).
/// </summary>
public class QuitConfirmDialog : MonoBehaviour
{
    static QuitConfirmDialog _instance;
    static bool _allowQuit;

    GameObject _root;
    TextMeshProUGUI _message;
    Button _saveQuit, _quit, _cancel;
    float _prevTimeScale = 1f;
    GameObject _prevSelected;

    public static bool IsOpen => _instance != null && _instance._root != null && _instance._root.activeSelf;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { _instance = null; _allowQuit = false; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        if (_instance != null) return;
        var go = new GameObject("QuitConfirmDialog [Auto]");
        DontDestroyOnLoad(go);
        _instance = go.AddComponent<QuitConfirmDialog>();
        Application.wantsToQuit += OnWantsToQuit;
    }

    static bool OnWantsToQuit()
    {
        if (_allowQuit || _instance == null) return true;
        if (!InGameplay()) return true;
        if (IsOpen) return false;          // 이미 묻는 중 — 한 번 더 눌러도 그대로
        _instance.Open();
        return false;
    }

    static bool InGameplay()
    {
        string n = SceneManager.GetActiveScene().name;
        return n == SceneNames.Home || n == SceneNames.Map || n == SceneNames.Shelter;
    }

    void Open()
    {
        if (_root == null) Build();
        bool canSave = MainMenuUI.IsOpen || MainMenuUI.CanOpen();
        _message.text = canSave
            ? "그만두기로 저장하고 끝낼까요?"
            : "지금은 저장할 수 없습니다.\n마지막 토끼 뒤의 진행은 사라집니다.";
        _saveQuit.gameObject.SetActive(canSave);
        _quit.GetComponentInChildren<TextMeshProUGUI>().text = canSave ? "저장 없이 끝내기" : "끝내기";
        LayoutButtons(canSave);

        _prevTimeScale = Time.timeScale;
        Time.timeScale = 0f;
        _root.SetActive(true);
        if (EventSystem.current != null)
        {
            _prevSelected = EventSystem.current.currentSelectedGameObject;
            EventSystem.current.SetSelectedGameObject((canSave ? _saveQuit : _cancel).gameObject);
        }
    }

    void Close()
    {
        _root.SetActive(false);
        Time.timeScale = _prevTimeScale;
        if (EventSystem.current != null && _prevSelected != null && _prevSelected.activeInHierarchy)
            EventSystem.current.SetSelectedGameObject(_prevSelected);
    }

    void QuitNow(bool save)
    {
        if (save) SaveManager.Instance?.SaveSuspend();
        _allowQuit = true;
        Application.Quit();
    }

    void Update()
    {
        if (!IsOpen) return;
        if (Input.GetKeyDown(KeyCode.Escape)) { Close(); return; }
        if (_root != null) MenuFocus.RestoreOnNavigate(_root.transform);
    }

    // ─── 화면 (코드 생성 · 640×360 기준) ─────────────────────────────────
    static readonly Color Dim      = new Color(0f, 0f, 0f, 0.6f);
    static readonly Color PanelBg  = new Color(0.10f, 0.10f, 0.12f, 1f);
    static readonly Color BtnColor = new Color(0.22f, 0.22f, 0.22f, 1f);
    static readonly Color BtnSel   = new Color(0.30f, 0.55f, 0.90f, 1f);

    void Build()
    {
        _root = new GameObject("QuitConfirmCanvas");
        _root.transform.SetParent(transform, false);
        var canvas = _root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 200;   // 메뉴(96) · 설정(99) · 저장 안내(120) 위
        UiCanvasScale.Add(_root);
        _root.AddComponent<GraphicRaycaster>();

        var dim = NewRect("Dim", _root.transform);
        dim.gameObject.AddComponent<Image>().color = Dim;
        dim.anchorMin = Vector2.zero; dim.anchorMax = Vector2.one; dim.offsetMin = dim.offsetMax = Vector2.zero;

        var panel = NewRect("Panel", _root.transform);
        panel.gameObject.AddComponent<Image>().color = PanelBg;
        panel.sizeDelta = new Vector2(400f, 150f);

        var msg = NewRect("Message", panel);
        _message = msg.gameObject.AddComponent<TextMeshProUGUI>();
        _message.fontSize = 18f; _message.color = Color.white;
        _message.alignment = TextAlignmentOptions.Center;
        msg.anchoredPosition = new Vector2(0f, 28f); msg.sizeDelta = new Vector2(380f, 70f);

        _saveQuit = MakeButton(panel, "저장하고 끝내기", () => QuitNow(true));
        _quit     = MakeButton(panel, "저장 없이 끝내기", () => QuitNow(false));
        _cancel   = MakeButton(panel, "취소", Close);
        _root.SetActive(false);
    }

    void LayoutButtons(bool three)
    {
        if (three)
        {
            Place(_saveQuit, -128f); Place(_quit, 0f); Place(_cancel, 128f);
        }
        else
        {
            Place(_quit, -64f); Place(_cancel, 64f);
        }
    }

    static void Place(Button b, float x) => ((RectTransform)b.transform).anchoredPosition = new Vector2(x, -42f);

    static RectTransform NewRect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var r = (RectTransform)go.transform;
        r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
        return r;
    }

    static Button MakeButton(Transform parent, string label, System.Action onClick)
    {
        var r = NewRect("Btn_" + label, parent);
        r.sizeDelta = new Vector2(120f, 34f);
        var img = r.gameObject.AddComponent<Image>(); img.color = Color.white;
        var btn = r.gameObject.AddComponent<Button>();
        btn.targetGraphic = img;
        var cb = btn.colors;
        cb.normalColor = BtnColor; cb.highlightedColor = BtnSel; cb.selectedColor = BtnSel; cb.pressedColor = BtnSel;
        btn.colors = cb;
        btn.onClick.AddListener(() => onClick());
        var t = NewRect("Label", r);
        t.anchorMin = Vector2.zero; t.anchorMax = Vector2.one; t.offsetMin = t.offsetMax = Vector2.zero;
        var txt = t.gameObject.AddComponent<TextMeshProUGUI>();
        txt.text = label; txt.fontSize = 14f; txt.color = Color.white; txt.alignment = TextAlignmentOptions.Center;
        return btn;
    }
}
