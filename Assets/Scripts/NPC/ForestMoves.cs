using System.Collections;
using UnityEngine;

/// <summary>
/// 우편함 22 — 숲 구간 인물의 방향 · 한 걸음 · 박자(yarn 명령). 그림이 필요 없는 것만 한다.
/// 값은 동선값.asset(없으면 아래 원래 값) · 동선표.md. 이 컴포넌트는 씬에 붙이지 않는다(정적 yarn 명령만 쓴다).
/// </summary>
public class ForestMoves : MonoBehaviour
{
    static Transform Lu => PlayerStats.Instance != null ? PlayerStats.Instance.transform : GameObject.FindWithTag("Player")?.transform;
    static CompanionFollow Kuru => FindAnyObjectByType<CompanionFollow>();

    /// <summary>가장 가까운 늑대(EnemyHealth) — 꺼진 것도 본다(정화 뒤 사라진 자리).</summary>
    static Transform NearestWolf(Vector2 from)
    {
        Transform best = null; float bd = float.MaxValue;
        foreach (var e in FindObjectsByType<EnemyHealth>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            float d = Vector2.Distance(from, e.transform.position);
            if (d < bd) { bd = d; best = e.transform; }
        }
        return best;
    }

    /// <summary>
    /// <c>&lt;&lt;lu_step_toward_wolf&gt;&gt;</c> — S#17A 「배고픈가 봐요.」 뒤. 루가 늑대 쪽(큰 축 한 방향)으로 한 걸음 걷는다(걷기 그림).
    /// 걸음이 끝나야 다음 대사가 나온다.
    /// </summary>
    [Yarn.Unity.YarnCommand("lu_step_toward_wolf")]
    public static IEnumerator LuStepTowardWolf()
    {
        var lu = Lu; if (lu == null) yield break;
        var wolf = NearestWolf(lu.position);
        if (wolf == null) { Debug.LogWarning("[YarnCommand:lu_step_toward_wolf] 늑대가 없어 건너뜁니다."); yield break; }
        Vector2 d = (Vector2)wolf.position - (Vector2)lu.position;
        Vector2 axis = Mathf.Abs(d.x) >= Mathf.Abs(d.y) ? new Vector2(Mathf.Sign(d.x), 0f) : new Vector2(0f, Mathf.Sign(d.y));
        float dist = MoveValues.Get("S17A_루_한발_거리", 1.0f);
        float speed = MoveValues.Get("S17A_루_한발_속도", 2.25f);
        yield return WalkStraight(lu, axis, dist, speed, faceDir: axis);
        Dbg.Log($"[ForestMoves] S#17A 루 한 발 — {dist} · {speed}/초 · 늑대 쪽 {axis} · 루 {(Vector2)lu.position}");
    }

    /// <summary>한 축으로 걷는다(걷기 그림 · 1px 그리기 맞춤). faceDir 쪽을 본다.</summary>
    static IEnumerator WalkStraight(Transform who, Vector2 axis, float dist, float speed, Vector2 faceDir)
    {
        var rb = who.GetComponent<Rigidbody2D>();
        var anim = who.GetComponentInChildren<Animator>();
        LuPose.Face(who, faceDir);
        if (anim != null) anim.SetBool("isRun", true);
        PixelSnap.Begin(who);
        Vector2 start = rb != null ? rb.position : (Vector2)who.position, end = start + axis * dist, p = start;
        while (who != null && (p - end).sqrMagnitude > 0.000001f)
        {
            p = Vector2.MoveTowards(p, end, Mathf.Max(0.01f, speed) * Time.fixedDeltaTime);
            if (rb != null) { rb.position = p; rb.linearVelocity = Vector2.zero; }
            who.position = new Vector3(p.x, p.y, who.position.z);
            yield return new WaitForFixedUpdate();
        }
        PixelSnap.End(who);
        if (anim != null) anim.SetBool("isRun", false);
    }

    /// <summary><c>&lt;&lt;kuru_look_wolf_then_lu&gt;&gt;</c> — S#17E. 쿠루가 늑대가 사라진 쪽을 보다가 루 쪽으로 돌아본다.</summary>
    [Yarn.Unity.YarnCommand("kuru_look_wolf_then_lu")]
    public static IEnumerator KuruLookWolfThenLu()
    {
        var k = Kuru; var lu = Lu;
        if (k == null || lu == null) yield break;
        var wolf = NearestWolf(k.transform.position);
        if (wolf != null) LuPose.Face(k.transform, (Vector2)wolf.position - (Vector2)k.transform.position);
        Dbg.Log($"[ForestMoves] S#17E 쿠루 늑대 쪽 — dir {k.GetComponent<Animator>()?.GetInteger("dir")}");
        yield return new WaitForSeconds(MoveValues.Get("S17E_쿠루_늑대쪽_초", 0.8f));
        LuPose.Face(k.transform, (Vector2)lu.position - (Vector2)k.transform.position);
        Dbg.Log($"[ForestMoves] S#17E 쿠루 루 쪽 — dir {k.GetComponent<Animator>()?.GetInteger("dir")}");
    }

    /// <summary><c>&lt;&lt;kuru_face_lu&gt;&gt;</c> — S#19A 「…또 있네」 뒤. 쿠루가 늑대가 아니라 루를 본다.</summary>
    [Yarn.Unity.YarnCommand("kuru_face_lu")]
    public static void KuruFaceLu()
    {
        var k = Kuru; var lu = Lu;
        if (k == null || lu == null) return;
        LuPose.Face(k.transform, (Vector2)lu.position - (Vector2)k.transform.position);
        Dbg.Log($"[ForestMoves] 쿠루 루 쪽 — dir {k.GetComponent<Animator>()?.GetInteger("dir")}");
    }

    /// <summary><c>&lt;&lt;lu_face_kuru&gt;&gt;</c> — S#20-A 쿠루 「자.」 뒤(0~30). 루가 쿠루를 올려다본다(쿠루 쪽을 본다).</summary>
    [Yarn.Unity.YarnCommand("lu_face_kuru")]
    public static void LuFaceKuru()
    {
        var k = Kuru; var lu = Lu;
        if (k == null || lu == null) return;
        LuPose.Face(lu, (Vector2)k.transform.position - (Vector2)lu.position);
        Dbg.Log($"[ForestMoves] 루 쿠루 쪽 — dir {lu.GetComponent<Animator>()?.GetInteger("dir")}");
    }

    /// <summary>
    /// <c>&lt;&lt;kuru_approach_slow&gt;&gt;</c> — S#19E 「루, 후회하진 않겠어?」 앞. 쿠루가 느린 걸음으로 루 곁까지 걸어온다.
    /// 이미 루 곁(S19E_쿠루_곁_거리 안)이면 걷지 않는다. 가로 · 세로로 걷고 루에게서 S19E_쿠루_멈춤_거리 떨어진 곳에서 선다.
    /// </summary>
    [Yarn.Unity.YarnCommand("kuru_approach_slow")]
    public static IEnumerator KuruApproachSlow()
    {
        var k = Kuru; var lu = Lu;
        if (k == null || lu == null) yield break;
        float near = MoveValues.Get("S19E_쿠루_곁_거리", 1.0f);
        float d0 = Vector2.Distance(k.transform.position, lu.position);
        if (d0 <= near) { Dbg.Log($"[ForestMoves] S#19E 쿠루 이미 곁 — 거리 {d0:0.00}"); yield break; }
        float speed = MoveValues.Get("S19E_쿠루_다가옴_속도", 1.2f);
        float stop = MoveValues.Get("S19E_쿠루_멈춤_거리", 0.8f);
        var path = new AxisPath(k.transform.position).AddAuto(lu.position, false, k.transform, "S#19E 쿠루").Begin().TrimEnd(stop);
        var pts = new System.Collections.Generic.List<Vector2>(path.Points);
        Dbg.Log($"[ForestMoves] S#19E 쿠루 천천히 다가옴 — 거리 {d0:0.00} · {speed}/초 · 길 {path.Length:0.00}");
        k.BeginLead(pts, speed, 0f);   // 다가오는 동안만 앞장 걸음을 쓴다 — 도착하면 바로 따라오기로 돌린다
        float t = 0f, limit = path.Length / Mathf.Max(0.01f, speed) + 2f;
        while (k != null && k.IsLeading && !k.LeadArrived && t < limit) { t += Time.deltaTime; yield return null; }
        if (k != null) { k.EndLead(); LuPose.Face(k.transform, (Vector2)lu.position - (Vector2)k.transform.position); }
        Dbg.Log($"[ForestMoves] S#19E 쿠루 도착 — {t:0.00}초 · 루와 거리 {(k != null ? Vector2.Distance(k.transform.position, lu.position) : 0f):0.00}");
    }
}
