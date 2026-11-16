using System.Collections;
using UnityEngine;

/// <summary>
/// S#6 다락방 문 잠금.
/// - AtticKey 미보유 시 잠겨있다는 대사를 출력한다.
/// - AtticKey 보유 시 문 오브젝트를 비활성화하고 다락방으로 이동한다.
/// InteractionTrigger.onInteract UnityEvent 에 OnAtticDoorInteract() 를 연결하세요.
/// </summary>
public class LockedDoorInteraction : MonoBehaviour
{
    [Header("잠금 해제에 필요한 아이템 이름 (ItemData.itemName 과 일치해야 함)")]
    public string requiredItemName = "다락방 열쇠";

    [Header("잠겨있을 때 Yarn 노드 이름")]
    [Tooltip("D-4-1 집_복도_다락방문 — 「잠겨있네. 열쇠가 필요해」. 변환기 Objects.yarn 의 노드다.")]
    public string yarnNode_locked = "house_hallway_attic_door";

    [Header("잠긴 문고리 소리 (D-4-1 · E-74-2)")]
    [Tooltip("문고리를 돌려 보지만 잠겨서 돌아가지 않는 소리. 대사 앞에 낸다. 제한 시간 뒤에는 이 소리만 낸다.\n" +
             "세라 방 문과 같은 1종이며 S#06 현관 손잡이 소리와 섞지 않는다. AudioManager 등록 이름. 비우면 무음.")]
    public string sfxLockedKnobName = "locked_knob";

    [Header("문을 열 때 (S#09)")]
    [Tooltip("다락방 문을 열 때 인형화 변동. 데모 고정값 -1(C-2-2 · F-2-6 · E-71-2). 열쇠는 이때 인벤토리에서 사라진다.")]
    public float openCorruption = -1f;

    [Header("문 열릴 때 활성화할 오브젝트 (다락방 RoomTransfer 등)")]
    public GameObject[] objectsToEnable;

    [Header("문 열릴 때 비활성화할 오브젝트 (문 스프라이트, 이 콜라이더 등)")]
    public GameObject[] objectsToDisable;

    [Header("문 열린 후 플레이어가 이동할 다락방 위치")]
    public Transform targetLocation;

    private bool _unlocked = false;
    private bool _sealedByPressure = false;

    // ── 탈출 압박 중 잠금 (C-14-2-3) ────────────────────────────────────────
    void OnEnable()
    {
        HouseEscapePressureController.OnPressureBegan += SealForEscapePressure;
        HouseEscapePressureController.OnPressureEnded += ReleaseEscapePressureSeal;
    }

    void OnDisable()
    {
        HouseEscapePressureController.OnPressureBegan -= SealForEscapePressure;
        HouseEscapePressureController.OnPressureEnded -= ReleaseEscapePressureSeal;
    }

    /// <summary>
    /// 압박 발동과 동시에 다락방을 닫는다 (C-14-2-3).
    ///
    /// 되돌아갈 수 있게 두면 제한 시간 안에 이미 본 장면을 다시 지나는 경로가 생긴다.
    /// ⚠ <b>대사를 붙이지 않는다.</b> 잠겼다는 말도 하지 않고 그냥 열리지 않는다.
    /// </summary>
    void SealForEscapePressure()
    {
        if (_sealedByPressure) return;
        _sealedByPressure = true;   // 문 상호작용은 지금부터 막힌다(OnAtticDoorInteract)

        // ⚠ 2026-09-27: 압박은 S#11 라디오 끝에서 시작하는데, 그때 루는 **아직 다락방 안**이다.
        //   예전에는 여기서 곧바로 objectsToEnable(= `다락방` 방 전체)을 껐다. 상자에 붙은 S#11·S#12
        //   컷씬 코루틴이 같이 죽어 단검이 나오지 않고, 루는 빈 공간에서 조작이 잠긴 채 영원히 남았다.
        //   봉인의 목적은 「되돌아가지 못하게」다(C-14-2-3). 그래서 루가 그 영역을 벗어난 뒤에 닫는다.
        if (isActiveAndEnabled)
            _sealRoutine = StartCoroutine(SealWhenLuIsOutside());
        else
            ApplySeal();
    }

    Coroutine _sealRoutine;

    IEnumerator SealWhenLuIsOutside()
    {
        while (_sealedByPressure && LuIsInsideSealedArea())
            yield return null;
        _sealRoutine = null;
        if (_sealedByPressure) ApplySeal();
    }

    void ApplySeal()
    {
        // 열어 두었던 통로(다락방 RoomTransfer 등)를 닫고 문을 되돌린다.
        foreach (var obj in objectsToEnable)
            SetSealTarget(obj, false);
        foreach (var obj in objectsToDisable)
            if (obj != null) obj.SetActive(true);

        Dbg.Log("[탈출압박] 다락방 문 잠금 — 대사 없음 (C-14-2-3)");
    }

    // 봉인으로 끈 자식들 — 풀 때 이것만 되돌린다.
    readonly System.Collections.Generic.List<GameObject> _sealedChildren = new System.Collections.Generic.List<GameObject>();

    /// <summary>
    /// 봉인 대상 하나를 켜고 끈다. 이 문을 품은 루트(씬의 `다락방`)는 루트째 끄지 않는다 —
    /// 2026-11-01: 루트째 꺼서 복도의 다락방 문 그림 · 덮개까지 사라졌다(다락방에 다녀온 뒤 복도 왼끝에 벽도 문도 안 보임 · 사용자 직접 플레이).
    /// 문이 든 갈래만 남기고 나머지 자식(다락방 안)만 끈다. 되돌아가는 통로(계단 텔레포트)는 따로 목록에 있어 함께 꺼진다.
    /// </summary>
    void SetSealTarget(GameObject obj, bool active)
    {
        if (obj == null) return;
        if (obj.transform != transform && transform.IsChildOf(obj.transform))
        {
            if (!active)
            {
                foreach (Transform child in obj.transform)
                {
                    if (transform.IsChildOf(child) || !child.gameObject.activeSelf) continue;
                    child.gameObject.SetActive(false);
                    _sealedChildren.Add(child.gameObject);
                }
            }
            else
            {
                foreach (var go in _sealedChildren) if (go != null) go.SetActive(true);
                _sealedChildren.Clear();
                obj.SetActive(true);
            }
            return;
        }
        obj.SetActive(active);
    }

    /// <summary>
    /// 루가 봉인으로 꺼질 방 안에 있는가. 방의 범위는 그 안의 RoomTransfer.roomBound(카메라 경계)로 잰다.
    /// ⚠ 렌더러를 전부 합치면 안 된다 — `다락방` 밑에 아래층 계단까지 들어 있어 집 전체를 덮는다(2026-09-27 실측).
    /// </summary>
    bool LuIsInsideSealedArea()
    {
        var lu = PlayerStats.Instance != null
            ? PlayerStats.Instance.transform
            : Object.FindAnyObjectByType<ClearSky.SimplePlayerController>()?.transform;
        if (lu == null) return false;
        Vector2 p = lu.position;

        foreach (var obj in objectsToEnable)
        {
            if (obj == null || !obj.activeInHierarchy) continue;
            foreach (var room in obj.GetComponentsInChildren<RoomTransfer>())
            {
                if (room.roomBound == null) continue;
                var b = room.roomBound.bounds;
                b.Expand(1f);
                if (p.x >= b.min.x && p.x <= b.max.x && p.y >= b.min.y && p.y <= b.max.y) return true;
            }
        }
        return false;
    }

    /// <summary>압박이 풀리면(정문 통과) 잠금도 푼다. 실패 경로에서는 어차피 씬이 넘어간다.</summary>
    void ReleaseEscapePressureSeal()
    {
        if (!_sealedByPressure) return;
        _sealedByPressure = false;

        // 루가 아직 다락방에 있어 봉인이 미뤄진 채였다면 닫은 적이 없으니 되돌릴 것도 없다.
        if (_sealRoutine != null) { StopCoroutine(_sealRoutine); _sealRoutine = null; return; }

        if (!_unlocked) return;   // 애초에 열린 적이 없으면 되돌릴 것도 없다
        foreach (var obj in objectsToEnable)
            SetSealTarget(obj, true);
        foreach (var obj in objectsToDisable)
            if (obj != null) obj.SetActive(false);
    }

    /// <summary>InteractionTrigger.onInteract 에 연결.</summary>
    public void OnAtticDoorInteract()
    {
        // 압박 중에는 열리지 않는다. 잠긴 문고리 소리만 내고 대사를 붙이지 않는다 (C-14-2-3 · D-4-1).
        if (_sealedByPressure)
        {
            PlayLockedKnob();
            return;
        }
        if (_unlocked) return;

        var inv = InventoryManager.Instance
                  ?? Object.FindAnyObjectByType<InventoryManager>();
        if (inv == null) return;

        if (inv.HasItem(requiredItemName))
            UnlockAttic();
        else
        {
            // 소리가 먼저, 그 뒤에 대사(E-74-2). 반복 조사해도 같다.
            PlayLockedKnob();
            StartCoroutine(YarnDialogue.PlayIfExists(yarnNode_locked, lockPlayer: true));
        }
    }

    void PlayLockedKnob()
    {
        if (!string.IsNullOrEmpty(sfxLockedKnobName))
            AudioManager.Instance?.Play(sfxLockedKnobName);
    }

    /// <summary>다락방 열쇠를 쓴다 — 인벤토리에서 사라지고 인형화 -1. 별도 연출은 없다(D-S#09 · E-71-2).</summary>
    void ConsumeKey()
    {
        var inv = InventoryManager.Instance;
        if (inv != null)
        {
            ItemData key = null;
            foreach (var it in inv.inventoryItems)
                if (it != null && it.itemName == requiredItemName) { key = it; break; }
            if (key != null) inv.RemoveItem(key);
        }
        CorruptionManager.Instance?.AddCorruption(openCorruption);
        HouseClock.NoteAtticOpened();   // 1시간 판정 정지(C-14-2-4)
    }

    void UnlockAttic()
    {
        _unlocked = true;
        ConsumeKey();

        foreach (var obj in objectsToEnable)
            if (obj != null) obj.SetActive(true);

        foreach (var obj in objectsToDisable)
            if (obj != null) obj.SetActive(false);

        var trigger = GetComponent<InteractionTrigger>();
        if (trigger != null) trigger.enabled = false;

        InteractionManager.Instance?.SetCooldown(1.5f);

        if (AtticDoorCutscene.Instance != null)
        {
            Transform playerRef = GetPlayerTransform();
            Transform dest      = targetLocation;
            RoomTransfer room   = targetLocation != null
                                  ? targetLocation.GetComponentInParent<RoomTransfer>()
                                  : null;

            StartCoroutine(AtticDoorCutscene.Instance.PlayCutscene(() =>
            {
                if (playerRef != null && dest != null)
                    playerRef.position = dest.position;

                if (room != null)
                {
                    room.EnterRoom();
                    CameraFollow.Instance?.SetBound(room.roomBound, snap: true);
                }
                else
                {
                    CameraFollow.Instance?.SetBound(null, snap: true);
                }
            }));
        }
        else
        {
            if (targetLocation == null) return;
            Transform playerRef = GetPlayerTransform();
            if (playerRef == null) return;

            Transform dest = targetLocation;
            RoomTransfer room = targetLocation.GetComponentInParent<RoomTransfer>();

            TransitionManager.Instance?.DoTransition(() =>
            {
                playerRef.position = dest.position;
                if (room != null)
                {
                    room.EnterRoom();
                    CameraFollow.Instance?.SetBound(room.roomBound, snap: true);
                }
                else
                {
                    CameraFollow.Instance?.SetBound(null, snap: true);
                }
            });
        }
    }

    static Transform GetPlayerTransform()
    {
        if (PlayerStats.Instance != null) return PlayerStats.Instance.transform;
        var p = GameObject.FindGameObjectWithTag("Player");
        return p != null ? p.transform : null;
    }
}
