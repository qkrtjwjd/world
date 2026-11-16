using UnityEngine;

/// <summary>
/// 컷신이 「이 물건을 조사할 때까지」 기다리는 자리. 같은 오브젝트의 <see cref="InspectableObject"/> 와 함께 쓴다.
///
///   Arm()  — 기다리기 시작. 이때부터 첫 조사(E)는 이 신호가 가로챈다(대사 · 오버레이는 컷신이 낸다).
///            세라 외출 전 잠금(requireSeraOut)보다 앞선다 — 기다리는 동안은 그 물건만 열린다.
///   HasReached — 조사했다. 컷신이 폴링한다.
///   Disarm() — 그만 기다린다. 이후 조사는 평소 층 처리(밀도 등)로 간다.
///
/// 첫 사용: S#04H 루의 방 창문 — 첫 조사 = 「…한번만 더 와요.」, 이후 = 「기다리고 있어요」(E-76-2 · D-4-1).
/// 거실 창문(S#04F)은 옛 구조 그대로 <see cref="WindowTrigger"/> + <see cref="LivingWindowInspect"/> 를 쓴다.
/// </summary>
[RequireComponent(typeof(InspectableObject))]
public class InspectWait : MonoBehaviour, IInspectOverride
{
    public bool IsArmed    { get; private set; }
    public bool HasReached { get; private set; }

    public void Arm()    { HasReached = false; IsArmed = true; }
    public void Disarm() { IsArmed = false; }

    /// <summary>배치 검증용 — 키를 누를 수 없는 환경에서 조사한 것으로 친다.</summary>
    public void MarkReached()
    {
        if (!IsArmed) return;
        HasReached = true;
        IsArmed = false;
    }

    public bool TryInspect(InspectableObject obj)
    {
        if (!IsArmed) return false;   // 기다리는 중이 아니면 평소 처리
        MarkReached();
        return true;
    }
}
