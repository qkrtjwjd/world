using UnityEngine;

/// <summary>
/// 우편함 52 — 결계 밖에서 온 물건 표식(F-3-1 · E-79 · E-80). 이 컴포넌트가 붙은 오브젝트의 SpriteRenderer 는
/// 화면 색 효과(<see cref="RealityGradeRenderPass"/> · RealityColorGrade)를 받지 않는다 — 환상 · 현실 · 무채색 어느 게이지에서나 같은 색.
/// 2D 빛은 지금처럼 받는다(그리는 머티리얼은 그대로 · 표시용 값 하나만 렌더러에 싣는다).
/// <para>같은 종류의 물건이 생기면 그 SpriteRenderer 오브젝트에 이 컴포넌트만 붙인다.</para>
/// <para>원리: 색 보정 직전에 화면의 모든 그림을 같은 순서로 한 번 더 그려 「표식 물건이 맨 앞에 보이는 화소」 마스크를 만든다.
/// 표식 물건은 1, 그 뒤에 그려지는 물건은 자기 투명도만큼 덮어 0 으로 — 앞에서 가리는 것은 계속 가린다.
/// 색 보정은 마스크 1 인 화소에 원래 색을 그대로 둔다. 켜진 표식이 하나도 없으면 마스크를 그리지 않고 예전 경로 그대로다.</para>
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(SpriteRenderer))]
public class BarrierOutsideObject : MonoBehaviour
{
    // ── 이름 붙인 값(우편함 52) ──
    /// <summary>표식 물건의 그림 투명도가 이 값보다 크면 그 화소는 통째로 색 효과에서 뺀다(반투명 각설탕 0.7 도 1 로).</summary>
    public const float MaskCoverageThreshold = 0.004f;
    /// <summary>렌더러에 싣는 표시 값 이름 — 마스크 셰이더(Hidden/GradeExemptMask)가 읽는다.</summary>
    public const string ExemptPropertyName = "_GradeExempt";

    static readonly int ExemptId = Shader.PropertyToID(ExemptPropertyName);
    static MaterialPropertyBlock _mpb;

    /// <summary>켜진 표식 수. 0 이면 색 보정은 마스크 없이 예전 그대로 돈다.</summary>
    public static int ActiveCount { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { ActiveCount = 0; }

    SpriteRenderer _sr;

    void OnEnable()
    {
        _sr = GetComponent<SpriteRenderer>();
        Mark(1f);
        ActiveCount++;
    }

    void OnDisable()
    {
        ActiveCount = Mathf.Max(0, ActiveCount - 1);
        Mark(0f);
    }

    void Mark(float v)
    {
        if (_sr == null) return;
        _mpb ??= new MaterialPropertyBlock();
        _sr.GetPropertyBlock(_mpb);
        _mpb.SetFloat(ExemptId, v);
        _sr.SetPropertyBlock(_mpb);
    }
}
