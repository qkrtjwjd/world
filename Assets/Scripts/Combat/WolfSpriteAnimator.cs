using UnityEngine;

/// <summary>
/// 필드 늑대 그림 — 환상(큰 개) / 현실(썩은 늑대) × 정지 · 걷기 · 덤빔 · 맞음.
/// 정본 Pixel_Art_Guide 8장 「오염 늑대 — 걷기 · 공격 · 피격 · 물러남」 · D S#17A(환상) · S#19B(현실).
///
/// - 필터: 심리 게이지 ≤30 환상 · ≥70 현실 · 사이는 그대로(WorldObject · CharacterSpriteController 와 같은 기준).
///   그림만 바꾼다 — 렌더러를 켜고 끄지 않는다(EnemyHealth · BattleSystem 이 렌더러 enabled 로 숨긴다).
/// - 걷기: 실제로 움직일 때만 「걷기1 → 정지 → 걷기2 → 정지」를 걸음마다 <see cref="stepSeconds"/>(가이드 5장과 같은 박자).
///   물러남(도주)도 같은 걷기 그림 — 방향은 EnemyAI 가 flipX 로 바꾼다(그림은 오른쪽을 본다).
/// - 덤빔: EnemyAI 가 켜져 있고 루가 공격 거리 안이면.
/// - 맞음: EnemyHealth.currentHealth 가 줄어든 직후 <see cref="hurtSeconds"/>.
/// 그림이 비어 있는 칸은 정지 그림으로 대신한다.
/// </summary>
[RequireComponent(typeof(SpriteRenderer))]
public class WolfSpriteAnimator : MonoBehaviour
{
    [Header("환상 — 큰 개")]
    public Sprite fantasyIdle;
    public Sprite[] fantasyWalk;
    public Sprite fantasyAttack;
    public Sprite fantasyHurt;

    [Header("현실 — 썩은 늑대")]
    public Sprite realityIdle;
    public Sprite[] realityWalk;
    public Sprite realityAttack;
    public Sprite realityHurt;

    [Header("박자")]
    [Tooltip("걷기 한 걸음(초). 가이드 5장 0.15.")]
    public float stepSeconds = 0.15f;
    [Tooltip("이보다 빠르게 움직일 때만 걷기 그림(유닛/초).")]
    public float moveThreshold = 0.05f;
    [Tooltip("맞은 뒤 맞음 그림을 보이는 시간(초).")]
    public float hurtSeconds = 0.2f;
    [Tooltip("EnemyAI.attackRange × 이 값 안이면 덤빔 그림.")]
    public float attackRangeScale = 1.2f;

    SpriteRenderer _sr;
    EnemyHealth _hp;
    EnemyAI _ai;
    bool _real;
    float _lastHp = -1f, _hurtUntil = -1f;
    Vector3 _lastPos;

    void Awake()
    {
        _sr = GetComponent<SpriteRenderer>();
        _hp = GetComponentInParent<EnemyHealth>();
        _ai = GetComponentInParent<EnemyAI>();
    }

    void OnEnable()
    {
        _lastPos = transform.position;
        _lastHp = _hp != null ? _hp.currentHealth : -1f;
        _hurtUntil = -1f;
        var gm = GaugeManager.Instance;
        _real = gm != null && gm.fantasyRealityGauge >= 70f;
        Apply(_real ? realityIdle : fantasyIdle);
    }

    void LateUpdate()
    {
        var gm = GaugeManager.Instance;
        if (gm != null)
        {
            float g = gm.fantasyRealityGauge;
            if (g >= 70f) _real = true;
            else if (g <= 30f) _real = false;
        }

        if (_hp != null)
        {
            if (_lastHp >= 0f && _hp.currentHealth < _lastHp - 0.001f) _hurtUntil = Time.time + hurtSeconds;
            _lastHp = _hp.currentHealth;
        }

        Vector3 p = transform.position;
        float speed = Time.deltaTime > 0f ? (p - _lastPos).magnitude / Time.deltaTime : 0f;
        _lastPos = p;

        Sprite s = null;
        if (Time.time < _hurtUntil) s = _real ? realityHurt : fantasyHurt;
        else if (InAttackRange()) s = _real ? realityAttack : fantasyAttack;
        else if (speed > moveThreshold)
        {
            var walk = _real ? realityWalk : fantasyWalk;
            if (walk != null && walk.Length > 0)
            {
                int i = (int)(Time.time / Mathf.Max(0.01f, stepSeconds)) % walk.Length;
                s = walk[i];
            }
        }
        if (s == null) s = _real ? realityIdle : fantasyIdle;
        Apply(s);
    }

    bool InAttackRange()
    {
        if (_ai == null || !_ai.enabled || PlayerStats.Instance == null) return false;
        Vector2 me = _ai.transform.position;
        return Vector2.Distance(PlayerStats.Instance.transform.position, me) <= _ai.attackRange * attackRangeScale;
    }

    void Apply(Sprite s)
    {
        if (s != null && _sr != null && _sr.sprite != s) _sr.sprite = s;
    }
}
