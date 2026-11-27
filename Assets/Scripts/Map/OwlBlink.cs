using System.Collections;
using UnityEngine;

/// <summary>
/// 부엉이 — 창틀에서 눈을 한 번 느리게 깜빡인다.
/// 정본 D S#01 ▶ 스프라이트 「창틀 정지 포즈. 고개를 돌리지 않고 루 쪽만 응시한다. 눈 깜빡임 애니메이션 1회(느리게).」
/// 켜질 때마다 1회. 그림이 비어 있으면 아무것도 하지 않는다. 꺼지면 뜬 눈으로 돌려 둔다.
/// 대화 중에도 돌도록 실제 시간으로 잰다.
/// </summary>
[RequireComponent(typeof(SpriteRenderer))]
public class OwlBlink : MonoBehaviour
{
    public Sprite halfClosed;
    public Sprite closed;
    [Tooltip("켜진 뒤 깜빡이기까지(초). S#01 은 검은 화면에서 밝아진 뒤 첫 울음 대사 때쯤.")]
    public float delay = 3.5f;
    [Tooltip("반쯤 감은 그림(초) — 감을 때 · 뜰 때 한 번씩.")]
    public float halfSeconds = 0.12f;
    [Tooltip("감은 채(초). 「느리게」.")]
    public float closedSeconds = 0.45f;

    SpriteRenderer _sr;
    Sprite _open;

    void Awake()
    {
        _sr = GetComponent<SpriteRenderer>();
        _open = _sr.sprite;
    }

    void OnEnable()
    {
        if (_sr != null && halfClosed != null && closed != null) StartCoroutine(BlinkOnce());
    }

    void OnDisable()
    {
        if (_sr != null && _open != null) _sr.sprite = _open;
    }

    IEnumerator BlinkOnce()
    {
        yield return new WaitForSecondsRealtime(delay);
        _sr.sprite = halfClosed; yield return new WaitForSecondsRealtime(halfSeconds);
        _sr.sprite = closed;     yield return new WaitForSecondsRealtime(closedSeconds);
        _sr.sprite = halfClosed; yield return new WaitForSecondsRealtime(halfSeconds);
        _sr.sprite = _open;
    }
}
