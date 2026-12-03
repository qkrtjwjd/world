using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// 빠른 저장 키(기본 F5, 설정에서 리바인딩 가능) 폴링 컨트롤러.
/// 씬 배선 없이 RuntimeInitializeOnLoadMethod 로 자동 생성됩니다 (GameOverUI 패턴).
/// 저장 가능 여부 판정(전투/대화/씬/디바운스)은 SaveManager.SaveCheckpoint 가 담당하고,
/// 여기서는 실제 저장된 경우에만 "저장 완료" 토스트를 띄웁니다.
/// </summary>
public class QuickSaveController : MonoBehaviour
{
    static QuickSaveController _instance;

    [Tooltip("토스트 배경 스프라이트. 비워 두면 단색 반투명 상자다 — 예전 동작 그대로다. " +
             "도트 더미는 Assets/Images/UI/_dummy/ui_panel.png 다.")]
    public Sprite toastBackground;

    CanvasGroup     _toastGroup;
    TextMeshProUGUI _toastText;
    Coroutine       _toastRoutine;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => _instance = null;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        if (_instance != null) return;
        var root = new GameObject("QuickSaveController [Auto]");
        DontDestroyOnLoad(root);
        _instance = root.AddComponent<QuickSaveController>();
    }

    void Update()
    {
        KeyCode key = SettingsManager.Instance != null
                      ? SettingsManager.Instance.keyQuickSave : KeyCode.F5;
        if (!Input.GetKeyDown(key)) return;
        if (SaveManager.Instance == null) return;
        // 설정에서 키를 다시 정하는 중이면 그 누름은 키 지정이다 — 저장도 안내도 하지 않는다.
        if (SettingsPanelUI.IsRebinding) return;

        // 직접 누른 빠른 저장만 더 막는다(자동 저장은 SaveCheckpoint 기준 그대로). 컷씬 · 페이드로 조작이 잠긴 동안,
        // 사망 화면, 메뉴가 시간을 멈춘 동안 저장하면 불러올 때 컷씬 한가운데 · 죽은 상태로 돌아왔다.
        if ((PlayerInputLock.Instance != null && PlayerInputLock.Instance.IsLocked)
            || BattleDeathScreen.IsShowing || MainMenuUI.IsOpen || SettingsPanelUI.IsOpen)
        {
            ShowToast("지금은 저장할 수 없습니다");
            return;
        }

        // 명시적 사용자 요청이므로 자동 저장용 디바운스를 건너뛴다 (방금 자동 저장돼도 즉시 저장)
        switch (SaveManager.Instance.SaveCheckpoint("빠른 저장", bypassDebounce: true))
        {
            case SaveManager.CheckpointResult.Saved:
                ShowToast("저장 완료");
                break;
            case SaveManager.CheckpointResult.Busy:
                ShowToast("지금은 저장할 수 없습니다");
                break;
            // NotGameplay(타이틀 등): 조용히 무시. Debounced: bypass라 발생하지 않음.
        }
    }

    // ─────────────────────────────────────────────
    //  토스트 (코드 생성 UI — GameOverUI 패턴)
    // ─────────────────────────────────────────────
    void EnsureToast()
    {
        if (_toastGroup != null) return;

        var canvasGo = new GameObject("QuickSaveToast");
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode  = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 120;
        UiCanvasScale.Add(canvasGo);   // 640x360 Expand — 단일 출처

        _toastGroup = canvasGo.AddComponent<CanvasGroup>();
        _toastGroup.alpha          = 0f;
        _toastGroup.blocksRaycasts = false;
        _toastGroup.interactable   = false;

        var bg  = new GameObject("BG");
        bg.transform.SetParent(canvasGo.transform, false);
        var img = bg.AddComponent<Image>();
        if (toastBackground != null)
        {
            // 스프라이트가 있으면 그쪽 알파가 투명도를 맡는다 (필드 UI 교체와 같은 방식)
            img.sprite = toastBackground;
            img.type   = Image.Type.Sliced;
            img.color  = Color.white;
        }
        else
        {
            img.color = new Color(0f, 0f, 0f, 0.7f);
        }
        var bgRect = bg.GetComponent<RectTransform>();
        bgRect.anchorMin        = bgRect.anchorMax = new Vector2(0.5f, 0f);
        bgRect.anchoredPosition = new Vector2(0f, 90f);
        bgRect.sizeDelta        = new Vector2(220f, 44f);

        var txtGo = new GameObject("Text");
        txtGo.transform.SetParent(bg.transform, false);
        _toastText = txtGo.AddComponent<TextMeshProUGUI>();
        _toastText.fontSize  = 20;
        _toastText.color     = Color.white;
        _toastText.alignment = TextAlignmentOptions.Center;
        var tr = txtGo.GetComponent<RectTransform>();
        tr.anchorMin = Vector2.zero;
        tr.anchorMax = Vector2.one;
        tr.offsetMin = tr.offsetMax = Vector2.zero;
    }

    void ShowToast(string message)
    {
        EnsureToast();
        _toastText.text = message;
        if (_toastRoutine != null) StopCoroutine(_toastRoutine);
        _toastRoutine = StartCoroutine(ToastRoutine());
    }

    IEnumerator ToastRoutine()
    {
        _toastGroup.alpha = 1f;

        float shown = 0f;
        while (shown < 1.5f)
        {
            shown += Time.unscaledDeltaTime;
            yield return null;
        }

        const float fadeDuration = 0.3f;
        float t = 0f;
        while (t < fadeDuration)
        {
            t += Time.unscaledDeltaTime;
            _toastGroup.alpha = 1f - Mathf.Clamp01(t / fadeDuration);
            yield return null;
        }
        _toastGroup.alpha = 0f;
        _toastRoutine = null;
    }
}
