using System.Collections;
using UnityEngine;

/// <summary>
/// 타격 멈춤(F-3-1 · E-79 · 연출 강화 명령 7) — 액션 전투에서 공격이 적중한 프레임에 게임 전체를 0.05초 멈춘다.
/// 연타로 겹쳐도 한 번에 0.05초를 넘지 않는다(이미 멈춘 동안 들어온 적중은 버린다).
/// 섬광 그림(24×24 · 2프레임)은 아직 없어 멈춤만 한다.
///
/// timeScale 을 0 이 아닌 표식 값으로 내려 두고, 0.05초 뒤 그 값 그대로일 때만 되돌린다.
/// 그 사이 다른 장치(턴제 전환 0 · 일시정지 0 · 전환 연출 0.3/1)가 timeScale 을 바꿨으면 손대지 않는다.
/// 코루틴은 숨은 DontDestroyOnLoad 실행기에서 돌린다 — 루 · 적이 꺼지거나 씬이 바뀌어도 멈춘 채 남지 않게.
/// </summary>
public static class HitStop
{
    public const float Duration = 0.05f;

    // 사실상 정지(0.05초 동안 게임 시간 0.0000005초). 0 과 구분해 「내가 건 멈춤」인지 알아본다.
    const float Marker = 0.00001f;

    static bool  _active;
    static float _before = 1f;
    static Runner _runner;

    public static bool IsActive => _active;

    sealed class Runner : MonoBehaviour { }

    public static void Trigger()
    {
        if (_active) return;
        float before = Time.timeScale;
        if (before <= 0f) return;   // 이미 멈춰 있음(일시정지 · 턴제)

        if (_runner == null)
        {
            var go = new GameObject("HitStop [Auto]") { hideFlags = HideFlags.HideAndDontSave };
            Object.DontDestroyOnLoad(go);
            _runner = go.AddComponent<Runner>();
        }
        _runner.StartCoroutine(Run(before));
    }

    static IEnumerator Run(float before)
    {
        _active = true;
        _before = before;
        Time.timeScale = Marker;
        float start = Time.realtimeSinceStartup;
        yield return new WaitForSecondsRealtime(Duration);
        Release();
        Debug.Log($"[타격 멈춤] {(Time.realtimeSinceStartup - start):F3}초 · 복귀 timeScale {Time.timeScale}");
    }

    static void Release()
    {
        if (Time.timeScale == Marker)
            Time.timeScale = _before;
        _active = false;
    }
}
