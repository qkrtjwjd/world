using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;

/// <summary>
/// 현재 화면을 임시 RT 로 복사 → RealityColorGrade 셰이더로 다시 Blit.
/// RealityGradeRenderFeature 에 의해 AfterRenderingPostProcessing 타이밍에 삽입됨.
/// URP 17+ RenderGraph API 사용 (GlitchRenderPass 와 동일 구조).
/// </summary>
public class RealityGradeRenderPass : ScriptableRenderPass
{
    private static readonly int PropGauge = Shader.PropertyToID("_Gauge");
    private static readonly int PropSpreadActive = Shader.PropertyToID("_SpreadActive");
    private static readonly int PropSpreadCenter = Shader.PropertyToID("_SpreadCenter");
    private static readonly int PropSpreadRadius = Shader.PropertyToID("_SpreadRadius");
    private static readonly int PropSpreadOuter  = Shader.PropertyToID("_SpreadOuterGauge");
    private static readonly int PropSpreadRim    = Shader.PropertyToID("_SpreadRim");
    private static readonly int PropSpreadInvert = Shader.PropertyToID("_SpreadInvert");   // 우편함 46

    private readonly Material _material;

    public RealityGradeRenderPass(Material material)
    {
        _material                   = material;
        profilingSampler            = new ProfilingSampler("RealityColorGrade");
        requiresIntermediateTexture = true;
    }

    public void SetGauge(float normalizedGauge)
    {
        _material?.SetFloat(PropGauge, normalizedGauge);
    }

    /// <summary>번지는 전환(S#21C). 물결 안쪽은 _Gauge, 바깥쪽은 outerGauge.
    /// <paramref name="invert"/>(우편함 46)가 true 면 안팎을 바꾼다 — 바깥(가장자리)이 _Gauge, 안쪽이 outerGauge.</summary>
    public void SetSpread(Vector2 centerViewport, float radius, float outerGauge, Color rim, bool invert = false)
    {
        if (_material == null) return;
        _material.SetFloat(PropSpreadInvert, invert ? 1f : 0f);
        _material.SetFloat(PropSpreadActive, 1f);
        _material.SetVector(PropSpreadCenter, centerViewport);
        _material.SetFloat(PropSpreadRadius, radius);
        _material.SetFloat(PropSpreadOuter, outerGauge);
        _material.SetColor(PropSpreadRim, rim);
    }

    /// <summary>번짐을 끈다. 머티리얼은 에셋이라 끄지 않으면 값이 남는다.</summary>
    public void ClearSpread()
    {
        if (_material == null) return;
        _material.SetFloat(PropSpreadActive, 0f);
        _material.SetFloat(PropSpreadRadius, 0f);
        _material.SetFloat(PropSpreadInvert, 0f);
    }

    /// <summary>
    /// 우편함 47 — 데모 종료 화면을 본 뒤의 타이틀만 채도 0(E-80). <see cref="DemoEndTitle"/> 가 씬을 불러올 때마다 정한다.
    /// 피처 인스턴스가 첫 렌더 때 생기므로 정적 값으로 두고 그릴 때마다 머티리얼에 싣는다.
    /// </summary>
    public static bool ForceGray;
    private static readonly int PropForceGray = Shader.PropertyToID("_ForceGray");

    public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
    {
        if (_material == null) return;
        _material.SetFloat(PropForceGray, ForceGray ? 1f : 0f);

        var resourceData = frameData.Get<UniversalResourceData>();
        var cameraData   = frameData.Get<UniversalCameraData>();

        // 백버퍼 직접 접근 불가 — 중간 버퍼가 없으면 스킵
        if (resourceData.isActiveTargetBackBuffer) return;

        TextureHandle activeColor = resourceData.activeColorTexture;

        var desc = cameraData.cameraTargetDescriptor;
        desc.depthBufferBits = 0;
        TextureHandle tempHandle = UniversalRenderer.CreateRenderGraphTexture(
            renderGraph, desc, "_RealityGradeTemp", false);

        // ① 현재 화면 → 임시 RT (셰이더 없이 복사)
        var copyParams = new RenderGraphUtils.BlitMaterialParameters(
            activeColor, tempHandle, Blitter.GetBlitMaterial(TextureDimension.Tex2D), 0);
        renderGraph.AddBlitPass(copyParams, "RealityGrade - Copy");

        // 우편함 52 — 결계 밖 물건(BarrierOutsideObject)이 켜져 있으면 마스크를 그려 그 화소만 색 보정에서 뺀다.
        //   켜진 표식이 없으면 아래 예전 ② 경로 그대로(마스크 없음 · _GradeExemptOn 0).
        if (BarrierOutsideObject.ActiveCount > 0 && RecordExemptApply(renderGraph, frameData, tempHandle, activeColor))
            return;
        _material.SetFloat(PropExemptOn, 0f);

        // ② 임시 RT → 화면 (컬러 그레이드 셰이더 적용)
        var gradeParams = new RenderGraphUtils.BlitMaterialParameters(
            tempHandle, activeColor, _material, 0);
        renderGraph.AddBlitPass(gradeParams, "RealityGrade - Apply");
    }

    // ── 우편함 52 — 결계 밖 물건 색 보정 제외 ─────────────────────────────
    private static readonly int PropExemptOn   = Shader.PropertyToID("_GradeExemptOn");
    private static readonly int PropExemptMask = Shader.PropertyToID("_GradeExemptMask");
    private static readonly int PropCoverage   = Shader.PropertyToID("_CoverageThreshold");
    /// <summary>마스크 머티리얼(Resources) — 셰이더 Hidden/GradeExemptMask.</summary>
    private const string ExemptMaskMaterialPath = "Materials/GradeExemptMask";
    // 2D 렌더러(DrawRenderer2DPass)가 그리는 패스 이름과 같게 — 같은 물건을 같은 순서로 다시 그린다.
    private static readonly System.Collections.Generic.List<ShaderTagId> ExemptShaderTags =
        new System.Collections.Generic.List<ShaderTagId> { new ShaderTagId("SRPDefaultUnlit"), new ShaderTagId("Universal2D") };
    private Material _exemptMaskMaterial;

    private class ExemptMaskData { public RendererListHandle list; }
    private class ExemptApplyData { public TextureHandle src; public TextureHandle mask; public Material mat; }

    /// <summary>마스크를 그리고 마스크를 쓰는 ② 를 기록한다. 준비가 안 되면 false(예전 경로로).</summary>
    private bool RecordExemptApply(RenderGraph renderGraph, ContextContainer frameData, TextureHandle tempHandle, TextureHandle activeColor)
    {
        if (_exemptMaskMaterial == null) _exemptMaskMaterial = Resources.Load<Material>(ExemptMaskMaterialPath);
        if (_exemptMaskMaterial == null) return false;
        _exemptMaskMaterial.SetFloat(PropCoverage, BarrierOutsideObject.MaskCoverageThreshold);

        var cameraData    = frameData.Get<UniversalCameraData>();
        var renderingData = frameData.Get<UniversalRenderingData>();
        var lightData     = frameData.Get<UniversalLightData>();

        var maskDesc = cameraData.cameraTargetDescriptor;
        maskDesc.depthBufferBits = 0;
        maskDesc.msaaSamples = 1;
        maskDesc.graphicsFormat = UnityEngine.Experimental.Rendering.GraphicsFormat.R8_UNorm;
        TextureHandle mask = UniversalRenderer.CreateRenderGraphTexture(renderGraph, maskDesc, "_GradeExemptMask", true, FilterMode.Point);

        // ⓐ 마스크 — 2D 렌더러와 같은 정렬(CommonTransparent · 정사영이면 Orthographic 거리)로 모든 그림을 덮어쓰기 셰이더 하나로
        using (var builder = renderGraph.AddRasterRenderPass<ExemptMaskData>("RealityGrade - Exempt Mask", out var md))
        {
            var ds = RenderingUtils.CreateDrawingSettings(ExemptShaderTags, renderingData, cameraData, lightData, SortingCriteria.CommonTransparent);
            var ss = ds.sortingSettings;
            ss.distanceMetric = cameraData.camera.orthographic ? DistanceMetric.Orthographic : DistanceMetric.Perspective;
            ds.sortingSettings = ss;
            ds.overrideMaterial = _exemptMaskMaterial;
            ds.overrideMaterialPassIndex = 0;
            var fs = new FilteringSettings(RenderQueueRange.all);
            md.list = renderGraph.CreateRendererList(new RendererListParams(renderingData.cullResults, ds, fs));
            builder.UseRendererList(md.list);
            builder.SetRenderAttachment(mask, 0);
            builder.AllowPassCulling(false);
            builder.SetRenderFunc(static (ExemptMaskData d, RasterGraphContext ctx) =>
            {
                ctx.cmd.ClearRenderTarget(RTClearFlags.Color, Color.clear, 1f, 0);
                ctx.cmd.DrawRendererList(d.list);
            });
        }

        // ② 임시 RT → 화면 (컬러 그레이드 + 마스크 1 인 화소는 원래 색)
        _material.SetFloat(PropExemptOn, 1f);
        using (var builder = renderGraph.AddRasterRenderPass<ExemptApplyData>("RealityGrade - Apply (Exempt)", out var ad))
        {
            ad.src = tempHandle; ad.mask = mask; ad.mat = _material;
            builder.UseTexture(tempHandle);
            builder.UseTexture(mask);
            builder.SetRenderAttachment(activeColor, 0);
            builder.SetRenderFunc(static (ExemptApplyData d, RasterGraphContext ctx) =>
            {
                d.mat.SetTexture(PropExemptMask, d.mask);
                Blitter.BlitTexture(ctx.cmd, d.src, new Vector4(1f, 1f, 0f, 0f), d.mat, 0);
            });
        }
        return true;
    }

    public void Cleanup()
    {
        // _RealityGradeTemp TextureHandle은 RenderGraph가 수명 관리.
        // Material은 RealityGradeRenderFeature 소유이므로 여기서 해제하지 않음.
    }
}
