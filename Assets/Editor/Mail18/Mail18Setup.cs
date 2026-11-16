using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// 우편함 18 — 동선 표식 · 값 에셋을 만든다(한 번 돌리는 편집 도구). 좌표 · 값은 지금 코드 · 씬 값을 그대로 옮긴다.
/// 실행: Unity -batchmode -executeMethod Mail18Setup.Run · 결과 목록은 프로젝트 폴더 mail18_setup.txt.
/// </summary>
public static class Mail18Setup
{
    static readonly StringBuilder Out = new StringBuilder();
    static void L(string s) { Out.AppendLine(s); Debug.Log("[Mail18] " + s); }

    public static void Run()
    {
        Out.Clear();
        Home();
        Map();
        Values();
        File.WriteAllText("mail18_setup.txt", Out.ToString(), new UTF8Encoding(false));
    }

    static Transform Root(string sceneTag)
    {
        var existing = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                             .FirstOrDefault(t => t.parent == null && t.name == "동선");
        if (existing != null) return existing;
        var go = new GameObject("동선");
        go.transform.position = Vector3.zero;
        L($"[{sceneTag}] 부모 「동선」 만듦");
        return go.transform;
    }

    static void Mark(Transform root, string name, Vector2 pos, string note, bool vFirst = false)
    {
        var t = root.Find(name);
        if (t == null) { t = new GameObject(name).transform; t.SetParent(root, false); }
        t.position = new Vector3(pos.x, pos.y, 0f);
        var m = t.GetComponent<MoveMarker>();
        if (m == null) m = t.gameObject.AddComponent<MoveMarker>();
        m.verticalFirst = vFirst;
        m.note = note;
        L($"표식 {name} = ({pos.x:0.###}, {pos.y:0.###}) · {(vFirst ? "세로 먼저" : "가로 먼저")} · {note}");
    }

    /// <summary>원래 씬에 있던 자리 오브젝트에 표식 기능(이름 표시 · 세로 먼저)만 붙인다. 이름 · 자리는 그대로.</summary>
    static void Tag(Transform t, string note)
    {
        if (t == null) return;
        var m = t.GetComponent<MoveMarker>();
        if (m == null) m = t.gameObject.AddComponent<MoveMarker>();
        m.note = note;
        L($"기존 자리 {Path(t)} = ({t.position.x:0.###}, {t.position.y:0.###}) · 표식 기능만 붙임 · {note}");
    }

    static string Path(Transform t) => t.parent == null ? t.name : Path(t.parent) + "/" + t.name;

    static Transform FindGo(string name)
    {
        return Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(t => t.name == name);
    }

    static T One<T>() where T : Object => Object.FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault();

    static readonly Dictionary<string, (float v, string d)> Vals = new Dictionary<string, (float, string)>();
    static void V(string name, float v, string d) { Vals[name] = (v, d); }

    static void Home()
    {
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/Home.unity");
        var root = Root("Home");
        var nsm = One<NightSequenceManager>();
        var kc  = One<KitchenTriggerCutscene>();
        var be  = One<BadEndingDirector>();
        var fd  = One<FrontDoorInteraction>();
        var lu  = GameObject.FindWithTag("Player");

        var luDoor = FindGo("루 방 문");
        var front  = FindGo("현관문");
        L($"[Home] 루 방 문 {(luDoor != null ? (Vector2)luDoor.position : Vector2.zero)} · 현관문 {(front != null ? (Vector2)front.position : Vector2.zero)} · 루 {(lu != null ? (Vector2)lu.transform.position : Vector2.zero)}");

        // S#02
        Mark(root, NightSequenceManager.M_Hall,        nsm.seraHallPoint,        "S#02 발소리 — 세라가 모습 없이 서는 복도 자리(순간 이동)");
        Mark(root, NightSequenceManager.M_DoorOutside, nsm.seraDoorOutsidePoint, "S#02 문 바로 밖 — 문틈 대사 · 퇴장 때 지남");
        Mark(root, NightSequenceManager.M_Door,        new Vector2(nsm.seraDoorOutsidePoint.x, luDoor != null ? luDoor.position.y : nsm.seraDoorInsidePoint.y), "S#02 루의 방 문 자리 — 세라가 여기서 나타나고 여기서 사라진다(항목 7 · 문 오브젝트 y)");
        Mark(root, NightSequenceManager.M_DoorInside,  nsm.seraDoorInsidePoint,  "S#02 문 바로 안");
        Mark(root, NightSequenceManager.M_Window,      nsm.seraWindowPoint,      "S#02 창가 — 창문을 잠그는 자리");
        Mark(root, NightSequenceManager.M_HallExit,    nsm.seraHallExitPoint,    "S#02 퇴장 — 모습 없이 빛만 멀어지는 복도 끝");
        if (nsm.luBedPoint == null && lu != null)
            Mark(root, NightSequenceManager.M_LuBed, lu.transform.position, "S#02 루가 돌아가 서는 자리 = 깨어난 자리(씬의 루 시작 자리 · luBedPoint 비어 있음)");

        // S#04
        Mark(root, KitchenTriggerCutscene.M_FrontDoor, kc.seraFrontDoorPoint, "S#04B 초인종 · S#04H 외출 — 현관 앞");
        Mark(root, KitchenTriggerCutscene.M_Sink,      kc.seraSinkPoint,      "S#04F · G 싱크대 앞(등을 보이고 선다)");
        Mark(root, KitchenTriggerCutscene.M_Window,    kc.seraWindowPoint,    "S#04G 창가 — 루가 창문 폭 밖일 때 서는 자리(폭 안이면 루 옆 · 이 표식의 y 줄)");
        Tag(kc.seraDiningSpawn, "S#04 세라 식탁 자리(table) — 순간 이동 자리이자 걸어 돌아가는 자리");

        // S#13
        Tag(fd.yardSpawnPoint, "S#13 마당 — 현관문에서 걸어 나와 서는 자리(출발 = 이 자리 − yardWalkOut)");

        // BE#01
        Mark(root, BadEndingDirector.M_BE01c_Door,    new Vector2(be.seraEnterPoint.x, front != null ? front.position.y : be.seraEnterPoint.y), "BE#01-c 세라 귀가 — 현관문 자리에서 나타난다(항목 7 · 문 오브젝트 y)");
        Mark(root, BadEndingDirector.M_BE01c_Enter,   be.seraEnterPoint,   "BE#01-c 들어선 자리(전에는 여기서 나타났다)");
        Mark(root, BadEndingDirector.M_BE01c_Greet,   be.seraGreetPoint,   "BE#01-c 루에게 인사하는 자리");
        Mark(root, BadEndingDirector.M_BE01c_Kitchen, be.seraKitchenPoint, "BE#01-c 부엌(싱크대) — 저녁 준비");
        Mark(root, BadEndingDirector.M_BE01d_Sofa,    be.luLeaveSofaPoint, "BE#01-d 루가 소파에서 일어나 걷는 자리");
        Mark(root, BadEndingDirector.M_BE01d_Bed,     be.luBedLeavePoint,  "BE#01-d 침대 경로 — 루가 침대에서 걸어 나가는 자리");

        V("S02_세라_걸음_속도", nsm.seraWalkSpeed, "유닛/초 · S#02 세라 모든 걸음");
        V("S02_루_침대로_초", nsm.returnToBedDuration, "초 · S#02 루가 침대 자리로 돌아가는 시간(속도가 아니라 시간)");
        V("S02_손잡이뒤_루첫걸음_초", 0f, "초 · 손잡이 소리와 루 첫 걸음 사이(0 = 같은 프레임)");
        V("S02_세라_창가_멈춤_초", 1f, "초 · 창가에 선 뒤 딸깍까지");
        V("S02_딸깍뒤_멈춤_초", 0.7f, "초 · 딸깍 뒤 「위험해」까지");
        V("S02_세라_머리맡_멈춤_초", 0.5f, "초 · 머리맡에 선 뒤 이불 여미기까지");
        V("S02_세라퇴장_고정_초", 3f, "초 · 퇴장 뒤 카메라 고정");
        V("S04_세라_걸음_속도", kc.seraWalkSpeed, "유닛/초 · S#04 세라 모든 걸음(현관 · 싱크대 · 창가 · 식탁 · 루 앞)");
        V("S04H_루_떨리는걸음_배율", kc.tremblingSpeedMultiplier, "배 · S#04H 루 걸음과 걷기 그림 재생 속도에 함께 곱한다(항목 8)");
        V("S06_루_손잡이물러남_거리", fd.knobRecoilDistance, "유닛 · S#06 네 번째 손잡이 — 문에서 물러나는 거리");
        V("S06_루_손잡이물러남_초", 0.12f, "초 · 위 거리를 물러나는 시간");
        V("집_루_유의의자피함_거리", 0.25f, "유닛 · 유의 의자 2회째부터 — 물러서는 거리(D-4-1)");
        V("집_루_유의의자피함_초", 0.25f, "초 · 위 거리를 걷는 시간");
        V("집_루_유의의자피함뒤_초", 0.15f, "초 · 물러선 뒤 조작이 돌아오기까지");
        V("BE01_루_걸음_속도", be.walkSpeed, "유닛/초 · BE#01-d 루 걸음(소파 · 침대에서 일어나 걷기)");
        V("BE01a_루_물러남_거리", 0.25f, "유닛 · BE#01-a 열쇠를 돌리다 손을 떼며 물러나는 거리");
        V("BE01a_루_물러남_초", 0.12f, "초 · 위 거리를 물러나는 시간");
        V("BE01c_세라_걸음_속도", 1.2f, "유닛/초 · BE#01-c 세라 귀가 걸음(현관 → 인사 → 부엌)");

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        L("[Home] 저장");
    }

    static void Map()
    {
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/MapScene.unity");
        var root = Root("MapScene");
        var patrol = One<SeraPatrol>();
        if (patrol != null && patrol.zones != null)
        {
            int i = 0;
            foreach (var z in patrol.zones)
            {
                i++;
                if (z == null) continue;
                if (z.waypoints != null) foreach (var w in z.waypoints) Tag(w, $"마을 순찰 — 구역 {i} 「{(z.point != null ? z.point.name : "?")}」로 가는 경유점");
                Tag(z.point, $"마을 순찰 — 구역 {i} 점검 자리(체류 {z.dwellSeconds}초 · F-6 — 자리 · 시간은 이 명령에서 안 바꿈)");
            }
        }
        Mark(root, CompanionFollow.M_S17D_LeadEnd, new Vector2(-18.30f, -46.60f), "S#17D 쿠루가 앞장서 멈추는 자리(우편함 17 실측 — 루 (−18.30, −43.60) 일 때 3타일 앞)");
        Mark(root, CompanionFollow.M_S19D_Exit,    new Vector2(-31.13f, -44.22f), "S#19D 쿠루가 걸어 나가는 자리(우편함 17 실측 — 화면 밖에 나간 자리). 길을 따라 걷기는 명령 16");

        var vpc = One<VillagePatrolController>();
        var kr  = One<KuruReunionDirector>();
        var tbm = One<TutorialBattleManager>();
        var fb  = One<ForestBarrierDirector>();
        V("BE02_세라_다가옴_속도", vpc.approachWalkSpeed, "유닛/초 · BE#02-a 발각 뒤 세라가 루에게 다가오는 걸음");
        V("숲_쿠루_따라오기_속도", kr.followSpeed, "유닛/초 · S#16 합류 뒤 쿠루 따라오기(KuruReunionDirector.followSpeed 를 대신한다)");
        V("S17D_쿠루_앞장_속도", 2f, "유닛/초");
        V("S17D_쿠루_앞장멈춤_타일", 3f, "타일 · 멈춤 표식이 없을 때만 쓴다(루보다 진행 방향으로)");
        V("S17D_쿠루_따라오기복귀_타일", 1f, "타일 · 루가 이 안으로 오면 따라오기로(S#19D 도 같이)");
        V("S17D_쿠루_비켜서기_타일", 0.75f, "타일 · 쿠루가 루 바로 뒤 같은 줄이면 먼저 옆으로");
        V("S17D_쿠루_앞장상한_초", 8f, "초 · 멈춤 자리에 못 닿아도 대사를 이어가는 상한");
        V("S17D_쿠루_기다림상한_초", 8f, "초 · 조작 가능한 시간 동안 루가 안 오면 따라오기로(17번 안전장치 · S#19D 도 같이)");
        V("S19D_쿠루_퇴장_속도", 2f, "유닛/초");
        V("S19D_루_뒤따름_속도", 2.25f, "유닛/초 · 쿠루가 화면 밖에 나간 뒤 루 걸음");
        V("S19D_루_뒤따름_타일", 1.5f, "타일");
        V("S19D_쿠루_퇴장상한_초", 10f, "초 · 화면 밖에 못 나가도 루를 걷게 하는 상한");
        V("S19A_늑대_다가옴_속도", tbm.wolf2ApproachSpeed, "유닛/초 · S#19A 늑대 2 가 나무 사이에서 걸어 나온다");
        V("S19A_늑대_다가옴상한_초", 3f, "초 · 다가오는 시간 상한(그 전에 2.5 안이면 선다)");
        V("S21_쿠루_나서기_속도", fb.kuruStepInSpeed, "유닛/초 · S#21A 쿠루가 루 앞(결계 쪽)으로 나선다");
        V("S21_쿠루_걸어나감_속도", 2f, "유닛/초 · S#21 끝 쿠루가 걸어 떠난다(루는 평소 걸음)");
        V("S21C_쿠루_물러남_초", 0.35f, "초 · 결계에 밀려 쿠루가 물러나는 시간(거리는 kuruStepBack)");
        V("S21C_둘_물러남_초", 0.5f, "초 · 결계에 밀려 둘이 물러나는 시간(거리는 pairStepBack)");

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        L("[MapScene] 저장");
    }

    static void Values()
    {
        const string path = "Assets/Resources/동선값.asset";
        var asset = AssetDatabase.LoadAssetAtPath<MoveValues>(path);
        if (asset == null)
        {
            asset = ScriptableObject.CreateInstance<MoveValues>();
            AssetDatabase.CreateAsset(asset, path);
        }
        asset.값목록.Clear();
        foreach (var kv in Vals.OrderBy(k => Order(k.Key)).ThenBy(k => k.Key, System.StringComparer.Ordinal))
        {
            asset.값목록.Add(new MoveValues.Entry { 이름 = kv.Key, 값 = kv.Value.v, 설명 = kv.Value.d });
            L($"값 {kv.Key} = {kv.Value.v:0.###} · {kv.Value.d}");
        }
        EditorUtility.SetDirty(asset);
        AssetDatabase.SaveAssets();
        L($"값 에셋 {path} · {asset.값목록.Count}개");
    }

    static int Order(string n)
    {
        string[] order = { "S02", "S04_", "S04H", "S06", "집_", "BE01_", "BE01a", "BE01c", "BE02", "숲_", "S17D", "S19A", "S19D", "S21_", "S21C" };
        for (int i = 0; i < order.Length; i++) if (n.StartsWith(order[i])) return i;
        return 99;
    }
}
