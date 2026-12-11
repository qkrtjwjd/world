using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using Yarn.Unity;

/// <summary>
/// S#04A~H (부엌 아침 · 초인종 · 마당의 각설탕) 컷씬 트리거.
/// NightSequenceManager 종료 후 자동 호출되거나 플레이어가 트리거존에 진입하면 발동.
/// isBreakfastWatched 플래그로 한 번만 발동된다.
///
/// 2026-08-04 개편: 기존 S#04(팬케이크·마시멜로)를 S#04A~D로 전면 교체.
/// 2026-08-08 개편 (D 정본 2026-08-07): S#04E~H 추가, S#05 폐기.
///   S#04A 세 개의 접시 / S#04B 초인종 / S#04C 문틈 엿듣기 / S#04D 쪽지
///   S#04E 마시멜로   / S#04F 마당의 각설탕 / S#04G 마당인데요 / S#04H 한번만 더 와요
///
/// ⚠ S#05(세라 산책 · "다락방은 절대 가면 안 되고")는 폐기됐다.
///   정본은 세라가 금지하지 않는다. 루는 나가려다 막혀서(S#06 손잡이) 집을 뒤진다.
///   폐기 노드 원문은 Scenario/원본/폐기_드론버전_대사.md 참조.
///
/// 대사·연출 순서는 Assets/Dialogue/House_Opening.yarn 을 따른다.
/// </summary>
public class KitchenTriggerCutscene : MonoBehaviour
{
    public static KitchenTriggerCutscene Instance { get; private set; }

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
    }

    // ── S#04A~D 대사 ─────────────────────────────
    [Header("S#04A — 세 개의 접시")]
    public string yarnNode_S4A_ThreePlates = "House_Kitchen_ThreePlates";
    [Tooltip("식탁의 세 접시(E-77-2). 밤에는 없고 S#04A 시작에 차린 뒤 집을 떠날 때까지 둔다. 비우면 건너뛴다.")]
    public DiningTablePlates diningPlates;

    [Header("S#04B — 초인종")]
    public string yarnNode_S4B_Ring  = "House_Doorbell_Ring";
    public string yarnNode_S4B_Tap   = "House_Doorbell_Tap";
    public string yarnNode_S4B_Sugar = "House_Doorbell_Sugar";

    [Header("S#04C — 문틈 엿듣기")]
    public string yarnNode_S4C_Tea     = "House_Eavesdrop_Tea";
    public string yarnNode_S4C_Silence = "House_Eavesdrop_Silence";
    public string yarnNode_S4C_Name    = "House_Eavesdrop_Name";
    public string yarnNode_S4C_Light   = "House_Eavesdrop_Light";

    [Header("S#04D — 쪽지")]
    public string yarnNode_S4D_Note     = "House_Note";
    public string yarnNode_S4D_Table    = "House_Note_Table";

    [Header("S#04E — 마시멜로")]
    public string yarnNode_S4E_Marshmallow = "House_Marshmallow_Eat";

    [Header("S#04F — 마당의 각설탕")]
    public string yarnNode_S4F_YardSugar = "House_Yard_Sugar";

    [Header("S#04G — 마당인데요")]
    public string yarnNode_S4G_Refuse  = "House_Yard_Refuse";
    public string yarnNode_S4G_Refuse2 = "House_Yard_Refuse2";
    [Tooltip("S#04G [FILTER] 환상(F) → 빛 과다(D 251). 장면 동안 맵 위에 밝은 빛을 덧씌운다. 바닥이 Light2D 를 받지 않아 전역광으로는 " +
             "화면이 변하지 않는다(실측). 정본에 수치 정의가 없어 우리가 정한 값이다 — 수동작업 4-3.")]
    public float s4gOverlightAlpha = 0.18f;
    public float s4gOverlightSeconds = 0.8f;

    [Header("S#04H — 한번만 더 와요")]
    public string yarnNode_S4H_Plea = "House_Window_Plea";

    // ── 세라 ─────────────────────────────────────
    // 2026-09-27: 옛 Freeze·ToDoor·Dishwash·LeaveHouse·TurnAround 트리거를 걷어냈다.
    //   Sera.controller 에는 dir·Speed 뿐이라 트리거가 있어도 세라가 움직이지 않았다.
    //   이제 SeraStageWalker 로 아래 자리까지 직접 걷게 한다(S#02 NightSequenceManager 와 공용).
    //   좌표는 Home.unity 실측(2026-09-27) — 싱크대 (-3.20, 2.29) · 거실 창문 (7.40, -2.83, 아래 벽) ·
    //   현관문 (-0.02, -2.70) · 식탁 자리 = seraDiningSpawn(S_KitchenSpawn).
    //   부엌에는 창문이 없다(E-77-3) — 창가 자리는 E-72-2 로 거실 창문 앞으로 옮겼다.
    //   yarn 노드 안에서는 <<sera_walk "자리">> · <<sera_face "방향">> 으로 부른다(아래 Yarn 커맨드).
    [Header("세라")]
    public Animator seraAnimator;
    [Tooltip("현관문 앞. 초인종에 문을 열러 가는 자리(S#04B), 외출할 때 사라지는 자리(S#04H).")]
    public Vector2 seraFrontDoorPoint = new Vector2(-0.02f, -2.1f);
    [Tooltip("싱크대 앞. 설거지하는 자리(S#04F·G). 등을 보이고 선다.")]
    public Vector2 seraSinkPoint      = new Vector2(-3.20f, 1.65f);
    [Tooltip("거실 창문 앞. 꽃을 바라보고 잠금장치를 다시 잠그는 자리(S#04G · E-72-2).\n" +
             "창문(x 2.09~5.77 · 거실 아래 벽) 가운데 바로 위다. 세라는 싱크대에서 여기까지 걸어온다(D S#04G).\n" +
             "루가 창문 폭 안에 있으면 여기 대신 루 옆에 선다(seraWindowSideGap · SeraWindowSpot) — 이 점은 루가 폭 밖일 때 · y 줄로 쓴다.")]
    public Vector2 seraWindowPoint    = new Vector2(7.40f, -2.26f);
    [Tooltip("S#04G 창가 — 루가 거실 창문 폭(kitchenWindowTrigger 콜라이더의 x 범위) 안에 있으면 세라는 창 가운데 대신 루 옆에 선다.\n" +
             "창문 폭 안에서 루와 먼 쪽으로 이만큼(월드 유닛) 떨어진 자리. 루가 창 정중앙이면 싱크대 쪽에 선다(돌아갈 때 루를 가로지르지 않게).\n" +
             "루가 창문 폭 밖이면 예전대로 seraWindowPoint. 2026-11-01 — 루가 창 가운데서 조사하면 세라가 루와 같은 자리에 섰다(직접 플레이).")]
    public float   seraWindowSideGap  = 1f;
    [Tooltip("창가 자리를 창문 끝에서 이만큼 안쪽까지만 둔다(세라 폭의 절반) — 세라가 창문 끝을 넘어 벽 앞에 서지 않게.")]
    public float   seraWindowEdgeInset = 0.28f;
    [Tooltip("루에게 다가갈 때 루 앞에서 멈추는 거리(월드 유닛). 머리를 쓰다듬는 거리.")]
    public float   seraNearLuDistance = 0.6f;
    [Tooltip("싱크대 · 창가로 갈 때 곧은 길이 루를 이만큼(월드 유닛)보다 가까이 지나가면, 먼저 루에게서 비켜선 뒤 간다.\n" +
             "그림 높이(0.84)보다 조금 넓게 — 루 머리 위를 지나도 그림이 겹치지 않는다. 2026-11-01 — S#04G 루가 창 왼쪽 끝일 때 쓰다듬은 뒤 싱크대로 가며 루를 가로질렀다(배치 실측).")]
    public float   seraPassLuClearance = 0.9f;
    [Tooltip("세라 걷는 속도(월드 유닛/초).")]
    public float   seraWalkSpeed      = 1.2f;
    [Tooltip("세라가 돌아가는 가구(식탁 · 의자). 콜라이더들을 감싼 사각형을 아래 여유만큼 넓혀 그 둘레로 걷는다.\n" +
             "비우면 곧게 걷는다. 2026-10-31 — 앉은 루에게 갈 때 식탁을 가로질렀다(실측).")]
    public Collider2D[] seraAvoidColliders;
    [Tooltip("돌아갈 때 가구에서 띄우는 거리(월드 유닛). 세라 폭의 절반(0.28)보다 조금 넓게.")]
    public float   seraAvoidMargin    = 0.3f;

    // ── 효과음 ───────────────────────────────────
    [Header("효과음")]
    [SerializeField] private AudioClip sfxDoorClose;
    [Tooltip("AudioManager 에 등록한 초인종 이름. 비우면 무음으로 진행한다.")]
    public string doorbellSfxName = "";

    // ── 거실 식탁 시작 위치 ────────────────────────
    [Header("거실 식탁 시작 위치")]
    public Transform playerDiningSpawn;
    public Transform seraDiningSpawn;
    public RoomTransfer diningRoom;

    // ── S#04 연출 ─────────────────────────────────
    [Header("S#04 — BGM")]
    [Tooltip("AudioManager 프리팹 Sounds 배열에 동일 name으로 등록된 BGM 클립 이름 (category: BGM)")]
    public string bgmMusicBoxName = "music_box";

    [Header("S#04A~B — 새소리 반복 (D-S#04A [SFX] · 초안값)")]
    [Tooltip("AudioManager 등록 이름. 같은 마디가 되풀이되는 반복음(변주 없음). 파일이 아직 없다 — 등록되기 전에는 재생을 건너뛰고 로그만 남긴다(임시).")]
    public string birdsongLoopName = "birdsong_loop";
    [Tooltip("새소리 볼륨 배율(오르골보다 작게). 카테고리 볼륨에 곱한다. 초안 0.4.")]
    [Range(0f, 1f)] public float birdsongVolume = 0.4f;

    [Header("S#04B — 초인종 순간 정지 (D-S#04B [CAM] · 초안값)")]
    [Tooltip("초인종 프레임부터 세라 · 루의 스프라이트 애니메이션을 그 그림에서 멈춰 두는 시간(초). 끝나면 기존 순서대로 진행한다.")]
    public float doorbellFreezeSeconds = 0.8f;

    [Header("S#04B — 각설탕 오버레이")]
    [Tooltip("⛔ 폐기됨(2026-10-01) — 오버레이 공용 시스템(OverlayCut · house_overlay_sugarcube_palm)으로 옮겼다. 직렬화 값 때문에 필드만 남긴다.")]
    public Image sugarCubeCloseupImage;

    [Header("S#04B·S#04C — 루 도자기 손 오버레이")]
    [Tooltip("⛔ 폐기됨(2026-10-01) — 오버레이 공용 시스템(OverlayCut · house_overlay_lu_porcelain_hand)으로 옮겼다. 직렬화 값 때문에 필드만 남긴다.")]
    public Image  ceramicHandCloseupImage;
    [Tooltip("AudioManager 등록명. 밤 씬과 달리 부엌 구간에서는 딱 소리가 난다.")]
    public string ceramicTapSfxName = "ceramic_tap";

    [Header("S#04C — 문틈 엿듣기")]
    [Tooltip("문틈 거리 감쇠. 비우면 씬에서 자동 탐색한다.")]
    public EavesdropAttenuator eavesdrop;
    [Tooltip("루의 방 문틈으로 들어오는 빛 오브젝트. 화이트아웃 대상.")]
    public Image doorGapLightImage;
    [Tooltip("들킬 뻔한 순간의 완전 무음 길이(초).")]
    public float heldBreathSilence = 1.5f;
    [Tooltip("루의 방(문 안쪽 RoomSpawnPoint 의 RoomTransfer). 조작을 푼 뒤 루가 이 방에 들어서야 엿듣기 대사가 시작된다(D S#04C [CAM] 루의 방 전경 · 부엌은 보이지 않는다).\n" +
             "2026-11-01 — 전에는 조작을 풀자마자 대사를 틀어 루가 부엌에 선 채로 엿들었다(사용자 직접 플레이).")]
    public RoomTransfer luRoom;
    [Tooltip("방 경계 안쪽으로 이만큼(월드 유닛) 들어와야 방에 들어선 것으로 본다. 문간에 걸친 채로 시작하지 않게.")]
    public float luRoomEnterInset = 0.3f;
    [Tooltip("S#04C 조작을 풀 때 띄우는 목표(D S#04C [UI]).")]
    public string s4cObjectiveBody = "문틈에 귀를 대고 있으세요.";

    [Header("S#04 — 부엌 · 거실 한 화면 (D S#04A · S#04F)")]
    [Tooltip("부엌 · 거실을 감싼 카메라 경계(꺼 둔 BoxCollider2D — 크기만 읽는다). 화면보다 작아 그 가운데에 고정된다.\n" +
             "식탁 · 현관 · 거실 창문 장면(S#04A · B · D 끝 · E · F · G)에 걸고, 루가 방으로 걸어가는 S#04C · S#04H 에서 푼다.\n" +
             "2026-11-01 — 경계가 없어 카메라가 식탁의 루를 가운데에 두어 화면 왼쪽 절반이 집 밖이었다(사용자 직접 플레이).")]
    public BoxCollider2D kitchenLivingBound;

    [Header("S#04D — 쪽지")]
    // 쪽지 표시는 House_Note 노드의 <<show_readable "kuru_note">> 가 맡는다 (ReadableOverlay · F-8-9).
    // 문구를 문자열로 띄우던 noteCloseupImage · noteBodyText · noteLines 는 폐지했다 —
    // 읽는 물건은 문구까지 그려 넣은 이미지 1장이며 텍스트 출력이 없다 (F-4-4 v1.25).
    [Tooltip("획득할 아이템. 비워두면 획득을 건너뛴다.")]
    public ItemData kuruNoteItem;
    public ItemData sugarCubeItem;
    [Tooltip("집_루의방_문틈쪽지(house_lu_room_door_note) — 진행 오브젝트. 문틈 아래 종이. 평소에는 꺼 두고 S#04D 에만 켠다.\n" +
             "House_Note 의 <<door_note_pickup>> 이 이것을 조사(E)할 때까지 대사를 멈춘다(D S#04D [UI] · D-4-1).")]
    public InspectableObject doorNote;
    [Tooltip("쪽지를 줍기 전에는 루의 방 문이 열리지 않는다 — 기다리는 동안 끌 문 상호작용(소리 · 대사 없음 · D-4-1).")]
    public InteractionTrigger[] luRoomDoorTriggers;

    [Header("S#04E — 마시멜로 씹기")]
    [Tooltip("Assets/Sound/ 에 추가할 마시멜로 씹기 클립을 여기에 드래그")]
    public AudioClip sfxMarshmallowChew;
    [Tooltip("전체 화면 흰 반투명 오버레이 Image (Canvas, 초기 alpha=0 비활성)")]
    public Image     fullScreenBlurImage;
    [Tooltip("마시멜로 섭취로 오르는 인형화 수치. 데모 고정값 +2(C-2-2 · F-2-6 · E-71-3 — 「시작 20 + S#04E +2」).\n" +
             "Home 씬에는 2 로 직렬화돼 있다. 기본값도 같게 둔다.")]
    public float marshmallowCorruption = 2f;

    [Header("S#04F — 이동 범위 (E-72-2)")]
    [Tooltip("S#04F~G 동안 루의 이동을 부엌 · 거실로 묶는 벽(복도로 가는 통로를 막는다). S#04F 시작에 켠다 — S#04A~E 는 열어 둔다(S#04C · D 에 루가 자기 방으로 간다). 평소에는 꺼 둔다.\n" +
             "S#04H 「방으로 돌아가세요」에서 걷는다 — 자유 탐색은 S#04H 이후에 열린다(D-S#04F).")]
    public GameObject breakfastAreaBlocker;

    [Header("S#04F — 마당의 각설탕")]
    [Tooltip("거실 창문의 WindowTrigger(E-72-2 — 부엌 창문에서 옮겼다). 창문을 조사하면 창밖을 본 것으로 처리한다. 비우면 대기 없이 진행.")]
    public WindowTrigger kitchenWindowTrigger;
    [Tooltip("⛔ 폐기됨(2026-11-02 사용자 지시) — S#04F 는 거실 창문을 조사해야만 진행한다(D S#04F 문단 238). 제한 시간 근거가 C · E · F 에 없다. 직렬화 값 때문에 필드만 남긴다.")]
    public float yardLookTimeout = 25f;
    [Tooltip("⛔ 폐기됨(2026-10-01) — 오버레이 공용 시스템(OverlayCut · house_overlay_yard_sugarcube)으로 옮겼다. 직렬화 값 때문에 필드만 남긴다.")]
    public Image yardSugarCloseupImage;
    [Tooltip("⛔ 폐기됨(2026-10-01) — 오버레이 공용 시스템(OverlayCut · house_overlay_window_lock_open)으로 옮겼다. 직렬화 값 때문에 필드만 남긴다.")]
    public Image windowLockCloseupImage;
    [Tooltip("설거지 물소리 (AudioManager 등록 이름, 루프). 비우면 무음.")]
    public string sfxDishwashingLoopName = "";
    [Tooltip("각설탕이 유리에 부딪히는 '툭' 소리 (AudioManager 등록 이름). 비우면 무음.")]
    public string sfxGlassTapName = "";

    [Header("S#04G — 세라 대치")]
    [Tooltip("창문 잠금장치 딸깍 (AudioManager 등록 이름). 비우면 무음. yarn 의 <<kitchen_window_lock>> 이 울린다.")]
    public string sfxWindowLockName = "";

    [Header("S#04H — 창유리")]
    public Animator luAnimator;
    [Tooltip("다리가 떨리는 동안 적용할 이동 속도 배율. 1이면 평소와 같다.")]
    [Range(0.1f, 1f)] public float tremblingSpeedMultiplier = 0.55f;
    [Tooltip("'…아무도 오지 않는다' 뒤에 아무 일도 일어나지 않게 두는 시간(초). 정본 지정 3초.")]
    public float noAnswerSilence = 3f;
    [Tooltip("루의 방 창문의 InspectWait. 「…한번만 더 와요」는 이 창문의 첫 조사 반응이다(E-76-2 · D S#04H). 이후 조사는 「기다리고 있어요」(InspectableObject 밀도 노드).\n" +
             "비우면 예전처럼 조작을 풀자마자 대사를 튼다.")]
    public InspectWait luRoomWindowWait;
    [Tooltip("S#04H 조작을 풀 때 띄우는 목표(D S#04H [UI]).")]
    public string s4hObjectiveBody = "방으로 돌아가세요";

    [Header("S#04D — 식탁으로")]
    [Tooltip("「지금 가요」 뒤 루를 식탁 자리로 옮길 때의 짧은 암전(초, 들어갈 때 · 나올 때 각각). D S#04D [CAM] 식탁 전경.")]
    public float noteToTableFade = 0.25f;

    [Header("S#06 — 조작권이 넘어올 때의 첫 목표 (D 문단 291)")]
    public string s6ObjectiveHeader = "[목표]";
    public string s6ObjectiveBody   = "마당으로 나가세요";

    // ── 캐싱된 WaitForSeconds ─────────────────────
    private static readonly WaitForSeconds _wait03s = new WaitForSeconds(0.3f);
    private static readonly WaitForSeconds _wait05s = new WaitForSeconds(0.5f);
    private static readonly WaitForSeconds _wait1s  = new WaitForSeconds(1f);

    // ─────────────────────────────────────────────

    void Start()
    {
        // 세라가 이미 외출한 뒤의 세이브를 불러오면 세라는 집에 없다(S#04H 이후).
        if (GameState.isSeraOut && seraAnimator != null)
            seraAnimator.gameObject.SetActive(false);
        if (breakfastAreaBlocker != null) breakfastAreaBlocker.SetActive(false);
    }

    /// <summary>NightSequenceManager 종료 후 자동 호출.</summary>
    public void BeginCutscene()
    {
        if (GameState.isBreakfastWatched) return;
        GameState.isBreakfastWatched = true;
        StartCoroutine(PlayCutscene());
    }

    /// <summary>직접 트리거존에 진입했을 때 fallback.</summary>
    void OnTriggerEnter2D(Collider2D other)
    {
        if (!other.CompareTag("Player")) return;
        BeginCutscene();
    }

    IEnumerator PlayCutscene()
    {
        TeleportToDiningTable();
        if (diningPlates != null) diningPlates.Show(true);
        ObjectiveManager.Instance?.HideHUD();
        var ctrl = YarnDialogue.LockPlayer();
        RoomMaskController.BeginEvent();   // S#04A~H — 이벤트 동안 그 방 밖을 가린다(RoomMaskController)
        // ⚠ 2026-10-31: breakfastAreaBlocker 는 여기서 켜지 않는다 — S#04C(문틈) · S#04D(쪽지)에서 루가 자기 방까지
        //   걸어가야 하는데 복도 통로가 막혀 S#04D 에서 진행이 멈췄다(에디터 실측). S#04F 시작에 켠다(E-72-2 · D-S#04F).

        yield return StartCoroutine(RunS4A_ThreePlates());
        yield return StartCoroutine(RunS4B_Doorbell());
        yield return StartCoroutine(RunS4C_Eavesdrop());
        yield return StartCoroutine(RunS4D_Note());
        yield return StartCoroutine(RunS4E_Marshmallow());
        yield return StartCoroutine(RunS4F_YardSugar());
        yield return StartCoroutine(RunS4G_Refuse());
        yield return StartCoroutine(RunS4H_Window());

        // ⚠ 정본: "암전 없이 그대로 조작권을 넘긴다. 집 안 전체가 개방된다."
        //   페이드를 넣지 말 것. 세라가 나간 직후의 정적이 그대로 이어져야 한다.
        RoomMaskController.EndEvent();
        YarnDialogue.UnlockPlayer(ctrl);

        GameState.isSeraOut = true;
        ObjectiveManager.Instance?.ResetCutscene();

        // 집 시계 시작 — 각설탕 녹음 · 다락방 미진입 1시간. 이 순간이 1시간 경로의 복귀 지점이다(C-14-2-4 · F-6).
        HouseClock.BeginOuting();

        // 조작권이 넘어오는 순간 첫 목표를 띄운다 — D S#06 문단 291 「[UI][목표] 마당으로 나가세요」.
        //   마당의 각설탕을 본 직후라 현관이 가장 강한 유인이지만 강제하지 않는다(문단 293).
        //   2026-09-27 사용자 결정. 예전 주석은 「정본은 여기서 아무 지시도 주지 않는다」였으나 D 와 어긋났다.
        //   손잡이 4회 뒤의 「나갈 방법을 찾으세요」 갱신은 FrontDoorInteraction 소관.
        ObjectiveManager.Instance?.ShowObjective(s6ObjectiveHeader, s6ObjectiveBody);
    }

    // ─── S#04A — 세 개의 접시 ──────────────────────
    // 결계 안의 아침은 늘 똑같다. 유의 접시는 아무도 언급하지 않는다.
    IEnumerator RunS4A_ThreePlates()
    {
        AudioManager.Instance?.PlayLoop(bgmMusicBoxName);
        StartBirdsongLoop();
        // D 97~101: 「나와. 다 됐어.」 → 접시 → 루가 나온다 → 「잘 잤니?」(플레이 점검 12-05 명령 7 · 사용자 결정 「루 등장만」).
        //   루는 가려진 복도(부엌 화면 밖)에서 시작해 노드 안 <<lu_come_to_table>> 에서 식탁까지 걸어 나온다.
        // 우편함 63: 루는 루의 방 안 문 가까이에서 시작하고 카메라는 루를 비춘다(루의 방 경계) — 걸어 나오는 동안 추적.
        //   ⚠ D S#04A [CAM] 문단 95(부엌 전경 고정)와 다름 — 사용자 지시 2026-12-08, 카메라는 루를 비춘다. D 원고 개정 대기.
        PlaceLuForS4A();
        yield return YarnDialogue.PlayAndWait(yarnNode_S4A_ThreePlates, false);
        // 대사를 건너뛰는 등으로 걷기 명령이 안 불렸으면 식탁 자리로 바로 옮긴다.
        if (_s4aLuWaiting) { _s4aLuWaiting = false; ShowS4ALu(); TeleportToDiningTable(); }
    }

    // ── S#04A 루 등장(플레이 점검 12-05 명령 7) ──
    public const string M_S4A_LuStart = "동선_S04A_루_출발";     // 우편함 63: 루의 방 안 문 가까이(전에는 복도 · 거실 벽 틈 위)
    public const string M_S4A_LuVia   = "동선_S04A_루_거실통로"; // 벽 틈 아래 · 소파와 장식장 사이 줄
    static readonly Vector2 S4A_LuStartDefault = new Vector2(-2.42f, 7.25f);   // 우편함 64(전 5.85 — 대화창에 가림) · 63(전 4.60, 3.40)
    // 우편함 63: 루의 방 문 밖(복도) · 복도에서 거실로 내려가는 벽 틈 위. 문 구간(출발 → 문밖)은 문 · 벽 충돌을 끄고 곧게 세로로 지난다.
    public const string M_S4A_LuDoorOut = "동선_S04A_루_문밖";
    public const string M_S4A_LuHall    = "동선_S04A_루_복도";
    static readonly Vector2 S4A_LuDoorOutDefault = new Vector2(-2.42f, 4.60f);
    static readonly Vector2 S4A_LuHallDefault    = new Vector2(4.60f, 4.60f);
    static readonly Vector2 S4A_LuViaDefault   = new Vector2(4.60f, 1.55f);
    // 우편함 61-3: 소파 위끝(1.15)과 싱크대 · 냉장고 아래끝(1.78) 사이 줄 × 식탁 자리 x. 거실통로에서 세로 먼저 내려와 이 줄로 가로 → 식탁 자리로 곧게 세로.
    public const string M_S4A_LuTableAbove = "동선_S04A_루_식탁위";
    static readonly Vector2 S4A_LuTableAboveDefault = new Vector2(-5.17f, 1.25f);
    bool _s4aLuWaiting;
    bool _s4aLuWalking;
    readonly System.Collections.Generic.List<SpriteRenderer> _s4aHidden = new System.Collections.Generic.List<SpriteRenderer>();

    /// <summary>가려진 복도(벽 줄 위)에 있는 동안 루 그림을 끈다 — 가림 위로 머리가 떠 보였다(12-05 사본 화면).</summary>
    void UpdateS4ALuVisible(Transform lu)
    {
        bool hide = lu.position.y > MoveValues.Get("S04A_루_보이기_y", 2.80f);
        if (hide && _s4aHidden.Count == 0)
            foreach (var r in lu.GetComponentsInChildren<SpriteRenderer>(false)) if (r.enabled) { r.enabled = false; _s4aHidden.Add(r); }
        if (!hide) ShowS4ALu();
    }

    void ShowS4ALu()
    {
        foreach (var r in _s4aHidden) if (r != null) r.enabled = true;
        _s4aHidden.Clear();
    }

    void PlaceLuForS4A()
    {
        var lu = LuPose.Lu;
        if (lu == null || playerDiningSpawn == null) return;
        SetLuPos(lu, MoveMarker.Pos(M_S4A_LuStart, S4A_LuStartDefault));
        LuPose.Face(lu, Vector2.down);
        // 우편함 63: 루의 방에 있는 것으로 하고 카메라를 그 방(루)에 붙인다 — 흰 화면이 걷힐 때 루가 보인다.
        //   루 그림을 끄던 UpdateS4ALuVisible(부엌 화면에서 벽 위로 머리가 떠 보이던 것)은 이 구간에서 부르지 않는다.
        FrameLuRoomForS4A();
        _s4aLuWaiting = true;
    }

    /// <summary>우편함 63: 루의 방에 들어선 것으로 하고 카메라를 루의 방 경계에 붙인 채 추적(루)으로 둔다.</summary>
    void FrameLuRoomForS4A()
    {
        if (luRoom != null)
        {
            luRoom.EnterRoom();
            CameraFollow.Instance?.SetBound(luRoom.roomBound, snap: true);
        }
        CameraDirector.Instance?.Track();
        CameraFollow.Instance?.SnapCameraToFollow();
    }

    /// <summary>우편함 63: a → b 를 루 몸통 크기로 쓸어 걸리는 단단한 벽 · 문과의 충돌을 끈다(루의 방 문 구간). 끈 것을 돌려준다.</summary>
    static System.Collections.Generic.List<Collider2D> IgnoreS4APassCollisions(Transform lu, Vector2 a, Vector2 b)
    {
        var list = new System.Collections.Generic.List<Collider2D>();
        var luCol = lu.GetComponent<Collider2D>();
        Vector2 d = b - a;
        if (luCol == null || d.sqrMagnitude < 0.0001f) return list;
        Vector2 off = (Vector2)luCol.bounds.center - (Vector2)lu.position;
        foreach (var h in Physics2D.BoxCastAll(a + off, (Vector2)luCol.bounds.size * 0.98f, 0f, d.normalized, d.magnitude))
        {
            var c = h.collider;
            if (c == null || c.isTrigger || c == luCol || list.Contains(c)) continue;
            if (c.attachedRigidbody != null && c.attachedRigidbody.bodyType != RigidbodyType2D.Static) continue;
            Physics2D.IgnoreCollision(luCol, c, true);
            list.Add(c);
        }
        if (list.Count > 0) Dbg.Log($"[KitchenTriggerCutscene] S#04A 루의 방 문 구간 — {string.Join(", ", list.ConvertAll(c => c.name))} 충돌을 걷는 동안 끈다");
        return list;
    }

    /// <summary>우편함 63: 부엌 · 거실 한 화면 자리(경계 사각형 — 화면보다 작은 축은 가운데)로 스크롤한 뒤 그 경계에 붙인다.</summary>
    IEnumerator ScrollToKitchenLivingForS4A()
    {
        var cd = CameraDirector.Instance;
        var cam = Camera.main;
        if (cd == null || cam == null || kitchenLivingBound == null) yield break;
        var b = kitchenLivingBound; var t = b.transform; Vector2 h = b.size * 0.5f;
        Vector2 c0 = t.TransformPoint(b.offset - h), c1 = t.TransformPoint(b.offset + h);
        Rect r = Rect.MinMaxRect(Mathf.Min(c0.x, c1.x), Mathf.Min(c0.y, c1.y), Mathf.Max(c0.x, c1.x), Mathf.Max(c0.y, c1.y));
        float halfH = cam.orthographicSize, halfW = halfH * cam.aspect;
        // 화면보다 큰 축은 식탁 자리(도착 뒤 TeleportToDiningTable 이 붙는 자리)를 기준으로 자른다 — 도착 뒤 화면이 전과 같게.
        Vector2 p = playerDiningSpawn != null ? (Vector2)playerDiningSpawn.position : (Vector2)cam.transform.position;
        Vector2 target = new Vector2(
            r.width  <= halfW * 2f ? r.center.x : Mathf.Clamp(p.x, r.xMin + halfW, r.xMax - halfW),
            r.height <= halfH * 2f ? r.center.y : Mathf.Clamp(p.y, r.yMin + halfH, r.yMax - halfH));
        yield return cd.ScrollTo(target, MoveValues.Get("S04A_부엌화면_스크롤_속도", 6f));
        CameraFollow.Instance?.SetBound(kitchenLivingBound, snap: true);
        Dbg.Log($"[KitchenTriggerCutscene] S#04A 부엌 · 거실 한 화면 {target}");
    }

    static void RestoreS4APassCollisions(Transform lu, System.Collections.Generic.List<Collider2D> list)
    {
        var luCol = lu != null ? lu.GetComponent<Collider2D>() : null;
        if (luCol == null || list == null) return;
        foreach (var c in list) if (c != null) Physics2D.IgnoreCollision(luCol, c, false);
    }

    static void SetLuPos(Transform lu, Vector2 p)
    {
        var rb = lu.GetComponent<Rigidbody2D>();
        var v = new Vector3(p.x, p.y, lu.position.z);
        if (rb != null) { rb.position = p; rb.linearVelocity = Vector2.zero; }
        lu.position = v;
    }

    /// <summary>
    /// 우편함 63: 루의 방 안(출발) → 문밖(세로 · 문 구간) → 복도(가로) → 벽 틈 아래 거실 통로(세로) → 식탁위 줄 · 식탁 x(우편함 61-3) → 식탁 자리(세로).
    /// 카메라는 추적으로 루를 따라간다 — 걷기 시작에 방 경계를 풀고(씬 기본 경계), 방 경계를 벗어나면 방에서 나간 것으로, 거실 통로에 닿으면 부엌 · 거실 한 화면 자리로 스크롤.
    /// ⚠ D S#04A [CAM] 문단 95(부엌 전경 고정)와 다름 — 사용자 지시 2026-12-08, 카메라는 루를 비춘다. D 원고 개정 대기. 속도 S04A_루_걸음_속도.
    /// </summary>
    IEnumerator LuComeToTable()
    {
        Dbg.Log($"[KitchenTriggerCutscene] S#04A 루 걸어 나옴 시작(대기 {_s4aLuWaiting})");
        if (!_s4aLuWaiting) yield break;
        var lu = LuPose.Lu;
        if (lu == null || playerDiningSpawn == null) { _s4aLuWaiting = false; yield break; }
        _s4aLuWalking = true;
        Vector2 seat = playerDiningSpawn.position;
        Vector2 doorOut = MoveMarker.Pos(M_S4A_LuDoorOut, S4A_LuDoorOutDefault);
        Vector2 livingVia = MoveMarker.Pos(M_S4A_LuVia, S4A_LuViaDefault);
        var passIgnored = IgnoreS4APassCollisions(lu, lu.position, doorOut);
        var path = new AxisPath(lu.position)
            .Add(doorOut, true)   // 루의 방 문 구간 — 벽 · 문 콜라이더를 지나므로 검사하지 않는다(우편함 63)
            .AddAuto(MoveMarker.Pos(M_S4A_LuHall, S4A_LuHallDefault), MoveMarker.VerticalFirst(M_S4A_LuHall), lu, "S#04A 루")
            .AddAuto(livingVia, true, lu, "S#04A 루")
            .AddAuto(MoveMarker.Pos(M_S4A_LuTableAbove, S4A_LuTableAboveDefault), MoveMarker.Find(M_S4A_LuTableAbove) == null || MoveMarker.VerticalFirst(M_S4A_LuTableAbove), lu, "S#04A 루")
            .Add(seat, true)   // 식탁 자리는 「부엌 의자」 콜라이더 안이라 검사하면 늘 막힌다 — 식탁위 표식에서 곧게 세로(우편함 61-3)
            .Begin();
        float speed = MoveValues.Get("S04A_루_걸음_속도", 2.25f);
        CameraDirector.Instance?.Track(rejoin: true);   // 우편함 63: 노드의 <<cam "고정">> 뒤 — 루를 따라간다
        // 걷기 시작에 루의 방 경계(방 전경 고정)를 풀어 씬 기본 경계로 — 문을 지나는 루를 카메라가 따라간다(Home 에는 SceneCameraBounds 가 없어 제한 없이 추적).
        CameraFollow.Instance?.SetBound(null, blend: true);
        bool leftRoom = false, kitchenFramed = false;
        var anim = lu.GetComponent<Animator>();
        LuPose.Face(lu, path.Direction);
        if (anim != null) anim.SetBool("isRun", true);
        PixelSnap.Begin(lu);
        while (!path.Done)
        {
            Vector2 q = path.Step(speed * Time.deltaTime);
            SetLuPos(lu, q);
            // 우편함 63: 루의 방 경계를 벗어나면 방에서 나간 것으로(덮개 · 현재 방) — 걸어서 방을 나갈 때(RoomTransfer.OnTriggerExit2D)와 같다.
            if (!leftRoom && luRoom != null && luRoom.roomBound != null && !luRoom.roomBound.bounds.Contains(new Vector3(q.x, q.y, luRoom.roomBound.bounds.center.z)))
            {
                leftRoom = true;
                if (RoomTransfer.CurrentRoom == luRoom) RoomTransfer.LeaveCurrent();
                Dbg.Log($"[KitchenTriggerCutscene] S#04A 루 방을 나옴 {q}");
            }
            // 거실 통로에 닿으면 부엌 · 거실 한 화면 자리로 스크롤(CameraDirector.ScrollTo) — 닿으면 그 경계에 붙인다.
            //   ⚠ 복도 구간은 씬 기본 경계가 없어(Home 에 SceneCameraBounds 없음) CameraFollow 의 넘김 보간 시작점이 루의 방 자리로 남아 있다 —
            //   SetBound(blend) 로는 한 프레임 루의 방으로 튀었다(우편함 63 사본 실측). 그래서 스크롤로 옮긴다.
            if (!kitchenFramed && (q - livingVia).sqrMagnitude < 0.0001f)
            {
                kitchenFramed = true;
                if (kitchenLivingBound != null) StartCoroutine(ScrollToKitchenLivingForS4A());
                Dbg.Log($"[KitchenTriggerCutscene] S#04A 루 거실 통로 {q} — 부엌 · 거실 한 화면으로 스크롤");
            }
            if (path.LegChanged) { LuPose.Face(lu, path.Direction); if (anim != null) anim.SetBool("isRun", true); }
            if (path.Done) break;
            yield return null;
        }
        PixelSnap.End(lu);
        RestoreS4APassCollisions(lu, passIgnored);
        ShowS4ALu();   // 끝까지 위에 있었어도 다시 켠다
        _s4aLuWaiting = false;
        TeleportToDiningTable();            // 앉는 자리 처리(SeatIgnore)와 세라 자리를 원래대로 맞춘다
        LuPose.Face(lu, Vector2.right);     // 식탁 쪽
        _s4aLuWalking = false;
        Dbg.Log("[KitchenTriggerCutscene] S#04A 루 식탁 도착");
    }

    /// <summary>S#04A 새소리 반복을 건다. 파일이 등록돼 있지 않으면 건너뛴다(임시 — 이름만 연결하면 된다).</summary>
    void StartBirdsongLoop()
    {
        var am = AudioManager.Instance;
        if (am == null || string.IsNullOrEmpty(birdsongLoopName)) return;
        if (!am.HasSound(birdsongLoopName))
        {
            Dbg.Log($"[KitchenTriggerCutscene] S#04A 새소리 반복 — '{birdsongLoopName}' 이 AudioManager 에 없어 건너뛴다(임시 · 파일 대기)");
            return;
        }
        var before = new System.Collections.Generic.HashSet<AudioSource>(am.GetComponents<AudioSource>());
        am.PlayLoop(birdsongLoopName);
        foreach (var src in am.GetComponents<AudioSource>())
            if (!before.Contains(src)) src.volume *= birdsongVolume;   // 새로 생긴 루프 재생기만 낮춘다
        Dbg.Log($"[KitchenTriggerCutscene] S#04A 새소리 반복 시작 — '{birdsongLoopName}' × {birdsongVolume}");
    }

    /// <summary>초인종 프레임 — 세라 · 루의 스프라이트 애니메이션을 그 그림에서 멈춰 두었다가 되돌린다.</summary>
    IEnumerator FreezeAtDoorbell()
    {
        var lu = GameObject.FindGameObjectWithTag("Player");
        Animator luAnim = luAnimator != null ? luAnimator : (lu != null ? lu.GetComponentInChildren<Animator>() : null);
        Animator[] anims = { seraAnimator, luAnim };
        float[] speeds = new float[anims.Length];
        for (int i = 0; i < anims.Length; i++)
            if (anims[i] != null) { speeds[i] = anims[i].speed; anims[i].speed = 0f; }

        float t0 = Time.time;
        Dbg.Log($"[KitchenTriggerCutscene] S#04B 초인종 — 세라 · 루 정지 {doorbellFreezeSeconds}초 시작");
        yield return new WaitForSeconds(doorbellFreezeSeconds);

        for (int i = 0; i < anims.Length; i++)
            if (anims[i] != null) anims[i].speed = speeds[i];
        Dbg.Log($"[KitchenTriggerCutscene] S#04B 정지 끝 — {Time.time - t0:0.000}초");
    }

    // ─── S#04B — 초인종 ───────────────────────────
    // 세라는 쿠루를 죽일 수 있는데 죽이지 않는다. 자기 규칙에 스스로 묶여 있다.
    IEnumerator RunS4B_Doorbell()
    {
        // 오르골이 뚝 끊기고 초인종이 울린다 — 결계 안에서 한 번도 난 적 없는 소리
        AudioManager.Instance?.StopLoop(bgmMusicBoxName);
        AudioManager.Instance?.StopLoop(birdsongLoopName);   // 새소리 반복도 같은 프레임에 끊는다(페이드 없음 · D-S#04B [BGM])
        PlaySfxIfNamed(doorbellSfxName);
        // 세라의 손이 멈춘다 — 세라와 루가 같은 프레임에 멈춰 0.8초 그대로 둔다(D-S#04B [CAM]).
        yield return StartCoroutine(FreezeAtDoorbell());

        yield return YarnDialogue.PlayAndWait(yarnNode_S4B_Ring, false);

        // 루의 도자기 손가락이 저절로 딱 — 부엌 구간은 소리가 난다
        yield return StartCoroutine(ShowCeramicHand(1));

        // 세라가 현관으로 가 문을 살짝 연다(D 문단 105). 다음 노드 첫 줄이 현관문 클로즈업이다.
        yield return SeraGo("door");

        yield return YarnDialogue.PlayAndWait(yarnNode_S4B_Tap, false);

        // 각설탕 — 결계 밖에서 들어온 물건이라 채도·윤곽이 다르다(그림이 맡는다). 오버레이 컷(F-3-9).
        //   앞 노드가 쿠루 문틈 얼굴 오버레이를 띄운 채 끝난다 — Show 가 그림만 바꾸므로 닫힘 없이 이어진다.
        yield return OverlayCut.Instance.ShowForSeconds(OverlayIds.HouseSugarcubePalm, 1f);

        yield return YarnDialogue.PlayAndWait(yarnNode_S4B_Sugar, false);

        // 2026-10-07: 여기 있던 「문이 열린다. 딱. 딱. 딱.」(ShowCeramicHand(3))을 걷어냈다.
        //   D 2026-08-08 개정이 삭제한 부분이다 — S#04B 의 딱은 초인종 뒤 1회뿐(E v5.1 · C-7-2 「1 → 2 → 2 → 1」).
    }

    // ─── S#04C — 문틈 엿듣기 ──────────────────────
    // 문틈에서 멀어지면 소리가 줄고 자막이 흐려진다. 강제하지 않고 유도한다.
    IEnumerator RunS4C_Eavesdrop()
    {
        if (eavesdrop == null)
            eavesdrop = Object.FindAnyObjectByType<EavesdropAttenuator>();

        // 손님을 들이고 식탁으로 돌아간다. 루가 방으로 가는 동안 같이 일어난다 — 이후 부엌은 소리로만 나온다.
        StartCoroutine(SeraGo("table"));

        // 루가 방까지 걸어간다 — 부엌 · 거실 고정을 풀고 따라간다. 방에 들어서면 방 경계가 전경에 고정한다(RoomTransfer).
        ReleaseKitchenLivingBound();
        // ⚠ 2026-11-01 (2): S#04A · B 노드의 <<cam "고정">> 이 남아 있었다 — 「추적」으로 돌리는 줄은 House_Eavesdrop_Tea 첫머리인데,
        //   그 노드는 이제 루가 방에 들어선 뒤에야 열린다. 그래서 루가 가려진 검은 복도를 걸었다(직접 플레이). 조작을 풀 때 추적으로 돌린다.
        CameraDirector.Instance?.Track(rejoin: true);

        // 이 구간만 조작을 풀어 준다 — 플레이어가 문틈에 붙는 행위 자체가 연출이다
        // ⚠ 2026-11-01: 엿듣기 대사는 루가 방에 들어선 뒤에 시작한다(D S#04C — 루의 방 전경 · 부엌은 보이지 않는다 · 소리만 있다).
        //   그전까지는 목표만 띄운다. 방 안에서는 문틈 거리 감쇠(EavesdropAttenuator)가 그대로 걸린다.
        ObjectiveManager.Instance?.ShowObjective("", s4cObjectiveBody);
        PlayerInputLock.Instance?.Unlock();
        yield return WaitUntilLuInRoom(luRoom);
        eavesdrop?.Begin();

        yield return YarnDialogue.PlayAndWait(yarnNode_S4C_Tea, false);

        // 루가 자신도 모르게 딱딱 — 부엌의 소리가 멈춘다
        yield return StartCoroutine(ShowCeramicHand(2));

        // 완전한 무음. 조작도 함께 잠근다.
        // ⚠ 감쇠 컴포넌트를 잠시 꺼야 한다. 켜둔 채로 두면 LateUpdate 가 매 프레임
        //    거리 기반 값으로 덮어써서 무음이 0.1초도 유지되지 않는다.
        PlayerInputLock.Instance?.Lock();
        if (eavesdrop != null) eavesdrop.enabled = false;
        AudioManager.SetMuffle(0f);
        yield return new WaitForSeconds(heldBreathSilence);
        if (eavesdrop != null) eavesdrop.enabled = true;

        yield return YarnDialogue.PlayAndWait(yarnNode_S4C_Silence, false);

        PlayerInputLock.Instance?.Unlock();
        yield return YarnDialogue.PlayAndWait(yarnNode_S4C_Name, false);

        // '뿌리가 없어요' — 세라가 터진다. 대사로 설명하지 않고 빛 하나로 처리한다.
        PlayerInputLock.Instance?.Lock();
        eavesdrop?.End();
        yield return StartCoroutine(DoorGapWhiteout());

        yield return YarnDialogue.PlayAndWait(yarnNode_S4C_Light, false);
    }

    // ─── S#04D — 쪽지 ─────────────────────────────
    // 루의 독백과 손의 동작이 어긋나는 것이 이 컷의 전부다.
    IEnumerator RunS4D_Note()
    {
        // 쪽지는 노드 안에서 원고 순서대로 뜬다 — 세라의 첫 부름 뒤, [자막] 앞.
        //   <<show_readable "kuru_note">> 가 전체화면 이미지를 띄우고 플레이어가 닫을 때까지 멈춘다.
        yield return YarnDialogue.PlayAndWait(yarnNode_S4D_Note, false);

        // 쪽지 · 각설탕 지급은 House_Note 노드의 <<give_item>> 이 쪽지를 닫은 직후에 한다(D 197 · 플레이 점검 12-05 명령 9).
        //   kuruNoteItem · sugarCubeItem 필드는 직렬화 값 때문에 남긴다.

        // 「지금 가요」 — 문을 열고 식탁으로 간다. 짧은 암전 동안 식탁 자리로 옮긴다(D S#04D [CAM] 식탁 전경).
        //   2026-11-01: 전에는 옮기지 않아 루가 복도에 남은 채 S#04E~G 가 진행됐고, S#04F 거실 창문에 갈 수 없어
        //   창밖 보기가 제한 시간(25초)으로만 넘어갔다(사용자 직접 플레이). 세라는 S#04C 에서 이미 식탁으로 돌아가 있다.
        yield return MoveToDiningTableWithFade();

        // 루가 식탁에 앉으면 오르골이 돌아온다
        AudioManager.Instance?.PlayLoop(bgmMusicBoxName);

        yield return YarnDialogue.PlayAndWait(yarnNode_S4D_Table, false);
    }

    // ─── S#04E — 마시멜로 ─────────────────────────
    // 초인종 사건으로 흔들린 루를 세라가 마시멜로로 진정시킨다.
    // 환상 필터 튜토리얼이 이 지점에서 성립한다(C-3-2, C-5-1).
    IEnumerator RunS4E_Marshmallow()
    {
        SeraFaceMark("lu");
        yield return YarnDialogue.PlayAndWait(yarnNode_S4E_Marshmallow, false);

        // 씹을 때마다 화면 가장자리가 뽀얗게 번지고, 네 번째에 화면 전체가 흐려진다.
        yield return StartCoroutine(PlayMarshmallowChewing());

        // 인형화 상승 / 환상 게이지 강제 100
        CorruptionManager.Instance?.AddCorruption(marshmallowCorruption);
        GaugeManager.Instance?.ForceFantasyMax();
        Dbg.Log($"[KitchenTriggerCutscene] S#04E 마시멜로 — 인형화 +{marshmallowCorruption}, 환상 강제 100");
    }

    // ─── S#04F — 마당의 각설탕 ────────────────────
    // 쿠루가 남긴 것은 쪽지만이 아니었다. 각설탕을 던져 창을 두드리고 잠금장치를 풀어놓았다.
    // 루가 나오기만 하면 되는 상태를 만들어놓고 간 것이다.
    IEnumerator RunS4F_YardSugar()
    {
        // S#04F~G 동안 루를 부엌 · 거실에 묶는다(E-72-2). S#04H 에서 걷는다.
        if (breakfastAreaBlocker != null) breakfastAreaBlocker.SetActive(true);

        // 마시멜로가 남긴 흐릿함 정리
        if (fullScreenBlurImage != null && fullScreenBlurImage.gameObject.activeSelf)
            yield return StartCoroutine(FadeOutImage(fullScreenBlurImage, 0.3f));

        AudioManager.Instance?.StopLoop(bgmMusicBoxName);

        // 다 먹고 세라는 설거지를 시작한다(D 문단 224). 싱크대 앞에서 등을 보인다.
        yield return SeraGo("sink");

        // 설거지 물소리 — 이 소리 때문에 세라는 '툭'도 딱 소리도 듣지 못한다
        if (!string.IsNullOrEmpty(sfxDishwashingLoopName))
            AudioManager.Instance?.PlayLoop(sfxDishwashingLoopName);

        // 앞부분 대사(툭 소리까지)를 먼저 재생한 뒤 창밖 보기를 기다린다.
        PlaySfxIfNamed(sfxGlassTapName);
        // 개정 D S#04F [CAM] 「툭 소리에 창 쪽으로 약한 흔들림 1회」 — 툭과 같은 프레임(우편함 17).
        //   방향 · 크기 · 길이는 CameraDirector 의 방향 흔들림 값(2px · 0.3초)을 쓴다. 창문 조사 뒤의 흔들림은 yarn 에서 뺐다.
        ShakeTowardLivingWindow();

        // 창밖 보기 — 강제하지 않고 유도한다. 트리거가 없거나 시간이 지나면 자동 진행.
        PlayerInputLock.Instance?.Unlock();
        yield return StartCoroutine(WaitForWindowLook());
        PlayerInputLock.Instance?.Lock();

        GameState.isYardSugarSeen = true;

        // 각설탕 → 잠금장치 순서로 오버레이를 차례로 띄운다(D 235). 각설탕만 채도·윤곽이 다르다.
        yield return OverlayCut.Instance.ShowForSeconds(OverlayIds.HouseYardSugarcube, 1.2f);
        yield return OverlayCut.Instance.ShowForSeconds(OverlayIds.HouseWindowLockOpen, 1f);

        yield return YarnDialogue.PlayAndWait(yarnNode_S4F_YardSugar, false);
    }

    // ─── S#04G — 마당인데요 ───────────────────────
    // 세라의 시선이 각설탕 위를 멈추지 않고 통과한다. 플레이어만 그것을 안다.
    IEnumerator RunS4G_Refuse()
    {
        if (!string.IsNullOrEmpty(sfxDishwashingLoopName))
            AudioManager.Instance?.StopLoop(sfxDishwashingLoopName);

        var wash = BuildOverlightWash();
        StartCoroutine(BlendWash(wash, s4gOverlightAlpha, s4gOverlightSeconds));

        // 물소리가 멈추고 한 박자 뒤, 세라가 천천히 뒤돌아본다(D 문단 241).
        // 우편함 20(#37): 한 프레임에 돌지 않고 등 → 옆(루가 있는 쪽) → 루 쪽 순서로 돈다. 있는 방향 그림만 쓴다.
        yield return new WaitForSeconds(MoveValues.Get("S04G_세라_뒤돌기_첫멈춤_초", 0.5f));
        SeraTurnSideTowardLu();
        yield return new WaitForSeconds(MoveValues.Get("S04G_세라_옆_초", 0.3f));
        SeraFaceMark("lu");
        yield return _wait05s;

        // 창가 → 딸깍 → 루 앞 → 싱크대 는 대사 사이에 끼므로 노드 안의 <<sera_walk>> 가 맡는다.
        // 딸깍도 D 순서(문단 247→248→249)대로 노드 안의 <<kitchen_window_lock>> 이 울린다.
        yield return YarnDialogue.PlayAndWait(yarnNode_S4G_Refuse, false);

        yield return YarnDialogue.PlayAndWait(yarnNode_S4G_Refuse2, false);

        yield return BlendWash(wash, 0f, s4gOverlightSeconds);
        if (wash != null) Destroy(wash.gameObject);
    }

    /// <summary>카메라를 덮는 흰 판. 조명을 받지 않고, UI 는 Overlay 라 덮이지 않는다.</summary>
    public static SpriteRenderer BuildOverlightWash()
    {
        var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        tex.SetPixels32(new[] { new Color32(255, 255, 255, 255), new Color32(255, 255, 255, 255),
                                new Color32(255, 255, 255, 255), new Color32(255, 255, 255, 255) });
        tex.Apply();
        var go = new GameObject("S#04G 빛 과다 [Auto]");
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = Sprite.Create(tex, new Rect(0, 0, 2, 2), new Vector2(0.5f, 0.5f), 2f);
        var cam = Camera.main;
        if (cam != null) go.transform.position = new Vector3(cam.transform.position.x, cam.transform.position.y, 0f);
        go.transform.localScale = new Vector3(40f, 24f, 1f);
        sr.sortingLayerName = "Player";
        sr.sortingOrder = 500;
        Shader unlit = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
        if (unlit != null) sr.material = new Material(unlit);
        sr.color = new Color(1f, 0.97f, 0.88f, 0f);
        return sr;
    }

    static IEnumerator BlendWash(SpriteRenderer wash, float to, float seconds)
    {
        if (wash == null) yield break;
        float from = wash.color.a;
        for (float t = 0f; t < seconds && wash != null; t += Time.deltaTime)
        {
            Color c = wash.color;
            c.a = Mathf.Lerp(from, to, t / seconds);
            wash.color = c;
            yield return null;
        }
        if (wash != null) { Color c = wash.color; c.a = to; wash.color = c; }
    }

    // ─── S#04H — 한번만 더 와요 ───────────────────
    // 루가 처음으로 먼저 손을 뻗었는데 아무 반응이 없다. 그 직후 세라가 나가고 루가 혼자 남는다.
    IEnumerator RunS4H_Window()
    {
        // 다리가 떨린다 — 이동 속도를 낮춰 조작감으로 전달한다.
        var player = Object.FindAnyObjectByType<ClearSky.SimplePlayerController>();
        float originalSpeed = player != null ? player.walkSpeed : 0f;
        float tremble = MoveValues.Get("S04H_루_떨리는걸음_배율", tremblingSpeedMultiplier);
        if (player != null) player.walkSpeed = originalSpeed * tremble;
        // 우편함 18 항목 8: 걷기 그림의 재생 속도도 같은 비율로 낮춘다(발 디딤과 이동 거리가 맞게).
        var trembleAnim = player != null ? player.GetComponent<Animator>() : null;
        float originalAnimSpeed = trembleAnim != null ? trembleAnim.speed : 1f;
        if (trembleAnim != null) trembleAnim.speed = originalAnimSpeed * tremble;
        Dbg.Log($"[KitchenTriggerCutscene] S#04H 떨리는 다리 — 걸음 {originalSpeed:0.###} → {originalSpeed * tremble:0.###} · 그림 재생 {originalAnimSpeed:0.##} → {originalAnimSpeed * tremble:0.##}");

        // 이 구간은 플레이어가 직접 방으로 걸어간다. 부엌 · 거실에 묶어 두던 벽을 걷는다.
        if (breakfastAreaBlocker != null) breakfastAreaBlocker.SetActive(false);
        ReleaseKitchenLivingBound();
        // ⚠ 잠금 카운트 균형: 여기서 Unlock 한 만큼 이 코루틴 끝에서 다시 Lock 한다.
        //   PlayCutscene 이 마지막에 UnlockPlayer(ctrl) 로 0을 만든다. RunS4C_Eavesdrop 과 같은 패턴.
        ObjectiveManager.Instance?.ShowObjective("", s4hObjectiveBody);
        PlayerInputLock.Instance?.Unlock();

        // 「…한번만 더 와요」는 루의 방 창문을 조사했을 때의 첫 반응이다(E-76-2 · D S#04H [CAM] 「이 창문의 이후 조사 반응은 D-4-1」).
        //   2026-11-01: 전에는 조작을 풀자마자 재생해 루가 부엌에 선 채로 말했다(사용자 직접 플레이).
        //   기다리는 동안 반응하는 것은 루의 방 문과 이 창문뿐이다 — 나머지 조사 물건은 세라 외출 전 잠금(requireSeraOut) 그대로.
        if (luRoomWindowWait != null)
        {
            luRoomWindowWait.Arm();
            while (!luRoomWindowWait.HasReached) yield return null;
            var lu = LuPose.Lu;
            if (lu != null) LuPose.Face(lu, Vector2.up);   // 창유리에 이마를 댄다(자세 그림은 아트 대기 — 창 쪽을 보고 선다)
        }

        yield return YarnDialogue.PlayAndWait(yarnNode_S4H_Plea, false);

        // '…아무도 오지 않는다' — 아무것도 주지 않고 그냥 둔다.
        yield return new WaitForSeconds(noAnswerSilence);

        // 세라 외출. 루는 방에 있어 보지 못하고 소리로만 안다.
        // 현관까지 걸어가서 사라진다 — 누가 부엌에 나와 있으면 나가는 모습을 본다.
        yield return SeraGo("door");
        if (seraAnimator != null) seraAnimator.gameObject.SetActive(false);
        AudioManager.Instance?.Play(sfxDoorClose);

        // 속도 복원 — 다리 떨림이 풀린다(정본 S#07: "이동 속도를 S#04H보다 빠르게 되돌린다").
        if (player != null) player.walkSpeed = originalSpeed;
        if (trembleAnim != null) trembleAnim.speed = originalAnimSpeed;

        yield return _wait05s;

        PlayerInputLock.Instance?.Lock();
    }

    public void TeleportToDiningTable()
    {
        var ctrl = Object.FindAnyObjectByType<ClearSky.SimplePlayerController>();
        if (ctrl != null && playerDiningSpawn != null)
        {
            ctrl.transform.position = playerDiningSpawn.position;
            var rb = ctrl.GetComponent<Rigidbody2D>();
            if (rb != null) { rb.position = playerDiningSpawn.position; rb.linearVelocity = Vector2.zero; }
            SeatIgnore(ctrl);
        }

        if (seraAnimator != null && seraDiningSpawn != null)
        {
            var companion = seraAnimator.GetComponent<CompanionFollow>();
            if (companion != null)
                companion.TeleportTo(seraDiningSpawn.position);
            else
                seraAnimator.transform.position = seraDiningSpawn.position;

            // 루가 부엌으로 나오자 세라가 환하게 웃는다(D 문단 88) — 루 쪽을 보고 선다.
            SeraFaceMark("lu");
        }

        if (diningRoom != null)
        {
            diningRoom.EnterRoom();
            CameraFollow.Instance?.SetBound(diningRoom.roomBound, snap: true);
        }
        else
        {
            // 2026-09-27: 밤은 루의 방 안에서 시작해 방 경계가 걸려 있다(RoomTransfer.Start). 부엌으로 순간이동하면서
            //   방을 나간 것으로 처리한다 — 안 하면 카메라가 루의 방 중앙에 묶인 채 아침 장면이 진행된다.
            RoomTransfer.CurrentRoom?.ExitRoom();
            // 2026-11-01: 부엌 · 거실을 한 화면에(D S#04A · S#04F). 경계가 없으면 풀어 둔다(예전 동작).
            CameraFollow.Instance?.SetBound(kitchenLivingBound, snap: true);
        }
    }

    // ── 식탁 자리 — 앉은 의자와 부딪히지 않게 ─────────────────────
    // 2026-11-01 (2): 식탁 자리(L_KitchenSpawn)는 「부엌 의자」 단단한 콜라이더 안이라 루가 0.4 위로 밀려나,
    //   의자 위 · 식탁 왼쪽 사이에 끼어 아래 · 오른쪽으로 못 움직였다(S#04F 창밖 보기를 못 하고 25초 제한 시간으로 넘어감 · 직접 플레이).
    //   자리에 놓을 때 그 자리에서 루와 겹치는 단단한 콜라이더(의자)와의 충돌을 끄고, 루가 그 콜라이더에서 완전히 벗어나면 되돌린다.
    readonly System.Collections.Generic.List<Collider2D> _seatIgnored = new System.Collections.Generic.List<Collider2D>();
    Coroutine _seatRoutine;

    void SeatIgnore(ClearSky.SimplePlayerController lu)
    {
        var luCol = lu.GetComponent<Collider2D>();
        if (luCol == null) return;
        RestoreSeatCollisions(luCol);
        Physics2D.SyncTransforms();
        var b = luCol.bounds;
        foreach (var c in Physics2D.OverlapBoxAll(b.center, (Vector2)b.size - new Vector2(0.02f, 0.02f), 0f))
        {
            if (c == null || c.isTrigger || c.attachedRigidbody == luCol.attachedRigidbody) continue;
            Physics2D.IgnoreCollision(luCol, c, true);
            _seatIgnored.Add(c);
        }
        if (_seatIgnored.Count == 0) return;
        Dbg.Log($"[KitchenTriggerCutscene] 식탁 자리 — 앉은 자리와 겹친 {string.Join(", ", _seatIgnored.ConvertAll(c => c.name))} 충돌을 잠시 끈다");
        if (_seatRoutine != null) StopCoroutine(_seatRoutine);
        _seatRoutine = StartCoroutine(RestoreSeatWhenClear(luCol));
    }

    IEnumerator RestoreSeatWhenClear(Collider2D luCol)
    {
        while (luCol != null && _seatIgnored.Exists(c => c != null && c.bounds.Intersects(luCol.bounds)))
            yield return new WaitForFixedUpdate();
        RestoreSeatCollisions(luCol);
        _seatRoutine = null;
    }

    void RestoreSeatCollisions(Collider2D luCol)
    {
        foreach (var c in _seatIgnored)
            if (c != null && luCol != null) Physics2D.IgnoreCollision(luCol, c, false);
        _seatIgnored.Clear();
    }

    /// <summary>부엌 · 거실 한 화면 고정을 푼다 — 루가 방으로 걸어가는 구간(S#04C · S#04H). 씬 기본 경계로 돌아간다.</summary>
    void ReleaseKitchenLivingBound()
    {
        if (kitchenLivingBound == null) return;
        CameraFollow.Instance?.SetBound(null, blend: true);
    }

    /// <summary>
    /// 루가 그 방에 들어설 때까지 기다린다 — 문으로 들어가면 RoomTransfer 가 현재 방이 되고, 경계 안쪽으로 inset 만큼 들어와야 한다.
    /// 방이 비어 있으면 기다리지 않는다(예전 동작).
    /// </summary>
    IEnumerator WaitUntilLuInRoom(RoomTransfer room)
    {
        if (room == null || room.roomBound == null) yield break;
        while (true)
        {
            var lu = LuPose.Lu;
            if (lu != null)
            {
                var b = room.roomBound.bounds;
                b.Expand(-luRoomEnterInset * 2f);
                Vector2 p = lu.position;
                if (p.x >= b.min.x && p.x <= b.max.x && p.y >= b.min.y && p.y <= b.max.y) yield break;
            }
            yield return null;
        }
    }

    /// <summary>S#04D 「지금 가요」 뒤 — 짧게 암전하고 루 · 세라를 식탁 자리로 옮긴다(카메라는 부엌 · 거실 고정).</summary>
    IEnumerator MoveToDiningTableWithFade()
    {
        var tm = TransitionManager.Instance;
        if (tm != null) yield return tm.FadeToBlack(noteToTableFade);
        TeleportToDiningTable();
        yield return null;   // 카메라 스냅이 한 프레임 걸린다(CameraFollow.DoSnap)
        if (tm != null) yield return tm.FadeFromBlack(noteToTableFade);
    }

    // ── 세라 무대 ─────────────────────────────────

    SeraStageWalker SeraWalker => SeraStageWalker.On(seraAnimator);

    /// <summary>돌아갈 가구 묶음의 사각형(여유 포함). 가구가 없으면 크기 0 — 곧게 걷는다.</summary>
    Rect SeraAvoidRect()
    {
        Bounds? all = null;
        if (seraAvoidColliders != null)
            foreach (var c in seraAvoidColliders)
            {
                if (c == null || !c.gameObject.activeInHierarchy) continue;
                if (all == null) all = c.bounds;
                else { var b = all.Value; b.Encapsulate(c.bounds); all = b; }
            }
        if (all == null) return new Rect();
        var m = all.Value;
        return Rect.MinMaxRect(m.min.x - seraAvoidMargin, m.min.y - seraAvoidMargin, m.max.x + seraAvoidMargin, m.max.y + seraAvoidMargin);
    }

    /// <summary>
    /// S#04G 창가 자리. 루가 거실 창문 폭 안이면 창문 폭 안에서 루와 먼 쪽으로 <see cref="seraWindowSideGap"/> 만큼 옆,
    /// 창 정중앙이면 싱크대 쪽. 창문 끝에서 <see cref="seraWindowEdgeInset"/> 안쪽을 넘지 않는다.
    /// 루가 폭 밖이거나 창문 콜라이더를 못 읽으면 <see cref="seraWindowPoint"/>(창 정중앙).
    /// </summary>
    /// <summary>루가 창 가운데에서 이만큼 안이면 「정중앙」으로 보고 싱크대 쪽에 선다(양쪽 남은 폭이 거의 같다).</summary>
    const float SeraWindowCenterBand = 0.25f;

    public Vector2 SeraWindowSpot(Vector2 lu)
    {
        Vector2 windowPt = MoveMarker.Pos(M_Window, seraWindowPoint);   // 우편함 18 — 씬 표식(없으면 위 필드 값)
        var col = kitchenWindowTrigger != null ? kitchenWindowTrigger.GetComponent<Collider2D>() : null;
        if (col == null || !col.enabled || !col.gameObject.activeInHierarchy) return windowPt;   // 꺼진 콜라이더 bounds 는 0 이다
        float min = col.bounds.min.x, max = col.bounds.max.x;
        if (max - min <= 0.01f || lu.x < min || lu.x > max) return windowPt;

        float center = (min + max) * 0.5f;
        float side;
        if (Mathf.Abs(lu.x - center) < SeraWindowCenterBand) side = Mathf.Sign(MoveMarker.Pos(M_Sink, seraSinkPoint).x - center);   // 정중앙 근처 — 싱크대 쪽
        else side = lu.x < center ? 1f : -1f;                                                  // 루와 먼 쪽(넓은 쪽)
        float x = Mathf.Clamp(lu.x + side * seraWindowSideGap, min + seraWindowEdgeInset, max - seraWindowEdgeInset);
        return new Vector2(x, windowPt.y);
    }

    // ── 우편함 20 — 부엌 ↔ 거실 창가 통로. 싱크대 줄(y 1.65)은 책장 · 싱크대 아래 끝에, 창가로 내려가는 세로 줄은 소파에 걸린다.
    //   통로 위(1.70, 1.40) · 아래(1.70, −2.26) 표식을 거쳐 돈다. 표식이 없으면 예전 길(가구 둘레 자동)로 간다.
    public const string M_LivingTop    = "동선_S04_세라_거실통로_위";
    public const string M_LivingBottom = "동선_S04_세라_거실통로_아래";

    IEnumerator SeraViaLivingCorridor(SeraStageWalker w, bool towardKitchen)
    {
        var top = MoveMarker.Find(M_LivingTop); var bottom = MoveMarker.Find(M_LivingBottom);
        if (top == null || bottom == null) yield break;
        Vector2 t = top.transform.position, b = bottom.transform.position;
        bool inLiving = w.Position.x > t.x - 0.3f;
        if (towardKitchen && inLiving)
        {
            yield return w.WalkTo(b, SeraSpeed, MoveMarker.VerticalFirst(M_LivingBottom));
            yield return w.WalkTo(t, SeraSpeed, true);
        }
        else if (!towardKitchen && !inLiving)
        {
            yield return w.WalkTo(t, SeraSpeed, true);   // 싱크대 앞에서 먼저 통로 줄(y 1.40)로 내려선다
            yield return w.WalkTo(b, SeraSpeed, true);
        }
    }

    // ── 우편함 18 — S#04 동선 표식 이름 · 세라 걸음 값(동선표.md) ──
    public const string M_FrontDoor = "동선_S04_세라_현관";
    public const string M_Sink      = "동선_S04_세라_싱크대";
    public const string M_Window    = "동선_S04_세라_창가";
    float SeraSpeed => MoveValues.Get("S04_세라_걸음_속도", seraWalkSpeed);

    /// <summary>
    /// 세라 → target 곧은 길이 루 곁을 <see cref="seraPassLuClearance"/> 보다 가까이 지나가면(루가 길 앞쪽에 있을 때만 — 루에게서 멀어지는 길은 그대로),
    /// 길의 루 반대편으로 루에게서 그만큼 떨어진 점까지 먼저 걷는다. 루가 멀거나 길 뒤쪽이면 아무것도 하지 않는다.
    /// </summary>
    IEnumerator SeraPassLu(SeraStageWalker w, Vector2 target)
    {
        var luT = LuPose.Lu;
        if (luT == null) yield break;
        Vector2 lu = luT.position, from = w.Position, d = target - from;
        float len = d.magnitude;
        if (len < 0.01f) yield break;
        Vector2 dir = d / len, rel = lu - from;
        float t = Vector2.Dot(rel, dir);
        if (t <= 0f || t >= len) yield break;                       // 루가 길 앞쪽에 없다
        Vector2 n = new Vector2(-dir.y, dir.x);
        float side = Vector2.Dot(rel, n);
        if (Mathf.Abs(side) >= seraPassLuClearance) yield break;    // 충분히 비켜 지나간다
        Vector2 away = side > 0f ? -n : n;                          // 길의 루 반대편
        yield return w.WalkTo(lu + away * seraPassLuClearance, SeraSpeed);
    }

    static Vector2 LuPosition()
    {
        var lu = Object.FindAnyObjectByType<ClearSky.SimplePlayerController>();
        return lu != null ? (Vector2)lu.transform.position : Vector2.zero;
    }

    /// <summary>
    /// 이름 붙은 자리로 세라를 걷게 한다. 도착하면 그 자리에 맞는 쪽을 본다.
    /// door=현관(문을 본다) · sink=싱크대(등) · window=창가(아래 — 아래 벽 창 너머를 본다) · table=식탁 자리(루를 본다) · lu=루 앞(루를 본다).
    /// 모르는 이름은 경고를 남기고 건너뛴다(CLAUDE.md §0-7 — 조용히 버리지 않는다).
    /// 식탁 · 의자(<see cref="seraAvoidColliders"/>)는 둘레로 돌아간다 — 식탁 자리에서는 가까운 변으로 일어나 나온다.
    /// </summary>
    IEnumerator SeraGo(string mark)
    {
        var w = SeraWalker;
        if (w == null || !w.isActiveAndEnabled) yield break;

        // 우편함 18: 자리는 씬 표식(없으면 위 필드 값) · 속도는 값 에셋(없으면 씬 값). 걸음은 가로 · 세로로만(SeraStageWalker).
        Vector2 doorPt = MoveMarker.Pos(M_FrontDoor, seraFrontDoorPoint);
        Vector2 sinkPt = MoveMarker.Pos(M_Sink, seraSinkPoint);
        switch (mark)
        {
            case "door":
                yield return w.WalkAround(doorPt, SeraAvoidRect(), SeraSpeed);
                w.Face(Vector2.down);
                break;
            case "sink":
                yield return SeraViaLivingCorridor(w, towardKitchen: true);
                yield return SeraPassLu(w, sinkPt);
                yield return w.WalkAround(sinkPt, SeraAvoidRect(), SeraSpeed);
                w.Face(Vector2.up);
                break;
            case "window":
                yield return SeraViaLivingCorridor(w, towardKitchen: false);
                yield return SeraPassLu(w, SeraWindowSpot(LuPosition()));
                yield return w.WalkAround(SeraWindowSpot(LuPosition()), SeraAvoidRect(), SeraSpeed);
                // 거실 창문은 아래 벽(y −2.83)이다 — 창 너머 꽃을 보려면 아래를 본다(D S#04G). 2026-11-01: 예전 up 은 창이 위 벽이던 시절 값이라 창을 등졌다.
                w.Face(Vector2.down);
                break;
            case "table":
                if (seraDiningSpawn != null) yield return w.WalkAround(seraDiningSpawn.position, SeraAvoidRect(), SeraSpeed);
                w.FaceToward(LuPosition());
                break;
            case "lu":
                yield return w.WalkAround(LuPosition(), SeraAvoidRect(), SeraSpeed, seraNearLuDistance);
                break;
            default:
                Debug.LogWarning($"[KitchenTriggerCutscene] sera_walk: 모르는 자리 '{mark}' — door·sink·window·table·lu 중 하나");
                break;
        }
    }

    /// <summary>우편함 20 — 루가 있는 쪽 옆(왼쪽 · 오른쪽)을 본다. 루가 세라 바로 아래 · 위(가로 차 0.05 안)면 오른쪽.</summary>
    void SeraTurnSideTowardLu()
    {
        var w = SeraWalker;
        if (w == null) return;
        float dx = LuPosition().x - w.Position.x;
        w.Face(dx < -0.05f ? Vector2.left : Vector2.right);
        Dbg.Log($"[KitchenTriggerCutscene] S#04G 세라 뒤돌기 — 옆({(dx < -0.05f ? "왼쪽" : "오른쪽")})");
    }

    /// <summary>세라를 제자리에서 돌려 세운다. lu=루 쪽 · up · down · left · right.</summary>
    void SeraFaceMark(string mark)
    {
        var w = SeraWalker;
        if (w == null) return;
        switch (mark)
        {
            case "lu":    w.FaceToward(LuPosition()); break;
            case "up":    w.Face(Vector2.up);    break;
            case "down":  w.Face(Vector2.down);  break;
            case "left":  w.Face(Vector2.left);  break;
            case "right": w.Face(Vector2.right); break;
            default:
                Debug.LogWarning($"[KitchenTriggerCutscene] sera_face: 모르는 방향 '{mark}' — lu·up·down·left·right 중 하나");
                break;
        }
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.85f, 0.4f);
        Gizmos.DrawWireSphere(seraFrontDoorPoint, 0.15f);
        Gizmos.DrawWireSphere(seraSinkPoint,      0.15f);
        Gizmos.DrawWireSphere(seraWindowPoint,    0.15f);
        if (seraDiningSpawn != null) Gizmos.DrawWireSphere(seraDiningSpawn.position, 0.15f);
    }

    // ── Yarn 커맨드 ─────────────────────────────
    // Yarn Spinner 3.x: 인스턴스 [YarnCommand] 는 첫 인자를 GameObject 이름으로 해석하므로
    // static + Instance 패턴을 쓴다 (CameraDirector · YarnCommandBridge 와 같은 규약).

    // <<sera_walk "door|sink|window|table|lu">> — 도착할 때까지 대사를 멈춘다
    // <<lu_come_to_table>> — S#04A 「나와. 다 됐어.」 · 접시 뒤. 루가 복도에서 식탁까지 걸어 나온다(D 99~100 · 명령 7).
    [YarnCommand("lu_come_to_table")]
    public static async Awaitable YarnLuComeToTable()
    {
        if (Instance == null) return;
        // 걷기가 끝날 때까지 이 명령에서 대사를 멈춘다.
        // 걷는 동안 넘김 키를 막는다 — 누르면 Yarn 이 이 명령을 기다리지 않고 「잘 잤니?」로 넘어간다(12-05 사본 실측).
        YarnDialogue.AdvanceHold++;
        try
        {
            Instance.StartCoroutine(Instance.LuComeToTable());   // 첫 yield 전에 _s4aLuWalking = true
            while (Instance != null && Instance._s4aLuWalking) await Awaitable.NextFrameAsync();
        }
        finally { YarnDialogue.AdvanceHold--; }
        Dbg.Log("[KitchenTriggerCutscene] S#04A lu_come_to_table 명령 끝");
    }

    [YarnCommand("sera_walk")]
    public static IEnumerator YarnSeraWalk(string mark)
    {
        if (Instance == null) yield break;
        yield return Instance.StartCoroutine(Instance.SeraGo(mark));
    }

    // <<door_note_pickup>> — S#04D 세라의 첫 부름 뒤. 문틈 아래 종이를 조사(E)할 때까지 대사를 멈춘다.
    //   그동안 조작을 풀고(루의 방 안을 걸을 수 있다) 루의 방 문은 열리지 않는다. 방의 다른 물건은 세라 외출 전이라 반응하지 않는다.
    [YarnCommand("door_note_pickup")]
    public static IEnumerator YarnDoorNotePickup()
    {
        if (Instance == null) yield break;
        yield return Instance.StartCoroutine(Instance.WaitDoorNotePickup());
    }

    /// <summary>쪽지를 주웠다 — 검증 드라이버가 리플렉션으로 세울 수 있다(배치에서는 키를 누를 수 없다).</summary>
    bool _notePicked;

    IEnumerator WaitDoorNotePickup()
    {
        if (doorNote == null) yield break;
        _notePicked = false;
        doorNote.gameObject.SetActive(true);
        if (luRoomDoorTriggers != null)
            foreach (var t in luRoomDoorTriggers) if (t != null) t.enabled = false;
        PlayerInputLock.Instance?.Unlock();

        yield return null;   // 줄을 넘긴 키 입력이 같은 프레임에 줍기로 읽히지 않게
        KeyCode key = SettingsManager.Instance?.keyInteract ?? KeyCode.E;
        while (!_notePicked)
        {
            var lu = LuPose.Lu;
            if (lu != null && Input.GetKeyDown(key)
                && Vector2.Distance(lu.position, doorNote.transform.position) <= doorNote.Range)
                _notePicked = true;
            yield return null;
        }

        PlayerInputLock.Instance?.Lock();
        doorNote.gameObject.SetActive(false);   // 줍고 나면 사라진다 — 재조사 대상이 없다
        if (luRoomDoorTriggers != null)
            foreach (var t in luRoomDoorTriggers) if (t != null) t.enabled = true;
        Dbg.Log("[KitchenTriggerCutscene] S#04D 문틈 쪽지를 주웠다");
    }

    // <<sera_face "lu|up|down|left|right">>
    [YarnCommand("sera_face")]
    public static void YarnSeraFace(string mark)
    {
        if (Instance != null) Instance.SeraFaceMark(mark);
    }

    // <<kitchen_window_lock>> — S#04G 세라가 거실 창문 잠금장치를 다시 잠근다. 딸깍.
    //   명령 이름은 부엌 창문 시절 것을 그대로 둔다(yarn 이 부른다). 부엌에는 창문이 없다(E-77-3).
    [YarnCommand("kitchen_window_lock")]
    public static void YarnKitchenWindowLock()
    {
        if (Instance != null) Instance.PlaySfxIfNamed(Instance.sfxWindowLockName);
    }

    // ── 헬퍼 ────────────────────────────────────

    /// <summary>이름이 비어 있으면 조용히 건너뛴다. 미등록 SFX 경고 도배를 막는다.</summary>
    void PlaySfxIfNamed(string soundName)
    {
        if (string.IsNullOrEmpty(soundName)) return;
        AudioManager.Instance?.Play(soundName);
    }

    void GiveItem(ItemData item)
    {
        if (item == null) return;
        if (InventoryManager.Instance == null)
        {
            Debug.LogWarning($"[KitchenTriggerCutscene] InventoryManager가 없어 '{item.itemName}' 획득을 건너뜁니다.");
            return;
        }
        InventoryManager.Instance.AddItem(item);
    }

    /// <summary>도자기 손가락 오버레이 + 딱 소리 count회. 마디 수는 OverlayCut 이 인형화 단계로 고른다.</summary>
    IEnumerator ShowCeramicHand(int count)
    {
        OverlayCut.Instance.Show(OverlayIds.HouseLuPorcelainHand);

        for (int i = 0; i < count; i++)
        {
            PlaySfxIfNamed(ceramicTapSfxName);
            yield return _wait03s;
        }
        yield return _wait05s;

        OverlayCut.Instance.Hide();
    }

    /// <summary>문틈의 가는 빛이 화면 전체를 삼킬 만큼 확 밝아진다.</summary>
    IEnumerator DoorGapWhiteout()
    {
        if (doorGapLightImage == null)
        {
            yield return _wait05s;
            yield break;
        }

        yield return StartCoroutine(FadeInImage(doorGapLightImage, 1f, 0.15f));
        yield return _wait05s;
        yield return StartCoroutine(FadeOutImage(doorGapLightImage, 0.6f));
    }

    IEnumerator PlayMarshmallowChewing()
    {
        for (int i = 1; i <= 4; i++)
        {
            AudioManager.Instance?.Play(sfxMarshmallowChew);
            ScreenEdgeEffectController.ShowMarshmallow(0.8f);

            if (i == 4 && fullScreenBlurImage != null)
                yield return StartCoroutine(FadeInImage(fullScreenBlurImage, 0.7f, 0.5f));
            else
                yield return new WaitForSeconds(0.9f);
        }
    }

    /// <summary>S#04F 툭 — 거실 창문(kitchenWindowTrigger) 쪽으로 방향 흔들림 1회. 창문이 비어 있으면 방향 없는 흔들림.</summary>
    void ShakeTowardLivingWindow()
    {
        var cd = CameraDirector.Instance;
        if (cd == null) return;
        if (kitchenWindowTrigger == null)
        {
            Debug.LogWarning("[KitchenTriggerCutscene] S#04F 툭 — 거실 창문(kitchenWindowTrigger)이 비어 방향 없는 흔들림으로 처리합니다.");
            cd.Shake();
            return;
        }
        Dbg.Log($"[KitchenTriggerCutscene] S#04F 툭 + 창 쪽 흔들림 t={Time.time:0.000} · 창 {kitchenWindowTrigger.transform.position}");
        cd.ShakeToward(kitchenWindowTrigger.transform.position);
    }

    /// <summary>
    /// 플레이어가 거실 창문을 조사하기를 기다린다(S#04F · reachOnInspectOnly). 강제하지 않고 유도한다(정본).
    /// 필드 이름 kitchenWindowTrigger 는 옛 이름 그대로다 — 씬에서는 거실 창문을 가리킨다(E-72-2).
    /// ⚠ 2026-11-02 사용자 지시: 제한 시간(옛 yardLookTimeout 25초) 자동 진행을 없앴다. D S#04F 는 「거실 창문을 조사하면 진행」뿐이고
    ///   C · E · F 에 제한 시간 근거가 없다. 이동 범위가 부엌 · 거실로 묶여 있어(breakfastAreaBlocker) 창문은 늘 닿는 자리다.
    /// 트리거가 비어 있는 것은 씬 설정 오류다 — 그때만 경고를 남기고 진행해 멈추지 않게 한다.
    /// </summary>
    IEnumerator WaitForWindowLook()
    {
        if (kitchenWindowTrigger == null)
        {
            Debug.LogWarning("[KitchenTriggerCutscene] S#04F 거실 창문(kitchenWindowTrigger)이 비어 있어 창문 조사 없이 진행합니다 — 씬 설정을 확인하세요.");
            yield return _wait1s;
            yield break;
        }

        kitchenWindowTrigger.Arm();
        while (!kitchenWindowTrigger.HasReached)
            yield return null;
        kitchenWindowTrigger.Disarm();
    }

    IEnumerator FadeInImage(Image image, float targetAlpha, float duration)
    {
        Color c = image.color;
        c.a = 0f;
        image.color = c;
        image.gameObject.SetActive(true);
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            c.a = Mathf.Lerp(0f, targetAlpha, elapsed / duration);
            image.color = c;
            yield return null;
        }
        c.a = targetAlpha;
        image.color = c;
    }

    IEnumerator FadeOutImage(Image image, float duration)
    {
        Color c     = image.color;
        float start = c.a;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            c.a = Mathf.Lerp(start, 0f, elapsed / duration);
            image.color = c;
            yield return null;
        }
        c.a = 0f;
        image.color = c;
        image.gameObject.SetActive(false);
    }
}
