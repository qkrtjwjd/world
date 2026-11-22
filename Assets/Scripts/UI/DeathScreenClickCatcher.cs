using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// 우편함 36 — 사망 화면 검은 판이 받은 UI 클릭을 <see cref="BattleDeathScreen"/> 에 알린다.
/// 실제 마우스 클릭은 BattleDeathScreen 이 <c>Input.anyKeyDown</c> 으로 이미 받는다. 이것은 EventSystem 으로 들어오는 클릭(원격 플레이 장치 「클릭」)용이다.
/// 실행 중에 검은 판에 붙인다(씬 · 프리팹에 두지 않는다).
/// </summary>
public class DeathScreenClickCatcher : MonoBehaviour, IPointerClickHandler
{
    public BattleDeathScreen Owner;
    public void OnPointerClick(PointerEventData eventData) { if (Owner != null) Owner.NotifyClicked(); }
}
