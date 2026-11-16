using UnityEngine;

[DefaultExecutionOrder(1001)]
public class RoomMaskController : MonoBehaviour
{
    [Header("오버레이 색상")]
    [SerializeField] Color overlayColor = Color.black;
    [SerializeField] string overlaySortingLayer = "Default";
    [SerializeField] int overlaySortingOrder = 50;

    [Header("카메라")]
    [Tooltip("비워두면 CameraFollow → Camera.main 순으로 자동 감지")]
    [SerializeField] Camera targetCamera;

    [System.Serializable]
    public struct EventArea
    {
        public string name;
        [Tooltip("월드 좌표 사각형(x · y = 왼쪽 아래). 벽까지 넣는다.")]
        public Rect area;
    }

    [Header("지금 있는 곳만 보이게 (2026-10-31 이벤트 · 2026-11-02 평소에도 — 사용자 지시)")]
    [Tooltip("화면 중심(카메라가 보는 곳)이 든 구역 밖을 가린다(이벤트 · 평소 모두). RoomTransfer.roomBound 가 없는 구역(부엌 · 거실 · 복도)을 여기 적는다.\n" +
             "roomBound 가 있는 방(루의 방 · 다락방)은 그 경계를 그대로 쓴다. 화면 중심이 어느 구역에도 없으면(마당) 가리지 않는다.")]
    [SerializeField] EventArea[] eventAreas;

    public static RoomMaskController Instance { get; private set; }

    // 이벤트 중인가 — 컷씬이 BeginEvent/EndEvent 로 감싼다. 배드 엔딩은 BadEndingDirector.IsPlaying 으로 본다.
    //   씬이 바뀌면 0 으로 돌린다(코루틴이 씬과 함께 죽어 EndEvent 가 안 불린 경우).
    static int _eventDepth;
    public static void BeginEvent() => _eventDepth++;
    public static void EndEvent()   => _eventDepth = Mathf.Max(0, _eventDepth - 1);
    public static bool EventActive  => _eventDepth > 0 || BadEndingDirector.IsPlaying;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        _eventDepth = 0;
        UnityEngine.SceneManagement.SceneManager.sceneLoaded -= ResetOnSceneLoad;
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += ResetOnSceneLoad;
    }
    static void ResetOnSceneLoad(UnityEngine.SceneManagement.Scene s, UnityEngine.SceneManagement.LoadSceneMode m)
    {
        if (m == UnityEngine.SceneManagement.LoadSceneMode.Single) _eventDepth = 0;
    }

    /// <summary>지금 가리는 기준 사각형 이름 — 검증 드라이버용. 가리지 않으면 null.</summary>
    public string ActiveAreaName { get; private set; }

    Transform _top, _bottom, _left, _right;
    SpriteRenderer _topSR, _bottomSR, _leftSR, _rightSR;
    BoxCollider2D _currentRoomCol;
    bool _debugLogged;
    RoomTransfer[] _rooms;   // 이벤트 구역 마지막 후보 — 처음 쓸 때 한 번 모은다(이 컴포넌트는 씬 소속)

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        ResolveCamera();
        CreatePanels();
    }

    void Start()
    {
        ResolveCamera();
        if (RoomTransfer.CurrentRoom != null)
        {
            ApplyRoom(RoomTransfer.CurrentRoom);
            return;
        }
        var player = GameObject.FindWithTag("Player");
        if (player == null) return;
        var playerPos = player.transform.position;
        foreach (var room in FindObjectsByType<RoomTransfer>())
        {
            BoxCollider2D rb = room.roomBound;
            if (rb == null) continue;
            if (rb.bounds.Contains(playerPos)) { ApplyRoom(room); break; }
        }
    }

    void OnEnable()
    {
        RoomTransfer.OnRoomEntered += HandleRoomEntered;
        RoomTransfer.OnRoomExited  += HandleRoomExited;
    }

    void OnDisable()
    {
        RoomTransfer.OnRoomEntered -= HandleRoomEntered;
        RoomTransfer.OnRoomExited  -= HandleRoomExited;
    }

    void LateUpdate()
    {
        if (targetCamera == null)
        {
            ResolveCamera();
            if (targetCamera == null) { SetPanelsActive(false); ActiveAreaName = null; return; }
        }

        float halfH = targetCamera.orthographicSize;
        float halfW = halfH * targetCamera.aspect;
        Vector3 cam  = targetCamera.transform.position;
        float   z    = transform.position.z;
        Bounds  room;

        // 2026-11-02 사용자 지시: 평소에도 이벤트 때처럼 지금 있는 곳만 비춘다 — 화면 중심이 든 구역 밖을 언제나 가린다.
        //   (전에는 이벤트 중에만 이렇게 했고, 평소에는 방 경계가 있는 방 — 루의 방 · 다락방 — 안에서만 가렸다.)
        //   구역 = 지금 방 경계 → eventAreas(부엌 · 거실 / 복도) → 다른 방 경계. 어디에도 없으면(마당) 가리지 않는다.
        if (TryEventArea(out room, out string areaName))
        {
            ActiveAreaName = areaName;
        }
        else
        {
            if (_currentRoomCol == null) { SetPanelsActive(false); ActiveAreaName = null; return; }
            room = _currentRoomCol.bounds;

            // 카메라 중심이 방 bounds 밖 → 텔레포트 후 _currentRoomCol 미갱신, 마스킹 해제
            if (cam.x < room.min.x || cam.x > room.max.x || cam.y < room.min.y || cam.y > room.max.y)
            {
                _currentRoomCol = null;
                _debugLogged    = false;
                SetPanelsActive(false);
                ActiveAreaName  = null;
                return;
            }
            ActiveAreaName = _currentRoomCol.name;
        }

        float topOver   = Mathf.Max(0f, (cam.y + halfH) - room.max.y);
        float botOver   = Mathf.Max(0f, room.min.y - (cam.y - halfH));
        float leftOver  = Mathf.Max(0f, room.min.x - (cam.x - halfW));
        float rightOver = Mathf.Max(0f, (cam.x + halfW) - room.max.x);

        if (!_debugLogged)
        {
            _debugLogged = true;
            Debug.Log($"[RoomMask] col={ActiveAreaName} bounds={room} | cam={cam} orthoH={halfH} aspect={targetCamera.aspect:F2} | over T{topOver:F2} B{botOver:F2} L{leftOver:F2} R{rightOver:F2}");
        }

        float pW = halfW * 4f;
        float pH = halfH * 4f;

        SetPanel(_top,    topOver   > 0.001f, cam.x,                         room.max.y + topOver   * 0.5f, z, pW,             topOver   + 0.1f);
        SetPanel(_bottom, botOver   > 0.001f, cam.x,                         room.min.y - botOver   * 0.5f, z, pW,             botOver   + 0.1f);
        SetPanel(_left,   leftOver  > 0.001f, room.min.x - leftOver  * 0.5f, cam.y,                         z, leftOver  + 0.1f, pH);
        SetPanel(_right,  rightOver > 0.001f, room.max.x + rightOver * 0.5f, cam.y,                         z, rightOver + 0.1f, pH);
    }

    /// <summary>
    /// 이벤트 중 기준 구역 — 화면 중심이 든 곳. 지금 방(RoomTransfer.CurrentRoom)의 경계가 먼저,
    /// 다음은 <see cref="eventAreas"/>, 마지막은 다른 방의 roomBound. 어디에도 없으면 false(가리지 않는다).
    /// ⚠ 방 범위를 렌더러 합집합으로 재지 않는다(수동작업 5-3 — 다락방 밑 계단이 집 전체를 덮는다).
    /// </summary>
    bool TryEventArea(out Bounds area, out string areaName)
    {
        area = default; areaName = null;
        // 기준은 화면 중심(카메라가 보는 곳)이다. ⚠ 루 위치로 고르면 안 된다 — BE#02-c 는 루를 루의 방에 둔 채
        //   카메라만 식탁으로 옮겨, 루의 방만 남기고 식탁 화면을 전부 가렸다(2026-11-01 배치 실측).
        Vector2 p = targetCamera.transform.position;

        var cur = RoomTransfer.CurrentRoom;
        if (cur != null && cur.roomBound != null && Inside(cur.roomBound.bounds, p))
        { area = cur.roomBound.bounds; areaName = cur.roomBound.name; return true; }

        if (eventAreas != null)
            foreach (var a in eventAreas)
                if (a.area.Contains(p))
                {
                    area = new Bounds(a.area.center, a.area.size);
                    areaName = a.name;
                    return true;
                }

        if (_rooms == null) _rooms = FindObjectsByType<RoomTransfer>(FindObjectsInactive.Include);
        foreach (var room in _rooms)
        {
            if (room == null || room.roomBound == null || !room.roomBound.isActiveAndEnabled) continue;
            if (Inside(room.roomBound.bounds, p))
            { area = room.roomBound.bounds; areaName = room.roomBound.name; return true; }
        }
        return false;
    }

    /// <summary>
    /// 그 점이 든 구역 이름 — 켜진 방 경계(RoomTransfer.roomBound)가 먼저, 다음은 <see cref="eventAreas"/>. 어디에도 없으면(마당 · 씬에 이 컴포넌트가 없음) null.
    /// 조사 대상 고르기가 벽을 넘지 않게 쓴다(<see cref="InspectableObjectManager"/> · 2026-11-01 (2) 복도에서 냉장고가 잡혔다).
    /// </summary>
    public static string AreaAt(Vector2 p)
    {
        var m = Instance;
        if (m == null) return null;
        if (m._rooms == null) m._rooms = FindObjectsByType<RoomTransfer>(FindObjectsInactive.Include);
        foreach (var room in m._rooms)
        {
            if (room == null || room.roomBound == null || !room.roomBound.isActiveAndEnabled) continue;
            if (Inside(room.roomBound.bounds, p)) return room.roomBound.GetInstanceID().ToString();
        }
        if (m.eventAreas != null)
            foreach (var a in m.eventAreas)
                if (a.area.Contains(p)) return a.name;
        return null;
    }

    static bool Inside(Bounds b, Vector2 p) => p.x >= b.min.x && p.x <= b.max.x && p.y >= b.min.y && p.y <= b.max.y;

    void HandleRoomEntered(BoxCollider2D _)
    {
        if (RoomTransfer.CurrentRoom != null)
            ApplyRoom(RoomTransfer.CurrentRoom);
    }

    void HandleRoomExited()
    {
        _currentRoomCol = null;
        _debugLogged    = false;
        SetPanelsActive(false);
    }

    void ApplyRoom(RoomTransfer room)
    {
        if (room.roomBound != null) { _currentRoomCol = room.roomBound; return; }
        // roomBound 없음 → 이 방에서는 마스킹 안 함
    }

    void ResolveCamera()
    {
        if (targetCamera != null) return;

        if (CameraFollow.Instance != null)
            targetCamera = CameraFollow.Instance.GetComponent<Camera>();
        if (targetCamera != null) return;

        targetCamera = Camera.main;
        if (targetCamera != null) return;

        var cf = FindAnyObjectByType<CameraFollow>();
        if (cf != null) targetCamera = cf.GetComponent<Camera>();
        if (targetCamera != null) return;

        Debug.LogWarning("[RoomMaskController] 카메라를 찾지 못했습니다. Inspector에서 Target Camera를 직접 연결하세요.");
    }

    void CreatePanels()
    {
        _top    = MakePanel("_RoomMask_Top",    out _topSR);
        _bottom = MakePanel("_RoomMask_Bottom", out _bottomSR);
        _left   = MakePanel("_RoomMask_Left",   out _leftSR);
        _right  = MakePanel("_RoomMask_Right",  out _rightSR);
        SetPanelsActive(false);
    }

    Transform MakePanel(string panelName, out SpriteRenderer sr)
    {
        var go  = new GameObject(panelName);
        go.transform.SetParent(null);
        sr  = go.AddComponent<SpriteRenderer>();
        var tex = new Texture2D(1, 1);
        tex.SetPixel(0, 0, Color.white);
        tex.Apply();
        sr.sprite           = Sprite.Create(tex, new Rect(0, 0, 1, 1), Vector2.one * 0.5f, 1f);
        sr.color            = overlayColor;
        sr.sortingLayerName = overlaySortingLayer;
        sr.sortingOrder     = overlaySortingOrder;
        return go.transform;
    }

    void SetPanel(Transform t, bool active, float x, float y, float z, float w, float h)
    {
        if (t == null) return;
        t.gameObject.SetActive(active);
        if (!active) return;
        t.position   = new Vector3(x, y, z);
        t.localScale = new Vector3(w, h, 1f);
    }

    void SetPanelsActive(bool active)
    {
        if (_top)    _top.gameObject.SetActive(active);
        if (_bottom) _bottom.gameObject.SetActive(active);
        if (_left)   _left.gameObject.SetActive(active);
        if (_right)  _right.gameObject.SetActive(active);
    }
}
