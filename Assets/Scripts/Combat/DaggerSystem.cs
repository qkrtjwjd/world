using UnityEngine;

/// <summary>
/// 단검 장착/해제 상태를 관리합니다.
/// - 외부에서 Equip/Unequip 직접 호출
/// - FrontDoorInteraction·BakeryNPC 등이 IsEquipped 로 진행 분기
/// </summary>
public class DaggerSystem : MonoBehaviour
{
    public static DaggerSystem Instance => _instance;
    private static DaggerSystem _instance;

    [Header("현재 상태 (읽기 전용)")]
    [SerializeField] private bool _isDaggerEquipped = false;

    public bool IsDaggerEquipped => _isDaggerEquipped;

    /// <summary>정적 접근용 헬퍼.</summary>
    public static bool IsEquipped => _instance != null && _instance._isDaggerEquipped;

    void Awake()
    {
        if (_instance != null && _instance != this) { SingletonGuard.DestroyDuplicate(this); return; }

        // 2026-11-09: 이 컴포넌트는 숲 BattleManager 프리팹에 함께 실려 있다(조우 · 액션 전투 · 튜토리얼 · 쿠루 대사 관리자와 같은 GO).
        //   그 GO 째 DontDestroyOnLoad 하면 숲 전투 관리자 전부가 씬을 넘어 집까지 따라가고, 숲에 다시 들어오면 새 관리자는
        //   중복으로 지워져 옛 것이 계속 쓰인다 — 사망 복귀 뒤 S#19 흐름이 집에서 이어지던 것(11-06)과
        //   원격 장치 「값 BattleManager …」 가 빈 쪽을 집던 것(우편함 12번)이 이 때문이었다.
        //   다른 스크립트와 GO 를 나눠 쓰면 상태만 들고 전용 GO 로 옮겨 간다.
        if (SharesGameObject())
        {
            var own = new GameObject("DaggerSystem").AddComponent<DaggerSystem>();   // own.Awake 가 _instance 가 된다
            own._isDaggerEquipped = _isDaggerEquipped;
            Destroy(this);
            return;
        }
        _instance = this;
        DontDestroyOnLoad(gameObject);
    }

    bool SharesGameObject()
    {
        foreach (var mb in GetComponents<MonoBehaviour>())
            if (mb != null && !ReferenceEquals(mb, this)) return true;
        return transform.parent != null;
    }

    public void Equip()   => _isDaggerEquipped = true;
    public void Unequip() => _isDaggerEquipped = false;
}
