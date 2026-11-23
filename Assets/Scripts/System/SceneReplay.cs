#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 장면 다시 보기 — 개발 전용(우편함 18 · 항목 9). 씬 번호를 골라 그 컷신부터 바로 시작한다.
/// 에디터와 개발 빌드(Development Build)에서만 컴파일된다 — 출시 빌드에는 이 코드가 없다.
///
/// 쓰는 법
///   · 에디터 메뉴 「무채색 낙원 ▸ 장면 다시 보기 ▸ S17D」(재생 중이 아니면 재생을 시작한 뒤 그 장면으로 간다)
///   · 원격 플레이 장치 요청 한 줄: <c>장면 S17D</c>
///   · 개발 빌드 실행 인자: <c>-장면 S17D</c>
/// 대사는 평소처럼 넘긴다. 앞 장면을 건너뛰고 상태만 맞추므로, 다시 보기는 움직임 · 연출 확인용이다(저장 · 진행 판정 확인용이 아니다).
/// </summary>
public static class SceneReplay
{
    public class Entry
    {
        public string Id, Scene, What;
        public Func<IEnumerator> Setup;
        public bool Night;   // 밤 장면(새 게임처럼 시작)
    }

    const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    const BindingFlags SF = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;

    static readonly string[] KitchenParts = { "S04A", "S04B", "S04C", "S04D", "S04E", "S04F", "S04G", "S04H" };
    static readonly string[] KitchenMethods = { "RunS4A_ThreePlates", "RunS4B_Doorbell", "RunS4C_Eavesdrop", "RunS4D_Note",
                                                "RunS4E_Marshmallow", "RunS4F_YardSugar", "RunS4G_Refuse", "RunS4H_Window" };

    static List<Entry> _entries;
    public static IReadOnlyList<Entry> Entries
    {
        get
        {
            if (_entries != null) return _entries;
            _entries = new List<Entry>
            {
                new Entry { Id = "S01", Scene = "Home", Night = true, What = "집 · 밤 처음부터(오프닝 독백 · 부엉이)", Setup = () => Nothing() },
                new Entry { Id = "S02", Scene = "Home", Night = true, What = "집 · 밤 — 부엉이 대사 뒤 창문에 닿은 것으로 하고 세라 개입부터", Setup = () => SkipToWindow() },
            };
            for (int i = 0; i < KitchenParts.Length; i++)
            {
                int k = i;
                _entries.Add(new Entry { Id = KitchenParts[k], Scene = "Home", What = $"집 · 아침 — {KitchenParts[k]} 부터 S#04H 까지", Setup = () => Kitchen(k) });
            }
            _entries.Add(new Entry { Id = "S06", Scene = "Home", What = "집 · 낮 — 세라 외출 뒤 현관 앞(손잡이는 E 로)", Setup = () => AfterBreakfast(new Vector2(-0.02f, -1.9f)) });
            // 우편함 43 — 다락방 문이 열린 뒤 · 루가 다락 상자 바로 앞에서 상자를 보고 선 상태(상자는 E 로).
            _entries.Add(new Entry { Id = "S10", Scene = "Home", What = "집 · 낮 — 다락방 안 상자 앞(상자는 E 로 · S#10~12)", Setup = () => AtticBox() });
            _entries.Add(new Entry { Id = "BE01", Scene = "Home", What = "집 · 낮 — 탈출 제한 시간을 1초로 줄여 BE#01 부터", Setup = () => BadEnding01() });
            _entries.Add(new Entry { Id = "S14", Scene = "MapScene", What = "마을 진입(순찰 1회차)", Setup = () => Nothing() });
            _entries.Add(new Entry { Id = "S16", Scene = "MapScene", What = "숲 — 쿠루 재회 앞(대사는 넘긴다)", Setup = () => ForestAt(new Vector2(-18.9f, -40.4f), join: false) });
            _entries.Add(new Entry { Id = "S17D", Scene = "MapScene", What = "숲 — 늑대 1 정화 뒤 마무리 노드(쿠루 앞장)", Setup = () => ForestNode(new Vector2(-18.3f, -43.6f), "Forest_Wolf_KillEnd") });
            // 우편함 45 — S19D · S19E 는 마무리 노드가 끝나면 실제 S#19 끝처럼 step 2 로 둔다(그래야 솔 재조우 S#20 이 열린다).
            _entries.Add(new Entry { Id = "S19D", Scene = "MapScene", What = "숲 — 늑대 2 처치 뒤 마무리 노드(쿠루 퇴장) · 끝나면 S#20 열림", Setup = () => ForestNode(new Vector2(-21.3f, -45.0f), "Forest_Wolf2_KillEnd", stepAfter: 2) });
            // 우편함 34 — 놓아주기(정화) 갈래 마무리 노드. S17D · S19D 와 같은 방식(필드 늑대 끄기 · 쿠루 합류 · 그 노드부터).
            _entries.Add(new Entry { Id = "S17E", Scene = "MapScene", What = "숲 — 늑대 1 쓰다듬기로 끝낸 뒤 마무리 노드(루 앞장 · 쿠루 0.8초 멈춤)", Setup = () => ForestNode(new Vector2(-18.3f, -43.6f), "Forest_Wolf_PurifyEnd") });
            _entries.Add(new Entry { Id = "S19E", Scene = "MapScene", What = "숲 — 늑대 2 놓아준 뒤 마무리 노드(쿠루 천천히 다가옴) · 끝나면 S#20 열림", Setup = () => ForestNode(new Vector2(-21.3f, -45.0f), "Forest_Wolf2_SpareEnd", stepAfter: 2) });
            _entries.Add(new Entry { Id = "S21", Scene = "MapScene", What = "숲 — S#20 끝난 뒤 솔 북쪽 길(결계는 걸어 들어가면 발동)", Setup = () => Barrier() });
            return _entries;
        }
    }

    public static bool Busy { get; private set; }
    public static string Status { get; private set; } = "";

    public static Entry Find(string id)
    {
        foreach (var e in Entries) if (string.Equals(e.Id, id, StringComparison.OrdinalIgnoreCase)) return e;
        return null;
    }

    /// <summary>그 장면부터 시작한다. 재생 중이어야 한다. 모르는 번호면 false.</summary>
    public static bool Play(string id)
    {
        var e = Find(id);
        if (e == null)
        {
            Status = $"모르는 장면 '{id}' — " + string.Join(" · ", Ids());
            Debug.LogWarning("[SceneReplay] " + Status);
            return false;
        }
        Busy = true;
        Status = $"{e.Id} 준비 중";
        SceneReplayRunner.Run(Go(e));
        return true;
    }

    public static IEnumerable<string> Ids() { foreach (var e in Entries) yield return e.Id; }

    static IEnumerator Go(Entry e)
    {
        Debug.Log($"[SceneReplay] {e.Id} — {e.What}");
        Time.timeScale = 1f;
        GameState.ResetForNewGame();
        if (!e.Night)
        {
            GameState.isNightSequenceWatched = true;
            if (e.Id.StartsWith("S04")) GameState.isBreakfastWatched = true;   // 자동 시작을 막고 아래에서 그 부분부터 돌린다
        }
        PlayerInputLock.Instance?.ForceUnlock();
        SceneManager.LoadScene(e.Scene);
        yield return null;
        yield return null;
        // 씬 Start 들이 돌 시간을 준다.
        float until = Time.realtimeSinceStartup + 1.0f;
        while (Time.realtimeSinceStartup < until) yield return null;
        IEnumerator setup = null;
        try { setup = e.Setup(); }
        catch (Exception ex) { Fail(e, ex); yield break; }
        while (true)
        {
            object cur;
            try { if (!setup.MoveNext()) break; cur = setup.Current; }
            catch (Exception ex) { Fail(e, ex); yield break; }
            yield return cur;
        }
        Status = $"{e.Id} 시작함";
        Busy = false;
    }

    static void Fail(Entry e, Exception ex)
    {
        Status = $"{e.Id} 실패 — {ex.GetType().Name}: {ex.Message}";
        Debug.LogError("[SceneReplay] " + Status);
        Busy = false;
    }

    // ── 장면별 준비 ─────────────────────────────

    static IEnumerator Nothing() { yield break; }

    static IEnumerator SkipToWindow()
    {
        var night = UnityEngine.Object.FindAnyObjectByType<NightSequenceManager>();
        if (night == null) throw new Exception("NightSequenceManager 없음");
        // 부엉이 대사가 끝나 조작이 풀리는 순간 창문에 닿은 것으로 한다(대사는 평소처럼 넘긴다).
        while (PlayerInputLock.Instance != null && (PlayerInputLock.Instance.IsLocked || YarnDialogue.IsRunning)) yield return null;
        night.OnWindowReached();
    }

    static void PlaceLu(Vector2 p)
    {
        var lu = PlayerStats.Instance != null ? PlayerStats.Instance.transform : GameObject.FindWithTag("Player")?.transform;
        if (lu == null) throw new Exception("루 없음");
        lu.position = new Vector3(p.x, p.y, lu.position.z);
        var rb = lu.GetComponent<Rigidbody2D>();
        if (rb != null) { rb.position = p; rb.linearVelocity = Vector2.zero; }
        Physics2D.SyncTransforms();
        CameraFollow.Instance?.SnapCameraToFollow();
    }

    static IEnumerator Kitchen(int from)
    {
        var kc = KitchenTriggerCutscene.Instance;
        if (kc == null) throw new Exception("KitchenTriggerCutscene 없음");
        kc.TeleportToDiningTable();
        if (kc.diningPlates != null) kc.diningPlates.Show(true);
        ObjectiveManager.Instance?.HideHUD();
        var ctrl = YarnDialogue.LockPlayer();
        RoomMaskController.BeginEvent();
        for (int i = from; i < KitchenMethods.Length; i++)
        {
            var m = typeof(KitchenTriggerCutscene).GetMethod(KitchenMethods[i], F);
            if (m == null) throw new Exception(KitchenMethods[i] + " 없음");
            Status = $"{KitchenParts[i]} 재생 중";
            yield return kc.StartCoroutine((IEnumerator)m.Invoke(kc, null));
        }
        RoomMaskController.EndEvent();
        YarnDialogue.UnlockPlayer(ctrl);
        GameState.isSeraOut = true;
    }

    static IEnumerator AfterBreakfast(Vector2 luAt)
    {
        GameState.isBreakfastWatched = true;
        GameState.isSeraOut = true;
        GameState.isYardSugarSeen = true;
        var kc = KitchenTriggerCutscene.Instance;
        if (kc != null && kc.seraAnimator != null) kc.seraAnimator.gameObject.SetActive(false);
        if (kc != null && kc.breakfastAreaBlocker != null) kc.breakfastAreaBlocker.SetActive(false);
        RoomTransfer.CurrentRoom?.ExitRoom();
        CameraFollow.Instance?.SetBound(null, snap: true);
        PlaceLu(luAt);
        yield break;
    }

    /// <summary>
    /// 우편함 43 — S#10 직전. 다락방 문을 연 뒤의 상태만 맞춘다(열쇠를 쓰는 인형화 · 열쇠 소모 · 문 연출은 건너뛴다).
    /// 루는 상자 오른쪽 바로 앞에 서서 왼쪽(상자)을 본다. 상자 상호작용은 시작하지 않는다.
    /// </summary>
    static IEnumerator AtticBox()
    {
        yield return AfterBreakfast(new Vector2(-0.02f, -1.9f));
        GameState.isAtticKeyFound = true;

        LockedDoorInteraction door = null;
        foreach (var d in UnityEngine.Object.FindObjectsByType<LockedDoorInteraction>(FindObjectsInactive.Include))
            if (d.targetLocation != null) { door = d; break; }
        if (door == null) throw new Exception("다락방 문(LockedDoorInteraction) 없음");
        // UnlockAttic 의 상태 부분만 — ConsumeKey(열쇠 · 인형화)와 문 연출은 하지 않는다.
        typeof(LockedDoorInteraction).GetField("_unlocked", F)?.SetValue(door, true);
        if (door.objectsToEnable != null) foreach (var o in door.objectsToEnable) if (o != null) o.SetActive(true);
        if (door.objectsToDisable != null) foreach (var o in door.objectsToDisable) if (o != null) o.SetActive(false);
        var doorTrigger = door.GetComponent<InteractionTrigger>();
        if (doorTrigger != null) doorTrigger.enabled = false;
        HouseClock.NoteAtticOpened();
        yield return null;

        var box = UnityEngine.Object.FindAnyObjectByType<AtticBoxInteraction>(FindObjectsInactive.Include);
        if (box == null) throw new Exception("다락 상자(AtticBoxInteraction) 없음");
        if (!box.gameObject.activeInHierarchy) throw new Exception("다락 상자가 꺼져 있음");
        Bounds b = default; bool has = false;
        foreach (var c in box.GetComponents<Collider2D>())
            if (!c.isTrigger) { b = c.bounds; has = true; break; }
        if (!has) foreach (var c in box.GetComponents<Collider2D>()) { b = c.bounds; has = true; break; }
        if (!has) b = new Bounds(box.transform.position, Vector3.zero);
        // 상자는 다락 왼쪽 아래 구석(아래 · 왼쪽 벽에 붙음)이라 오른쪽에서 다가간다.
        // 루 발밑 = 상자 오른쪽 끝에서 루 반폭(콜라이더 0.56/2) + 틈만큼 오른쪽 · 루 몸 가운데가 상자 가운데 높이.
        float gap = 0.04f, luHalfWidth = 0.28f, luHalfHeight = 0.215f;
        var stand = new Vector2(b.max.x + luHalfWidth + gap, b.center.y - luHalfHeight);

        var room = door.targetLocation.GetComponentInParent<RoomTransfer>();
        PlaceLu(stand);
        if (room != null)
        {
            room.EnterRoom();
            CameraFollow.Instance?.SetBound(room.roomBound, snap: true);
        }
        FaceLeft();
        var cut = UnityEngine.Object.FindAnyObjectByType<AtticDoorCutscene>();
        if (cut != null) ObjectiveManager.Instance?.ShowObjective(cut.objectiveHeader, cut.objectiveBody);
        Debug.Log($"[SceneReplay] S10 — 상자 {box.name} 경계 {b.min}~{b.max} · 루 {stand} · 방 {(room != null ? room.name : "-")}");
        yield return null;
    }

    /// <summary>루가 왼쪽을 보게 한다(SimplePlayerController 의 방향 1 · 애니메이터 dir 1 · scale.x 양수 = 왼쪽).</summary>
    static void FaceLeft()
    {
        var lu = PlayerStats.Instance != null ? PlayerStats.Instance.gameObject : GameObject.FindWithTag("Player");
        if (lu == null) return;
        var ctrl = lu.GetComponent<ClearSky.SimplePlayerController>();
        if (ctrl != null) typeof(ClearSky.SimplePlayerController).GetField("_dir", F)?.SetValue(ctrl, 1);
        var anim = lu.GetComponent<Animator>();
        if (anim != null) anim.SetInteger("dir", 1);
        var s = lu.transform.localScale; s.x = Mathf.Abs(s.x); lu.transform.localScale = s;
    }

    static IEnumerator BadEnding01()
    {
        yield return AfterBreakfast(new Vector2(-0.02f, -1.9f));
        HouseEscapePressureController.Begin(true);
        var c = typeof(HouseEscapePressureController).GetField("_instance", SF)?.GetValue(null) as HouseEscapePressureController;
        if (c != null) c.timeLimit = 1f;
    }

    static IEnumerator ForestAt(Vector2 luAt, bool join, Vector2? kuruAt = null)
    {
        PlaceLu(luAt);
        if (!join) yield break;
        var kuruDir = UnityEngine.Object.FindAnyObjectByType<KuruReunionDirector>();
        if (kuruDir == null) throw new Exception("KuruReunionDirector 없음");
        GameState.isKuruJoined = true;
        typeof(KuruReunionDirector).GetMethod("BeginFollowing", F)?.Invoke(kuruDir, null);
        var kuru = kuruDir.GetComponent<CompanionFollow>();
        yield return null;
        if (kuru != null) kuru.TeleportTo(kuruAt ?? luAt + new Vector2(0f, 0.85f));
        var entrance = UnityEngine.Object.FindAnyObjectByType<ForestEntranceDirector>();
        CameraDirector.Instance?.Track(entrance != null ? entrance.forwardOffset : Vector2.zero);
        yield return null;
    }

    static IEnumerator ForestNode(Vector2 luAt, string node, int stepAfter = -1)
    {
        // 필드의 늑대가 루를 보고 전투를 걸지 않게 끈다(노드만 본다).
        foreach (var n in new[] { "Enemy", "Enemy (1)" }) { var go = GameObject.Find(n); if (go != null) go.SetActive(false); }
        yield return ForestAt(luAt, join: true);
        float until = Time.realtimeSinceStartup + 1f;
        while (Time.realtimeSinceStartup < until) yield return null;
        if (stepAfter < 0) SceneReplayRunner.Run(YarnDialogue.PlayAndWait(node, lockPlayer: true));
        else SceneReplayRunner.Run(NodeThenStep(node, stepAfter));
    }

    /// <summary>우편함 45 — 마무리 노드가 끝나면 실제 전투 흐름(TutorialBattleManager.Battle2Flow 끝)처럼 진행 단계를 올린다.</summary>
    static IEnumerator NodeThenStep(string node, int step)
    {
        yield return YarnDialogue.PlayAndWait(node, lockPlayer: true);
        GameState.tutorialBattleStep = step;
        Debug.Log($"[SceneReplay] {node} 끝 — tutorialBattleStep {step}");
    }

    // 우편함 45 — 장면 S21 시작 자리(S#20 이 끝난 뒤 솔 북쪽 길).
    //   결계(−23.26, −56.49)에서 루 5.92 · 쿠루 6.75 — 발동 거리 3.5 · 황금색 스침 거리 5.5 밖이다.
    //   솔(−26.16, −53.16)은 결계에서 4.41 이라 솔과 결계 사이는 전부 5.5 안 → 솔 북쪽(다가오던 길)에 세운다.
    //   결계까지는 원격 `이동 -25.3 -54.5`(발동 거리 안 · 결계 북쪽 돌 왼쪽).
    static readonly Vector2 S21_LuStart   = new Vector2(-24.5f, -50.7f);
    static readonly Vector2 S21_KuruStart = new Vector2(-24.5f, -49.85f);

    /// <summary>
    /// 우편함 45 — S#20(솔 재조우)이 끝난 직후의 상태. ForcePlay 를 부르지 않는다 —
    /// 걸어서 결계에 다가가면 ForestBarrierDirector.Update 가 실제 플레이와 같은 조건으로 연다.
    /// 쿠루 합류 · S#17 · S#19 끝(step 2) · 솔 재조우 끝(isForestSolMet) · 필드 늑대(S#17A · S#19A 트리거 포함) 끔 · 열린 대사 없음.
    /// </summary>
    static IEnumerator Barrier()
    {
        foreach (var n in new[] { "Enemy", "Enemy (1)" }) { var go = GameObject.Find(n); if (go != null) go.SetActive(false); }
        GameState.tutorialBattleStep = 2;
        GameState.isForestSolMet = true;
        yield return ForestAt(S21_LuStart, join: true, kuruAt: S21_KuruStart);
        var fb = UnityEngine.Object.FindAnyObjectByType<ForestBarrierDirector>();
        if (fb == null) throw new Exception("ForestBarrierDirector 없음");
        if (YarnDialogue.IsRunning) throw new Exception("열린 대사가 있음");
    }

    /// <summary>개발 빌드 실행 인자 <c>-장면 S17D</c>. 타이틀이 뜬 뒤 그 장면으로 간다.</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void FromCommandLine()
    {
        string id = null;
#if UNITY_EDITOR
        id = UnityEditor.SessionState.GetString("SceneReplay.Pending", "");
        UnityEditor.SessionState.EraseString("SceneReplay.Pending");
#endif
        if (string.IsNullOrEmpty(id))
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == "-장면" || args[i] == "-scene") { id = args[i + 1]; break; }
        }
        if (!string.IsNullOrEmpty(id)) Play(id);
    }
}
#endif
