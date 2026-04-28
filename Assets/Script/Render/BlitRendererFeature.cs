using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

// Layer objects -> render to RT (with alpha) -> apply effect materials -> composite back over original camera color.
public class BlitRendererFeature : ScriptableRendererFeature
{
    [Header("Layer Filter")]
    [SerializeField, Tooltip("이 레이어에 속한 오브젝트만 별도 RT에 렌더 후 효과를 적용합니다.")]
    LayerMask m_TargetLayers = ~0;

    [Header("Effect Materials (applied to Layer RT)")]
    [SerializeField]
    [Tooltip("레이어 RT에만 적용할 머티리얼들. 리스트 순서대로 블릿 체인 적용됩니다.")]
    List<Material> m_Materials;

    [Header("Composite")]
    [SerializeField, Tooltip("Base(원본) + Layer(효과 결과) 합성용 머티리얼")]
    Material m_CompositeMaterial;

    // Persistent RTHandles (managed by Feature)
    RTHandle m_LayerColorRT;
    RTHandle m_EffectFrontRT;
    RTHandle m_EffectBackRT;

    // frameData item: owns per-frame TextureHandles
    public class BlitData : ContextItem
    {
        public TextureHandle layerColor;
        
        // Effect ping-pong
        public TextureHandle effectFront;
        public TextureHandle effectBack;

        public bool isFront = true;

        // Most recent effect output
        public TextureHandle effectTexture;

        public override void Reset()
        {
            layerColor = TextureHandle.nullHandle;
            effectFront = TextureHandle.nullHandle;
            effectBack = TextureHandle.nullHandle;
            effectTexture = TextureHandle.nullHandle;
            isFront = true;
        }
    }

    // Pass 1: render only selected layers (opaque + transparent) into layer RT (clear to transparent)
    class LayerRenderPass : ScriptableRenderPass
    {
        static readonly List<ShaderTagId> s_ShaderTags = new List<ShaderTagId>
        {
            new ShaderTagId("UniversalForward"),
            new ShaderTagId("UniversalForwardOnly"),
            new ShaderTagId("SRPDefaultUnlit"),
            new ShaderTagId("Universal2D") // Added for 2D support
        };

        LayerMask m_LayerMask;
        BlitRendererFeature m_Owner;

        public void Setup(LayerMask layerMask, BlitRendererFeature owner)
        {
            m_LayerMask = layerMask;
            m_Owner = owner;
        }

        class PassData
        {
            public TextureHandle target;
            public RendererListHandle opaqueList;
            public RendererListHandle transparentList;
        }

        public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
        {
            var data = frameData.Create<BlitData>();
            var cameraData = frameData.Get<UniversalCameraData>();
            var desc = cameraData.cameraTargetDescriptor;
            desc.msaaSamples = 1;
            desc.depthStencilFormat = UnityEngine.Experimental.Rendering.GraphicsFormat.None;
            desc.graphicsFormat = UnityEngine.Experimental.Rendering.GraphicsFormat.R16G16B16A16_SFloat;

            // Reallocate RTHandles (Persistent)
            RenderingUtils.ReAllocateHandleIfNeeded(ref m_Owner.m_LayerColorRT, desc, FilterMode.Bilinear, TextureWrapMode.Clamp, name: "_LayerColor");
            RenderingUtils.ReAllocateHandleIfNeeded(ref m_Owner.m_EffectFrontRT, desc, FilterMode.Bilinear, TextureWrapMode.Clamp, name: "_EffectFront");
            RenderingUtils.ReAllocateHandleIfNeeded(ref m_Owner.m_EffectBackRT, desc, FilterMode.Bilinear, TextureWrapMode.Clamp, name: "_EffectBack");

            // Import to RenderGraph
            data.layerColor = renderGraph.ImportTexture(m_Owner.m_LayerColorRT);
            data.effectFront = renderGraph.ImportTexture(m_Owner.m_EffectFrontRT);
            data.effectBack = renderGraph.ImportTexture(m_Owner.m_EffectBackRT);
            
            // Start with layerColor. If no effects are applied, we composite this directly.
            data.effectTexture = data.layerColor; 
            data.isFront = true;

            // if (m_LayerMask.value == 0)
            //    return;

            var renderingData = frameData.Get<UniversalRenderingData>();
            var lightData = frameData.Get<UniversalLightData>();
            var resourceData = frameData.Get<UniversalResourceData>();

            // Pass 1.1: Lit Render
            using (var builder = renderGraph.AddRasterRenderPass<PassData>("RenderLitLayers", out var passData))
            {
                passData.target = data.layerColor;
                builder.SetRenderAttachment(passData.target, 0, AccessFlags.Write);
                builder.SetRenderAttachmentDepth(resourceData.activeDepthTexture, AccessFlags.ReadWrite);

                var opaqueSort = cameraData.defaultOpaqueSortFlags;
                var opaqueDraw = RenderingUtils.CreateDrawingSettings(s_ShaderTags, renderingData, cameraData, lightData, opaqueSort);
                var opaqueFilter = new FilteringSettings(RenderQueueRange.opaque, m_LayerMask);
                var opaqueParams = new RendererListParams(renderingData.cullResults, opaqueDraw, opaqueFilter);
                passData.opaqueList = renderGraph.CreateRendererList(opaqueParams);
                builder.UseRendererList(passData.opaqueList);

                var transparentSort = SortingCriteria.CommonTransparent;
                var transparentDraw = RenderingUtils.CreateDrawingSettings(s_ShaderTags, renderingData, cameraData, lightData, transparentSort);
                var transparentFilter = new FilteringSettings(RenderQueueRange.transparent, m_LayerMask);
                var transparentParams = new RendererListParams(renderingData.cullResults, transparentDraw, transparentFilter);
                passData.transparentList = renderGraph.CreateRendererList(transparentParams);
                builder.UseRendererList(passData.transparentList);

                builder.SetRenderFunc(static (PassData pd, RasterGraphContext ctx) =>
                {
                    ctx.cmd.ClearRenderTarget(false, true, Color.clear);
                    ctx.cmd.DrawRendererList(pd.opaqueList);
                    ctx.cmd.DrawRendererList(pd.transparentList);
                });
            }
        }
    }

    // Pass 2: apply effect materials chain to layer RT only
    class LayerEffectPass : ScriptableRenderPass
    {
        List<Material> m_Materials;
        static readonly Vector4 k_ScaleBias = new Vector4(1f, 1f, 0f, 0f);

        public void Setup(List<Material> materials) => m_Materials = materials;

        class PassData
        {
            public TextureHandle source;
            public TextureHandle destination;
            public Material material;
        }

        public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
        {
            var data = frameData.Get<BlitData>();
            if (!data.layerColor.IsValid())
                return;
            
            if (m_Materials == null || m_Materials.Count == 0)
                return;

            foreach (var mat in m_Materials)
            {
                if (mat == null) continue;

                using (var builder = renderGraph.AddRasterRenderPass<PassData>($"LayerEffect {mat.name}", out var passData))
                {
                    data.isFront = !data.isFront;
                    passData.material = mat;
                    passData.source = data.effectTexture;
                    passData.destination = data.isFront ? data.effectFront : data.effectBack;

                    builder.UseTexture(passData.source);
                    
                    builder.SetRenderAttachment(passData.destination, 0);
                    builder.AllowGlobalStateModification(true);

                    data.effectTexture = passData.destination;
                    builder.SetRenderFunc((PassData pd, RasterGraphContext ctx) =>
                    {
                        Blitter.BlitTexture(ctx.cmd, pd.source, k_ScaleBias, pd.material, 0);
                    });
                }
            }
        }
    }

    // Pass 3: composite layer over camera color using Hardware Blending
    class CompositePass : ScriptableRenderPass
    {
        static readonly Vector4 k_ScaleBias = new Vector4(1f, 1f, 0f, 0f);
        Material m_Material;
        public void Setup(Material mat) => m_Material = mat;

        class PassData
        {
            public TextureHandle source;
            public TextureHandle destination;
            public Material material;
        }

        public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
        {
            if (m_Material == null)
                return;

            var data = frameData.Get<BlitData>();
            var resourceData = frameData.Get<UniversalResourceData>();

            if (!data.effectTexture.IsValid())
                return;

            using (var builder = renderGraph.AddRasterRenderPass<PassData>("CompositeLayerOverBase", out var passData))
            {
                passData.source = data.effectTexture;
                passData.destination = resourceData.activeColorTexture;
                passData.material = m_Material;

                builder.UseTexture(passData.source, AccessFlags.Read);
                
                // Load existing content to blend over it (ReadWrite forces LoadAction.Load)
                builder.SetRenderAttachment(passData.destination, 0, AccessFlags.ReadWrite);
                builder.AllowGlobalStateModification(true);

                builder.SetRenderFunc(static (PassData pd, RasterGraphContext ctx) =>
                {
                    // Blit effect texture onto screen using the material (which has Blend enabled)
                    Blitter.BlitTexture(ctx.cmd, pd.source, k_ScaleBias, pd.material, 0);
                });
            }
        }
    }

    LayerRenderPass m_LayerRenderPass;
    LayerEffectPass m_LayerEffectPass;
    CompositePass m_CompositePass;

    public override void Create()
    {
        m_LayerRenderPass = new LayerRenderPass();
        m_LayerEffectPass = new LayerEffectPass();
        m_CompositePass = new CompositePass();

        m_LayerRenderPass.renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing;
        m_LayerEffectPass.renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing;
        m_CompositePass.renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing;
    }

    protected override void Dispose(bool disposing)
    {
        m_LayerColorRT?.Release();
        m_EffectFrontRT?.Release();
        m_EffectBackRT?.Release();
    }

    public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
    {
#if UNITY_EDITOR
        if (Application.isPlaying == false)
            return;
#endif
        // if (m_Materials == null || m_Materials.Count == 0) return;
        if (m_CompositeMaterial == null) return;

        m_LayerRenderPass.Setup(m_TargetLayers, this);
        m_LayerEffectPass.Setup(m_Materials);
        m_CompositePass.Setup(m_CompositeMaterial);

        renderer.EnqueuePass(m_LayerRenderPass);
        renderer.EnqueuePass(m_LayerEffectPass);
        renderer.EnqueuePass(m_CompositePass);
    }

    public void SetCenterPosition(Vector2 centerPosition)
    {
        if (m_Materials == null) return;

        m_Materials.ForEach(mat =>
        {
            if (mat != null)
                mat.SetVector("_TargetCenterPosition", centerPosition);
        });
    }
}


