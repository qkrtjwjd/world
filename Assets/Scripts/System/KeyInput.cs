using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 레거시 <c>Input.GetKeyDown</c> 을 감싼다. 게임 동작은 그대로다.
/// 에디터 · 개발 빌드에서만 검증 드라이버가 <see cref="SimulateKeyDown"/> 으로 「한 프레임 눌림」을 넣을 수 있다 —
/// 배치 플레이모드에서는 키를 누를 수 없어, 예전 드라이버는 트리거의 Interact() 를 직접 불렀고 그래서
/// 「E → 조사 매니저 → 트리거」 경로의 문제(2026-11-01 다락방 문 — 감지 영역에 루가 닿지 못함)를 놓쳤다.
/// 넣은 눌림은 그 뒤 처음 읽힌 프레임 동안 모든 호출에 true 이고, 다음 프레임에 사라진다(실제 키와 같다).
/// </summary>
public static class KeyInput
{
    public static bool GetKeyDown(KeyCode key)
    {
        if (Input.GetKeyDown(key)) return true;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        if (_pending.TryGetValue(key, out int frame))
        {
            int now = Time.frameCount;
            if (frame < 0) { _pending[key] = now; return true; }
            if (frame == now) return true;
            _pending.Remove(key);
        }
#endif
        return false;
    }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    static readonly Dictionary<KeyCode, int> _pending = new Dictionary<KeyCode, int>();

    /// <summary>검증 드라이버 전용 — 다음에 읽히는 한 프레임 동안 이 키가 눌린 것으로 본다.</summary>
    public static void SimulateKeyDown(KeyCode key) => _pending[key] = -1;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => _pending.Clear();
#endif
}
