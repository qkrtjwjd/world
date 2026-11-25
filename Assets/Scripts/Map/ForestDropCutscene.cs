using System.Linq;
using UnityEngine;

/// <summary>
/// 우편함 53 — 숲 전투 뒤 컷신(S#17D · S#17E · S#19D · S#19E) 동안에만 붉은 결정 · 검은 구슬 그림을 맵에 보여 준다.
/// 아이템은 지금처럼 전투 결과로 소지품에 바로 들어간다(<c>BattleTutorialDirector.ApplyEnemyResult</c> — 건드리지 않음).
/// 이 컴포넌트는 그림만 켰다 끈다: 노드가 시작되면 켜고, 정해진 루 대사가 뜨는 프레임(= 앞 대사창이 닫히는 프레임) 또는 노드가 끝나면 끈다.
/// 그림은 실행 중에만 만드는 오브젝트라 저장되지 않는다. 씬이 바뀌면 함께 사라진다.
/// 우편함 55 — 시작 훅을 없앴다. MapScene 맨 위 오브젝트 「숲 컷신 물건」 에 컴포넌트로 붙어 있어 MapScene 에서만 돈다.
/// </summary>
public class ForestDropCutscene : MonoBehaviour
{
    // ── 이름 붙인 값(우편함 53 · 초안값) ──
    public const string SceneName         = "MapScene";
    public const float  ItemWorldSize     = 0.5f;    // 16×16px = 반 칸(32px = 1칸)
    public const float  GroundLift        = 0.25f;   // 바닥 물건 중심 = 늑대 기준점에서 위로(그림 아래 끝이 바닥에 닿게)
    public const float  HandLift          = 1.0f;    // S#17E 결정 중심 = 루 발끝에서 위로 1칸(32px)
    public const int    GroundOrder       = 2;       // 바닥(숲 바닥 −3 · 길 0 · 장식 −1~0) 위 · 루(60) · 쿠루(100) 아래
    public const int    HandOrderAboveLu  = 1;       // 손 위 결정 = 루 정렬 + 1
    public const string OrbItemPath       = "Items/BlackOrb";
    public const string CrystalItemPath   = "Items/RedCrystal";
    public const string OrbDropSfxName    = "orb_drop_roll";   // S#17D 「구슬이 땅에 떨어져 구르는 소리」 — 파일 없음(임시 · 등록되면 울린다)

    // 노드 → (그림 · 루 손 위인가 · 늑대(step) · 이 글로 시작하는 대사가 뜨면 끈다 · 비어 있으면 노드 끝에 끈다)
    static readonly (string node, string item, bool onHand, int wolfStep, string hideAt, string label)[] Cuts =
    {
        (YarnNodes.Forest_Wolf_KillEnd,   OrbItemPath,     false, 0, "이걸 정화할 수 있다고요",      "S#17D 검은 구슬"),
        (YarnNodes.Forest_Wolf_PurifyEnd, CrystalItemPath, true,  0, "",                              "S#17E 붉은 결정"),
        (YarnNodes.Forest_Wolf2_KillEnd,  OrbItemPath,     false, 1, "네, 가요",                      "S#19D 검은 구슬"),
        (YarnNodes.Forest_Wolf2_SpareEnd, CrystalItemPath, false, 1, "…제가 정화를 다 할 수 있을까요", "S#19E 붉은 결정"),
    };

    SpriteRenderer _sr;
    int _active = -1;          // 켜진 Cuts 번호
    string _lastNode;
    Vector2? _wolfSpot;        // 전투 중 마지막으로 본 늑대 자리
    int _wolfSpotStep = -1;

    void Awake()
    {
        var go = new GameObject("결정 · 구슬 그림");
        go.transform.SetParent(transform, false);
        _sr = go.AddComponent<SpriteRenderer>();
        _sr.enabled = false;
        DialogueLogRecorder.OnEntryAdded += OnLine;
    }

    void OnDestroy() => DialogueLogRecorder.OnEntryAdded -= OnLine;

    void Update()
    {
        TrackWolf();

        var r = YarnDialogue.Runner;
        string node = r != null && r.IsDialogueRunning && r.Dialogue != null ? r.Dialogue.CurrentNode : null;
        if (node != _lastNode)
        {
            if (_active >= 0 && node != Cuts[_active].node) Hide("노드 끝 · " + (node ?? "대화 없음"));
            int i = System.Array.FindIndex(Cuts, c => c.node == node);
            if (i >= 0 && _active != i) Show(i);
            _lastNode = node;
        }
    }

    void LateUpdate()
    {
        if (_active < 0 || !Cuts[_active].onHand) return;
        var lu = LuPose.Lu;
        if (lu != null) _sr.transform.position = new Vector3(lu.position.x, lu.position.y + HandLift, 0f);
    }

    // 전투(턴제 · 액션) 동안 루에게서 가장 가까운 늑대 자리를 기억한다 — 죽거나 달아나 사라진 뒤에도 「늑대가 있던 자리」를 쓴다.
    void TrackWolf()
    {
        if (!BattleSystem.IsActive && !HackSlashCombatManager.IsActive) return;
        var lu = LuPose.Lu; if (lu == null) return;
        EnemyHealth best = null; float bd = float.MaxValue;
        foreach (var e in FindObjectsByType<EnemyHealth>(FindObjectsSortMode.None))
        {
            float d = Vector2.Distance(e.transform.position, lu.position);
            if (d < bd) { bd = d; best = e; }
        }
        if (best == null) return;
        _wolfSpot = best.transform.position;
        var t = best.GetComponent<TutorialEnemyTrigger>();
        _wolfSpotStep = t != null ? t.tutorialStep : -1;
    }

    Vector2 WolfSpot(int step)
    {
        if (_wolfSpot.HasValue && (_wolfSpotStep < 0 || _wolfSpotStep == step)) return _wolfSpot.Value;
        // 전투를 거치지 않은 경우(장면 다시 보기) — 필드 늑대(꺼져 있어도) 자리
        var t = Resources.FindObjectsOfTypeAll<TutorialEnemyTrigger>().FirstOrDefault(x => x.gameObject.scene.IsValid() && x.tutorialStep == step);
        return t != null ? (Vector2)t.transform.position : (Vector2)(LuPose.Lu != null ? LuPose.Lu.position : Vector3.zero);
    }

    // 우편함 57 — 필드 늑대(꺼져 있어도) 자리. 없으면 null. 다시 보기가 WolfSpot 에서 쓰는 자리와 같다.
    static Vector2? FieldWolfSpot(int step)
    {
        var t = Resources.FindObjectsOfTypeAll<TutorialEnemyTrigger>().FirstOrDefault(x => x.gameObject.scene.IsValid() && x.tutorialStep == step);
        return t != null ? (Vector2?)(Vector2)t.transform.position : null;
    }

    void Show(int i)
    {
        var c = Cuts[i];
        var item = Resources.Load<ItemData>(c.item);
        if (item == null || item.itemIcon == null) { Debug.LogWarning($"[결정구슬] 그림을 못 찾음 — Resources/{c.item}"); return; }
        _active = i;
        _sr.sprite = item.itemIcon;
        float s = ItemWorldSize / Mathf.Max(0.0001f, item.itemIcon.bounds.size.x);
        _sr.transform.localScale = new Vector3(s, s, 1f);

        if (c.onHand)
        {
            var luSr = LuRenderer();
            // 우편함 56 — 정렬 레이어는 루(Player)가 아니라 숲 바닥 물건과 같은 층으로. 숲 Global Light 2D 는 Player 층을 비추지 않아
            // 루 층에 두면 결정이 빛을 못 받아 새까맣게 그려졌다(실제 전투 뒤 색이 돌아온 화면에서 드러남). 순서(루 + 1) · 머티리얼 · 자리는 그대로.
            var litLayer = GroundLike();
            if (luSr != null) { _sr.sharedMaterial = luSr.sharedMaterial; _sr.sortingLayerID = litLayer != null ? litLayer.sortingLayerID : luSr.sortingLayerID; _sr.sortingOrder = luSr.sortingOrder + HandOrderAboveLu; }
            LateUpdate();
        }
        else
        {
            var ground = GroundLike();
            if (ground != null) { _sr.sharedMaterial = ground.sharedMaterial; _sr.sortingLayerID = ground.sortingLayerID; }
            _sr.sortingOrder = GroundOrder;
            // 우편함 57 — S#17D 는 실제 흐름에서도 다시 보기와 같은 「필드 늑대 1이 서 있던 자리」. 못 얻을 때만 예전 방식(TrackWolf).
            var p = c.node == YarnNodes.Forest_Wolf_KillEnd ? (FieldWolfSpot(c.wolfStep) ?? WolfSpot(c.wolfStep)) : WolfSpot(c.wolfStep);
            _sr.transform.position = new Vector3(p.x, p.y + GroundLift, 0f);
            if (c.item == OrbItemPath && c.node == YarnNodes.Forest_Wolf_KillEnd) PlayDropSound();
        }
        _sr.enabled = true;
        Dbg.Log($"[결정구슬] 켬 {c.label} — 프레임 {Time.frameCount} · 자리 ({_sr.transform.position.x:0.00}, {_sr.transform.position.y:0.00}) · 정렬 {SortingLayer.IDToName(_sr.sortingLayerID)}/{_sr.sortingOrder} · 머티리얼 {(_sr.sharedMaterial ? _sr.sharedMaterial.name : "-")}");
        _wolfSpot = null; _wolfSpotStep = -1;
    }

    void Hide(string why)
    {
        if (_active < 0) return;
        Dbg.Log($"[결정구슬] 끔 {Cuts[_active].label} — 프레임 {Time.frameCount} · {why}");
        _active = -1;
        _sr.enabled = false;
    }

    void OnLine()
    {
        if (_active < 0) return;
        var hideAt = Cuts[_active].hideAt;
        if (string.IsNullOrEmpty(hideAt)) return;
        var es = DialogueLogRecorder.Entries;
        if (es.Count == 0) return;
        var t = es[es.Count - 1].text;
        if (t != null && t.StartsWith(hideAt)) Hide($"「{hideAt}…」 대사가 뜸");
    }

    static SpriteRenderer LuRenderer()
    {
        var lu = LuPose.Lu; if (lu == null) return null;
        return lu.GetComponentsInChildren<SpriteRenderer>(true)
            .Where(s => !s.name.Contains("Shadow") && !s.name.Contains("그림자"))
            .OrderByDescending(s => s.sortingOrder).FirstOrDefault();
    }

    static SpriteRenderer GroundLike()
    {
        // 숲 바닥 물건과 같은 머티리얼 · 정렬 레이어
        var rock = GameObject.Find("숲/돌");
        return rock != null ? rock.GetComponent<SpriteRenderer>() : LuRenderer();
    }

    static void PlayDropSound()
    {
        var am = AudioManager.Instance;
        if (am != null && am.HasSound(OrbDropSfxName)) am.Play(OrbDropSfxName);
        else Dbg.Log($"[결정구슬] S#17D 구슬 구르는 소리 재생 호출 — '{OrbDropSfxName}' 파일이 없어 건너뜀(임시 · 파일 대기)");
    }
}
