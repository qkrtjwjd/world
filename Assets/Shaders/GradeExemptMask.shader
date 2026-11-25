// GradeExemptMask.shader — 우편함 52. 색 보정에서 뺄 화소 마스크(R8)를 그리는 덮어쓰기 셰이더.
// RealityGradeRenderPass 가 화면의 모든 그림을 2D 렌더러와 같은 순서로 이 셰이더 하나로 다시 그린다.
//   표식 물건(BarrierOutsideObject · _GradeExempt 1): 그림이 있는 화소를 1 로.
//   그 밖의 물건: 자기 투명도만큼 덮는다(마스크 × (1 − 알파)) — 앞에서 가리는 것은 계속 가린다.
// 화면 색 버퍼에는 아무것도 쓰지 않는다(마스크 전용 텍스처).
Shader "Hidden/GradeExemptMask"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _CoverageThreshold ("Exempt coverage threshold", Float) = 0.004
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite Off
        ZTest Always
        Blend One OneMinusSrcAlpha

        Pass
        {
            Name "GradeExemptMask"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            float4 _MainTex_ST;
            float _CoverageThreshold;
            float _GradeExempt;   // 렌더러마다(MaterialPropertyBlock) — 표식 물건만 1

            struct Attributes { float3 positionOS : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings   { float4 positionCS : SV_POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS);
                o.color = v.color;
                o.uv = v.uv;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half a = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv).a * i.color.a;
                if (_GradeExempt > 0.5)
                {
                    half cov = a > _CoverageThreshold ? 1.0h : 0.0h;
                    return half4(cov, cov, cov, cov);
                }
                return half4(0, 0, 0, a);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
