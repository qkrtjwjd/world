using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// S#11 라디오 — 유의 목소리.
///
/// 2026-08-08 (D 정본 2026-08-07): 상호작용이 아니라 **AtticBoxInteraction 이 S#10 직후에
/// PlayRoutine() 을 호출**한다. 정본 S#11: "라디오 다이얼이 저 혼자 미세하게 떨리다가
/// 지지직— 하고 갈라진 소리를 뱉는다."
///
/// ⚠ **라디오가 스스로 재생되는 것은 이 씬이 유일하다.** 첫 재생만 예외라는 것을 잊지 말 것.
///
/// 2026-08-30 — 「이후로는 [라디오] 선택지로 호출된다(Radio_Yu.yarn / RadioManager)」는
///   구 설계였다. E-52 가 그 방식을 폐기했고 셋 다 삭제했다. 이후의 유의 반응은
///   <b>대비 오브젝트를 조사하면 결과 뒤에 한 줄</b>이 붙는 형태이며, 대비 노드 안에서
///   <c>$라디오소지</c> 로 조건 분기한다(F-8-4). 선택지도 별도 노드도 매니저도 두지 않는다.
///   구 D이관-3절 규약은 그 선택지 방식을 전제한 것이므로 여기서는 따르지 않는다.
///
/// ※ 이 씬이 데모 전체의 동기다. 루는 자유를 찾아 나가는 것이 아니라 아빠를 찾아 나간다.
/// </summary>
public class AtticRadioCutscene : MonoBehaviour
{
    public static AtticRadioCutscene Instance { get; private set; }

    /// <summary>
    /// S#11 이 끝나 루가 "제가 아빠 데리러 갈게요" 라고 말한 직후 발행됩니다.
    /// 집 탈출 압박(90초)의 발동 신호입니다 — S#06~S#10 에는 걸지 않습니다(C-14-2).
    /// </summary>
    public static event System.Action OnResolved;

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
    }

    // ── S#11 ─────────────────────────────────────────────────────────────
    [Header("S#11 — 효과음")]
    public AudioClip sfxRadioButton;
    [Tooltip("AudioManager 에 등록된 라디오 잡음 루프 클립 이름")]
    public string sfxRadioStaticName = "radio_static";

    [Header("S#11 — Yarn 노드 이름 (아빠 녹음 대사)")]
    public string yarnNode_radio = "House_Radio_Yu_First";

    [Header("연출")]
    [Tooltip("⛔ 폐기됨(2026-10-01) — 오버레이 공용 시스템(OverlayCut · house_overlay_radio_dial)으로 옮겼다. 직렬화 값 때문에 필드만 남긴다.")]
    public Image radioDialImage;

    // ─────────────────────────────────────────────────────────────────────

    /// <summary>단독 호출용. 기다리지 않고 시작만 한다.</summary>
    public void BeginCutscene()
    {
        if (GameState.isAtticRadioPlayed) return;
        StartCoroutine(PlayRoutine());
    }

    /// <summary>
    /// 시퀀스 안에서 순서를 지켜 기다려야 할 때 쓴다 (AtticBoxInteraction 의 S#11).
    /// 이미 재생됐으면 즉시 끝난다.
    /// </summary>
    public IEnumerator PlayRoutine(System.Action wearCoat = null)
    {
        if (GameState.isAtticRadioPlayed) yield break;
        GameState.isAtticRadioPlayed = true;
        yield return StartCoroutine(PlayCutscene(wearCoat));
    }

    [Header("S#11 끝 — 채광창 햇살 아래 코트를 입는 루 (E-75-3)")]
    [Tooltip("오버레이를 띄워 두는 시간(초). 스크립트가 닫는다. 정본에 수치가 없어 S#04F 각설탕 컷(1.2초)보다 조금 길게 잡았다 — 대사가 없는 컷이다.")]
    public float skylightSeconds = 2.5f;

    IEnumerator PlayCutscene(System.Action wearCoat)
    {
        var ctrl = YarnDialogue.LockPlayer();
        RoomMaskController.BeginEvent();   // S#11 — 이벤트 동안 그 방 밖을 가린다(RoomMaskController)

        // 다이얼이 저 혼자 떨린다 — 루는 버튼을 누르지 않았다.
        AudioManager.Instance?.Play(sfxRadioButton);

        // 라디오 · 다이얼 떨림 오버레이(F-3-9) — 즉시 띄우고, 떨림은 그림 안 2~3프레임 반복이 맡는다.
        // 정본: 유의 목소리가 나오는 동안 컷을 바꾸지 않는다 — 대사가 끝날 때까지 그대로 둔다.
        OverlayCut.Instance.Show(OverlayIds.HouseRadioDial);

        yield return new WaitForSeconds(0.5f);

        // 지직거리는 잡음 루프
        if (!string.IsNullOrEmpty(sfxRadioStaticName))
            AudioManager.Instance?.PlayLoop(sfxRadioStaticName);
        yield return new WaitForSeconds(1f);

        // 잡음은 목소리 앞에서 끊는다 — 「유의 목소리 외에 아무 소리도 없어야 한다」(D 문단 374·375).
        // 이 게임엔 음성이 없어 목소리는 대사창 글자뿐이므로, 유의 대사는 무음으로 흐른다(2026-09-27 사용자 결정 A).
        if (!string.IsNullOrEmpty(sfxRadioStaticName))
            AudioManager.Instance?.StopLoop(sfxRadioStaticName);

        // 아빠 녹음 Yarn 대사
        // ⚠ 정본: 유의 목소리가 나오는 동안 컷을 바꾸지 않는다. 루의 얼굴을 보여주지 않는다.
        if (!string.IsNullOrEmpty(yarnNode_radio))
            yield return YarnDialogue.PlayAndWait(yarnNode_radio, false);

        OverlayCut.Instance.Hide();

        yield return new WaitForSeconds(0.3f);

        // 루가 스스로 결론을 낸다 — "제가 아빠 데리러 갈게요."
        // 현관문은 이제 이 플래그가 아니라 현관문 열쇠(S#10)로 열린다.
        // 플래그는 저널·엔딩 판정 등이 참조하므로 계속 세운다.
        GameState.isResolved = true;

        // 루가 코트를 입는다 — 채광창으로 햇살이 드는 오버레이 컷 1장, 대사 없음(E-75-3 · D-S#11).
        // 빛은 S#13 현관문의 「바깥의 빛」과 같은 계열이다. 코트는 이 순간부터 착용 상태다(E-75-4).
        OverlayCut.Instance.Show(OverlayIds.HouseAtticSkylight);
        wearCoat?.Invoke();
        if (OverlayCut.IsOpen)
        {
            yield return new WaitForSeconds(skylightSeconds);
            OverlayCut.Instance.Hide();
        }

        // 결계가 뒤늦게 조이기 시작하는 지점이다(A-13-3 의 시차). 탈출 압박은 이 컷이 닫히는 순간 발동한다 —
        // 컷을 보는 동안 시간이 흐르지 않게(C-14-2 · C-14-2-1 0초 · F-6 · E-75-3).
        OnResolved?.Invoke();

        // 목표는 시퀀스 전체가 끝난 뒤 AtticBoxInteraction 이 한 번만 띄운다.

        RoomMaskController.EndEvent();
        YarnDialogue.UnlockPlayer(ctrl);
    }

}
