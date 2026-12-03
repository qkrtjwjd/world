using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 마을 발각 규칙 — 순찰 라운드 기준 (C-14-3-4 / E-34-1).
///
/// | 순찰 1회차   | 결계의 신호가 아직 닿지 않았다. 마주쳐도 알아보지 못하고 "…루?" 하고 넘어간다 |
/// | 1회차 종료   | 걸음을 멈추고 손끝이 결계 쪽으로 당겨진다. 2회차 진입 예고                    |
/// | 2회차 이후   | 한 번 걸리면 잡힌다. 다정하게 집으로 데려가고 방문이 잠긴다 → 감금 엔딩       |
///
/// ⚠ 1회차 종료 예고 연출은 선택이 아니라 필수다. 없으면 1회차를 완벽하게 피한 플레이어가
///   3회차에 처음 걸렸을 때 경고 없이 감금된다 — 잘한 사람이 더 크게 처벌받는 구조가 된다(E-34-1).
///
/// 세라가 루의 이탈을 알게 되는 근거는 결계의 시차다(A-13-3). 세라는 집으로 돌아가지 않으므로
/// 루가 없다는 것을 눈으로 확인하지 않는다.
/// </summary>
public class VillagePatrolController : MonoBehaviour
{
    public static VillagePatrolController Instance { get; private set; }

    [Header("Yarn 노드")]
    [Tooltip("1차 발각 — D-2 S#15 15-A 의 세라 \"…루?\". Village_Demo.yarn 에 반영돼 있다.")]
    public string yarnNode_firstSighting = "Village_Sera_Spotted";
    [Tooltip("감금 엔딩 직전 대사. 원고 미작성이라 비워둬도 된다.")]
    public string yarnNode_captured = "Village_Sera_Captured";

    [Header("BE#02-a — 발각 컷 (D-BE#02-a 문단 632~648)")]
    [Tooltip("⛔ 폐기됨(2026-10-01) — 오버레이 공용 시스템(OverlayCut · town_overlay_sera_take_hand)으로 옮겼다. 직렬화 값 때문에 필드만 남긴다.")]
    public Image handTakenCloseup;
    [Tooltip("손 오버레이를 띄워 두는 시간(초).")]
    public float closeupHoldSeconds = 1.4f;
    [Tooltip("뒤에서 다가오는 발소리(AudioManager 등록 이름. 비우면 무음).")]
    public string sfxApproachStepsName = "";
    [Tooltip("손을 잡는 아주 작은 소리(AudioManager 등록 이름. 비우면 무음).")]
    public string sfxHandTakenName = "";
    [Tooltip("세라가 뒤에서 다가오는 데 걸리는 시간(초). 루는 굳어서 움직이지 못한다.")]
    public float approachSeconds = 1.6f;   // ⚠ 2026-09-27 부터 쓰지 않는다 — 세라가 실제로 걸어온다(approachWalkSpeed)
    [Tooltip("BE#02-a — 세라가 루에게 걸어오는 속도(월드 유닛/초). 「천천히」(D 659). 뛰지 않는다(D 587).")]
    public float approachWalkSpeed = 1.0f;
    [Tooltip("BE#02-a — 세라가 멈춰 서서 손을 잡는 거리(월드 유닛).")]
    public float handReachDistance = 0.55f;
    [Tooltip("대사가 끝나고 집으로 넘기기 전 여백(초). 0 으로 두지 말 것 — 아래 주석 참조.")]
    public float postCaptureSeconds = 0.6f;

    [Header("1회차 종료 예고")]
    [Tooltip("예고 연출 시간(초). 세라가 멈추고 손끝이 결계 쪽으로 당겨지는 구간.")]
    public float warningDuration = 2.5f;
    [Tooltip("예고 시점에 재생할 SFX (AudioManager 등록 이름. 비우면 무음).")]
    public string sfxWarningName = "";

    bool _handlingSighting;
    bool _captured;

    void Awake()
    {
        // ⚠ Destroy(gameObject) 를 쓰면 안 된다. 이 컴포넌트는 세라 GameObject 에 붙어 있어
        //    SeraVision·SeraPatrol·Animator 가 통째로 날아간다. 에러는 0건이라 콘솔로도 안 잡힌다.
        if (Instance != null && Instance != this) { SingletonGuard.DestroyDuplicate(this); return; }
        Instance = this;
    }

    void OnEnable()
    {
        SeraVision.OnPlayerSpotted  += HandleSpotted;
        SeraPatrol.OnRoundCompleted += HandleRoundCompleted;
    }

    void OnDisable()
    {
        SeraVision.OnPlayerSpotted  -= HandleSpotted;
        SeraPatrol.OnRoundCompleted -= HandleRoundCompleted;
        if (Instance == this) Instance = null;
    }

    void Start()
    {
        // 감금 엔딩 후 돌아올 자리 = 마을에 처음 들어온 지점 (C-14-3-4 · 데모 범위 §5).
        // 마을에는 세이브 포인트를 두지 않으므로(C-14-3-5) 이 지점이 유일한 복귀 지점이다.
        if (SceneManager.GetActiveScene().name != SceneNames.Map) return;

        bool rewind = _rewindPending;
        _rewindPending = false;

        SaveManager.Instance?.SaveRewindPoint();
        ResetVillageState();

        // 첫 진입이면 세라는 남쪽으로 걸어가는 중이다(D 586 · 2026-09-27 사용자 결정). 되감기는 광장 점검 그대로(C-14-3-6).
        if (!rewind) SeraPatrol.Instance?.StartOpening();
    }

    /// <summary>BE#02 발각 → 감금 엔딩을 거쳐 다시 들어오는 중. 씬을 넘어 살아야 하므로 static.</summary>
    static bool _rewindPending;

    /// <summary>
    /// 마을 진입 시점의 상태로 되돌립니다 (C-14-3-6 · 수치 F-6).
    ///
    /// BE#02 이후의 복귀는 <b>되감기이며 저장 데이터를 불러오는 것이 아니다.</b>
    /// 아이템·인형화는 마을 진입 스냅샷(전용 되감기 키)이 되돌리고, 저장 슬롯은 읽지도 덮지도 않는다.
    /// 이 메서드는 그 스냅샷에 담기지 않는 <b>런타임 상태</b>만 맡는다.
    ///
    ///   · 순찰 라운드 카운터 → 1회차
    ///   · 세라 → 광장에서 점검 상태로 재시작
    ///   · 세라 걸음 → 1회차 속도(라운드에서 나오므로 카운터와 함께 돌아간다 · 마을 평면도 v1.1 10-1)
    ///   · 필터 → 환상 복귀, 단검 파지 해제
    ///   (엄폐물 전량 복원은 2026-11-09 엄폐물 폐기로 없앴다 — 마을 평면도 v1.1 10-1 · 우편함 13번)
    ///
    /// 첫 진입에서는 전부 이미 그 상태이므로 아무 일도 일어나지 않는다.
    /// 되감기로 다시 들어왔을 때만 실제로 되돌린다.
    ///
    /// ⚠ 인형화 페널티는 붙이지 않는다. 발각 자체로는 어떤 값도 올리지 않는다 (C-14-3-6).
    /// </summary>
    void ResetVillageState()
    {
        SeraPatrol.Instance?.ResetPatrol();   // 라운드 1 · 광장 점검 · 걸음 1회차 속도

        // 단검을 파지한 채 잡혔더라도 환상으로 돌려놓는다. 상태는 IsRealityView 하나만 본다.
        DaggerFilterController.Instance?.SwitchToFantasyForced();
        FilterManager.Instance?.SetFilter(FilterType.Fantasy);

        _captured         = false;
        _handlingSighting = false;

        Dbg.Log("[마을순찰] 진입 상태 초기화 완료 (C-14-3-6)");
    }

    // ── 발각 ─────────────────────────────────────────────────────────────────
    void HandleSpotted()
    {
        if (_captured || _handlingSighting) return;

        // 우편함 33: 대화 중(S#14 등)에는 발각 대사 · 결과를 내지 않고 세라만 잠깐 멈췄다 걷는다. 그 접근이 끝날 때까지(시야를 벗어날 때까지)는 다시 받지 않는다.
        if (_dialogueSightBusy) return;
        if (YarnDialogue.IsRunning) { StartCoroutine(DialogueSightPauseRoutine()); return; }

        int round = SeraPatrol.Instance != null ? SeraPatrol.Instance.RoundNumber : 1;

        if (round <= 1) StartCoroutine(FirstSightingRoutine());
        else            StartCoroutine(CaptureRoutine());
    }

    // ── 우편함 33 — 대화 중 발각 판정이 참이 된 경우 ──
    bool _dialogueSightBusy;

    /// <summary>
    /// 대화 중에 발각 판정이 참이 되면: 발각 대사 · 결과 없이 세라가 그 자리에서 「마을_대화중발각_멈춤_초」(1.0) 멈췄다가 순찰을 이어 간다.
    /// 고개 돌림 · 빛 · 아이콘 · 소리 없음. 다시 걷기 시작한 뒤 루가 시야를 한 번 벗어날 때까지(판정 거짓) 다음 멈춤 · 발각을 받지 않는다.
    /// 대화가 끝난 뒤에 이 발각을 다시 처리하지 않는다.
    /// </summary>
    IEnumerator DialogueSightPauseRoutine()
    {
        _dialogueSightBusy = true;
        var patrol = SeraPatrol.Instance;
        float sec = MoveValues.Get("마을_대화중발각_멈춤_초", 1.0f);
        bool pausedByMe = patrol != null && !patrol.Paused;
        if (pausedByMe) patrol.SetPaused(true);
        Dbg.Log($"[마을순찰] 대화 중 발각 무시 · 세라 {sec}초 멈춤 {(patrol != null ? (Vector2)patrol.transform.position : Vector2.zero)}");
        float t = 0f;
        while (t < sec) { t += Time.deltaTime; yield return null; }
        if (pausedByMe && patrol != null) patrol.SetPaused(false);
        Dbg.Log($"[마을순찰] 대화 중 발각 멈춤 끝 — 세라 다시 걷기 {(patrol != null ? (Vector2)patrol.transform.position : Vector2.zero)}");

        var vision = patrol != null ? patrol.GetComponentInChildren<SeraVision>() : null;
        if (vision != null)
            yield return new WaitUntil(() => vision == null || !vision.PlayerInSight);
        _dialogueSightBusy = false;
        Dbg.Log("[마을순찰] 대화 중 발각 — 루가 시야를 벗어남(다음 판정을 다시 받음)");
    }

    /// <summary>
    /// 1회차 — 세라가 루를 정확히 알아보지 못한다. "…루?" 하고 이내 고개를 돌려버린다.
    /// 그 자리를 벗어나면 넘어간다. 이 장면 하나가 은폐 규칙의 튜토리얼이자 경고다(D-2 15-A 각주).
    /// </summary>
    IEnumerator FirstSightingRoutine()
    {
        _handlingSighting = true;

        // 우편함 21(#9): 「…루?」가 떠 있는 동안 세라는 걸음을 멈추고 루 쪽을 본다. 대사가 끝나면 고개를 돌리고 순찰을 이어 간다.
        var lu = FindAnyObjectByType<ClearSky.SimplePlayerController>();
        var patrolNow = SeraPatrol.Instance;
        if (patrolNow != null)
        {
            patrolNow.SetPaused(true);
            if (lu != null) patrolNow.LookToward(lu.transform.position, turnVision: false);
            Dbg.Log($"[마을순찰] 1회차 발각 — 세라 멈춤 {(Vector2)patrolNow.transform.position}");
        }

        yield return YarnDialogue.PlayIfExists(yarnNode_firstSighting);

        // 이내 고개를 돌려버린다 — 착각이라고 치부한다(D 584). 2026-09-27: 전에는 계속 루를 보고 있었다.
        if (lu != null) SeraPatrol.Instance?.LookAwayFrom(lu.transform.position);
        if (patrolNow != null)
        {
            // 고개를 돌린 채 잠깐 선다 — 멈춤이 풀리면 걷는 쪽을 다시 보므로(SeraPatrol), 바로 풀면 돌리는 모습이 보이지 않는다.
            float hold = MoveValues.Get("마을_1회차발각_고개돌림_초", 0.6f);
            float h = 0f;
            while (h < hold) { h += Time.deltaTime; yield return null; }
            patrolNow.SetPaused(false);
            Dbg.Log($"[마을순찰] 1회차 발각 끝 — 세라 다시 걷기 {(Vector2)patrolNow.transform.position}");
        }

        // 그 자리를 벗어날 때까지 같은 대사를 반복하지 않는다.
        //   예전엔 「시야 밖」만 기다렸는데, 위에서 세라가 고개를 돌리니 바로 다음 프레임에 풀렸다 —
        //   루가 가만히 서 있어도 시야가 돌아오면 「…루?」가 다시 나왔다. 발각 자리에서 일정 거리를 벗어나야 푼다.
        var vision = SeraPatrol.Instance != null
            ? SeraPatrol.Instance.GetComponentInChildren<SeraVision>() : null;
        if (lu != null)
        {
            Vector2 spot = lu.transform.position;
            float leave = MoveValues.Get("마을_1회차발각_벗어남_거리", 1.0f);
            yield return new WaitUntil(() => lu == null
                || Vector2.Distance(lu.transform.position, spot) >= leave);
        }
        if (vision != null)
            yield return new WaitUntil(() => vision == null || !vision.PlayerInSight);

        _handlingSighting = false;
    }

    /// <summary>
    /// 2회차 이후 — 한 번 걸리면 잡힌다. 세라는 화내지 않는다.
    /// 다정하게 집으로 데려가고 방문이 잠긴다 (C-14-3-4).
    /// </summary>
    IEnumerator CaptureRoutine()
    {
        _captured = true;
        _handlingSighting = true;

        // D-BE#02-a 문단 635 — 마을 BGM 이 뚝 끊긴다. 페이드아웃하지 않는다.
        AudioManager.Instance?.StopAllBGM();

        // D-BE#02-a 문단 634 — 단검을 파지한 상태에서 발각되었더라도 발동과 동시에 환상으로 되돌린다.
        DaggerFilterController.Instance?.SwitchToFantasyForced();
        FilterManager.Instance?.SetFilter(FilterType.Fantasy);

        // D-BE#02 문단 630 — 발각 판정이 성립한 순간부터 엔딩이 끝날 때까지 조작권을 돌려주지 않는다.
        // D-BE#02-a 문단 637 — 발각 알림을 띄우지 않는다. 그래서 HUD 를 내리기만 한다.
        var ctrl = YarnDialogue.LockPlayer();
        ObjectiveManager.Instance?.HideHUD();

        // [CAM] 고정(D 658).
        CameraDirector.Instance?.Hold();

        // 루의 뒤쪽에서 세라가 천천히 걸어온다. 루는 굳어서 움직이지 못한다(D 659) — 루는 돌아보지 않는다.
        // 2026-09-27: 전에는 세라가 순찰 자리에 선 채 1.6초 기다리기만 했고, 순찰도 계속 돌았다(배치 실측).
        PlaySfxIfNamed(sfxApproachStepsName);
        var patrol = SeraPatrol.Instance;
        var lu = ctrl != null ? ctrl : FindAnyObjectByType<ClearSky.SimplePlayerController>();
        if (patrol != null && lu != null)
        {
            patrol.Halt();
            // 우편함 21(#20): 발각된 프레임에 루는 세라를 등진 쪽으로 굳어 선다(돌아보지 않는다).
            LuPose.Face(lu.transform, (Vector2)lu.transform.position - (Vector2)patrol.transform.position);
            var walker = SeraStageWalker.On(patrol.animator);
            // 블록 · 건물을 뚫지 않게 길 위로만 걷는다(SeraStageWalker.WalkNearRouted · 길이 없으면 예전 WalkNear).
            // 우편함 23(D-2 발각 주석 · BE#02-a): 다가오는 걸음을 따로 두지 않는다 — 발각 시점의 순찰 걸음 그대로(1.0 × 회차 배율).
            //   「BE02_세라_다가옴_속도」 · approachWalkSpeed 는 이제 쓰지 않는다(직렬화 · 에셋 값은 남김).
            float approachSpeed = patrol.CurrentWalkSpeed;
            Dbg.Log($"[BE02] 발각 — {patrol.RoundNumber}회차 · 직전 순찰 걸음 {approachSpeed:0.00} → 다가오는 걸음 {approachSpeed:0.00}유닛/초");
            if (walker != null)
                yield return walker.WalkNearRouted(lu.transform.position, handReachDistance, approachSpeed);   // 걸음은 가로 · 세로로만 · 길찾기(우편함 21 · SeraStageWalker)
        }
        yield return new WaitForSeconds(0.4f);

        // [CAM] 손을 잡는 순간 손 클로즈업 — 세라의 손과 루의 도자기 손가락이 한 화면에(D-BE#02-a 문단 638).
        PlaySfxIfNamed(sfxHandTakenName);
        yield return OverlayCut.Instance.ShowForSeconds(OverlayIds.TownSeraTakeHand, closeupHoldSeconds);

        yield return YarnDialogue.PlayIfExists(yarnNode_captured, false);

        // ⚠ 대사가 끝난 '직후' 에 씬을 넘기면 안 된다.
        //    DialogueRunner 는 줄이 끝나면 IsDialogueRunning 을 내리지만, 대사창을 지우는
        //    페이드는 아직 돌고 있다(Yarn 의 LinePresenter → Effects.FadeAlphaAsync).
        //    그 상태로 씬을 넘기면 CanvasGroup 이 파괴돼 MissingReferenceException 이 난다
        //    (2026-08-23 실측). 한 박자 두면 페이드가 끝난다.
        //    연출로도 이쪽이 맞다 — 손을 잡히고 나서 컷이 넘어가는 사이의 정적이다.
        yield return new WaitForSeconds(postCaptureSeconds);

        // 인형화 페널티 없음 (CLAUDE.md §2 · C-14-3-4).
        // D-BE#02-a 문단 646 — 마을에서 집까지의 이동은 컷 하나로 넘긴다. 걸어가는 과정을 보여주지 않는다.
        // 집에 도착한 뒤의 BE#02-b · c 는 Home 씬의 BadEndingDirector 가 이어 재생한다.
        BadEndingDirector.QueueCapturedHousePart();
        _rewindPending = true;   // 다음 마을 진입은 되감기다 — 세라는 광장 점검에서 시작한다(C-14-3-6)
        YarnDialogue.UnlockPlayer(ctrl);

        if (TransitionManager.Instance != null)
            TransitionManager.Instance.DoSceneTransition(SceneNames.Home);
        else
            SceneManager.LoadScene(SceneNames.Home);
    }

    void PlaySfxIfNamed(string soundName)
    {
        if (string.IsNullOrEmpty(soundName)) return;
        AudioManager.Instance?.Play(soundName);
    }

    // ── 1회차 종료 예고 ──────────────────────────────────────────────────────
    void HandleRoundCompleted(int finishedRound)
    {
        // 1회차가 끝나는 순간에만. 이후 회차는 이미 위험 구간이므로 예고하지 않는다.
        if (finishedRound != 1) return;
        StartCoroutine(WarningRoutine());
    }

    IEnumerator WarningRoutine()
    {
        Dbg.Log("[마을순찰] 1회차 종료 — 2회차 진입 예고");

        if (!string.IsNullOrEmpty(sfxWarningName))
            AudioManager.Instance?.Play(sfxWarningName);

        // 화면 전체가 아니라 아주 짧게 한 번 — 결계가 세라에게 닿았다는 신호다.
        // 집 구간의 지속형 압박과 구분되어야 한다(C-14-3: 마을과 반드시 다르게).
        ScreenEdgeEffectController.ShowEdge(new Color(0.05f, 0.05f, 0.08f, 0.5f), warningDuration);

        // 세라의 빛이 잠깐 꺼지듯 낮아졌다 돌아온다(2026-12-04 사용자 결정). 경고 소리가 비어 있고 가장자리 효과를 끈
        // 플레이어에게는 예고가 아무것도 없었다(E-34-1 필수). 기존 세기 펄스(sera_light_pulse)를 낮은 쪽으로 쓴다 —
        // 표정 · 색 · 반경 · presence 는 그대로이고 발각 판정과 무관하다.
        float dipDown = MoveValues.Get("마을_1회차예고_빛낮춤_세기", 0.1f);
        StartCoroutine(SeraLightDirector.PulseFromYarn(dipDown, 0.3f, Mathf.Max(0.3f, warningDuration - 0.3f)));

        yield return new WaitForSeconds(warningDuration);
    }
}
