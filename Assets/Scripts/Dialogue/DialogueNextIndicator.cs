using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// 대사 「다음」 표시 — 한 줄이 다 보이고 넘김을 기다리는 동안 본문 오른쪽 아래에 작은 ▼ 가 깜빡인다.
/// 예전엔 표시가 없어 글자가 다 나왔는지 알 수 없었다(첫 누름 = 다 보이기와 짝).
///
/// 그림은 코드로 만든 7×4 도트 삼각형(흰색 · 본문 글자색으로 물들임) — 진짜 그림이 오면 <see cref="sprite"/> 에 넣는다.
/// <see cref="YarnCommandBridge"/> 가 실행 때 본문 TMP 아래에 붙인다(프리팹 편집 없음).
/// </summary>
public class DialogueNextIndicator : MonoBehaviour
{
    [Tooltip("비워 두면 코드로 만든 도트 삼각형.")]
    public Sprite sprite;
    [Tooltip("본문 상자 오른쪽 아래 모서리에서 떨어진 자리(UI 기준 해상도 픽셀).")]
    public Vector2 offset = new Vector2(2f, -8f);
    public float blinkPeriod = 0.8f;
    [Range(0f, 1f)] public float visibleFraction = 0.6f;

    TMP_Text _body;
    Image _image;

    public static DialogueNextIndicator Attach(TMP_Text body)
    {
        if (body == null) return null;
        var existing = body.GetComponentInChildren<DialogueNextIndicator>(true);
        if (existing != null) return existing;
        var go = new GameObject("NextIndicator", typeof(RectTransform));
        go.transform.SetParent(body.transform, false);
        var ind = go.AddComponent<DialogueNextIndicator>();
        ind._body = body;
        return ind;
    }

    void Awake()
    {
        _image = gameObject.AddComponent<Image>();
        _image.raycastTarget = false;
    }

    void Start()
    {
        if (_body == null) _body = GetComponentInParent<TMP_Text>();
        _image.sprite = sprite != null ? sprite : MakeTriangle();
        var rt = (RectTransform)transform;
        // 그림 한 칸 = UI 기준 해상도 1픽셀. SetNativeSize 는 PPU 를 거쳐 100배로 잡았다.
        rt.sizeDelta = _image.sprite.rect.size;
        rt.anchorMin = rt.anchorMax = new Vector2(1f, 0f);
        rt.pivot = new Vector2(1f, 0f);
        rt.anchoredPosition = offset;
        _image.enabled = false;
    }

    void LateUpdate()
    {
        bool waiting = DialogueBlipHandler.LineWaiting && YarnDialogue.IsRunning
                       && _body != null && !string.IsNullOrEmpty(_body.text);
        bool on = waiting && Mathf.Repeat(Time.unscaledTime, blinkPeriod) < blinkPeriod * visibleFraction;
        if (on && _body != null)
        {
            var c = _body.color;
            _image.color = new Color(c.r, c.g, c.b, c.a);
        }
        if (_image.enabled != on) _image.enabled = on;
    }

    static Sprite _generated;

    static Sprite MakeTriangle()
    {
        if (_generated != null) return _generated;
        const int w = 7, h = 4;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        var clear = new Color32(255, 255, 255, 0);
        var white = new Color32(255, 255, 255, 255);
        for (int y = 0; y < h; y++)
        {
            // 위 줄이 가장 넓다(y = h-1 → 7칸, 0 → 1칸).
            int half = y;
            for (int x = 0; x < w; x++)
                tex.SetPixel(x, y, Mathf.Abs(x - w / 2) <= half ? white : clear);
        }
        tex.Apply();
        _generated = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 1f);
        _generated.name = "next_indicator_generated";
        return _generated;
    }
}
