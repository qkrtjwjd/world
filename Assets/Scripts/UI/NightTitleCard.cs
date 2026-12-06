using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// S#03 → S#04A 사이의 타이틀 로고와 「흰색에서 열리는 아침」(D 77 · D 95 · E-79 · 플레이 점검 12-05 명령 6).
/// <list type="bullet">
/// <item>로고: 검정 1.0초 · 로고 2.5초 · 검정 0.5초. 무음 · 입력으로 넘기지 못한다(부르는 쪽이 조작을 잠근다).</item>
/// <item>아침: 흰 화면이 1.2초에 걸쳐 걷힌다 — 밤이 검정에서 열리는 것과 구분한다.</item>
/// </list>
/// 새 게임에서만 — NightSequenceManager.RunNightSequence(밤을 아직 안 본 경우에만 도는 경로)가 부른다.
/// 이어하기 · 불러오기 · 배드 엔딩 복귀는 이 경로를 지나지 않는다.
///
/// <para>Screen Space - Overlay(CLAUDE.md §7). 암전(TransitionManager 999) 위 1000 에 자기 캔버스를 둔다.
/// TransitionManager 는 바꾸지 않는다(S#01 첫 화면 페이드가 기대는 공용 시스템 · 보호 구역 §3).</para>
///
/// <para>로고 그림이 없으면 글자 「무채색 낙원」(맑은 고딕 · 시스템 글꼴)을 자리 표시로 띄운다.
/// 그림이 오면 NightSequenceManager.titleLogoSprite 에 넣으면 그림으로 바뀐다.</para>
/// </summary>
public class NightTitleCard : MonoBehaviour
{
    public const int    SortingOrder    = 1000;   // TransitionManager 의 암전(999) 위
    public const string PlaceholderText = "무채색 낙원";
    public const int    PlaceholderSize = 28;     // 640×360 기준 px

    Image   _bg;
    Graphic _logo;

    /// <summary>검정으로 화면 전체를 덮은 카드를 만든다. 로고는 꺼진 채로 시작한다.</summary>
    public static NightTitleCard Create(Sprite logoSprite)
    {
        var root = new GameObject("NightTitleCard");
        var canvas = root.AddComponent<Canvas>();
        canvas.renderMode   = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = SortingOrder;
        UiCanvasScale.Add(root);
        root.AddComponent<GraphicRaycaster>();
        var card = root.AddComponent<NightTitleCard>();

        var bgGo = new GameObject("Background");
        bgGo.transform.SetParent(root.transform, false);
        card._bg = bgGo.AddComponent<Image>();
        card._bg.color = Color.black;
        card._bg.raycastTarget = true;   // 뒤쪽 UI 클릭을 막는다
        Stretch(bgGo.GetComponent<RectTransform>());

        var logoGo = new GameObject("Logo");
        logoGo.transform.SetParent(root.transform, false);
        var rt = logoGo.AddComponent<RectTransform>();
        if (logoSprite != null)
        {
            var img = logoGo.AddComponent<Image>();
            img.sprite = logoSprite;
            img.preserveAspect = true;
            img.raycastTarget = false;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = logoSprite.rect.size;   // 도트 그림 원래 크기(640×360 기준)
            card._logo = img;
        }
        else
        {
            var txt = logoGo.AddComponent<Text>();
            txt.text      = PlaceholderText;
            txt.font      = PlaceholderFont();
            txt.fontSize  = PlaceholderSize;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.color     = Color.white;
            txt.horizontalOverflow = HorizontalWrapMode.Overflow;
            txt.verticalOverflow   = VerticalWrapMode.Overflow;
            txt.raycastTarget = false;
            Stretch(rt);
            card._logo = txt;
        }
        logoGo.SetActive(false);
        return card;
    }

    /// <summary>검정 before → 로고 hold → 검정 after. 시간은 실제 시간(일시정지 · 시간 배율과 무관).</summary>
    public IEnumerator PlayLogo(float blackBefore, float hold, float blackAfter)
    {
        _bg.color = Color.black;
        yield return Wait(blackBefore);
        _logo.gameObject.SetActive(true);
        yield return Wait(hold);
        _logo.gameObject.SetActive(false);
        yield return Wait(blackAfter);
    }

    /// <summary>그 프레임에 흰 화면으로 바꾼 뒤 seconds 에 걸쳐 걷는다. 끝나면 카드를 지운다.</summary>
    public IEnumerator OpenFromWhite(float seconds)
    {
        _logo.gameObject.SetActive(false);
        _bg.raycastTarget = false;
        float t = 0f;
        while (t < seconds)
        {
            _bg.color = new Color(1f, 1f, 1f, 1f - Mathf.Clamp01(t / seconds));
            yield return null;
            t += Time.unscaledDeltaTime;
        }
        Destroy(gameObject);
    }

    static IEnumerator Wait(float seconds)
    {
        float t = 0f;
        while (t < seconds) { yield return null; t += Time.unscaledDeltaTime; }
    }

    static Font PlaceholderFont()
    {
        var f = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "맑은 고딕" }, PlaceholderSize);
        return f != null ? f : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
    }

    static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }
}
