using UnityEngine;
using UnityEngine.SceneManagement;

public enum CorruptionStage { Autonomy, Crack, Backfire, Loss, Doll }

public class CorruptionManager : PersistentSingleton<CorruptionManager>
{
    // ── 구간 경계 — 이 파일 외부에 숫자로 적지 말 것 ────────────────────────
    private const float StageCrack    = 31f;
    private const float StageBackfire = 61f;
    private const float StageLoss     = 81f;
    private const float StageDoll     = 100f;

    public static CorruptionStage GetStage(float value)
    {
        if (value >= StageDoll)     return CorruptionStage.Doll;
        if (value >= StageLoss)     return CorruptionStage.Loss;
        if (value >= StageBackfire) return CorruptionStage.Backfire;
        if (value >= StageCrack)    return CorruptionStage.Crack;
        return CorruptionStage.Autonomy;
    }


    [Header("인형화 수치 설정")]
    [SerializeField] private float _currentCorruption = 20f;
    public float maxCorruption = 100f;

    public float currentCorruption
    {
        get => _currentCorruption;
        private set => _currentCorruption = value;
    }

    public event System.Action<float> OnCorruptionChanged;
    public event System.Action        OnCorruptionMaxReached;

    private const float DefaultCorruption = 20f;

    /// <summary>
    /// 전투 결과의 데모 고정값(C-2-2 ※ · F-2-6). 타격 중에는 움직이지 않고 <b>적 1마리의 결과마다</b> 한 번 움직인다
    /// (F-2-6 — 결과마다 아이템이 나오는 것과 같은 단위). 지금 전투는 적이 1마리라 전투당 한 번과 같다.
    /// 적이 여럿인 전투를 만들면 적마다 부른다.
    /// </summary>
    public const int CorruptionOnKill  = +1;
    public const int CorruptionOnSpare = -1;
    private const float MaxCorruptionCap  = 100f;

    private bool _isEnding = false;

    protected override void OnDestroy()
    {
        OnCorruptionChanged    = null;
        OnCorruptionMaxReached = null;
        base.OnDestroy();
    }

    public void AddCorruption(float amount)
    {
        if (_isEnding) return;

        // 2026-11-07 사용자 결정: 인형화는 정수로만 움직인다(C-2-2 ※ 「소수점 없는 구현」). 모든 변경이 여기를 지나므로
        //   소수가 들어오면 드러내고 반올림한다 — 호출자 쪽 값을 고칠 자리다.
        int whole = Mathf.RoundToInt(amount);
        if (!Mathf.Approximately(amount, whole))
            Debug.LogWarning($"[CorruptionManager] 소수 변동 {amount} → {whole} 로 반올림합니다. 호출자의 값을 정수로 고칠 것.");

        float prev = currentCorruption;
        currentCorruption = Mathf.Clamp(currentCorruption + whole, 0f, maxCorruption);
        float delta = currentCorruption - prev;
        if (!Mathf.Approximately(delta, 0f))
            OnCorruptionChanged?.Invoke(delta);
        Dbg.Log($"현재 인형화 수치: {currentCorruption}%");
        CheckEnding();
    }

    /// <summary>새 게임 시작값(데모 시작 20 — CLAUDE.md §2)으로 되돌린다. 이벤트를 발생시키지 않는다.</summary>
    public void ResetForNewGame() => LoadCorruption(DefaultCorruption);

    /// <summary>세이브 로드 전용. 이벤트를 발생시키지 않고 수치를 직접 복원합니다.</summary>
    public void LoadCorruption(float value)
    {
        _isEnding = false;
        // 옛 저장에 소수(18.5 등)가 남아 있을 수 있다.
        currentCorruption = Mathf.Clamp(Mathf.Round(value), 0f, maxCorruption);
    }

    private void CheckEnding()
    {
        if (GetStage(currentCorruption) == CorruptionStage.Doll && !_isEnding)
        {
            _isEnding = true;
            EndingManager.SetPending(BadEndingType.Doll);   // 앞서 겪은 BE#01 · BE#02 종류가 남지 않게(C-2-6 복귀 기준)
            OnCorruptionMaxReached?.Invoke();
            Time.timeScale = 1f; // 턴제 전투(timeScale 0) 중 도달해도 배드엔딩이 정지되지 않도록
            SceneManager.LoadScene(SceneNames.BadEnding);
        }
    }
}