using UnityEngine;

/// <summary>
/// 집 창문의 낮 · 밤 — 루의 방 창밖 하늘과 거실 바닥 햇빛(우편함 65 · 사용자 결정 2026-12-08).
///
///   밤(S#01~S#03)          nightOnly 를 켠다 — 창 안 밤하늘
///   아침(S#04A 흰 화면부터)  dayOnly 를 켠다 — 창 안 아침 하늘 · 거실 바닥 햇빛. hideAtDay(정원 — 부엉이 · 날개 그림자)를 끈다
///
/// 새 상태를 만들지 않는다. 집의 낮 전역광(NightSequenceManager.dayLightingRoot)이 켜져 있으면 낮이다 —
/// 새 게임의 아침 · 세라 외출 뒤 · 불러오기 · 배드 엔딩이 모두 그 조명을 쓴다(SeraLightDirector 의 낮 판정과 같다).
/// </summary>
public class HouseWindowDaylight : MonoBehaviour
{
    [Tooltip("집 낮 전역광(NightSequenceManager.dayLightingRoot 와 같은 것). 켜져 있으면 낮.")]
    public GameObject dayLightingRoot;
    [Tooltip("밤에만 켜는 것.")]
    public GameObject[] nightOnly;
    [Tooltip("낮에만 켜는 것.")]
    public GameObject[] dayOnly;
    [Tooltip("낮이 되면 끄기만 하는 것(밤에 켜는 것은 NightSequenceManager 몫) — 정원(부엉이 · 날개 그림자).\n" +
             "밤을 거치지 않고 아침을 열면(불러오기) 아무도 끄지 않아 아침 창에 부엉이가 남는다.")]
    public GameObject[] hideAtDay;

    public bool IsDay => dayLightingRoot != null && dayLightingRoot.activeInHierarchy;

    bool _applied, _day;

    void LateUpdate()
    {
        bool day = IsDay;
        if (_applied && day == _day) return;
        _applied = true;
        _day = day;
        Set(nightOnly, !day);
        Set(dayOnly, day);
        if (day) Set(hideAtDay, false);
        Dbg.Log($"[HouseWindowDaylight] 창밖 — {(day ? "아침" : "밤")}");
    }

    static void Set(GameObject[] list, bool on)
    {
        if (list == null) return;
        foreach (var o in list) if (o != null) o.SetActive(on);
    }
}
