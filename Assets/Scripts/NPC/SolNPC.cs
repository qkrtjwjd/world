using System.Collections;
using UnityEngine;

/// <summary>
/// 솔(상인) NPC. 광장/마을 출구 두 위치에 배치.
/// 플레이어 접근 시 자동 인사 대화 1회 시작.
///
/// 2026-09-27 (개정 D S#14 · S#15 15-E · C-14-3-1 · F-7-3):
///   · <b>세라가 광장에 있는 동안 솔은 없다.</b> 세라가 오면 창을 즉시 닫고 사라지며(F-7-3), 떠나면 돌아온다
///     (돌아오는 것은 사용자 결정 — 순찰이 매 라운드 광장을 지나므로 한 번 사라지고 끝나면 S#14 가 성립하지 않는다).
///     마을에서 세라를 인식하고 반응하는 유일한 사례다. 전에는 구현돼 있지 않아 세라 옆에서 인사했다(배치 실측).
///   · S#14 는 솔이 보일 때만 발동한다. 인사 도중 세라가 오면 인사를 끊고, 다음에 다시 발동한다.
///   · [CAM] 루의 걸음이 멈추는 순간 카메라도 멈춘다(D 541) — 인사 동안 고정, 끝나면 추적.
///   · 세이브 로드 뒤 인사를 다시 하지 않는다(GameState.hasMerchantMetAtSquare 를 읽는다).
/// </summary>
public class SolNPC : MonoBehaviour
{
    [Header("Yarn 노드")]
    [SerializeField] private string autoGreetNode   = "Village_Sol_Square";
    [SerializeField] private string breadRejectNode = "Sol_BreadDoughReject";

    [Header("근접 감지")]
    [SerializeField] private float     autoTriggerRadius = 1.125f;
    [SerializeField] private LayerMask playerLayer;
    [Tooltip("우편함 19 — 이 영역(트리거 콜라이더) 안에 루가 들어와도 S#14 가 발동한다. 광장과 출구 길 입구를 덮어, 솔을 만나지 않고 숲으로 가는 길을 없앤다(마을 평면도 10-2 ②). 비우면 반경만 본다(예전 동작).")]
    [SerializeField] private Collider2D[] extraTriggerAreas;

    [Header("세라가 오면 사라진다 (C-14-3-1 · F-7-3)")]
    [Tooltip("세라가 이 이름의 순찰 구역에 머무는 동안 솔은 없다.")]
    [SerializeField] private string seraZoneName = "광장";
    [Tooltip("세라가 솔에게서 이 거리(월드 유닛) 안에 들어오면 — 광장으로 걸어 들어오는 중에도 — 사라진다. 0 이면 구역만 본다.")]
    [SerializeField] private float seraVanishRadius = 2.5f;   // 2026-09-27 실측: 씬의 「상점」 구역이 솔에게서 3.2 — 그보다 작게 둬야 광장에만 반응한다

    private bool _hasGreeted;
    private bool _greeting;
    private bool _hidden;

    SpriteRenderer[] _renderers;
    Collider2D[]     _colliders;
    Behaviour[]      _interactions;

    void Start()
    {
        _hasGreeted   = GameState.hasMerchantMetAtSquare;
        _renderers    = GetComponentsInChildren<SpriteRenderer>(true);
        _colliders    = GetComponentsInChildren<Collider2D>(true);
        _interactions = new Behaviour[]
        {
            GetComponent<InteractionTrigger>(),
            GetComponent<SolTradeInteraction>(),
        };
    }

    void Update()
    {
        UpdateSparkle();   // 우편함 30 — 숨겨져 있어도 반짝임 판단은 한다(솔의 각설탕 자리)

        bool seraHere = SeraIsHere();
        if (seraHere != _hidden) SetHidden(seraHere);
        if (_hidden) return;

        if (_hasGreeted || YarnDialogue.IsRunning) return;

        Collider2D hit = Physics2D.OverlapCircle(transform.position, autoTriggerRadius, playerLayer);
        if (hit == null) hit = LuInExtraArea();
        if (hit == null) return;
        // 우편함 30 · 사용자 결정 2026-11-22 — 솔은 루와 같은 방(마을 방 카메라의 방)에 있을 때만 말한다.
        // 출구 길 입구(C3) 쪽 트리거 범위에서는 발동하지 않는다 — 그 범위는 아래 출구 길 멈춤이 쓴다.
        if (!LuInSolRoom()) return;
        // 우편함 39 · 사용자 결정 2026-11-23 — 루 그림 전체가 솔의 방 경계에서 「S14_발동_방안쪽_거리」 이상 안쪽에 들어온 첫 프레임에만 발동한다.
        //   (경계에서 멈추면 방 카메라 화면 끝에 루가 걸린다 — 37번.) 방 카메라가 없으면(숲) 예전 그대로.
        if (!LuDeepInSolRoom()) return;

        StartCoroutine(GreetRoutine(hit.transform));
    }

    /// <summary>
    /// 우편함 39 — 루 그림(SpriteRenderer 경계)이 솔의 방 사각형을 「S14_발동_방안쪽_거리」만큼 안으로 줄인 사각형 안에 다 들어 있는가.
    /// 방 카메라가 없거나 방을 모르면 true(예전 그대로).
    /// </summary>
    bool LuDeepInSolRoom()
    {
        var rooms = VillageRoomCamera.Instance;
        if (rooms == null || PlayerStats.Instance == null) return true;
        Rect r = rooms.RoomRectOf(transform.position);
        if (r.width <= 0f) return true;
        float d = MoveValues.Get("S14_발동_방안쪽_거리", 1.0f);
        Bounds b = BoundsOf(PlayerStats.Instance.transform);
        return b.min.x >= r.xMin + d && b.max.x <= r.xMax - d && b.min.y >= r.yMin + d && b.max.y <= r.yMax - d;
    }

    // ─── 우편함 30 — 같은 방 · 출구 길 멈춤 · 반짝임 ────────────────────────────

    /// <summary>방 카메라가 없으면(숲 등) 예전처럼 true. 있으면 루와 솔의 발 위치가 같은 방일 때만 true.</summary>
    bool LuInSolRoom()
    {
        var rooms = VillageRoomCamera.Instance;
        if (rooms == null || PlayerStats.Instance == null) return true;
        int a = rooms.RoomOf(PlayerStats.Instance.transform.position), b = rooms.RoomOf(transform.position);
        return a < 0 || b < 0 || a == b;
    }

    /// <summary>S#14 를 아직 보지 않았는가(끊긴 인사는 못 본 것으로 친다).</summary>
    bool BeforeGreeting => !_hasGreeted || _greeting;

    float _turnUntil = -1f, _nextTurnAt = -1f;
    ClearSky.SimplePlayerController _turnLock;
    BoxCollider2D _exitStop;
    Rect _exitStopSpan;   // x 범위 · y = 멈춤 선(yMax)
    bool _exitStopTried;

    /// <summary>
    /// S#14 전에만 켜는 보이지 않는 멈춤 — extraTriggerAreas 의 아래 끝(= 출구 길 위쪽 끝) 바로 아래 얇은 정적 콜라이더(루에게만 · 실행 중 생성).
    /// x 범위는 트리거 범위 왼쪽 끝 ~ 솔의 방 왼쪽 경계(= 솔과 다른 방 쪽만). 세라는 transform 으로 걸어 이 벽에 막히지 않는다.
    /// Default 레이어 — 세라 시야 차단(obstacleMask)에 걸리지 않게.
    /// </summary>
    void BuildExitStop()
    {
        _exitStopTried = true;
        var rooms = VillageRoomCamera.Instance;
        if (rooms == null || extraTriggerAreas == null) return;
        Rect solRoom = rooms.RoomRectOf(transform.position);
        foreach (var a in extraTriggerAreas)
        {
            if (a == null) continue;
            Bounds b = a.bounds;
            float x0 = b.min.x, x1 = Mathf.Min(b.max.x, solRoom.width > 0f ? solRoom.xMin : b.max.x);
            if (x1 <= x0) continue;
            float stopY = b.min.y;
            var go = new GameObject("S#14 전 출구 길 멈춤 [Auto]");
            go.layer = 0;
            go.transform.position = new Vector3((x0 + x1) * 0.5f, stopY - 0.1f, 0f);
            _exitStop = go.AddComponent<BoxCollider2D>();
            _exitStop.size = new Vector2(x1 - x0, 0.2f);
            _exitStop.enabled = false;
            _exitStopSpan = Rect.MinMaxRect(x0, stopY - 0.2f, x1, stopY);
            Dbg.Log($"[솔] S#14 전 출구 길 멈춤 선 y {stopY:0.00} · x {x0:0.00}~{x1:0.00}");
            return;
        }
    }

    /// <summary>
    /// S#14 전, 루가 멈춤 선에 닿은 채 아래로 가려 하면(걷는 중 · 아래를 봄) 광장(솔) 쪽을 보고 「출구길_솔전_돌아봄_초」 서 있다가 조작권이 돌아온다.
    /// 연속은 「출구길_솔전_간격_초」 간격. 글자 · 소리 · 카메라 · 강제 이동 없음.
    /// </summary>
    void FixedUpdate()
    {
        if (extraTriggerAreas == null || extraTriggerAreas.Length == 0 || PlayerStats.Instance == null) return;
        if (VillageRoomCamera.Instance == null) return;
        if (!_exitStopTried) BuildExitStop();
        if (_exitStop == null) return;
        bool on = BeforeGreeting;
        if (_exitStop.enabled != on) _exitStop.enabled = on;
        if (!on || _turnUntil >= 0f || Time.time < _nextTurnAt) return;

        var lu = PlayerStats.Instance.transform;
        var rb = lu.GetComponent<Rigidbody2D>();
        Vector2 p = rb != null ? rb.position : (Vector2)lu.position;
        if (p.x < _exitStopSpan.xMin || p.x > _exitStopSpan.xMax || Mathf.Abs(p.y - _exitStopSpan.yMax) > 0.06f) return;
        var ctrl = lu.GetComponent<ClearSky.SimplePlayerController>();
        var anim = lu.GetComponent<Animator>();
        bool pushingDown = ctrl != null && ctrl.IsMoving && anim != null && anim.GetInteger("dir") == 0;
        if (pushingDown) StartCoroutine(TurnTowardSquare(lu));
    }

    IEnumerator TurnTowardSquare(Transform lu)
    {
        float hold = Mathf.Max(0f, MoveValues.Get("출구길_솔전_돌아봄_초", 0.8f));
        _turnUntil = Time.time + hold;
        _turnLock = YarnDialogue.LockPlayer();
        var rb = lu.GetComponent<Rigidbody2D>();
        if (rb != null) rb.linearVelocity = Vector2.zero;
        FaceToward(lu, transform.position);
        Dbg.Log($"[솔] S#14 전 출구 길 멈춤 — 광장 쪽을 봄 · 프레임 {Time.frameCount} · t={Time.time:0.000} · 루 ({lu.position.x:0.00}, {lu.position.y:0.00})");
        while (Time.time < _turnUntil) yield return null;
        YarnDialogue.UnlockPlayer(_turnLock);
        _turnLock = null;
        _turnUntil = -1f;
        _nextTurnAt = Time.time + Mathf.Max(0f, MoveValues.Get("출구길_솔전_간격_초", 1f) - hold);
    }

    SpriteRenderer _sparkle;
    bool _sparkleTried;

    /// <summary>
    /// S#14 전 · 루가 솔의 방 서쪽 이웃 방(C3)에 있는 동안, 두 방 사이 길 입구에서 그 방 쪽으로 「솔반짝임_입구에서」 들어온 바닥에
    /// 작은 흰 반짝임 하나(솔의 각설탕이 빛을 받는 느낌 · 임시 그림 = 코드 투명도 그라데이션 · 기존 Unlit 머티리얼).
    /// </summary>
    void UpdateSparkle()
    {
        var rooms = VillageRoomCamera.Instance;
        if (extraTriggerAreas == null || extraTriggerAreas.Length == 0 || rooms == null) return;
        // 우편함 41 — 사용자 결정 「반짝이는 거 없애」: 켜기 값 하나로 끈다(만드는 코드는 그대로 둔다).
        if (MoveValues.Get("솔반짝임_켜기", 0f) < 0.5f)
        {
            if (_sparkle != null && _sparkle.enabled) _sparkle.enabled = false;
            return;
        }
        if (!_sparkleTried)
        {
            _sparkleTried = true;
            Rect solRoom = rooms.RoomRectOf(transform.position);
            if (solRoom.width <= 0f) return;
            Vector2 west = new Vector2(solRoom.xMin - 1f, solRoom.center.y);
            if (!rooms.TryGetEntrance(west, transform.position, out Vector2 ent)) return;
            float inset = MoveValues.Get("솔반짝임_입구에서", 1f);
            var go = new GameObject("솔 반짝임 [Auto]");
            go.transform.position = new Vector3(ent.x - inset, ent.y, 0f);
            float size = MoveValues.Get("솔반짝임_크기", 0.6f);
            go.transform.localScale = new Vector3(size, size, 1f);
            _sparkle = go.AddComponent<SpriteRenderer>();
            _sparkle.sprite = VillageRoomCamera.SharedGlowSprite();
            var mat = VillageRoomCamera.SharedUnlitMaterial();
            if (mat != null) _sparkle.sharedMaterial = mat;
            _sparkle.sortingLayerID = 0;
            _sparkle.sortingOrder = Mathf.RoundToInt(MoveValues.Get("길입구빛_정렬순서", 1f));
            _sparkle.color = new Color(1f, 1f, 1f, 0f);
            _sparkle.enabled = false;
            Dbg.Log($"[솔] 반짝임 자리 ({go.transform.position.x:0.00}, {go.transform.position.y:0.00}) · 입구 ({ent.x:0.00}, {ent.y:0.00})");
        }
        if (_sparkle == null) return;
        bool show = BeforeGreeting && PlayerStats.Instance != null &&
                    rooms.RoomOf(PlayerStats.Instance.transform.position) == rooms.RoomOf(_sparkle.transform.position);
        if (_sparkle.enabled != show) _sparkle.enabled = show;
        if (!show) return;
        float lo = MoveValues.Get("솔반짝임_알파_최소", 0.25f), hi = MoveValues.Get("솔반짝임_알파_최대", 0.6f);
        float period = Mathf.Max(0.01f, MoveValues.Get("솔반짝임_주기_초", 1.6f));
        float k = 0.5f - 0.5f * Mathf.Cos(Time.time * Mathf.PI * 2f / period);
        _sparkle.color = new Color(1f, 1f, 1f, Mathf.Lerp(lo, hi, k));
    }

    void OnDestroy()
    {
        if (_sparkle != null) Destroy(_sparkle.gameObject);
        if (_exitStop != null) Destroy(_exitStop.gameObject);
        if (_turnLock != null) { YarnDialogue.UnlockPlayer(_turnLock); _turnLock = null; }
    }

    IEnumerator GreetRoutine(Transform lu)
    {
        _hasGreeted = true;
        _greeting   = true;

        // 루의 걸음이 멈추는 순간 카메라도 멈춘다(D 541). 루는 솔 쪽을 본다 — 솔은 처음부터 루를 보고 있었다.
        CameraDirector.Instance?.Hold();
        // 우편함 30 · 사용자 결정 2026-11-22 — 27 · 28번의 「솔의 방으로 미리 넘기기」(VillageRoomCamera.ShowRoomOf · ClearShowRoom ·
        // 첫 대사 기다림)는 부르지 않는다. 솔은 루와 같은 방에서만 말하므로(Update) 카메라는 루의 방 그대로다. 함수는 남겨 둔다.
        FaceToward(lu, transform.position);
        Dbg.Log($"[솔] S#14 발동(루 멈춤) — 프레임 {Time.frameCount} · t={Time.time:0.000}");
        Dbg.Log($"[솔] S#14 첫 대사 시작 — 프레임 {Time.frameCount} · t={Time.time:0.000}");
        // 우편함 32 · D-S#14 ※ · E-87-2 · F-3-7 — 루의 걸음이 멈추는(카메라가 멈추는) 이 프레임에 솔 조우 소리. 「안녕」이 뜨는 프레임에 끊는다.
        PlayEncounterSound();
        // 우편함 37 · 사용자 결정 2026-11-23 「루가 멈추면 바로 C4 방으로」 — 루가 C3 · C4 경계에서 멈춰 카메라가 다른 방(C3)에 있으면,
        //   이 프레임에 카메라를 솔의 방(C4) 자리로 「마을방_넘김_초」(0.3)에 걸쳐 옮긴다. 같은 방이면 아무것도 안 한다.
        //   방 한 칸이 화면 한 장이라 루가 경계에 서 있으면 C4 방 자리에서도 루가 화면 끝에 걸린다 — 루 그림이 다 보일 만큼(「S14_대화카메라_여유」)만 덜 옮긴다.
        S14MoveToSolRoom(lu);
        // 우편함 33: 「안녕」 대사창이 뜨는 프레임에 카메라를 살짝 아래로(루 · 솔이 대화창 위에 보이게). 대화가 끝나면 아래 Track() 이 방 자리로 되돌린다.
        _s14CamWaiting = true;
        DialogueLogRecorder.OnEntryAdded -= OnS14FirstLineCamera;
        DialogueLogRecorder.OnEntryAdded += OnS14FirstLineCamera;

        // 우편함 35 · D S#14 지문 「루는 걸음을 멈춘다. 파동이 느껴진다. … 먼저 말을 건다」 · 사용자 결정 (가) —
        //   멈춤 프레임부터 「S14_안녕전_틈_초」 기다린 뒤 「안녕」. 그동안 루는 잠긴 채 서 있고 대사창 · 자막 · 빛은 없다(소리만 울린다).
        //   기다리는 동안 세라가 와서 솔이 사라지면 지금의 끊김(아래 interrupted)과 같게 처리한다 — 대화를 열지 않는다.
        float gap = MoveValues.Get("S14_안녕전_틈_초", 1.0f);
        if (gap > 0f)
        {
            var gapLock = YarnDialogue.LockPlayer();
            float gapStart = Time.time;
            while (Time.time - gapStart < gap && !_hidden) yield return null;
            YarnDialogue.UnlockPlayer(gapLock);   // 바로 아래 PlayAndWait 가 같은 프레임에 다시 잠근다
            if (_hidden) _greeting = false;
            Dbg.Log($"[솔] S#14 「안녕」 앞 틈 끝 — {Time.time - gapStart:0.000}초 · 프레임 {Time.frameCount} · 끊김 {_hidden}");
        }

        if (_greeting) yield return YarnDialogue.PlayAndWait(autoGreetNode, true);

        if (_s14CamWaiting) { _s14CamWaiting = false; DialogueLogRecorder.OnEntryAdded -= OnS14FirstLineCamera; }
        if (_s14CamDown) { _s14CamDown = false; Dbg.Log($"[솔] S#14 대화 끝 — 카메라 방 자리로 — 프레임 {Time.frameCount} · t={Time.time:0.000}"); }

        StopEncounterSound("대화 끝");   // 「안녕」이 뜨지 않고 끝난 경우(끊긴 인사 등)의 안전장치 — 이미 끊겼으면 아무것도 안 한다
        bool interrupted = !_greeting;
        _greeting = false;
        // 우편함 37: 대화가 끝나면 돌아가는 방을 솔의 방(C4)으로 정한다 — 루가 경계에 서 있어도 C3 로 튕기지 않는다. 그다음은 평소 방 규칙.
        var roomsEnd = VillageRoomCamera.Instance;
        if (roomsEnd != null)
        {
            roomsEnd.SetCurrentRoomOf(transform.position);
        }
        CameraDirector.Instance?.Track();

        if (interrupted)
        {
            // 세라가 와서 솔이 사라졌다. 인사는 없었던 것으로 하고, 솔이 돌아오면 다시 발동한다.
            _hasGreeted = false;
            yield break;
        }
        GameState.hasMerchantMetAtSquare = true;
    }

    // ── 우편함 32 — S#14 솔 조우 소리(높이가 거의 같은 두 음이 살짝 어긋나 겹쳐 울리는 소리 · 사람이 만드는 파일 · 지금은 없음) ──
    //   파일: Assets/Sound/sol_wave_encounter.(wav|ogg) → AudioManager 의 sounds 에 이 이름으로 등록하면 그때부터 울린다. 없으면 조용히 건너뛴다.
    //   볼륨 = 값 「S14_솔조우소리_볼륨」(0.4) × 설정 효과음 볼륨. 끊을 때 페이드 없음. 파일이 「안녕」보다 먼저 끝나면 그대로 끝난다.
    public const string EncounterSfxName = "sol_wave_encounter";
    AudioSource _encounterSrc;
    bool _encounterWaiting;

    void PlayEncounterSound()
    {
        _encounterWaiting = true;
        DialogueLogRecorder.OnEntryAdded -= OnEncounterLine;
        DialogueLogRecorder.OnEntryAdded += OnEncounterLine;
        var am = AudioManager.Instance;
        if (am == null || !am.TryGetSound(EncounterSfxName, out var clip) || clip == null)
        {
            Dbg.Log($"[솔] S#14 조우 소리 재생 호출 — 프레임 {Time.frameCount} · t={Time.time:0.000} · '{EncounterSfxName}' 파일이 없어 건너뜀(임시 · 파일 대기)");
            return;
        }
        if (_encounterSrc == null)
        {
            _encounterSrc = gameObject.AddComponent<AudioSource>();
            _encounterSrc.playOnAwake = false;
            _encounterSrc.loop = false;
            _encounterSrc.spatialBlend = 0f;
        }
        float vol = MoveValues.Get("S14_솔조우소리_볼륨", 0.4f) * (SettingsManager.Instance?.sfxVolume ?? 1f) * AudioManager.MuffleFactor;
        _encounterSrc.clip = clip;
        _encounterSrc.volume = vol;
        _encounterSrc.Play();
        Dbg.Log($"[솔] S#14 조우 소리 재생 호출 — 프레임 {Time.frameCount} · t={Time.time:0.000} · '{EncounterSfxName}' · 볼륨 {vol:0.00} · 길이 {clip.length:0.00}초");
    }

    void OnEncounterLine() => StopEncounterSound("「안녕」 대사창");

    void StopEncounterSound(string why)
    {
        if (!_encounterWaiting) return;
        _encounterWaiting = false;
        DialogueLogRecorder.OnEntryAdded -= OnEncounterLine;
        bool wasPlaying = _encounterSrc != null && _encounterSrc.isPlaying;
        if (_encounterSrc != null) _encounterSrc.Stop();
        var es = DialogueLogRecorder.Entries;
        string line = es.Count > 0 ? es[es.Count - 1].speaker + ": " + es[es.Count - 1].text : "";
        Dbg.Log($"[솔] S#14 조우 소리 정지 — 프레임 {Time.frameCount} · t={Time.time:0.000} · {why} · 대사 「{line}」 · 재생 중이었음 {wasPlaying}");
    }

    // ── 우편함 33 — S#14 대화 중 카메라를 살짝 아래로 ──
    //   거리 = 값 「S14_대화카메라_아래_거리」(유닛) · 이동 시간 = 「마을방_넘김_초」(마을 방 넘김과 같은 값 · 0.3). 줌은 그대로.
    //   돌아올 때는 GreetRoutine 끝의 CameraDirector.Track() → 마을 방 카메라의 방 넘김 보간(같은 0.3초)으로 방 자리에 선다.
    bool _s14CamWaiting, _s14CamDown;

    /// <summary>
    /// 우편함 37 — S#14 멈춤 프레임. 카메라가 솔의 방이 아닌 방에 있으면 솔의 방 자리로 옮긴다(직선 · 「마을방_넘김_초」).
    /// 루 그림(좌우 · 위아래)이 화면 안에 「S14_대화카메라_여유」 남게 그 자리에서 필요한 만큼만 덜 옮긴다. 줌 그대로.
    /// 「안녕」부터는 35번 맞춤(S14CameraFit)이 이 자리에서 출발한다.
    /// </summary>
    void S14MoveToSolRoom(Transform lu)
    {
        var rooms = VillageRoomCamera.Instance; var cd = CameraDirector.Instance; var cam = Camera.main;
        if (rooms == null || cd == null || cam == null) return;
        Vector2 c0 = cam.transform.position;
        Rect solRoom = rooms.RoomRectOf(transform.position);
        if (solRoom.width <= 0f || rooms.RoomOf(c0) == rooms.RoomOf(transform.position)) return;
        float m = MoveValues.Get("S14_대화카메라_여유", 0.5f);
        float sec = Mathf.Max(0.01f, MoveValues.Get("마을방_넘김_초", 0.3f));
        float h = cam.orthographicSize, w = h * cam.aspect;
        Vector2 target = solRoom.center;
        Bounds bl = BoundsOf(lu);
        if (lu != null)
        {
            target.x = Mathf.Clamp(target.x, bl.max.x + m - w, bl.min.x - m + w);
            target.y = Mathf.Clamp(target.y, bl.max.y + m - h, bl.min.y - m + h);
        }
        float dist = Vector2.Distance(c0, target);
        if (dist < 0.0001f) return;
        cd.ScrollTo(target, dist / sec);
        Dbg.Log($"[솔] S#14 멈춤 — 카메라를 솔의 방 {rooms.RoomNameOf(transform.position)} 자리로 ({c0.x:0.00}, {c0.y:0.00}) → ({target.x:0.00}, {target.y:0.00}) · 방 가운데 ({solRoom.center.x:0.00}, {solRoom.center.y:0.00}) · 루 x {bl.min.x:0.00}~{bl.max.x:0.00} · {sec}초 · 프레임 {Time.frameCount} · t={Time.time:0.000}");
    }

    void OnS14FirstLineCamera()
    {
        _s14CamWaiting = false;
        DialogueLogRecorder.OnEntryAdded -= OnS14FirstLineCamera;
        if (CameraDirector.Instance == null || Camera.main == null || !_greeting) return;
        // 우편함 35: 33번의 고정 거리(「S14_대화카메라_아래_거리」 — 이제 안 씀 · 값은 남김) 대신, 실제 대화창 윗선 · 루 · 솔 그림 끝으로 그때그때 계산한다.
        StartCoroutine(S14CameraFit());
    }

    /// <summary>
    /// 우편함 35 — 「안녕」 대사창이 뜬 뒤, 실행 중 대화창(DialoguePanel)의 화면 위치와 루 · 솔 그림의 위 · 아래 · 좌 · 우 끝으로 카메라 목표를 정한다.
    /// 조건: 발끝이 대화창 윗선보다 「S14_대화카메라_여유」(0.5) 이상 위 · 머리끝이 화면 위 끝 안 · 좌우 끝 안(같은 여유). 지금 자리에서 필요한 만큼만 옮긴다.
    /// 다 못 맞추면 루만 맞춘다. 줌은 그대로 · 옮기는 시간 「마을방_넘김_초」(0.3).
    /// </summary>
    IEnumerator S14CameraFit()
    {
        var cd = CameraDirector.Instance; var cam = Camera.main;
        // 대화창이 켜지고 배치가 잡힐 때까지(최대 5프레임)
        RectTransform panel = null;
        for (int i = 0; i < 6 && panel == null; i++)
        {
            var go = GameObject.Find("DialoguePanel");
            if (go != null && go.activeInHierarchy) { Canvas.ForceUpdateCanvases(); panel = go.transform as RectTransform; }
            if (panel == null) yield return null;
        }
        if (cd == null || cam == null || !_greeting) yield break;

        float m = MoveValues.Get("S14_대화카메라_여유", 0.5f);
        float sec = Mathf.Max(0.01f, MoveValues.Get("마을방_넘김_초", 0.3f));
        float h = cam.orthographicSize, w = h * cam.aspect;
        Vector2 c0 = cam.transform.position;

        // 대화창 윗선 — 카메라 가운데에서 잰 높이(월드). 대화창이 화면(카메라 칸) 아래 끝보다 아래면 화면 아래 끝.
        float topOff = -h;
        if (panel != null)
        {
            var corners = new Vector3[4]; panel.GetWorldCorners(corners);
            var canvas = panel.GetComponentInParent<Canvas>(); var rc = canvas != null ? canvas.rootCanvas : null;
            Camera uiCam = rc != null && rc.renderMode != RenderMode.ScreenSpaceOverlay ? rc.worldCamera : null;
            float topPx = float.MinValue;
            foreach (var cn in corners) topPx = Mathf.Max(topPx, RectTransformUtility.WorldToScreenPoint(uiCam, cn).y);
            Rect pr = cam.pixelRect;
            float k = (topPx - pr.yMin) / Mathf.Max(1f, pr.height);   // 카메라 칸 아래 끝 0 · 위 끝 1
            topOff = Mathf.Max(-h, -h + 2f * h * k);
        }

        var lu = PlayerStats.Instance != null ? PlayerStats.Instance.transform : null;
        Bounds bl = BoundsOf(lu), bs = BoundsOf(transform);
        bool hasLu = lu != null;

        Vector2 Fit(bool luOnly)
        {
            float footMin = luOnly ? bl.min.y : Mathf.Min(bl.min.y, bs.min.y);
            float headMax = luOnly ? bl.max.y : Mathf.Max(bl.max.y, bs.max.y);
            float xMin = luOnly ? bl.min.x : Mathf.Min(bl.min.x, bs.min.x);
            float xMax = luOnly ? bl.max.x : Mathf.Max(bl.max.x, bs.max.x);
            float yHi = footMin - topOff - m;   // 카메라 y 가 이보다 낮아야 발끝이 윗선 위 m
            float yLo = headMax + m - h;        // 카메라 y 가 이보다 높아야 머리끝이 위 끝 안
            float xLo = xMax + m - w, xHi = xMin - m + w;
            float y = Mathf.Min(c0.y, yHi); if (y < yLo) y = float.NaN;
            float x = xLo <= xHi ? Mathf.Clamp(c0.x, xLo, xHi) : float.NaN;
            return new Vector2(x, y);
        }

        Vector2 target = hasLu ? Fit(false) : c0;
        bool luFirst = false;
        if (float.IsNaN(target.x) || float.IsNaN(target.y))
        {
            luFirst = true;
            var t2 = Fit(true);
            target = new Vector2(float.IsNaN(t2.x) ? c0.x : t2.x, float.IsNaN(t2.y) ? c0.y : t2.y);
        }
        float dist = Vector2.Distance(c0, target);
        if (dist > 0.0001f)
        {
            cd.ScrollTo(target, dist / sec);
            _s14CamDown = true;
        }
        Dbg.Log($"[솔] S#14 「안녕」 — 카메라 맞춤 ({c0.x:0.00}, {c0.y:0.00}) → ({target.x:0.00}, {target.y:0.00}) · 거리 {dist:0.00} · {sec}초 · 대화창 윗선 가운데에서 {topOff:0.00} · " +
                  $"루 x {bl.min.x:0.00}~{bl.max.x:0.00} y {bl.min.y:0.00}~{bl.max.y:0.00} · 솔 x {bs.min.x:0.00}~{bs.max.x:0.00} y {bs.min.y:0.00}~{bs.max.y:0.00} · 루만 맞춤 {luFirst} · 대화창 {(panel != null)} · 프레임 {Time.frameCount} · t={Time.time:0.000}");
    }

    static Bounds BoundsOf(Transform t)
    {
        if (t == null) return default;
        var sr = t.GetComponentInChildren<SpriteRenderer>();
        return sr != null ? sr.bounds : new Bounds(t.position + Vector3.up * 0.5f, new Vector3(0.6f, 1f, 0f));
    }

    // 우편함 27 — 세라 시야의 「같은 방만」 판정이 S#14 트리거 안을 예외로 두려고 묻는다.
    static readonly System.Collections.Generic.List<SolNPC> _all = new System.Collections.Generic.List<SolNPC>();
    void OnEnable()  { if (!_all.Contains(this)) _all.Add(this); }
    void OnDisable() { _all.Remove(this); }

    /// <summary>그 점이 어느 솔의 extraTriggerAreas(S#14 트리거) 안이면 true.</summary>
    public static bool AnyTriggerAreaContains(Vector2 p)
    {
        foreach (var s in _all)
        {
            if (s == null || s.extraTriggerAreas == null) continue;
            foreach (var a in s.extraTriggerAreas)
                if (a != null && a.enabled && a.gameObject.activeInHierarchy && a.OverlapPoint(p)) return true;
        }
        return false;
    }

    /// <summary>루(PlayerStats)의 발 위치가 extraTriggerAreas 중 하나 안이면 루의 콜라이더. 없으면 null.</summary>
    Collider2D LuInExtraArea()
    {
        if (extraTriggerAreas == null || extraTriggerAreas.Length == 0 || PlayerStats.Instance == null) return null;
        Vector2 p = PlayerStats.Instance.transform.position;
        foreach (var a in extraTriggerAreas)
            if (a != null && a.enabled && a.gameObject.activeInHierarchy && a.OverlapPoint(p))
                return PlayerStats.Instance.GetComponent<Collider2D>();
        return null;
    }

    bool SeraIsHere()
    {
        var patrol = SeraPatrol.Instance;
        if (patrol == null || !patrol.isActiveAndEnabled) return false;
        if (patrol.CurrentZone != null && patrol.CurrentZone.name == seraZoneName) return true;
        return seraVanishRadius > 0f &&
               Vector2.Distance(patrol.transform.position, transform.position) <= seraVanishRadius;
    }

    /// <summary>
    /// 순간적으로 자리에서 사라진다/돌아온다. 오브젝트를 끄지 않는다 — 이 컴포넌트가 계속 세라를 봐야 돌아올 수 있다.
    /// 소멸 연출(F-6-1 에셋)이 오면 여기서 재생한다.
    /// </summary>
    void SetHidden(bool hidden)
    {
        _hidden = hidden;

        if (hidden)
        {
            // 창을 즉시 닫는다. 확인창을 띄우지 않는다(F-7-3).
            //   단 마을 창일 때만 — 거래창은 숲 솔과 같이 쓴다. 2026-09-28: 전에는 마을 광장에 세라가 들어올 때마다
            //   숲에서 열어 둔 거래창(S#20)까지 닫혔다.
            if (SolTradeUI.Instance != null && SolTradeUI.Instance.CurrentMode == TradeMode.VillageBrowse)
                SolTradeUI.Instance.ForceClose();
            if (_greeting && YarnDialogue.IsRunning)
            {
                _greeting = false;
                YarnDialogue.Runner.Stop();
            }
        }

        if (_renderers != null) foreach (var r in _renderers) if (r != null) r.enabled = !hidden;
        if (_colliders != null) foreach (var c in _colliders) if (c != null) c.enabled = !hidden;
        if (_interactions != null) foreach (var b in _interactions) if (b != null) b.enabled = !hidden;

        Dbg.Log(hidden ? "[솔] 세라가 광장에 — 사라짐" : "[솔] 세라가 떠남 — 돌아옴");
    }

    /// <summary>0=아래 1=옆 2=위, 옆은 localScale.x 부호만 뒤집는다(양수가 왼쪽 — CLAUDE.md §11).</summary>
    static void FaceToward(Transform who, Vector2 target)
    {
        if (who == null) return;
        var anim = who.GetComponent<Animator>();
        Vector2 d = target - (Vector2)who.position;
        if (d.sqrMagnitude < 0.0001f) return;
        int dir = Mathf.Abs(d.x) >= Mathf.Abs(d.y) ? 1 : (d.y > 0f ? 2 : 0);
        Vector3 s = who.localScale;
        s.x = dir == 1 ? Mathf.Abs(s.x) * (d.x > 0f ? -1f : 1f) : Mathf.Abs(s.x);
        who.localScale = s;
        if (anim != null) { anim.SetInteger("dir", dir); anim.SetBool("isRun", false); }
    }

    /// <summary>빵 반죽 거래 시도 시 호출 (InteractionTrigger.onInteract에 연결)</summary>
    public void OnBreadDoughTradeAttempt()
    {
        if (YarnDialogue.IsRunning || _hidden) return;
        StartCoroutine(YarnDialogue.PlayAndWait(breadRejectNode, true));
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, autoTriggerRadius);
        Gizmos.color = new Color(1f, 0.6f, 0.4f);
        Gizmos.DrawWireSphere(transform.position, seraVanishRadius);
    }
}
