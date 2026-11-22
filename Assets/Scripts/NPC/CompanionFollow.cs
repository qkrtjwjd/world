using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 플레이어를 뒤따르는 동료 NPC 동행 시스템.
/// 플레이어가 이동한 경로를 기록하여, 일정 거리 뒤에서 동일한 경로로 따라옵니다.
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
public class CompanionFollow : MonoBehaviour
{
    [Header("추적 설정")]
    [Tooltip("플레이어와 유지할 최소 거리 (유닛)")]
    public float followDistance = 0.84375f;
    [Tooltip("동료 이동 속도 — 플레이어 walkSpeed(4f)와 맞추세요")]
    public float moveSpeed = 2.25f;

    // ── 내부 상태 ──
    private Transform      _player;
    private Rigidbody2D    _rb;
    private Animator       _anim;

    // 플레이어 경로 기록 큐
    private readonly Queue<Vector2> _pathHistory = new Queue<Vector2>();
    private Vector2 _lastRecordedPos;

    // 이 거리(유닛)만큼 플레이어가 이동할 때마다 경로점 1개 추가
    private const float RECORD_STEP = 0.15f;

    // ════════════════════════════════════════
    //  Unity
    // ════════════════════════════════════════
    void Awake()
    {
        _rb = GetComponent<Rigidbody2D>();
        _rb.gravityScale   = 0f;
        _rb.freezeRotation = true;
        _anim = GetComponent<Animator>(); // 없어도 동작
    }

    void Start()
    {
        if (PlayerStats.Instance != null)
        {
            _player          = PlayerStats.Instance.transform;
            _lastRecordedPos = _player.position;
        }
        else
        {
            GameObject p = GameObject.FindGameObjectWithTag("Player");
            if (p != null)
            {
                _player          = p.transform;
                _lastRecordedPos = p.transform.position;
            }
            else
            {
                Debug.LogWarning("[CompanionFollow] 'Player' 태그를 가진 오브젝트를 찾을 수 없습니다.");
            }
        }
    }

    // ════════════════════════════════════════
    //  경로 기록 (Update — 매 프레임)
    // ════════════════════════════════════════
    void Update()
    {
        if (_player == null || Time.timeScale == 0f) return;

        // 플레이어가 RECORD_STEP 이상 이동했을 때만 큐에 추가 (과밀 방지)
        if (Vector2.Distance((Vector2)_player.position, _lastRecordedPos) >= RECORD_STEP)
        {
            _pathHistory.Enqueue(_player.position);
            _lastRecordedPos = _player.position;
        }
    }

    // ════════════════════════════════════════
    //  이동 처리 (FixedUpdate — 물리 주기)
    // ════════════════════════════════════════
    void FixedUpdate()
    {
        // 전투 중(timeScale = 0) 또는 플레이어 없음 → 정지
        if (_player == null || Time.timeScale == 0f)
        {
            _rb.linearVelocity = Vector2.zero;
            _anim?.SetBool("isRun", false);
            SetSnap(false);
            return;
        }

        // 우편함 31: 멈춰 세움(HoldStill) 중에는 선 그림으로 그 자리에 둔다. 루의 걸음 기록은 Update 가 계속 쌓는다 — 풀리면 평소 따라오기 그대로.
        if (_held)
        {
            _rb.linearVelocity = Vector2.zero;
            _anim?.SetBool("isRun", false);
            SetSnap(false);
            return;
        }

        // 앞장 중에는 따라오기 대신 앞장 걸음을 걷는다(우편함 17 · BeginLead). 앞장이 아니면 아래는 전과 같다.
        if (_leading)
        {
            LeadStep();
            return;
        }

        float distToPlayer = Vector2.Distance(transform.position, _player.position);

        // 플레이어가 충분히 가까우면 정지 + 경로 기록 초기화
        if (distToPlayer <= followDistance)
        {
            _rb.linearVelocity = Vector2.zero;
            _anim?.SetBool("isRun", false);
            _pathHistory.Clear();
            SetSnap(false);
            return;
        }

        // 이미 도달한 경로점 제거 (큐 앞부분 정리)
        while (_pathHistory.Count > 0 &&
               Vector2.Distance(transform.position, _pathHistory.Peek()) <= RECORD_STEP)
        {
            _pathHistory.Dequeue();
        }

        // 목표 지점: 큐에 경로가 있으면 가장 오래된 지점, 없으면 플레이어 직선
        Vector2 goal = _pathHistory.Count > 0
            ? _pathHistory.Peek()
            : (Vector2)_player.position;

        // 우편함 18: 대각선으로 걷지 않는다 — 한 번에 가로 또는 세로 한 축으로만 움직인다(FollowAxisDir).
        // 우편함 23: 「루_대각선이동_허용」이 켜져 있으면 루처럼 대각선으로 따라간다(길이 1 · 빨라지지 않음). 끄면 위 가로 · 세로 그대로.
        Vector2 toGoal = goal - (Vector2)transform.position;
        bool diagonal = ClearSky.SimplePlayerController.DiagonalAllowed;
        Vector2 dir = diagonal
            ? (toGoal.sqrMagnitude > 0.000001f ? toGoal.normalized : Vector2.zero)
            : FollowAxisDir(toGoal);
        _rb.linearVelocity = dir * FollowSpeed(distToPlayer);
        _anim?.SetBool("isRun", true);
        SetSnap(true);

        // 스프라이트 방향 전환 (SimplePlayerController 와 같은 방식: localScale.x 부호만 반전)
        // dir 파라미터는 0=아래 1=옆 2=위. right 스프라이트는 만들지 않고 left 를 뒤집는다(§11).
        // ⚠ 부호 규약이 2026-08-31 에 뒤집혔다 — left 가 왼쪽을 보므로 왼쪽이 +, 오른쪽이 − 다.
        //    루(SimplePlayerController)·세라(SeraPatrol)와 같은 규약이다. 되돌리지 말 것.
        Vector3 s = transform.localScale;
        // 우편함 23: 대각선으로 걷는 동안은 바라보는 그림을 바꾸지 않는다(루와 같이 — 먼저 보던 방향 유지).
        bool keepFacing = diagonal && Mathf.Abs(dir.x) > DiagonalFacingEps && Mathf.Abs(dir.y) > DiagonalFacingEps && _hasFacing;
        _hasFacing = true;
        if (keepFacing) { }
        else if (Mathf.Abs(dir.x) >= Mathf.Abs(dir.y))
        {
            if (Mathf.Abs(dir.x) > 0.01f)
            {
                _anim?.SetInteger("dir", 1);
                s.x = Mathf.Abs(s.x) * (dir.x > 0f ? -1f : 1f);
            }
        }
        else
        {
            _anim?.SetInteger("dir", dir.y > 0f ? 2 : 0);
            s.x = Mathf.Abs(s.x);   // 위·아래 스프라이트는 뒤집지 않는다
        }
        transform.localScale = s;
    }

    // ── 우편함 23 — 따라오는 걸음 ──
    // 루와 FollowCatchUpDistance(2.0) 안이면 루의 지금 속도(걷기 2.25 · 달리기 4.05)로, 넘게 벌어지면 FollowCatchUpSpeed(4.05)로 따라붙는다.
    // 멈추는 거리는 followDistance(0.84) 그대로다. 예전 「숲_쿠루_따라오기_속도」(항상 4)는 쓰지 않는다.
    const float DiagonalFacingEps = 0.2f;   // 두 축이 다 이만큼 넘어야 대각선으로 친다(작은 흔들림으로 그림이 바뀌지 않게)
    private bool _hasFacing;
    private ClearSky.SimplePlayerController _playerCtrl;

    float FollowSpeed(float distToPlayer)
    {
        float catchUpDist  = MoveValues.Get("쿠루_따라붙기_거리", 2.0f);
        float catchUpSpeed = MoveValues.Get("쿠루_따라붙기_속도", 4.05f);
        if (distToPlayer > catchUpDist) return catchUpSpeed;
        if (_playerCtrl == null && _player != null) _playerCtrl = _player.GetComponent<ClearSky.SimplePlayerController>();
        return _playerCtrl != null ? _playerCtrl.CurrentMoveSpeed : moveSpeed;
    }

    // ── 우편함 18 — 따라오기도 가로 · 세로 한 축씩 ──
    // 지금 걷는 축의 남은 거리가 AxisDoneEps 이하가 되면 다른 축으로 넘어간다(그 사이 방향은 바뀌지 않는다).
    // 벽 · 나무에 걸려 AxisStuckSeconds 동안 움직이지 못하면 다른 축으로 바꾼다.
    const float AxisDoneEps      = 0.02f;
    const float AxisStuckSeconds = 0.25f;
    private int     _followAxis;        // 0 = 가로 · 1 = 세로
    private Vector2 _lastFollowPos;
    private float   _stuckTime;
    private bool    _snapping;

    Vector2 FollowAxisDir(Vector2 delta)
    {
        bool xLeft = Mathf.Abs(delta.x) > AxisDoneEps, yLeft = Mathf.Abs(delta.y) > AxisDoneEps;
        if (_followAxis == 0 && !xLeft && yLeft) _followAxis = 1;
        else if (_followAxis == 1 && !yLeft && xLeft) _followAxis = 0;
        else if (!xLeft && !yLeft) _followAxis = Mathf.Abs(delta.x) >= Mathf.Abs(delta.y) ? 0 : 1;

        Vector2 here = _rb.position;
        if ((here - _lastFollowPos).sqrMagnitude < 0.000004f) _stuckTime += Time.fixedDeltaTime; else _stuckTime = 0f;
        _lastFollowPos = here;
        if (_stuckTime >= AxisStuckSeconds && xLeft && yLeft) { _followAxis = 1 - _followAxis; _stuckTime = 0f; }

        return _followAxis == 0
            ? new Vector2(delta.x >= 0f ? 1f : -1f, 0f)
            : new Vector2(0f, delta.y >= 0f ? 1f : -1f);
    }

    /// <summary>걷는 동안만 그리는 위치를 1px 에 맞춘다(우편함 18 · PixelSnap).</summary>
    void SetSnap(bool on)
    {
        if (on == _snapping) return;
        _snapping = on;
        if (on) PixelSnap.Begin(transform); else PixelSnap.End(transform);
    }

    void OnDisable() { if (_snapping) { _snapping = false; PixelSnap.End(transform); } }

    // ════════════════════════════════════════
    //  외부 API
    // ════════════════════════════════════════
    /// <summary>씬 전환 등으로 동료를 순간이동시킬 때 경로 기록을 초기화합니다.</summary>
    public void TeleportTo(Vector2 position)
    {
        transform.position = position;
        _pathHistory.Clear();
        if (_player != null) _lastRecordedPos = _player.position;
    }

    // ════════════════════════════════════════
    //  멈춰 세움 (우편함 31 — D-S#17E ▶ 연출 「쿠루는 0.8초 그 자리에 서 있다가 … 따라온다」)
    //  켜지 않으면 아무것도 바뀌지 않는다. 앞장 · 따라오기 코드는 그대로다.
    // ════════════════════════════════════════
    private bool _held;

    /// <summary>멈춰 세움 중인가.</summary>
    public bool IsHeld => _held;

    /// <summary>
    /// 켜면 다음 물리 주기부터 쿠루를 선 그림으로 그 자리에 세운다(방향 · 표정 그대로). 끄면 바로 평소 따라오기(또는 하던 앞장)로 돌아간다.
    /// 멈춰 있는 동안에도 루의 걸음 기록은 쌓이므로, 풀리면 루가 걸은 길을 그대로 따라온다.
    /// </summary>
    public void HoldStill(bool on, bool stepNow = false)
    {
        _held = on;
        if (on && _rb != null) { _rb.linearVelocity = Vector2.zero; _anim?.SetBool("isRun", false); }
        // stepNow — 푸는 바로 그 프레임에 평소 따라오기 한 걸음을 내딛는다(다음 물리 주기를 기다리지 않게). 걸음 계산은 FixedUpdate 그대로.
        if (!on && stepNow && _rb != null && isActiveAndEnabled)
        {
            FixedUpdate();
            Vector2 p = _rb.position + _rb.linearVelocity * Time.fixedDeltaTime;
            _rb.position = p;
            transform.position = new Vector3(p.x, p.y, transform.position.z);
        }
    }

    // ════════════════════════════════════════
    //  앞장 (우편함 17 — D-S#17D 「뒤를 돌아 앞장선다」 · S#19D 「루보다 먼저 화면 밖으로」)
    //  앞장이 아닐 때는 위 따라오기가 전과 똑같이 돈다. 값은 MovementBeats 에 있다.
    // ════════════════════════════════════════
    private bool          _leading;
    private bool          _leadArrived;
    private List<Vector2> _leadPoints = new List<Vector2>();
    private int           _leadIndex;
    private float         _leadSpeed;
    private float         _leadRejoin;
    private float         _leadWaitFree;

    /// <summary>앞장 걸음 중이거나, 멈춰서 루를 기다리는 중.</summary>
    public bool IsLeading   => _leading;
    /// <summary>앞장 걸음을 마치고 멈춰 있다.</summary>
    public bool LeadArrived => _leading && _leadArrived;

    /// <summary>
    /// 경유점을 차례로 걸어간 뒤 멈춰 기다리고, 루가 <paramref name="rejoinDistance"/> 안으로 오면 평소 따라오기로 돌아간다.
    /// 경유점은 가로 · 세로 한 방향씩 놓는다(D-0 · E-82 — 대각선으로 걷지 않는다).
    /// </summary>
    public void BeginLead(List<Vector2> waypoints, float speed, float rejoinDistance)
    {
        _leadPoints  = waypoints ?? new List<Vector2>();
        _leadIndex   = 0;
        _leadSpeed   = Mathf.Max(0.01f, speed);
        _leadRejoin  = rejoinDistance;
        _leadArrived = _leadPoints.Count == 0;
        _leadWaitFree = 0f;
        _leading     = true;
    }

    /// <summary>앞장 걸음을 지금 자리에서 끝내고 기다리기로 넘어간다.</summary>
    public void HoldLeadHere()
    {
        if (!_leading) return;
        _leadArrived = true;
        if (_rb != null) _rb.linearVelocity = Vector2.zero;
        _anim?.SetBool("isRun", false);
    }

    /// <summary>앞장을 끝내고 평소 따라오기로 돌아간다.</summary>
    public void EndLead()
    {
        _leading     = false;
        _leadArrived = false;
        _leadPoints.Clear();
        _pathHistory.Clear();
        if (_player != null) _lastRecordedPos = _player.position;
    }

    void LeadStep()
    {
        if (!_leadArrived)
        {
            float stepLen = _leadSpeed * Time.fixedDeltaTime;
            if (_leadIndex < _leadPoints.Count && Vector2.Distance(_rb.position, _leadPoints[_leadIndex]) <= stepLen)
            {
                // 꺾이는 자리 — 이 스텝은 경유점에 맞추기만 한다(한 스텝에 두 축을 같이 움직이지 않게 · E-82).
                _rb.position = _leadPoints[_leadIndex];
                _rb.linearVelocity = Vector2.zero;
                _leadIndex++;
                if (_leadIndex < _leadPoints.Count) return;
            }
            if (_leadIndex < _leadPoints.Count)
            {
                Vector2 d = (_leadPoints[_leadIndex] - _rb.position).normalized;
                _rb.linearVelocity = d * _leadSpeed;
                _anim?.SetBool("isRun", true);
                FaceLead(d);
                SetSnap(true);
                return;
            }
            _leadArrived = true;
        }

        _rb.linearVelocity = Vector2.zero;
        _anim?.SetBool("isRun", false);
        SetSnap(false);
        if (Vector2.Distance(transform.position, _player.position) <= _leadRejoin)
        {
            Dbg.Log($"[CompanionFollow] 앞장 끝 — 루가 {_leadRejoin:0.##} 안으로 와 따라오기로 돌아간다 · 쿠루 {(Vector2)transform.position}");
            EndLead();
            return;
        }
        // 안전장치 — 루가 닿지 못하는 자리(화면 밖 숲 너머 등)에서 영영 기다리지 않게 한다. 조작할 수 있는 시간만 센다.
        bool free = !(PlayerInputLock.Instance != null && PlayerInputLock.Instance.IsLocked) && !YarnDialogue.IsRunning;
        if (free) _leadWaitFree += Time.fixedDeltaTime;
        if (_leadWaitFree >= MovementBeats.KuruLeadWaitTimeoutSeconds)
        {
            Dbg.Log($"[CompanionFollow] 앞장 끝 — 조작 {MovementBeats.KuruLeadWaitTimeoutSeconds}초 동안 루가 오지 않아 따라오기로 돌아간다 · 쿠루 {(Vector2)transform.position} · 루와 거리 {Vector2.Distance(transform.position, _player.position):0.00}");
            EndLead();
        }
    }

    // 따라오기와 같은 방향 규약(0=아래 1=옆 2=위 · 왼쪽이 + 부호). 따라오기 쪽 코드는 그대로 둔다.
    void FaceLead(Vector2 d)
    {
        Vector3 s = transform.localScale;
        if (Mathf.Abs(d.x) >= Mathf.Abs(d.y))
        {
            if (Mathf.Abs(d.x) > 0.01f)
            {
                _anim?.SetInteger("dir", 1);
                s.x = Mathf.Abs(s.x) * (d.x > 0f ? -1f : 1f);
            }
        }
        else
        {
            _anim?.SetInteger("dir", d.y > 0f ? 2 : 0);
            s.x = Mathf.Abs(s.x);
        }
        transform.localScale = s;
    }

    /// <summary>숲의 진행 방향 — 숲 카메라 앞섬(ForestEntranceDirector.forwardOffset)의 큰 축 한 방향. 없으면 아래.</summary>
    static Vector2 ForestForwardAxis()
    {
        var entrance = FindAnyObjectByType<ForestEntranceDirector>();
        Vector2 f = entrance != null ? entrance.forwardOffset : Vector2.down;
        if (f.sqrMagnitude < 0.0001f) return Vector2.down;
        return Mathf.Abs(f.x) > Mathf.Abs(f.y)
            ? new Vector2(Mathf.Sign(f.x), 0f)
            : new Vector2(0f, Mathf.Sign(f.y));
    }

    /// <summary>
    /// 숲 진행 방향의 작은 축 한 방향(숲길은 남서쪽 — 지금 씬 값이면 왼쪽). S#19D 퇴장에 쓴다.
    /// 큰 축(아래)으로 나가면 루 바로 앞에서 정면 얼굴로 화면 가운데를 지나간다 — D 1017 「카메라를 쿠루의 얼굴 쪽으로 돌리지 않는다」.
    /// </summary>
    static Vector2 ForestSideAxis()
    {
        var entrance = FindAnyObjectByType<ForestEntranceDirector>();
        Vector2 f = entrance != null ? entrance.forwardOffset : Vector2.down;
        if (f.sqrMagnitude < 0.0001f) return Vector2.left;
        return Mathf.Abs(f.x) > Mathf.Abs(f.y)
            ? new Vector2(0f, f.y < 0f ? -1f : 1f)
            : new Vector2(f.x > 0f ? 1f : -1f, 0f);
    }

    /// <summary>
    /// 가로 · 세로 한 방향씩 걷는 경유점. 쿠루가 루와 같은 줄 뒤에 있으면 먼저 옆으로 비켜 루를 뚫지 않는다.
    /// <paramref name="backToLane"/> 이면 마지막에 루의 줄(<paramref name="stop"/>)로 들어선다.
    /// </summary>
    static List<Vector2> LeadPath(Vector2 from, Vector2 lu, Vector2 stop, Vector2 fwd, bool backToLane)
    {
        Vector2 side = new Vector2(-fwd.y, fwd.x);
        var pts = new List<Vector2>();
        Vector2 p = from;
        float lateral = Vector2.Dot(from - lu, side);
        float along   = Vector2.Dot(from - lu, fwd);
        if (Mathf.Abs(lateral) < MovementBeats.KuruLeadSidestepTiles * 0.8f && along < 0.5f)
        {
            float sign = lateral >= 0f ? 1f : -1f;
            p += side * (sign * MovementBeats.KuruLeadSidestepTiles - lateral);
            pts.Add(p);
        }
        p += fwd * Vector2.Dot(stop - p, fwd);
        pts.Add(p);
        if (backToLane && (stop - p).sqrMagnitude > 0.0001f) pts.Add(stop);
        return pts;
    }

    static CompanionFollow FindLeadingCompanion(string command)
    {
        var kuru = FindAnyObjectByType<CompanionFollow>();
        if (kuru == null || !kuru.isActiveAndEnabled || kuru._player == null || kuru._rb == null)
        {
            Debug.LogWarning($"[YarnCommand:{command}] 따라오는 쿠루(CompanionFollow)가 없어 건너뜁니다.");
            return null;
        }
        return kuru;
    }

    /// <summary>
    /// <c>&lt;&lt;kuru_lead&gt;&gt;</c> — S#17D. 쿠루가 진행 방향으로 몸을 돌려 먼저 걸어가 루보다
    /// <see cref="MovementBeats.KuruLeadStopTiles"/> 앞에서 멈출 때까지 대사를 기다린다. 그 뒤 노드가 끝나 조작권이 돌아온다.
    /// 쿠루는 멈춘 자리에서 기다리다 루가 가까이 오면 평소처럼 따라온다.
    /// </summary>
    [Yarn.Unity.YarnCommand("kuru_lead")]
    public static IEnumerator KuruLeadFromYarn()
    {
        var kuru = FindLeadingCompanion("kuru_lead");
        if (kuru == null) yield break;

        Vector2 fwd  = ForestForwardAxis();
        Vector2 lu   = kuru._player.position;
        // 우편함 18: 멈춤 자리는 씬 표식(동선_S17D_쿠루_앞장끝). 없으면 전처럼 루보다 진행 방향으로 KuruLeadStopTiles 앞.
        Vector2 stop = MoveMarker.Pos(M_S17D_LeadEnd, lu + fwd * MovementBeats.KuruLeadStopTiles);
        kuru.BeginLead(LeadPath(kuru._rb.position, lu, stop, fwd, true),
                       MovementBeats.KuruLeadSpeed, MovementBeats.KuruLeadRejoinTiles);
        Dbg.Log($"[CompanionFollow] 앞장 시작(S#17D) — 쿠루 {kuru._rb.position} → {stop} · 방향 {fwd} · {MovementBeats.KuruLeadSpeed}/초");

        float t = 0f;
        while (kuru != null && kuru.IsLeading && !kuru.LeadArrived && t < MovementBeats.KuruLeadTimeoutSeconds)
        {
            t += Time.deltaTime;
            yield return null;
        }
        if (kuru == null) yield break;
        if (kuru.IsLeading && !kuru.LeadArrived)
        {
            Debug.LogWarning($"[YarnCommand:kuru_lead] {MovementBeats.KuruLeadTimeoutSeconds}초 안에 멈춤 자리에 닿지 못해 그 자리에 세운다.");
            kuru.HoldLeadHere();
        }
        float ahead = Vector2.Dot((Vector2)kuru.transform.position - (Vector2)kuru._player.position, fwd);
        Dbg.Log($"[CompanionFollow] 앞장 멈춤(S#17D) — {t:0.00}초 · 쿠루 {(Vector2)kuru.transform.position} · 루보다 진행 방향으로 {ahead:0.00}");
    }

    /// <summary>
    /// <c>&lt;&lt;kuru_lead_out&gt;&gt;</c> — S#19D. 쿠루가 숲길 쪽(진행 방향의 가로 축 · <see cref="ForestSideAxis"/>)으로 걸어 화면 밖으로 나가고,
    /// 나간 프레임에 루가 뒤따라 <see cref="MovementBeats.LuFollowTiles"/> 걷는다. 카메라는 건드리지 않는다(루 기준 그대로).
    /// 쿠루는 화면 밖에서 기다리다 루가 가까이 오면 평소처럼 따라온다.
    /// </summary>
    [Yarn.Unity.YarnCommand("kuru_lead_out")]
    public static IEnumerator KuruLeadOutFromYarn()
    {
        var kuru = FindLeadingCompanion("kuru_lead_out");
        if (kuru == null) yield break;

        Vector2 fwd  = ForestSideAxis();
        Vector2 lu   = kuru._player.position;
        // 우편함 18: 나가는 자리는 씬 표식(동선_S19D_쿠루_퇴장). 표식까지 가로 · 세로로 걷다가 화면 밖에 나간 프레임에 선다.
        //   표식이 없으면 전처럼 진행 방향 옆 축으로 먼 곳(40타일)을 향해 걷는다. 길을 따라 걷게 하는 것은 명령 16 몫이다.
        var exitMarker = MoveMarker.Find(M_S19D_Exit);
        Vector2 far  = exitMarker != null ? (Vector2)exitMarker.transform.position : lu + fwd * 40f;
        var exitPath = exitMarker != null
            ? AxisPath.Between(kuru._rb.position, far, exitMarker.verticalFirst)
            : null;
        // 우편함 22(#11): 숲길 경유 표식(동선_S19D_쿠루_길1 · 길2 …)이 있으면 길을 따라 나간다. 첫 경유점은 루를 길 위에 비춘 자리보다
        //   앞(길 순서로 뒤)에 있는 가장 가까운 표식이다 — 쿠루가 루 뒤로 돌아가지 않게.
        var roadPath = ForestRoadPath(kuru._rb.position, lu);
        if (roadPath != null) exitPath = roadPath;
        kuru.BeginLead(exitPath != null ? new List<Vector2>(exitPath.Points) : LeadPath(kuru._rb.position, lu, far, fwd, false),
                       MovementBeats.KuruExitSpeed, MovementBeats.KuruLeadRejoinTiles);
        Dbg.Log($"[CompanionFollow] 앞장 시작(S#19D) — 쿠루 {kuru._rb.position} · 방향 {fwd} · {MovementBeats.KuruExitSpeed}/초");

        float t = 0f;
        while (kuru != null && kuru.IsLeading && !kuru.LeadArrived && !IsOffScreen(kuru.transform)
               && t < MovementBeats.KuruExitTimeoutSeconds)
        {
            t += Time.deltaTime;
            yield return null;
        }
        if (kuru == null) yield break;
        bool off = IsOffScreen(kuru.transform);
        kuru.HoldLeadHere();
        if (!off) Debug.LogWarning("[YarnCommand:kuru_lead_out] 쿠루가 화면 밖으로 나가지 못한 채 멈췄다 — 그 자리에서 루를 걷게 한다.");
        Dbg.Log($"[CompanionFollow] 쿠루 화면 밖(S#19D) — {t:0.00}초 · 화면 밖 {off} · 쿠루 {(Vector2)kuru.transform.position} · 루 걷기 시작");

        yield return WalkLu(kuru._player, fwd, MovementBeats.LuFollowTiles, MovementBeats.LuFollowSpeed);
        Dbg.Log($"[CompanionFollow] 루 뒤따름 끝(S#19D) — 루 {(Vector2)kuru._player.position}");
    }

    /// <summary>S#19D 숲길 경유 표식을 차례로(길1 → 길N). 루를 길 위에 비춘 자리 다음 표식부터 걷는다. 표식이 없으면 null.</summary>
    static AxisPath ForestRoadPath(Vector2 kuruPos, Vector2 luPos)
    {
        var marks = new List<MoveMarker>();
        for (int i = 1; i < 20; i++) { var m = MoveMarker.Find(M_S19D_Road + i); if (m == null) break; marks.Add(m); }
        if (marks.Count < 2) return null;
        // 루를 길(꺾은선)에 비춘다 — 가장 가까운 구간 i(길i → 길i+1)
        int seg = 0; float best = float.MaxValue;
        for (int i = 0; i < marks.Count - 1; i++)
        {
            Vector2 a = marks[i].transform.position, b = marks[i + 1].transform.position;
            Vector2 ab = b - a; float t = Mathf.Clamp01(Vector2.Dot(luPos - a, ab) / Mathf.Max(0.0001f, ab.sqrMagnitude));
            float d = Vector2.Distance(luPos, a + ab * t);
            if (d < best) { best = d; seg = i; }
        }
        var path = new AxisPath(kuruPos);
        for (int i = seg + 1; i < marks.Count; i++) path.Add(marks[i].transform.position, marks[i].verticalFirst);
        path.Begin();
        Dbg.Log($"[CompanionFollow] S#19D 숲길 — 첫 경유점 {marks[seg + 1].name} {(Vector2)marks[seg + 1].transform.position} · 표식 {marks.Count - seg - 1}개");
        return path;
    }

    // ── 우편함 22 — S#19D 숲길 경유 표식 이름 앞부분(길1 · 길2 …) ──
    public const string M_S19D_Road = "동선_S19D_쿠루_길";

    // ── 우편함 18 — 숲 동선 표식 이름(동선표.md) ──
    public const string M_S17D_LeadEnd = "동선_S17D_쿠루_앞장끝";
    public const string M_S19D_Exit    = "동선_S19D_쿠루_퇴장";

    /// <summary>스프라이트가 카메라 화면 밖에 완전히 나갔는가.</summary>
    static bool IsOffScreen(Transform who)
    {
        var cam = Camera.main;
        if (cam == null || who == null) return true;
        var sr = who.GetComponentInChildren<SpriteRenderer>();
        Bounds b = sr != null ? sr.bounds : new Bounds(who.position, Vector3.one);
        Vector3 lo = cam.WorldToViewportPoint(b.min);
        Vector3 hi = cam.WorldToViewportPoint(b.max);
        return hi.x < 0f || lo.x > 1f || hi.y < 0f || lo.y > 1f;
    }

    /// <summary>
    /// 잠긴 루를 한 방향으로 걷게 한다. 잠긴 컨트롤러가 속도를 덮어쓰므로 위치를 직접 옮긴다(NightSequenceManager.ReturnLuToBed 와 같은 방식).
    /// </summary>
    static IEnumerator WalkLu(Transform lu, Vector2 dir, float tiles, float speed)
    {
        if (lu == null || tiles <= 0f) yield break;
        var rb   = lu.GetComponent<Rigidbody2D>();
        var anim = lu.GetComponent<Animator>();
        if (anim != null)
        {
            int d = Mathf.Abs(dir.x) > Mathf.Abs(dir.y) ? 1 : (dir.y > 0f ? 2 : 0);
            Vector3 s = lu.localScale;
            s.x = d == 1 ? Mathf.Abs(s.x) * (dir.x > 0f ? -1f : 1f) : Mathf.Abs(s.x);
            lu.localScale = s;
            anim.SetInteger("dir", d);
            anim.SetBool("isRun", true);
        }
        Vector2 start = rb != null ? rb.position : (Vector2)lu.position;
        Vector2 end   = start + dir * tiles;
        Vector2 p     = start;
        PixelSnap.Begin(lu);
        while (lu != null && (p - end).sqrMagnitude > 0.000001f)
        {
            p = Vector2.MoveTowards(p, end, speed * Time.fixedDeltaTime);
            if (rb != null) { rb.position = p; rb.linearVelocity = Vector2.zero; }
            lu.position = new Vector3(p.x, p.y, lu.position.z);   // 우편함 18 — 그림도 같은 주기에
            yield return new WaitForFixedUpdate();
        }
        PixelSnap.End(lu);
        if (anim != null) anim.SetBool("isRun", false);
    }
}
