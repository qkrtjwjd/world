using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 메뉴 키보드 선택 되살리기. 마우스로 빈 곳을 누르거나 패널을 다시 만들면 EventSystem 의 선택이 비거나
/// 꺼진 오브젝트를 가리켜 방향키가 먹지 않았다. 방향키(또는 W · S)를 누른 프레임에 선택이 그 패널 밖이면 첫 항목을 고른다.
/// 선택이 살아 있으면 아무것도 하지 않는다 — 기본 내비게이션이 그대로 움직인다.
/// </summary>
public static class MenuFocus
{
    public static void RestoreOnNavigate(Transform panel)
    {
        if (panel == null || EventSystem.current == null) return;
        bool nav = Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.DownArrow)
                || Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.S);
        if (!nav) return;

        var cur = EventSystem.current.currentSelectedGameObject;
        if (cur != null && cur.activeInHierarchy && cur.transform.IsChildOf(panel)) return;

        foreach (var s in panel.GetComponentsInChildren<Selectable>(false))
        {
            if (!s.IsInteractable()) continue;
            EventSystem.current.SetSelectedGameObject(s.gameObject);
            return;
        }
    }
}
