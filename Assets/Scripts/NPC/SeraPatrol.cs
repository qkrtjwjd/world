using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 세라의 마을 순찰 (C-14-3-1 / 수치 F-6).
///
/// 세라는 루를 쫓지 않는다. 결계를 구역별로 점검하러 나와 있을 뿐이다.
/// 구역을 하나씩 돌며, 머무는 동안 그 구역이 위험 구역이 된다. 집으로 돌아가지 않는 무한 루프다.
///
/// 구역: 광장(가장 오래) · 빵집 앞 · 미정 구역(옛 「상점」 · 우물가 보류) · 마을 출구.
/// ※ 꽃집은 머무는 구역이 아니다. 2026-11-09 마을 평면도 v1.1 10-1: 세라는 꽃집 앞을 <b>지나가되 멈추지 않고</b>
///   아모와 눈을 마주치지 않는다(D 15-C). 꽃집은 더 이상 안전 구역이 아니다 — 시야 판정이 그대로 걸린다.
///
/// 걸음(v1.1 10-1 · 10-2 ④): 1회차는 구역 사이 이동 합계가 <see cref="roundMoveSeconds"/>(20초)가 되는 일정한 속도로 걷는다.
///   1회차 종료 예고 뒤부터 라운드마다 <see cref="roundSpeedSteps"/> 한 단계씩 빨라지고 마지막 값에서 멈춘다.
///   뛰지 않는다(D-6 ③ — 걷기 그림 그대로). 체류 시간은 바꾸지 않는다. 라운드가 1로 돌아가면(BE#02 복귀) 속도도 1회차로 돌아간다.
/// </summary>
public class SeraPatrol : MonoBehaviour
{
    [Serializable]
    public class PatrolZone
    {
        [Tooltip("구역 이름. 로그·디버그용.")]
        public string name = "";
        [Tooltip("세라가 서 있을 지점.")]
        public Transform point;
        [Tooltip("이 구역에 머무는 시간(초). F-6 「광장 30초 · 그 외 20초」 — 고정값이다.\n" +
                 "⚠ 20~30 난수는 폐기된 값이다(탈출 압박 v1.0 표지 2절). 되돌리지 말 것. " +
                 "라운드 합계가 110초로 떨어져야 하므로 흔들면 안 된다.")]
        public float dwellSeconds = 20f;
        [Tooltip("세라가 이 구역에 들어오면 솔이 사라진다. 미정 구역(옛 이름 「상점」 · 우물가는 보류 E-78)에만 체크한다.")]
        public SeraApproachTrigger approachTrigger;

        [Tooltip("이 구역으로 오는 도중 거쳐 갈 지점들. 비어 있으면 직선으로 간다.\n" +
                 "⚠ 건물을 뚫고 지나가지 않게 하려고 둔다. 세라가 벽을 통과하면 몰입이 깨지고, " +
                 "통과하는 동안에는 시야가 콜라이더 안에 갇혀 전방향이 막힌다.\n" +
                 "⚠ 경유점을 넣어도 구간 전체 이동 시간은 moveDuration 그대로다(F-6 「구역 간 이동 5초」). " +
                 "거리에 비례해 배분한다.")]
        public Transform[] waypoints;
    }

    public static SeraPatrol Instance { get; private set; }

    [Header("순찰 구역 (꽃집은 머무는 구역이 아니다 — 지나가는 길에 경유점으로만)")]
    public PatrolZone[] zones;

    [Header("이동")]
    [Tooltip("⛔ 2026-11-09 부터 쓰지 않는다 — 구간마다 같은 시간이 아니라 일정한 속도로 걷는다(roundMoveSeconds). 직렬화 값 때문에 남긴다.")]
    public float moveDuration = 5f;
    [Tooltip("1회차에 구역 사이를 걷는 시간의 합(초). F-6 초안 「이동 5×4 = 20」 · 마을 평면도 v1.1 10-2 ④ 「1회차 걸음 속도로 이동 합계 20초」.\n" +
             "구역 사이 거리가 달라도 속도는 하나다 — 먼 구간은 오래, 가까운 구간은 짧게 걸린다.")]
    public float roundMoveSeconds = 20f;
    [Tooltip("라운드별 걸음 배율. [0] = 1회차, [1] = 2회차 … 마지막 값에서 멈춘다(상한). 체류 시간은 안 바뀐다.\n" +
             "초안값(2026-11-09 · 마을 평면도 v1.1 10-1): 1.0 → 1.15 → 1.3 상한. 뛰지 않는다(D-6 ③).")]
    public float[] roundSpeedSteps = { 1f, 1.15f, 1.3f };

    /// <summary>지금 라운드의 걸음 배율.</summary>
    public float SpeedMultiplier
    {
        get
        {
            if (roundSpeedSteps == null || roundSpeedSteps.Length == 0) return 1f;
            int i = Mathf.Clamp(RoundNumber - 1, 0, roundSpeedSteps.Length - 1);
            return Mathf.Max(0.01f, roundSpeedSteps[i]);
        }
    }

    /// <summary>값 에셋 이름 — 1회차 순찰 걸음(유닛/초 · 우편함 23 · 사용자 결정 2026-11-17).</summary>
    public const string PatrolWalkValueName = "마을_세라_순찰_걸음";

    /// <summary>
    /// 1회차 걸음 속도(유닛/초). 우편함 23부터 값 에셋 「마을_세라_순찰_걸음」(초안 1.0)이다 — 걸리는 시간은 거리에 따른다.
    /// 에셋에 그 이름이 없으면 예전대로 한 바퀴 길이 ÷ <see cref="roundMoveSeconds"/>.
    /// </summary>
    public float BaseWalkSpeed
    {
        get
        {
            float fixedWalk = MoveValues.Get(PatrolWalkValueName, -1f);
            if (fixedWalk > 0.0001f) return fixedWalk;
            float len = RouteLength();
            return len > 0.0001f && roundMoveSeconds > 0.0001f ? len / roundMoveSeconds : 1f;
        }
    }

    /// <summary>루의 걷기 속도(Wizard.prefab walkSpeed) — 세라 순찰 걸음의 상한 검사용(우편함 23 · 경고만).</summary>
    const float LuWalkSpeedCap = 2.25f;

    /// <summary>지금 회차의 순찰 걸음(유닛/초) = <see cref="BaseWalkSpeed"/> × <see cref="SpeedMultiplier"/>. BE#02 다가옴도 이 걸음이다(우편함 23).</summary>
    public float CurrentWalkSpeed => BaseWalkSpeed * SpeedMultiplier;

    /// <summary>n회차 한 라운드 초(체류 합 + 곧은 선 한 바퀴 ÷ 그 회차 걸음). 보고 · 로그용(우편함 23).</summary>
    public float RoundSecondsAt(int round)
    {
        if (zones == null) return 0f;
        float mul = 1f;
        if (roundSpeedSteps != null && roundSpeedSteps.Length > 0)
            mul = Mathf.Max(0.01f, roundSpeedSteps[Mathf.Clamp(round - 1, 0, roundSpeedSteps.Length - 1)]);
        float total = RouteLength() / Mathf.Max(0.01f, BaseWalkSpeed * mul);
        foreach (var z in zones)
            if (z != null) total += Mathf.Max(0f, z.dwellSeconds);
        return total;
    }

    /// <summary>광장 → … → 마지막 구역 → 광장 한 바퀴의 길이(경유점 포함).</summary>
    public float RouteLength()
    {
        if (zones == null || zones.Length == 0) return 0f;
        float total = 0f;
        Vector3? prev = null;
        // 마지막 구역에서 시작해 한 바퀴 돈다 — 광장으로 들어오는 구간까지 센다.
        for (int k = 0; k <= zones.Length; k++)
        {
            var z = zones[(k + zones.Length - 1) % zones.Length];
            if (z?.point == null) continue;
            if (prev != null && k > 0)
                foreach (var p in LegPoints(z)) { total += Vector3.Distance(prev.Value, p); prev = p; }
            prev = z.point.position;
        }
        return total;
    }

    static List<Vector3> LegPoints(PatrolZone zone)
    {
        var legs = new List<Vector3>();
        if (zone.waypoints != null)
            foreach (var w in zone.waypoints)
                if (w != null) legs.Add(w.position);
        legs.Add(zone.point.position);
        return legs;
    }

    // 2026-09-27 사용자 결정: 마을 첫 진입에서 세라는 「남쪽으로 걸어가는 중」이다(D 586 — 집에서 나온 루가 남쪽으로
    //   걸어가는 세라의 뒷모습을 보는 첫 마주침). 광장에서 서 있는 채로 시작하면 루가 몇 초 만에 광장에 닿아 솔이 없는
    //   광장에서 세라와 마주쳤다(실측). 되감기 복귀는 C-14-3-6 대로 광장 점검에서 시작한다(ResetPatrol).
    [Header("첫 진입 (D 586)")]
    [Tooltip("첫 진입 때 세라가 서 있다가 곧바로 걸어 나가는 구역의 번호. 다음 구역(마을 출구, 남쪽)으로 향한다.\n" +
             "이 짧은 첫 구간은 1회차에 포함한다 — 라운드는 그 뒤 광장에서 시작하는 한 바퀴가 끝날 때 넘어간다.")]
    public int openingZoneIndex = 2;

    [Header("연출")]
    [Tooltip("1회차 종료 예고. 걸음을 멈추고 손끝이 결계 쪽으로 당겨지는 시간(초).")]
    public float roundEndPauseDuration = 2.5f;
    [Tooltip("Animator 가 있으면 이동/정지 상태를 넘긴다. 비워도 순찰은 동작한다.")]
    public Animator animator;
    public string animatorSpeedParam = "Speed";
    [Tooltip("바라보는 방향을 넘길 int 파라미터. 0=아래 1=옆 2=위. 비우면 방향 전환을 하지 않는다.")]
    public string animatorDirParam = "dir";

    /// <summary>현재 순찰 회차. 1부터 시작한다. 1회차는 결계의 신호가 아직 닿지 않은 구간이다.</summary>
    public int RoundNumber { get; private set; } = 1;

    /// <summary>현재 머물고 있는 구역. 이동 중이면 null.</summary>
    public PatrolZone CurrentZone { get; private set; }

    /// <summary>한 회차를 다 돌았을 때 발행된다. 인자는 방금 끝난 회차 번호.</summary>
    public static event Action<int> OnRoundCompleted;

    /// <summary>
    /// 순찰 1라운드(1회차 걸음)에 걸리는 시간(초). F-6 초안값은 110초다
    /// (광장 30 + 빵집 20 + 미정 구역 20 + 출구 20 + 이동 합계 20).
    /// </summary>
    public float RoundSeconds
    {
        get
        {
            if (zones == null) return 0f;
            // 우편함 23: 걸음이 값 에셋으로 정해지면 이동 합계는 거리 ÷ 걸음이다(roundMoveSeconds 가 아니라).
            float total = MoveValues.Get(PatrolWalkValueName, -1f) > 0.0001f
                ? RouteLength() / Mathf.Max(0.01f, BaseWalkSpeed)
                : Mathf.Max(0f, roundMoveSeconds);
            foreach (var z in zones)
                if (z != null) total += Mathf.Max(0f, z.dwellSeconds);
            return total;
        }
    }

    /// <summary>세라의 시야. 자식에 붙어 있다.</summary>
    public SeraVision Vision
    {
        get
        {
            if (_vision == null) _vision = GetComponentInChildren<SeraVision>();
            return _vision;
        }
    }

    Coroutine  _routine;
    SeraVision _vision;

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(this); return; }
        Instance = this;
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    void OnEnable()
    {
        if (Vision != null) Vision.OnTurnedToSound += HandleTurnedToSound;
        if (Vision != null) Vision.OnLookBackEnded += HandleTurnedToSound;
    }

    void Start()
    {
        if (zones == null || zones.Length == 0)
        {
            Debug.LogWarning("[SeraPatrol] 순찰 구역이 하나도 배치되지 않았습니다. 순찰을 시작하지 않습니다.");
            return;
        }

        // 1라운드 길이는 걸음이 빨라지는 박자를 정하는 값이라 어긋나면 난도가 통째로 흔들린다.
        if (Mathf.Abs(RoundSeconds - 110f) > 0.5f)
            Debug.LogWarning($"[SeraPatrol] 순찰 1라운드가 {RoundSeconds:F1}초입니다. " +
                             "F-6 초안값은 110초(광장 30 + 나머지 20×3 + 이동 합계 20)입니다. " +
                             $"지금은 거리 기준 · 사용자 결정(우편함 23 · 2026-11-17) — 걸음 {BaseWalkSpeed:0.00}유닛/초 × 회차 배율, 한 바퀴 {RouteLength():0.0}유닛.");
        for (int r = 1; r <= Mathf.Max(1, roundSpeedSteps != null ? roundSpeedSteps.Length : 1); r++)
            Dbg.Log($"[마을순찰] {r}회차 한 라운드 {RoundSecondsAt(r):0.0}초 · 걸음 {BaseWalkSpeed * (roundSpeedSteps != null && roundSpeedSteps.Length > 0 ? roundSpeedSteps[Mathf.Clamp(r - 1, 0, roundSpeedSteps.Length - 1)] : 1f):0.00}유닛/초");

        // VillagePatrolController.Start 가 먼저 돌아 순찰을 세웠으면(첫 진입 · 되감기) 그대로 둔다.
        // 여기서 다시 광장으로 세우면 첫 진입의 「남쪽으로 걸어가는 중」이 지워진다.
        if (_routine != null) return;

        SnapToStart();

        // ⚠⚠ 이미 돌고 있으면 갈아탄다. 새로 하나 더 만들면 안 된다.
        //
        //   VillagePatrolController 는 같은 GameObject 에 붙어 있고, 그쪽 Start() 가
        //   ResetVillageState() → ResetPatrol() 로 순찰 코루틴을 세운다. 엔진은 같은 GO 안에서
        //   Start() 순서를 보장하지 않으므로 그쪽이 먼저 돌 수 있고, 그러면 여기서 만드는 것이
        //   <b>두 번째 코루틴</b>이 된다. 둘이 나란히 돌면 위치는 같아 보이는데
        //   RoundNumber 와 OnRoundCompleted 가 <b>한 바퀴에 두 번씩</b> 올라간다.
        //
        //   2026-09-05 재생 실측에서 실제로 그랬다 — 첫 바퀴가 끝난 106초에 이미 3라운드였고
        //   엄폐물이 2단계까지 사라져 있었다. 그러면 C-14-3-4 의 「라운드마다 한 단계」와
        //   「1회차는 못 알아본다 / 2회차 이후 감금」이 둘 다 깨진다.
        if (_routine != null) StopCoroutine(_routine);
        _routine = StartCoroutine(PatrolRoutine());
    }

    /// <summary>
    /// 첫 구역(광장)에 점검 상태로 세워 둔다. 광장은 결계의 중심이며 가장 오래 머무는 곳이다(C-14-3-1).
    /// 순찰 경로가 광장에서 시작하므로 시작 위치도 거기여야 한다 — 아니면 첫 이동이 경로 밖에서 생긴다.
    /// </summary>
    void SnapToStart()
    {
        if (zones == null || zones.Length == 0 || zones[0]?.point == null) return;

        transform.position = zones[0].point.position;
        CurrentZone        = null;
        SetAnimatorSpeed(0f);
        Vision?.SetState(SeraVisionState.Inspecting);
    }

    /// <summary>
    /// 순찰을 처음 상태로 되돌립니다 — 라운드 카운터 0(= 1회차), 광장에서 점검 상태로 재시작 (C-14-3-6).
    ///
    /// 라운드 카운터를 초기화하지 않으면 복귀 직후 2회차부터 시작해 한 번만 걸려도 다시 감금된다.
    /// 되감기가 처벌이 되는 것이며, 이중 처벌 금지와 같은 근거다.
    /// </summary>
    public void ResetPatrol()
    {
        if (_routine != null) { StopCoroutine(_routine); _routine = null; }

        RoundNumber = 1;
        SnapToStart();

        if (isActiveAndEnabled && zones != null && zones.Length > 0)
            _routine = StartCoroutine(PatrolRoutine());

        Dbg.Log("[마을순찰] 초기화 — 1회차 · 광장 점검부터 다시 시작");
    }

    /// <summary>
    /// 우편함 21 — 순찰을 끊지 않고 잠시 세운다(1회차 발각 「…루?」 대사 동안). 켜져 있는 동안 걷지 않고 체류 시간도 세지 않는다.
    /// 끄면 서 있던 자리에서 같은 구역 순서로 이어 간다. 기본은 꺼짐(예전 동작).
    /// </summary>
    public bool Paused { get; private set; }
    public void SetPaused(bool paused)
    {
        Paused = paused;
        if (paused) SetAnimatorSpeed(0f);
    }

    /// <summary>우편함 21 — 그 방향을 본다(그림 · 시야). 1회차 발각 때 루 쪽을 본다.</summary>
    public void LookToward(Vector2 worldPoint, bool turnVision)
    {
        Vector3 d = (Vector3)worldPoint - transform.position;
        if (d.sqrMagnitude < 0.0001f) return;
        SetFacing(d);
        if (turnVision) Vision?.SetFacing(((Vector2)d).normalized);
    }

    /// <summary>순찰을 그 자리에서 멈춘다. BE#02-a 발각 — 세라가 순찰을 떠나 루에게 걸어간다.</summary>
    public void Halt()
    {
        if (_routine != null) { StopCoroutine(_routine); _routine = null; }
        CurrentZone = null;
        SetAnimatorSpeed(0f);
    }

    /// <summary>
    /// 마을 첫 진입 — 1회차로, <see cref="openingZoneIndex"/> 구역에서 다음 구역(마을 출구)으로 걸어 나가는 중에 시작한다(D 586).
    /// 그 구역을 마치면 광장부터 정상 순환한다. 이 첫 구간은 라운드를 넘기지 않는다.
    /// </summary>
    public void StartOpening()
    {
        if (zones == null || zones.Length == 0) return;
        int from = Mathf.Clamp(openingZoneIndex, 0, zones.Length - 1);
        if (zones[from]?.point == null) { ResetPatrol(); return; }

        if (_routine != null) { StopCoroutine(_routine); _routine = null; }
        RoundNumber = 1;
        transform.position = zones[from].point.position;
        CurrentZone = null;

        if (isActiveAndEnabled)
            _routine = StartCoroutine(PatrolRoutine(from + 1, opening: true));

        Dbg.Log($"[마을순찰] 첫 진입 — 1회차 · {zones[from].name} → 다음 구역으로 걸어가는 중에서 시작");
    }

    IEnumerator PatrolRoutine() => PatrolRoutine(0, opening: false);

    IEnumerator PatrolRoutine(int firstIndex, bool opening)
    {
        // 집으로 돌아가지 않는 무한 루프 (C-14-3-1)
        while (true)
        {
            for (int i = firstIndex; i < zones.Length; i++)
            {
                PatrolZone zone = zones[i];
                if (zone?.point == null) continue;

                yield return MoveVia(zone);

                CurrentZone = zone;
                SetAnimatorSpeed(0f);

                // 세라가 오면 솔은 순간적으로 자리에서 사라진다 (C-14-3-1).
                // 마을에서 세라를 인식하고 반응하는 유일한 사례다.
                zone.approachTrigger?.NotifyApproach();

                // 멈춰 서서 결계를 점검한다 — 시야가 넓고 짧아지며 느리게 회전한다 (C-14-3-2).
                Vision?.SetState(SeraVisionState.Inspecting);

                // 우편함 21: 잠시 멈춤(Paused) 동안은 체류 시간을 세지 않는다. 멈춤이 없으면 예전 WaitForSeconds 와 같다.
                for (float dwell = 0f; dwell < Mathf.Max(0f, zone.dwellSeconds); )
                {
                    yield return null;
                    if (!Paused) dwell += Time.deltaTime;
                }

                CurrentZone = null;
            }

            firstIndex = 0;
            if (opening)
            {
                // 첫 진입의 짧은 구간은 1회차의 앞부분이다. 라운드를 넘기지 않고 광장부터 한 바퀴를 돈다.
                opening = false;
                continue;
            }

            // 회차 종료 — 1회차 종료 예고 연출이 여기 붙는다.
            int finished = RoundNumber;
            RoundNumber++;

            SetAnimatorSpeed(0f);
            OnRoundCompleted?.Invoke(finished);

            // 걸음을 멈추고 손끝이 결계 쪽으로 당겨진다 (C-14-3-4).
            if (roundEndPauseDuration > 0f)
                yield return new WaitForSeconds(roundEndPauseDuration);
        }
    }

    /// <summary>
    /// 구역까지 경유점을 거쳐 이동합니다. 경유점이 없으면 직선입니다.
    ///
    /// 걸음은 일정한 속도다 — <see cref="BaseWalkSpeed"/>(1회차) × <see cref="SpeedMultiplier"/>(라운드).
    ///   1회차 한 바퀴의 이동 합계가 <see cref="roundMoveSeconds"/> 가 되도록 속도를 거리에서 구한다.
    /// </summary>
    IEnumerator MoveVia(PatrolZone zone)
    {
        // 이미 그 자리에 서 있으면 움직이지 않는다. 재시작 직후(SnapToStart·ResetPatrol)가 그렇다.
        // ⚠ 이 검사를 경유점 처리보다 먼저 해야 한다. 뒤에 두면 광장에 서 있는 세라가
        //   광장의 경유점까지 걸어 나갔다 돌아오게 되어 「광장에서 점검 상태로 재시작」(C-14-3-6)이 깨진다.
        if ((zone.point.position - transform.position).sqrMagnitude < 0.0001f)
        {
            SetAnimatorSpeed(0f);
            yield break;
        }

        var legs = LegPoints(zone);
        float speed = BaseWalkSpeed * SpeedMultiplier;
        if (speed > LuWalkSpeedCap)   // 우편함 23 — 세라는 어느 회차에도 루의 걸음(2.25)을 넘지 않는다. 넘으면 경고만(값을 고치라는 뜻).
            Debug.LogWarning($"[마을순찰] {RoundNumber}회차 걸음 {speed:0.00} 이 루의 걸음 {LuWalkSpeedCap} 을 넘습니다 — 값 에셋 「{PatrolWalkValueName}」을 낮추세요.");

        // 우편함 18: 경유점 사이를 곧은 선(대각선)이 아니라 가로 먼저 → 세로로 걷는다. 경유점 · 구역 자리에 붙은
        //   MoveMarker 의 「세로 먼저」를 켜면 그 자리로 올 때 세로부터 걷는다. 속도(BaseWalkSpeed — 곧은 선 길이 ÷ roundMoveSeconds)는 그대로다.
        var path = new AxisPath(transform.position);
        foreach (var p in legs) path.AddAuto(p, LegVerticalFirst(zone, p), transform, "마을 순찰 세라");
        path.Begin();
        yield return WalkAxis(path, speed);
        Dbg.Log($"[마을순찰] {RoundNumber}회차 · {zone.name} 도착 · 걸음 ×{SpeedMultiplier:0.##} ({speed:0.00}유닛/초) · t={Time.time:0.0}");
    }

    /// <summary>가로 · 세로 경로를 일정한 속도로 걷는다. 구간이 바뀔 때마다 그림 · 시야 방향을 그 구간 쪽으로 바꾼다(우편함 18).</summary>
    IEnumerator WalkAxis(AxisPath path, float speed)
    {
        if (path.Done) { SetAnimatorSpeed(0f); yield break; }
        float z = transform.position.z;
        float v = Mathf.Max(0.01f, speed);

        SetFacing(path.Direction);
        SetAnimatorSpeed(1f);
        // 이동 중에는 시야가 진행 방향으로 좁고 길어지며 회전하지 않는다 (C-14-3-2) — 꺾이는 곳에서만 방향을 바꾼다.
        Vision?.SetState(SeraVisionState.Moving);
        Vision?.SetFacing(path.Direction);
        PixelSnap.Begin(transform);
        bool wasPaused = false;
        while (!path.Done)
        {
            if (Paused) { wasPaused = true; SetAnimatorSpeed(0f); yield return null; continue; }   // 우편함 21 — 1회차 발각 대사 동안 그 자리에 선다
            if (wasPaused)
            {
                // 멈춤이 풀리면 걷는 쪽을 다시 본다 — 예전엔 멈춘 동안 돌린 방향(루 쪽 · 루 반대쪽)을 다음 모퉁이까지 보며 걸었다.
                wasPaused = false;
                SetFacing(path.Direction);
                Vision?.SetFacing(path.Direction);
            }
            if (BlockedByDialogueRoom(path.Direction, v * Time.deltaTime)) { SetAnimatorSpeed(0f); yield return null; continue; }   // 우편함 35
            if (_dialogueWaitLogged) { _dialogueWaitLogged = false; Dbg.Log($"[마을순찰] 대화 끝 — 세라 다시 걷기 {(Vector2)transform.position} · 기다림 {Time.time - _dialogueWaitStart:0.00}초 · t={Time.time:0.00}"); }
            SetAnimatorSpeed(1f);
            Vector2 q = path.Step(v * Time.deltaTime);
            transform.position = new Vector3(q.x, q.y, z);
            if (path.LegChanged)
            {
                SetFacing(path.Direction);
                Vision?.SetFacing(path.Direction);
            }
            if (path.Done) break;
            yield return null;
        }
        PixelSnap.End(transform);
    }

    // ── 우편함 35 — 대화 중에는 루가 있는 방(마을 방 카메라의 방)에 들어가지 않는다 ──
    //   대화가 진행 중이고 세라가 루의 방 밖에 있을 때, 이번 걸음 뒤 「앞쪽 여유(마을_대화중_방경계_여유 0.5)」가 루의 방에 들어가면 걷지 않고 선다.
    //   그래서 세라는 경계선에서 자기 쪽으로 약 0.5 떨어진 자리에 선다. 대화가 끝나면 그 자리에서 이어 걷는다.
    //   대화 시작 때 이미 루의 방 안이면 막지 않는다(경로대로 걸어 나간다 · 나간 뒤에는 다시 막힌다). 고개 · 빛 · 아이콘 · 소리 없음.
    bool _dialogueWaitLogged;
    float _dialogueWaitStart;

    bool BlockedByDialogueRoom(Vector2 dir, float step)
    {
        if (!YarnDialogue.IsRunning) return false;
        var rooms = VillageRoomCamera.Instance;
        var lu = PlayerStats.Instance;
        if (rooms == null || lu == null || dir.sqrMagnitude < 0.0001f) return false;
        int luRoom = rooms.RoomOf(lu.transform.position);
        if (luRoom < 0) return false;
        Vector2 here = transform.position;
        if (rooms.RoomOf(here) == luRoom) return false;
        float margin = MoveValues.Get("마을_대화중_방경계_여유", 0.5f);
        if (rooms.RoomOf(here + dir.normalized * (margin + step)) != luRoom) return false;
        if (!_dialogueWaitLogged)
        {
            _dialogueWaitLogged = true; _dialogueWaitStart = Time.time;
            Dbg.Log($"[마을순찰] 대화 중 — 루의 방 {rooms.RoomNameOf(lu.transform.position)} 경계 앞에서 세라 멈춤 {here} · 방향 {dir} · t={Time.time:0.00}");
        }
        return true;
    }

    /// <summary>그 자리(경유점 · 구역 자리)에 붙은 표식이 「세로 먼저」인가.</summary>
    static bool LegVerticalFirst(PatrolZone zone, Vector3 p)
    {
        if (zone.waypoints != null)
            foreach (var w in zone.waypoints)
                if (w != null && (w.position - p).sqrMagnitude < 0.000001f) { var m = w.GetComponent<MoveMarker>(); return m != null && m.verticalFirst; }
        if (zone.point != null) { var m = zone.point.GetComponent<MoveMarker>(); return m != null && m.verticalFirst; }
        return false;
    }

    IEnumerator MoveTo(Vector3 target) => MoveTo(target, moveDuration);

    IEnumerator MoveTo(Vector3 target, float duration)
    {
        Vector3 start   = transform.position;
        float   elapsed = 0f;
        float   dur     = Mathf.Max(0.01f, duration);

        // 이미 그 자리에 서 있으면 이동하지 않는다. 시야도 점검 상태로 둔다.
        // 재시작 직후(SnapToStart·ResetPatrol)가 이 경우다 — 여기서 걸어버리면
        // 「광장에서 점검 상태로 재시작」(C-14-3-6)이 5초 동안 깨진다.
        if ((target - start).sqrMagnitude < 0.0001f)
        {
            SetAnimatorSpeed(0f);
            yield break;
        }

        SetFacing(target - start);
        SetAnimatorSpeed(1f);

        // 이동 중에는 시야가 진행 방향으로 좁고 길어지며 회전하지 않는다 (C-14-3-2).
        Vision?.SetState(SeraVisionState.Moving);
        Vision?.SetFacing(((Vector2)(target - start)).normalized);

        while (elapsed < dur)
        {
            elapsed += Time.deltaTime;
            transform.position = Vector3.Lerp(start, target, Mathf.Clamp01(elapsed / dur));
            yield return null;
        }
        transform.position = target;
    }

    void SetAnimatorSpeed(float v)
    {
        if (animator != null && !string.IsNullOrEmpty(animatorSpeedParam))
            animator.SetFloat(animatorSpeedParam, v);
    }

    /// <summary>
    /// 이동 방향을 Animator 의 dir(0=아래 1=옆 2=위)로 넘기고, 좌우는 flipX 로 처리한다.
    /// right 스프라이트는 만들지 않고 left 를 뒤집는다(CLAUDE.md §11).
    /// ⚠ 부호 규약은 루와 같다 — left 가 왼쪽을 보므로 **왼쪽이 +, 오른쪽이 −** 다.
    /// ⚠ localScale 을 통째로 대입하지 않는다. 씬에 박힌 크기가 지워진다(§11).
    /// </summary>
    void SetFacing(Vector3 delta)
    {
        if (Mathf.Abs(delta.x) < 0.001f && Mathf.Abs(delta.y) < 0.001f) return;

        Vector3 s = transform.localScale;
        if (Mathf.Abs(delta.x) >= Mathf.Abs(delta.y))
        {
            if (animator != null && !string.IsNullOrEmpty(animatorDirParam))
                animator.SetInteger(animatorDirParam, 1);
            s.x = Mathf.Abs(s.x) * (delta.x > 0f ? -1f : 1f);
        }
        else
        {
            if (animator != null && !string.IsNullOrEmpty(animatorDirParam))
                animator.SetInteger(animatorDirParam, delta.y > 0f ? 2 : 0);
            s.x = Mathf.Abs(s.x);   // 위·아래 스프라이트는 뒤집지 않는다
        }
        transform.localScale = s;
    }

    /// <summary>
    /// 딱딱 소리가 난 방향으로 돌아본다. 발각 판정 전 단계다 (C-14-3-2 · F-6).
    ///
    /// 소리 → 회전(지연 1초) → 돌아봄 유지(3초) → 원복 순서는 <see cref="SeraVision"/> 이 관리한다.
    /// 여기서는 스프라이트가 같은 쪽을 보게만 한다.
    /// </summary>
    public void LookToward(Vector3 worldPosition)
    {
        Vector3 dir = worldPosition - transform.position;
        if (dir.sqrMagnitude < 0.0001f) return;

        // 스프라이트는 시야가 실제로 돌아본 순간에 맞춰 돌린다(OnTurnedToSound).
        // 여기서 바로 돌리면 지연 1초 동안 그림만 먼저 돌아 시야와 어긋난다.
        Vision?.NoticeSound(((Vector2)dir).normalized);
    }

    /// <summary>
    /// 순찰 1회차 발각 뒤 — 「이내 고개를 돌려버린다. 루 생각을 너무 많이 했더니 보이는 착각이라고 치부해버린다.」(D 584)
    /// 루 반대쪽을 보게 한다. 시야도 같이 돌린다 — 그래야 「그 자리를 벗어나면 넘어간다」(C-14-3-4)가 성립한다.
    /// </summary>
    public void LookAwayFrom(Vector3 worldPosition)
    {
        Vector3 away = transform.position - worldPosition;
        if (away.sqrMagnitude < 0.0001f) return;
        SetFacing(away);
        Vision?.SetFacing(((Vector2)away).normalized);
    }

    /// <summary>시야가 소리 쪽으로 돌아본 순간 스프라이트도 같은 쪽을 보게 한다.</summary>
    void HandleTurnedToSound(Vector2 direction) => SetFacing(direction);

    void OnDisable()
    {
        PixelSnap.EndAll(transform);
        if (_vision != null) _vision.OnTurnedToSound -= HandleTurnedToSound;
        if (_vision != null) _vision.OnLookBackEnded -= HandleTurnedToSound;
        if (_routine != null) { StopCoroutine(_routine); _routine = null; }
    }
}
