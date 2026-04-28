#if URP_COMPATIBILITY_MODE
using System;
using System.Collections.Generic;
using UnityEngine.Profiling;
using UnityEngine.Pool;

namespace UnityEngine.Rendering.Universal.CompatibilityMode
{
    internal class Render2DLightingPass : ScriptableRenderPass, IRenderPass2D
    {
        private static readonly int k_HDREmulationScaleID = Shader.PropertyToID("_HDREmulationScale");
        private static readonly int k_InverseHDREmulationScaleID = Shader.PropertyToID("_InverseHDREmulationScale");
        private static readonly int k_RendererColorID = Shader.PropertyToID("_RendererColor");
        private static readonly int k_LightLookupID = Shader.PropertyToID("_LightLookup");
        private static readonly int k_FalloffLookupID = Shader.PropertyToID("_FalloffLookup");

        private static readonly int[] k_ShapeLightTextureIDs =
        {
            Shader.PropertyToID("_ShapeLightTexture0"),
            Shader.PropertyToID("_ShapeLightTexture1"),
            Shader.PropertyToID("_ShapeLightTexture2"),
            Shader.PropertyToID("_ShapeLightTexture3")
        };

        private static readonly ShaderTagId k_CombinedRenderingPassName = new ShaderTagId("Universal2D");
        private static readonly ShaderTagId k_NormalsRenderingPassName = new ShaderTagId("NormalsRendering");
        private static readonly ShaderTagId k_LegacyPassName = new ShaderTagId("SRPDefaultUnlit");
        private static readonly List<ShaderTagId> k_ShaderTags = new List<ShaderTagId>() { k_LegacyPassName, k_CombinedRenderingPassName };
        // GameFramework: Shadow masks should only consider lit sprites (NormalsRendering pass), not unlit.
        private static readonly List<ShaderTagId> k_ShadowCasterShaderTagsLitOnly = new List<ShaderTagId>() { k_NormalsRenderingPassName };

        private static readonly ProfilingSampler m_ProfilingDrawLights = new ProfilingSampler("Draw 2D Lights");
        private static readonly ProfilingSampler m_ProfilingDrawLightTextures = new ProfilingSampler("Draw 2D Lights Textures");
        private static readonly ProfilingSampler m_ProfilingDrawRenderers = new ProfilingSampler("Draw All Renderers");
        private static readonly ProfilingSampler m_ProfilingDrawLayerBatch = new ProfilingSampler("Draw Layer Batch");
        private static readonly ProfilingSampler m_ProfilingSamplerUnlit = new ProfilingSampler("Render Unlit");

        // GameFramework: projected sprite shadow mask
        private const string k_ProjectedSpriteShadowMaskShaderName = "GameFramework/ProjectedSpriteShadow";
        private static Shader s_ProjectedSpriteShadowMaskShader;
        private static Material s_ProjectedSpriteShadowMaskMaterial;

        private static readonly int k_ProjectedShadowLightPosWSID = Shader.PropertyToID("_ProjectedShadowLightPosWS");
        private static readonly int k_ShadowMaskTexID = Shader.PropertyToID("_ShadowMaskTex");

        // GameFramework: offset sprite shadow mask
        private const string k_OffsetSpriteShadowMaskShaderName = "GameFramework/OffsetSpriteShadow";
        private static Shader s_OffsetSpriteShadowMaskShader;
        private static Material s_OffsetSpriteShadowMaskMaterial;
        private static readonly int k_OffsetShadowLightPosWSID = Shader.PropertyToID("_OffsetShadowLightPosWS");
        private static readonly int k_OffsetShadowStrengthID = Shader.PropertyToID("_ShadowStrength");
        private static readonly int k_ShadowDistanceFadeParamsID = Shader.PropertyToID("_ShadowDistanceFadeParams");
        private static readonly int k_ShadowAlphaCutoffID = Shader.PropertyToID("_ShadowAlphaCutoff");
        private static readonly int k_OffsetShadowBaseOffsetID = Shader.PropertyToID("_BaseOffset");
        private static readonly int k_OffsetShadowOffsetPerUnitID = Shader.PropertyToID("_OffsetPerUnit");
        private static readonly int k_OffsetShadowMaxOffsetID = Shader.PropertyToID("_MaxOffset");
        private static readonly int k_OffsetShadowFadeUseXYDistanceID = Shader.PropertyToID("_OffsetShadowFadeUseXYDistance");
        private static readonly int k_OffsetShadowFadeLimitToXYRadiusID = Shader.PropertyToID("_OffsetShadowFadeLimitToXYRadius");
        private static readonly int k_OffsetShadowFadeXYRadiusID = Shader.PropertyToID("_OffsetShadowFadeXYRadius");
        private static readonly int k_ShadowStrengthID = Shader.PropertyToID("_ShadowStrength");
        private static readonly int k_ShadowFlattenYID = Shader.PropertyToID("_FlattenY");
        private static readonly int k_ShadowBaseOffsetID = Shader.PropertyToID("_BaseOffset");
        private static readonly int k_ShadowOffsetPerUnitID = Shader.PropertyToID("_OffsetPerUnit");
        private static readonly int k_ShadowMaxOffsetID = Shader.PropertyToID("_MaxOffset");

        private const string k_SpriteDepthOnlyShaderName = "GameFramework/SpriteDepthOnly";
        private static Shader s_SpriteDepthOnlyShader;
        private static Material s_SpriteDepthOnlyMaterial;
        private static readonly int k_SpriteDepthAlphaCutoffID = Shader.PropertyToID("_AlphaCutoff");

        private static readonly int k_OffsetShadowOccluderDepthID = Shader.PropertyToID("_GameFramework_OffsetShadowOccluderDepth");
        private static readonly int k_OffsetShadowOccluderDummyColorID = Shader.PropertyToID("_GameFramework_OffsetShadowOccluderDummyColor");
        private bool m_OffsetShadowOccluderAllocated;
        private bool m_OffsetShadowOccluderDepthBuilt;
        private int m_OffsetShadowOccluderWidth;
        private int m_OffsetShadowOccluderHeight;

        Material m_BlitMaterial;
        Material m_SamplingMaterial;

        private readonly Renderer2DData m_Renderer2DData;
        private readonly Texture2D m_FallOffLookup;
        private bool m_NeedsDepth;
        private short m_CameraSortingLayerBoundsIndex;

        public Render2DLightingPass(Renderer2DData rendererData, Material blitMaterial, Material samplingMaterial, Texture2D fallOffLookup)
        {
            m_Renderer2DData = rendererData;
            m_BlitMaterial = blitMaterial;
            m_SamplingMaterial = samplingMaterial;
            m_FallOffLookup = fallOffLookup;

            m_CameraSortingLayerBoundsIndex = m_Renderer2DData.GetCameraSortingLayerBoundsIndex();
        }

        internal void Setup(bool useDepth)
        {
            m_NeedsDepth = useDepth;
        }

        private void CopyCameraSortingLayerRenderTexture(ScriptableRenderContext context, RenderingData renderingData, RenderBufferStoreAction mainTargetStoreAction)
        {
            var cmd = renderingData.commandBuffer;

            this.CreateCameraSortingLayerRenderTexture(renderingData, cmd, m_Renderer2DData.cameraSortingLayerDownsamplingMethod);

            Material copyMaterial = m_SamplingMaterial;
            int passIndex = 0;
            if (m_Renderer2DData.cameraSortingLayerDownsamplingMethod != Downsampling._4xBox)
            {
                copyMaterial = m_BlitMaterial;
                passIndex = colorAttachmentHandle.rt.filterMode == FilterMode.Bilinear ? 1 : 0;
            }

            Blitter.BlitCameraTexture(cmd, colorAttachmentHandle, m_Renderer2DData.cameraSortingLayerRenderTarget, RenderBufferLoadAction.DontCare, RenderBufferStoreAction.Store, copyMaterial, passIndex);
            CoreUtils.SetRenderTarget(cmd,
                colorAttachmentHandle, RenderBufferLoadAction.Load, mainTargetStoreAction,
                depthAttachmentHandle, RenderBufferLoadAction.Load, mainTargetStoreAction,
                ClearFlag.None, Color.clear);
            cmd.SetGlobalTexture(m_Renderer2DData.cameraSortingLayerRenderTarget.name, m_Renderer2DData.cameraSortingLayerRenderTarget.nameID);
            context.ExecuteCommandBuffer(cmd);
            cmd.Clear();
        }

        private void DetermineWhenToResolve(int startIndex, int batchesDrawn, int batchCount, LayerBatch[] layerBatches,
            out int resolveDuringBatch, out bool resolveIsAfterCopy)
        {
            bool anyLightWithVolumetricShadows = false;
            var lights = m_Renderer2DData.lightCullResult.visibleLights;
            for (int i = 0; i < lights.Count; i++)
            {
                anyLightWithVolumetricShadows = lights[i].renderVolumetricShadows;
                if (anyLightWithVolumetricShadows)
                    break;
            }

            var lastVolumetricLightBatch = -1;
            if (anyLightWithVolumetricShadows)
            {
                for (int i = startIndex + batchesDrawn - 1; i >= startIndex; i--)
                {
                    if (layerBatches[i].lightStats.totalVolumetricUsage > 0)
                    {
                        lastVolumetricLightBatch = i;
                        break;
                    }
                }
            }

            if (m_Renderer2DData.useCameraSortingLayerTexture)
            {
                var cameraSortingLayerBoundsIndex = m_Renderer2DData.GetCameraSortingLayerBoundsIndex();
                var copyBatch = -1;
                for (int i = startIndex; i < startIndex + batchesDrawn; i++)
                {
                    var layerBatch = layerBatches[i];
                    if (cameraSortingLayerBoundsIndex >= layerBatch.layerRange.lowerBound && cameraSortingLayerBoundsIndex <= layerBatch.layerRange.upperBound)
                    {
                        copyBatch = i;
                        break;
                    }
                }

                resolveIsAfterCopy = copyBatch > lastVolumetricLightBatch;
                resolveDuringBatch = resolveIsAfterCopy ? copyBatch : lastVolumetricLightBatch;
            }
            else
            {
                resolveDuringBatch = lastVolumetricLightBatch;
                resolveIsAfterCopy = false;
            }
        }

        private void Render(ScriptableRenderContext context, CommandBuffer cmd, ref RenderingData renderingData, ref FilteringSettings filterSettings, DrawingSettings drawSettings)
        {
            UniversalCameraData cameraData = renderingData.frameData.Get<UniversalCameraData>();
            var activeDebugHandler = GetActiveDebugHandler(cameraData);
            if (activeDebugHandler != null)
            {
                UniversalRenderingData universalRenderingData = renderingData.universalRenderingData;
                RenderStateBlock renderStateBlock = new RenderStateBlock();
                var debugRendererLists = activeDebugHandler.CreateRendererListsWithDebugRenderState(context,
                    ref universalRenderingData.cullResults, ref drawSettings, ref filterSettings, ref renderStateBlock);
                debugRendererLists.DrawWithRendererList(CommandBufferHelpers.GetRasterCommandBuffer(renderingData.commandBuffer));
            }
            else
            {
                var param = new RendererListParams(renderingData.cullResults, drawSettings, filterSettings);
                var rl = context.CreateRendererList(ref param);
                cmd.DrawRendererList(rl);
            }
        }

        private static bool EnsureSpriteDepthOnlyMaterial()
        {
            if (s_SpriteDepthOnlyShader == null)
                s_SpriteDepthOnlyShader = Shader.Find(k_SpriteDepthOnlyShaderName);
            if (s_SpriteDepthOnlyShader == null)
                return false;
            if (s_SpriteDepthOnlyMaterial == null)
                s_SpriteDepthOnlyMaterial = CoreUtils.CreateEngineMaterial(s_SpriteDepthOnlyShader);
            return s_SpriteDepthOnlyMaterial != null;
        }

        private static bool TryGetSortingLayerBoundsIndex(int sortingLayerId, out short boundsIndex)
        {
            SortingLayer[] sortingLayers = Light2DManager.GetCachedSortingLayer();
            for (short i = 0; i < sortingLayers.Length; i++)
            {
                if (sortingLayers[i].id == sortingLayerId)
                {
                    boundsIndex = i;
                    return true;
                }
            }

            boundsIndex = short.MinValue;
            return false;
        }

        private int CreateProjectedSpriteShadowMask(
            ScriptableRenderContext context,
            CommandBuffer cmd,
            ref RenderingData renderingData,
            Camera camera,
            short casterLayerIndex,
            short receiverLayerIndex,
            ref LayerBatch layerBatch,
            ref RenderTextureDescriptor lightDesc)
        {
            if (!m_Renderer2DData.enableProjectedSpriteShadows)
                return -1;

            if (receiverLayerIndex < layerBatch.layerRange.lowerBound || receiverLayerIndex > layerBatch.layerRange.upperBound)
                return -1;
            if (!layerBatch.lightStats.useLights)
                return -1;

            if (s_ProjectedSpriteShadowMaskShader == null)
                s_ProjectedSpriteShadowMaskShader = Shader.Find(k_ProjectedSpriteShadowMaskShaderName);
            if (s_ProjectedSpriteShadowMaskShader == null)
                return -1;
            if (s_ProjectedSpriteShadowMaskMaterial == null)
                s_ProjectedSpriteShadowMaskMaterial = CoreUtils.CreateEngineMaterial(s_ProjectedSpriteShadowMaskShader);

            s_ProjectedSpriteShadowMaskMaterial.SetFloat(k_ShadowStrengthID, m_Renderer2DData.projectedSpriteShadowStrength);
            s_ProjectedSpriteShadowMaskMaterial.SetFloat(k_ShadowAlphaCutoffID, m_Renderer2DData.projectedSpriteShadowAlphaCutoff);
            s_ProjectedSpriteShadowMaskMaterial.SetVector(k_ShadowDistanceFadeParamsID, new Vector4(m_Renderer2DData.projectedSpriteShadowDistanceFadeStart, m_Renderer2DData.projectedSpriteShadowDistanceFadeEnd, 0, 0));
            s_ProjectedSpriteShadowMaskMaterial.SetFloat(k_ShadowFlattenYID, m_Renderer2DData.projectedSpriteShadowFlattenY);
            s_ProjectedSpriteShadowMaskMaterial.SetFloat(k_ShadowBaseOffsetID, m_Renderer2DData.projectedSpriteShadowBaseOffset);
            s_ProjectedSpriteShadowMaskMaterial.SetFloat(k_ShadowOffsetPerUnitID, m_Renderer2DData.projectedSpriteShadowOffsetPerUnit);
            s_ProjectedSpriteShadowMaskMaterial.SetFloat(k_ShadowMaxOffsetID, m_Renderer2DData.projectedSpriteShadowMaxOffset);

            var shadowDrawSettings = CreateDrawingSettings(k_ShadowCasterShaderTagsLitOnly, ref renderingData, SortingCriteria.CommonTransparent);
            shadowDrawSettings.enableDynamicBatching = true;
            shadowDrawSettings.enableInstancing = true;
            var sortSettings = shadowDrawSettings.sortingSettings;
            RendererLighting.GetTransparencySortingMode(m_Renderer2DData, camera, ref sortSettings);
            shadowDrawSettings.sortingSettings = sortSettings;
            shadowDrawSettings.overrideMaterial = s_ProjectedSpriteShadowMaskMaterial;
            shadowDrawSettings.overrideMaterialPassIndex = 0;

            var shadowFilter = FilteringSettings.defaultValue;
            shadowFilter.renderQueueRange = RenderQueueRange.all;
            shadowFilter.layerMask = -1;
            shadowFilter.renderingLayerMask = 0xFFFFFFFF;
            shadowFilter.sortingLayerRange = new SortingLayerRange(casterLayerIndex, casterLayerIndex);

            var blendStylesUsed = layerBatch.lightStats.blendStylesUsed;
            if (blendStylesUsed == 0)
                return -1;

            if (!global::SpriteShadowSource2DRegistry.HasAny())
                return -1;

            var shadowMaskId = Shader.PropertyToID("_GameFramework_ProjectedSpriteShadowMask");
            var shadowDesc = lightDesc;
            shadowDesc.depthBufferBits = 0;
            shadowDesc.msaaSamples = 1;
            shadowDesc.graphicsFormat = UnityEngine.Experimental.Rendering.GraphicsFormat.R8G8B8A8_UNorm;

            var projectedShadowScale = Mathf.Clamp(m_Renderer2DData.projectedSpriteShadowRenderTextureScale, 0.01f, 1.0f);
            shadowDesc.width = Mathf.Max(1, (int)(lightDesc.width * projectedShadowScale));
            shadowDesc.height = Mathf.Max(1, (int)(lightDesc.height * projectedShadowScale));

            cmd.GetTemporaryRT(shadowMaskId, shadowDesc, FilterMode.Bilinear);
            cmd.SetRenderTarget(shadowMaskId, RenderBufferLoadAction.DontCare, RenderBufferStoreAction.Store);
            cmd.SetViewport(new Rect(0, 0, shadowDesc.width, shadowDesc.height));
            cmd.ClearRenderTarget(false, true, Color.white);

            using (ListPool<global::SpriteShadowSource2D>.Get(out var shadowSources))
            {
                global::SpriteShadowSource2DRegistry.GetVisibleSources(shadowSources, camera);
                for (int i = 0; i < shadowSources.Count; i++)
                {
                    var src = shadowSources[i];
                    if (src == null)
                        continue;

                    var pos = src.transform.position;
                    s_ProjectedSpriteShadowMaskMaterial.SetVector(k_ProjectedShadowLightPosWSID, new Vector4(pos.x, pos.y, pos.z, 1));

                    var rlParams = new RendererListParams(renderingData.cullResults, shadowDrawSettings, shadowFilter);
                    var rl = context.CreateRendererList(ref rlParams);
                    cmd.DrawRendererList(rl);
                }
            }

            cmd.SetGlobalTexture(k_ShadowMaskTexID, shadowMaskId);

            return shadowMaskId;
        }

        private int CreateOffsetSpriteShadowMask(
            ScriptableRenderContext context,
            CommandBuffer cmd,
            ref RenderingData renderingData,
            Camera camera,
            short casterLayerIndex,
            ref LayerBatch layerBatch,
            ref RenderTextureDescriptor lightDesc)
        {
            if (!m_Renderer2DData.enableOffsetSpriteShadows)
                return -1;

            if (casterLayerIndex < layerBatch.layerRange.lowerBound || casterLayerIndex > layerBatch.layerRange.upperBound)
                return -1;
            if (!layerBatch.lightStats.useLights)
                return -1;

            if (s_OffsetSpriteShadowMaskShader == null)
                s_OffsetSpriteShadowMaskShader = Shader.Find(k_OffsetSpriteShadowMaskShaderName);
            if (s_OffsetSpriteShadowMaskShader == null)
                return -1;
            if (s_OffsetSpriteShadowMaskMaterial == null)
                s_OffsetSpriteShadowMaskMaterial = CoreUtils.CreateEngineMaterial(s_OffsetSpriteShadowMaskShader);

            s_OffsetSpriteShadowMaskMaterial.SetFloat(k_OffsetShadowStrengthID, m_Renderer2DData.offsetSpriteShadowStrength);
            s_OffsetSpriteShadowMaskMaterial.SetFloat(k_ShadowAlphaCutoffID, m_Renderer2DData.offsetSpriteShadowAlphaCutoff);
            s_OffsetSpriteShadowMaskMaterial.SetVector(k_ShadowDistanceFadeParamsID, new Vector4(m_Renderer2DData.offsetSpriteShadowDistanceFadeStart, m_Renderer2DData.offsetSpriteShadowDistanceFadeEnd, 0, 0));
            s_OffsetSpriteShadowMaskMaterial.SetFloat(k_OffsetShadowFadeUseXYDistanceID, m_Renderer2DData.offsetSpriteShadowDistanceFadeUseXY ? 1.0f : 0.0f);
            s_OffsetSpriteShadowMaskMaterial.SetFloat(k_OffsetShadowFadeLimitToXYRadiusID, m_Renderer2DData.offsetSpriteShadowDistanceFadeLimitToXYRadius ? 1.0f : 0.0f);
            s_OffsetSpriteShadowMaskMaterial.SetFloat(k_OffsetShadowFadeXYRadiusID, m_Renderer2DData.offsetSpriteShadowDistanceFadeXYRadius);
            s_OffsetSpriteShadowMaskMaterial.SetFloat(k_OffsetShadowBaseOffsetID, m_Renderer2DData.offsetSpriteShadowBaseOffset);
            s_OffsetSpriteShadowMaskMaterial.SetFloat(k_OffsetShadowOffsetPerUnitID, m_Renderer2DData.offsetSpriteShadowOffsetPerUnit);
            s_OffsetSpriteShadowMaskMaterial.SetFloat(k_OffsetShadowMaxOffsetID, m_Renderer2DData.offsetSpriteShadowMaxOffset);

            var shadowDrawSettings = CreateDrawingSettings(k_ShadowCasterShaderTagsLitOnly, ref renderingData, SortingCriteria.CommonTransparent);
            shadowDrawSettings.enableDynamicBatching = true;
            shadowDrawSettings.enableInstancing = true;
            var sortSettings = shadowDrawSettings.sortingSettings;
            RendererLighting.GetTransparencySortingMode(m_Renderer2DData, camera, ref sortSettings);
            shadowDrawSettings.sortingSettings = sortSettings;
            shadowDrawSettings.overrideMaterial = s_OffsetSpriteShadowMaskMaterial;
            shadowDrawSettings.overrideMaterialPassIndex = 0;

            var shadowFilter = FilteringSettings.defaultValue;
            shadowFilter.renderQueueRange = RenderQueueRange.all;
            shadowFilter.layerMask = -1;
            shadowFilter.renderingLayerMask = 0xFFFFFFFF;
            shadowFilter.sortingLayerRange = new SortingLayerRange(casterLayerIndex, casterLayerIndex);

            var blendStylesUsed = layerBatch.lightStats.blendStylesUsed;
            if (blendStylesUsed == 0)
                return -1;

            if (!global::SpriteShadowSource2DRegistry.HasAny())
                return -1;

            var shadowMaskId = Shader.PropertyToID("_GameFramework_OffsetSpriteShadowMask");
            var shadowDesc = lightDesc;
            shadowDesc.depthBufferBits = 0;
            shadowDesc.msaaSamples = 1;
            shadowDesc.graphicsFormat = UnityEngine.Experimental.Rendering.GraphicsFormat.R8G8B8A8_UNorm;

            var offsetShadowScale = Mathf.Clamp(m_Renderer2DData.offsetSpriteShadowRenderTextureScale, 0.01f, 1.0f);
            shadowDesc.width = Mathf.Max(1, (int)(lightDesc.width * offsetShadowScale));
            shadowDesc.height = Mathf.Max(1, (int)(lightDesc.height * offsetShadowScale));

            cmd.GetTemporaryRT(shadowMaskId, shadowDesc, FilterMode.Bilinear);

            bool useDepthOcclusion = m_Renderer2DData.offsetSpriteShadowDepthOcclusion && EnsureSpriteDepthOnlyMaterial();
            if (useDepthOcclusion)
            {
                EnsureOffsetShadowOccluderDepth(context, cmd, ref renderingData, camera, shadowDesc.width, shadowDesc.height);

                shadowDrawSettings.overrideMaterialPassIndex = 2;

                CoreUtils.SetRenderTarget(cmd,
                    shadowMaskId, RenderBufferLoadAction.DontCare, RenderBufferStoreAction.Store,
                    k_OffsetShadowOccluderDepthID, RenderBufferLoadAction.Load, RenderBufferStoreAction.Store,
                    ClearFlag.Color, Color.white);
                cmd.SetViewport(new Rect(0, 0, shadowDesc.width, shadowDesc.height));
            }
            else
            {
                cmd.SetRenderTarget(shadowMaskId, RenderBufferLoadAction.DontCare, RenderBufferStoreAction.Store);
                cmd.SetViewport(new Rect(0, 0, shadowDesc.width, shadowDesc.height));
                cmd.ClearRenderTarget(false, true, Color.white);
            }

            using (ListPool<global::SpriteShadowSource2D>.Get(out var shadowSources))
            {
                global::SpriteShadowSource2DRegistry.GetVisibleSources(shadowSources, camera);
                for (int i = 0; i < shadowSources.Count; i++)
                {
                    var src = shadowSources[i];
                    if (src == null)
                        continue;

                    var pos = src.transform.position;
                    s_OffsetSpriteShadowMaskMaterial.SetVector(k_OffsetShadowLightPosWSID, new Vector4(pos.x, pos.y, pos.z, 1));

                    var rlParams = new RendererListParams(renderingData.cullResults, shadowDrawSettings, shadowFilter);
                    var rl = context.CreateRendererList(ref rlParams);
                    cmd.DrawRendererList(rl);
                }
            }

            return shadowMaskId;
        }

        private void EnsureOffsetShadowOccluderDepth(
            ScriptableRenderContext context,
            CommandBuffer cmd,
            ref RenderingData renderingData,
            Camera camera,
            int width,
            int height)
        {
            if (!m_OffsetShadowOccluderAllocated || m_OffsetShadowOccluderWidth != width || m_OffsetShadowOccluderHeight != height)
            {
                if (m_OffsetShadowOccluderAllocated)
                {
                    cmd.ReleaseTemporaryRT(k_OffsetShadowOccluderDepthID);
                    cmd.ReleaseTemporaryRT(k_OffsetShadowOccluderDummyColorID);
                }

                var dummyDesc = new RenderTextureDescriptor(width, height)
                {
                    depthBufferBits = 0,
                    msaaSamples = 1,
                    graphicsFormat = UnityEngine.Experimental.Rendering.GraphicsFormat.R8G8B8A8_UNorm
                };

                var depthDesc = new RenderTextureDescriptor(width, height)
                {
                    graphicsFormat = UnityEngine.Experimental.Rendering.GraphicsFormat.None,
                    colorFormat = RenderTextureFormat.Depth,
                    depthStencilFormat = CoreUtils.GetDefaultDepthStencilFormat(),
                    depthBufferBits = 32,
                    msaaSamples = 1
                };

                cmd.GetTemporaryRT(k_OffsetShadowOccluderDummyColorID, dummyDesc, FilterMode.Point);
                cmd.GetTemporaryRT(k_OffsetShadowOccluderDepthID, depthDesc, FilterMode.Point);

                m_OffsetShadowOccluderAllocated = true;
                m_OffsetShadowOccluderWidth = width;
                m_OffsetShadowOccluderHeight = height;
                m_OffsetShadowOccluderDepthBuilt = false;
            }

            if (m_OffsetShadowOccluderDepthBuilt)
                return;

            s_SpriteDepthOnlyMaterial.SetFloat(k_SpriteDepthAlphaCutoffID, m_Renderer2DData.offsetSpriteShadowAlphaCutoff);

            CoreUtils.SetRenderTarget(cmd,
                k_OffsetShadowOccluderDummyColorID, RenderBufferLoadAction.DontCare, RenderBufferStoreAction.DontCare,
                k_OffsetShadowOccluderDepthID, RenderBufferLoadAction.DontCare, RenderBufferStoreAction.Store,
                ClearFlag.Depth, Color.clear);
            cmd.SetViewport(new Rect(0, 0, m_OffsetShadowOccluderWidth, m_OffsetShadowOccluderHeight));

            var depthDrawSettings = CreateDrawingSettings(k_ShaderTags, ref renderingData, SortingCriteria.CommonTransparent);
            depthDrawSettings.enableDynamicBatching = true;
            depthDrawSettings.enableInstancing = true;
            var depthSortSettings = depthDrawSettings.sortingSettings;
            RendererLighting.GetTransparencySortingMode(m_Renderer2DData, camera, ref depthSortSettings);
            depthDrawSettings.sortingSettings = depthSortSettings;
            depthDrawSettings.overrideMaterial = s_SpriteDepthOnlyMaterial;
            depthDrawSettings.overrideMaterialPassIndex = 0;

            var occluderFilter = FilteringSettings.defaultValue;
            occluderFilter.renderQueueRange = RenderQueueRange.all;
            occluderFilter.layerMask = -1;
            occluderFilter.renderingLayerMask = 0xFFFFFFFF;

            var casterLayerIds = m_Renderer2DData.offsetSpriteShadowCasterSortingLayers;
            if (casterLayerIds != null && casterLayerIds.Length > 0)
            {
                var casterBounds = new int[casterLayerIds.Length];
                int casterBoundsCount = 0;
                for (int i = 0; i < casterLayerIds.Length; i++)
                {
                    if (TryGetSortingLayerBoundsIndex(casterLayerIds[i], out var boundsIndex))
                        casterBounds[casterBoundsCount++] = boundsIndex;
                }

                if (casterBoundsCount > 0)
                {
                    Array.Sort(casterBounds, 0, casterBoundsCount);

                    int rangeStart = casterBounds[0];
                    int prev = casterBounds[0];
                    for (int i = 1; i <= casterBoundsCount; i++)
                    {
                        int current = (i < casterBoundsCount) ? casterBounds[i] : int.MaxValue;
                        if (i == casterBoundsCount || current > prev + 1)
                        {
                            occluderFilter.sortingLayerRange = new SortingLayerRange((short)rangeStart, (short)prev);
                            Render(context, cmd, ref renderingData, ref occluderFilter, depthDrawSettings);

                            if (i == casterBoundsCount)
                                break;
                            rangeStart = current;
                        }

                        prev = current;
                    }
                }
            }

            m_OffsetShadowOccluderDepthBuilt = true;
        }

        private void ReleaseOffsetShadowOccluderDepth(CommandBuffer cmd)
        {
            if (!m_OffsetShadowOccluderAllocated)
                return;

            cmd.ReleaseTemporaryRT(k_OffsetShadowOccluderDepthID);
            cmd.ReleaseTemporaryRT(k_OffsetShadowOccluderDummyColorID);
            m_OffsetShadowOccluderAllocated = false;
            m_OffsetShadowOccluderDepthBuilt = false;
            m_OffsetShadowOccluderWidth = 0;
            m_OffsetShadowOccluderHeight = 0;
        }

        private void ApplyShadowMaskToLightTextures(CommandBuffer cmd, int shadowMaskId, ref LayerBatch layerBatch, ref RenderTextureDescriptor lightDesc)
        {
            if (!layerBatch.lightStats.useLights)
                return;

            var blendStylesUsed = layerBatch.lightStats.blendStylesUsed;
            if (blendStylesUsed == 0)
                return;

            if (!RendererLighting.TryGetProjectedSpriteShadowMultiplyMaterial(out var multiplyMat))
                return;

            cmd.SetGlobalTexture(k_ShadowMaskTexID, shadowMaskId);

            var blendStylesCount = m_Renderer2DData.lightBlendStyles.Length;
            for (var blendStyleIndex = 0; blendStyleIndex < blendStylesCount; blendStyleIndex++)
            {
                var blendStyleMask = (uint)(1 << blendStyleIndex);
                var blendStyleUsed = (blendStylesUsed & blendStyleMask) > 0;
                if (!blendStyleUsed)
                    continue;

                var identifier = layerBatch.GetRTId(cmd, lightDesc, blendStyleIndex);
                cmd.SetRenderTarget(identifier, RenderBufferLoadAction.Load, RenderBufferStoreAction.Store);
                cmd.SetViewport(new Rect(0, 0, lightDesc.width, lightDesc.height));
                CoreUtils.DrawFullScreen(cmd, multiplyMat);
            }
        }

        private static void ReleaseProjectedSpriteShadowMask(CommandBuffer cmd, int shadowMaskId)
        {
            cmd.ReleaseTemporaryRT(shadowMaskId);
        }

        private void ApplyAfterAllLightModificationsToLightTextures(
            CommandBuffer cmd,
            Camera camera,
            ref LayerBatch layerBatch,
            ref RenderTextureDescriptor lightDesc)
        {
            if (!layerBatch.lightStats.useLights)
                return;

            var blendStylesUsed = layerBatch.lightStats.blendStylesUsed;
            if (blendStylesUsed == 0)
                return;

            var blendStylesCount = m_Renderer2DData.lightBlendStyles.Length;
            for (var blendStyleIndex = 0; blendStyleIndex < blendStylesCount; blendStyleIndex++)
            {
                var blendStyleMask = (uint)(1 << blendStyleIndex);
                var blendStyleUsed = (blendStylesUsed & blendStyleMask) > 0;
                if (!blendStyleUsed)
                    continue;

                var identifier = layerBatch.GetRTId(cmd, lightDesc, blendStyleIndex);
                RendererLighting.ApplyLightModifications(m_Renderer2DData, cmd, camera, layerBatch.startLayerID, identifier, lightDesc);
            }
        }

        private int DrawLayerBatches(
            LayerBatch[] layerBatches,
            int batchCount,
            int startIndex,
            CommandBuffer cmd,
            ScriptableRenderContext context,
            ref RenderingData renderingData,
            ref DrawingSettings normalsDrawSettings,
            ref DrawingSettings drawSettings,
            ref RenderTextureDescriptor desc)
        {
            UniversalCameraData cameraData = renderingData.frameData.Get<UniversalCameraData>();

            // GameFramework: precompute projected shadow settings once for this batch set.
            bool applyProjectedShadows = false;
            short casterLayerIndex = short.MinValue;
            short receiverLayerIndex = short.MinValue;
            if (m_Renderer2DData.enableProjectedSpriteShadows &&
                TryGetSortingLayerBoundsIndex(m_Renderer2DData.projectedSpriteShadowCasterSortingLayer, out casterLayerIndex) &&
                TryGetSortingLayerBoundsIndex(m_Renderer2DData.projectedSpriteShadowReceiverSortingLayer, out receiverLayerIndex))
            {
                applyProjectedShadows = true;
            }

            var debugHandler = GetActiveDebugHandler(cameraData);
            bool drawLights = debugHandler?.IsLightingActive ?? true;
            var batchesDrawn = 0;
            var rtCount = 0U;

            // Account for sprite mask interaction with normals. Only clear normals at the start as we require stencil for sprite mask in different layer batches
            bool normalsFirstClear = true;

            // Draw lights
            using (new ProfilingScope(cmd, m_ProfilingDrawLights))
            {
                for (var i = startIndex; i < batchCount; ++i)
                {
                    ref var layerBatch = ref layerBatches[i];

                    var blendStyleMask = layerBatch.lightStats.blendStylesUsed;
                    var blendStyleCount = 0U;
                    while (blendStyleMask > 0)
                    {
                        blendStyleCount += blendStyleMask & 1;
                        blendStyleMask >>= 1;
                    }

                    rtCount += blendStyleCount;

                    if (rtCount > LayerUtility.maxTextureCount)
                        break;

                    batchesDrawn++;

                    if (layerBatch.useNormals)
                    {
                        LayerUtility.GetFilterSettings(m_Renderer2DData, ref layerBatch, out var filterSettings);
                        var depthTarget = m_NeedsDepth ? depthAttachmentHandle : null;
                        this.RenderNormals(context, renderingData, normalsDrawSettings, filterSettings, depthTarget, normalsFirstClear);
						normalsFirstClear = false;
                    }

                    using (new ProfilingScope(cmd, m_ProfilingDrawLightTextures))
                    {
                        // GameFramework: build projected sprite shadow mask before lighting.
                        var shadowMaskId = -1;
                        var shadowMaskActive = false;

                        // GameFramework: build offset sprite shadow mask.
                        var offsetShadowMaskId = -1;
                        var offsetShadowMaskActive = false;

                        if (applyProjectedShadows)
                        {
                            shadowMaskId = CreateProjectedSpriteShadowMask(
                                context,
                                cmd,
                                ref renderingData,
                                cameraData.camera,
                                casterLayerIndex,
                                receiverLayerIndex,
                                ref layerBatch,
                                ref desc);

                            shadowMaskActive = shadowMaskId != -1;
                        }

                        if (m_Renderer2DData.enableOffsetSpriteShadows)
                        {
                            bool isOffsetCasterLayer = m_Renderer2DData.IsOffsetSpriteShadowCasterLayer(layerBatch.startLayerID);
                            if (isOffsetCasterLayer && TryGetSortingLayerBoundsIndex(layerBatch.startLayerID, out short offsetCasterLayerIndex))
                            {
                                offsetShadowMaskId = CreateOffsetSpriteShadowMask(
                                    context,
                                    cmd,
                                    ref renderingData,
                                    cameraData.camera,
                                    offsetCasterLayerIndex,
                                    ref layerBatch,
                                    ref desc);
                            }

                            offsetShadowMaskActive = offsetShadowMaskId != -1;
                        }

                        RendererLighting.SetProjectedSpriteShadowMaskActive(shadowMaskActive);
                        RendererLighting.SetProjectedSpriteShadowMaskTexId(shadowMaskActive ? shadowMaskId : 0);

                        RendererLighting.SetOffsetSpriteShadowMaskActive(offsetShadowMaskActive);
                        RendererLighting.SetOffsetSpriteShadowMaskTexId(offsetShadowMaskActive ? offsetShadowMaskId : 0);

                        this.RenderLights(renderingData, cmd, ref layerBatch, ref desc);
                        RendererLighting.SetProjectedSpriteShadowMaskActive(false);
                        RendererLighting.SetProjectedSpriteShadowMaskTexId(0);
                        RendererLighting.SetOffsetSpriteShadowMaskActive(false);
                        RendererLighting.SetOffsetSpriteShadowMaskTexId(0);

                        if (shadowMaskActive)
                            ReleaseProjectedSpriteShadowMask(cmd, shadowMaskId);

                        if (offsetShadowMaskActive)
                            cmd.ReleaseTemporaryRT(offsetShadowMaskId);
                    }

                    // GameFramework: apply AfterAll modifications after shadow blending.
                    ApplyAfterAllLightModificationsToLightTextures(cmd, cameraData.camera, ref layerBatch, ref desc);
                }
            }

            // Determine when to resolve in case we use MSAA
            var msaaEnabled = renderingData.cameraData.cameraTargetDescriptor.msaaSamples > 1;
            var isFinalBatchSet = startIndex + batchesDrawn >= batchCount;
            var resolveDuringBatch = -1;
            var resolveIsAfterCopy = false;
            if (msaaEnabled && isFinalBatchSet)
                DetermineWhenToResolve(startIndex, batchesDrawn, batchCount, layerBatches, out resolveDuringBatch, out resolveIsAfterCopy);


            // Draw renderers
            var blendStylesCount = m_Renderer2DData.lightBlendStyles.Length;
            using (new ProfilingScope(cmd, m_ProfilingDrawRenderers))
            {
                RenderBufferStoreAction initialStoreAction;
                if (msaaEnabled)
                    initialStoreAction = resolveDuringBatch < startIndex ? RenderBufferStoreAction.Resolve : RenderBufferStoreAction.StoreAndResolve;
                else
                    initialStoreAction = RenderBufferStoreAction.Store;
                CoreUtils.SetRenderTarget(cmd,
                    colorAttachmentHandle, RenderBufferLoadAction.Load, initialStoreAction,
                    depthAttachmentHandle, RenderBufferLoadAction.Load, initialStoreAction,
                    ClearFlag.None, Color.clear);

                for (var i = startIndex; i < startIndex + batchesDrawn; i++)
                {
                    using (new ProfilingScope(cmd, m_ProfilingDrawLayerBatch))
                    {
                        // This is a local copy of the array element (it's a struct). Remember to add a ref here if you need to modify the real thing.
                        var layerBatch = layerBatches[i];

                        if (layerBatch.lightStats.useLights)
                        {
                            for (var blendStyleIndex = 0; blendStyleIndex < blendStylesCount; blendStyleIndex++)
                            {
                                var blendStyleMask = (uint)(1 << blendStyleIndex);
                                var blendStyleUsed = (layerBatch.lightStats.blendStylesUsed & blendStyleMask) > 0;

                                if (blendStyleUsed)
                                {
                                    var identifier = layerBatch.GetRTId(cmd, desc, blendStyleIndex);
                                    cmd.SetGlobalTexture(k_ShapeLightTextureIDs[blendStyleIndex], identifier);
                                }

                                RendererLighting.EnableBlendStyle(CommandBufferHelpers.GetRasterCommandBuffer(cmd), blendStyleIndex, blendStyleUsed);
                            }
                        }
                        else
                        {
                            for (var blendStyleIndex = 0; blendStyleIndex < k_ShapeLightTextureIDs.Length; blendStyleIndex++)
                            {
                                cmd.SetGlobalTexture(k_ShapeLightTextureIDs[blendStyleIndex], Texture2D.blackTexture);
                                RendererLighting.EnableBlendStyle(CommandBufferHelpers.GetRasterCommandBuffer(cmd), blendStyleIndex, blendStyleIndex == 0);
                            }
                        }

                        context.ExecuteCommandBuffer(cmd);
                        cmd.Clear();

                        short cameraSortingLayerBoundsIndex = m_Renderer2DData.GetCameraSortingLayerBoundsIndex();

                        RenderBufferStoreAction copyStoreAction;
                        if (msaaEnabled)
                            copyStoreAction = resolveDuringBatch == i && resolveIsAfterCopy ? RenderBufferStoreAction.Resolve : RenderBufferStoreAction.StoreAndResolve;
                        else
                            copyStoreAction = RenderBufferStoreAction.Store;


                        LayerUtility.GetFilterSettings(m_Renderer2DData, ref layerBatch, out var filterSettings);

                        Render(context, cmd, ref renderingData, ref filterSettings, drawSettings);

                        if (m_Renderer2DData.useCameraSortingLayerTexture)
                        {
                            if (cameraSortingLayerBoundsIndex >= layerBatch.layerRange.lowerBound && cameraSortingLayerBoundsIndex <= layerBatch.layerRange.upperBound)
                            {
                                CopyCameraSortingLayerRenderTexture(context, renderingData, copyStoreAction);
                            }
                        }

                        RendererLighting.DisableAllKeywords(CommandBufferHelpers.GetRasterCommandBuffer(cmd));

                        // Draw light volumes
                        if (drawLights && (layerBatch.lightStats.totalVolumetricUsage > 0))
                        {
                            var sampleName = "Render 2D Light Volumes";
                            cmd.BeginSample(sampleName);

                            RenderBufferStoreAction storeAction;
                            if (msaaEnabled)
                                storeAction = resolveDuringBatch == i && !resolveIsAfterCopy ? RenderBufferStoreAction.Resolve : RenderBufferStoreAction.StoreAndResolve;
                            else
                                storeAction = RenderBufferStoreAction.Store;
                            this.RenderLightVolumes(renderingData, cmd, ref layerBatch, colorAttachmentHandle.nameID, depthAttachmentHandle.nameID,
                                RenderBufferStoreAction.Store, storeAction, false, m_Renderer2DData.lightCullResult.visibleLights);

                            cmd.EndSample(sampleName);
                        }
                    }
                }
            }

            for (var i = startIndex; i < startIndex + batchesDrawn; ++i)
            {
                ref var layerBatch = ref layerBatches[i];
                layerBatch.ReleaseRT(cmd);
            }

            return batchesDrawn;
        }

        [Obsolete(DeprecationMessage.CompatibilityScriptingAPIObsoleteFrom2023_3)]
        public override void Execute(ScriptableRenderContext context, ref RenderingData renderingData)
        {
            var isLitView = true;

#if UNITY_EDITOR
            if (renderingData.cameraData.isSceneViewCamera && UnityEditor.SceneView.currentDrawingSceneView != null)
                isLitView = UnityEditor.SceneView.currentDrawingSceneView.sceneLighting;

            if (renderingData.cameraData.camera.cameraType == CameraType.Preview)
                isLitView = false;
#endif
            var camera = renderingData.cameraData.camera;
            var filterSettings = FilteringSettings.defaultValue;
            filterSettings.renderQueueRange = RenderQueueRange.all;
            filterSettings.layerMask = -1;
            filterSettings.renderingLayerMask = 0xFFFFFFFF;
            filterSettings.sortingLayerRange = SortingLayerRange.all;

            LayerUtility.InitializeBudget(m_Renderer2DData.lightRenderTextureMemoryBudget);
            ShadowRendering.InitializeBudget(m_Renderer2DData.shadowRenderTextureMemoryBudget);
            RendererLighting.lightBatch.Reset();

            // Set screenParams when pixel perfect camera is used with the reference resolution
            camera.TryGetComponent(out PixelPerfectCamera pixelPerfectCamera);
            if (pixelPerfectCamera != null && pixelPerfectCamera.enabled && pixelPerfectCamera.offscreenRTSize != Vector2Int.zero)
            {
                var cameraWidth = pixelPerfectCamera.offscreenRTSize.x;
                var cameraHeight = pixelPerfectCamera.offscreenRTSize.y;
                renderingData.commandBuffer.SetGlobalVector(ShaderPropertyId.screenParams, new Vector4(cameraWidth, cameraHeight, 1.0f + 1.0f / cameraWidth, 1.0f + 1.0f / cameraHeight));
            }

            var isSceneLit = m_Renderer2DData.lightCullResult.IsSceneLit() || global::MeshLight2DRegistry.HasAny();
            if (isSceneLit && isLitView)
            {
                var combinedDrawSettings = CreateDrawingSettings(k_ShaderTags, ref renderingData, SortingCriteria.CommonTransparent);
                var normalsDrawSettings = CreateDrawingSettings(k_NormalsRenderingPassName, ref renderingData, SortingCriteria.CommonTransparent);

                var sortSettings = combinedDrawSettings.sortingSettings;
                RendererLighting.GetTransparencySortingMode(m_Renderer2DData, camera, ref sortSettings);
                combinedDrawSettings.sortingSettings = sortSettings;
                normalsDrawSettings.sortingSettings = sortSettings;

                var cmd = renderingData.commandBuffer;
                cmd.SetGlobalFloat(k_HDREmulationScaleID, m_Renderer2DData.hdrEmulationScale);
                cmd.SetGlobalFloat(k_InverseHDREmulationScaleID, 1.0f / m_Renderer2DData.hdrEmulationScale);
                cmd.SetGlobalColor(k_RendererColorID, Color.white);
                cmd.SetGlobalTexture(k_FalloffLookupID, m_FallOffLookup);
                cmd.SetGlobalTexture(k_LightLookupID, Light2DLookupTexture.GetLightLookupTexture());
                RendererLighting.SetLightShaderGlobals(m_Renderer2DData, CommandBufferHelpers.GetRasterCommandBuffer(cmd));

                var desc = this.GetBlendStyleRenderTextureDesc(renderingData);

                ShadowRendering.CallOnBeforeRender(renderingData.cameraData.camera, m_Renderer2DData.lightCullResult);

                var layerBatches = LayerUtility.CalculateBatches(m_Renderer2DData, out var batchCount);
                var batchesDrawn = 0;

                m_OffsetShadowOccluderDepthBuilt = false;

                for (var i = 0; i < batchCount; i += batchesDrawn)
                    batchesDrawn = DrawLayerBatches(layerBatches, batchCount, i, cmd, context, ref renderingData, ref normalsDrawSettings, ref combinedDrawSettings, ref desc);

                ReleaseOffsetShadowOccluderDepth(cmd);

                RendererLighting.DisableAllKeywords(CommandBufferHelpers.GetRasterCommandBuffer(cmd));
                context.ExecuteCommandBuffer(cmd);
                cmd.Clear();
            }
            else
            {
                var unlitDrawSettings = CreateDrawingSettings(k_ShaderTags, ref renderingData, SortingCriteria.CommonTransparent);
                var msaaEnabled = renderingData.cameraData.cameraTargetDescriptor.msaaSamples > 1;
                var storeAction = msaaEnabled ? RenderBufferStoreAction.Resolve : RenderBufferStoreAction.Store;

                var sortSettings = unlitDrawSettings.sortingSettings;
                RendererLighting.GetTransparencySortingMode(m_Renderer2DData, camera, ref sortSettings);
                unlitDrawSettings.sortingSettings = sortSettings;

                var cmd = renderingData.commandBuffer;
                using (new ProfilingScope(cmd, m_ProfilingSamplerUnlit))
                {
                    CoreUtils.SetRenderTarget(cmd,
                        colorAttachmentHandle, RenderBufferLoadAction.Load, storeAction,
                        depthAttachmentHandle, RenderBufferLoadAction.Load, storeAction,
                        ClearFlag.None, Color.clear);

                    cmd.SetGlobalColor(k_RendererColorID, Color.white);

                    for (var blendStyleIndex = 0; blendStyleIndex < k_ShapeLightTextureIDs.Length; blendStyleIndex++)
                    {
                        if (blendStyleIndex == 0)
                            cmd.SetGlobalTexture(k_ShapeLightTextureIDs[blendStyleIndex], Texture2D.blackTexture);

                        RendererLighting.EnableBlendStyle(CommandBufferHelpers.GetRasterCommandBuffer(cmd), blendStyleIndex, blendStyleIndex == 0);
                    }
                }

                RendererLighting.DisableAllKeywords(CommandBufferHelpers.GetRasterCommandBuffer(cmd));
                context.ExecuteCommandBuffer(cmd);
                cmd.Clear();

                Profiler.BeginSample("Render Sprites Unlit");
                if (m_Renderer2DData.useCameraSortingLayerTexture)
                {
                    filterSettings.sortingLayerRange = new SortingLayerRange(short.MinValue, m_CameraSortingLayerBoundsIndex);
                    Render(context, cmd, ref renderingData, ref filterSettings, unlitDrawSettings);

                    CopyCameraSortingLayerRenderTexture(context, renderingData, storeAction);

                    filterSettings.sortingLayerRange = new SortingLayerRange((short)(m_CameraSortingLayerBoundsIndex + 1), short.MaxValue);
                    Render(context, cmd, ref renderingData, ref filterSettings, unlitDrawSettings);
                }
                else
                {
                    Render(context, cmd, ref renderingData, ref filterSettings, unlitDrawSettings);
                }

                Profiler.EndSample();
            }

            filterSettings.sortingLayerRange = SortingLayerRange.all;

            RendererList objectsWithErrorRendererList = RendererList.nullRendererList;
            RenderingUtils.CreateRendererListObjectsWithError(context, ref renderingData.cullResults, camera, filterSettings, SortingCriteria.None, ref objectsWithErrorRendererList);
            RenderingUtils.DrawRendererListObjectsWithError(CommandBufferHelpers.GetRasterCommandBuffer(renderingData.commandBuffer), ref objectsWithErrorRendererList);
        }

        Renderer2DData IRenderPass2D.rendererData
        {
            get { return m_Renderer2DData; }
        }

        public void Dispose()
        {
            m_Renderer2DData.normalsRenderTarget?.Release();
            m_Renderer2DData.normalsRenderTarget = null;
            m_Renderer2DData.cameraSortingLayerRenderTarget?.Release();
            m_Renderer2DData.cameraSortingLayerRenderTarget = null;
            m_Renderer2DData.sdfRenderTarget?.Release();
            m_Renderer2DData.sdfRenderTarget = null;

            m_Renderer2DData.jfaSeedA?.Release();
            m_Renderer2DData.jfaSeedA = null;
            m_Renderer2DData.jfaSeedB?.Release();
            m_Renderer2DData.jfaSeedB = null;
            m_Renderer2DData.jfaDistOutside?.Release();
            m_Renderer2DData.jfaDistOutside = null;
            m_Renderer2DData.jfaDistInside?.Release();
            m_Renderer2DData.jfaDistInside = null;
        }
    }
}
#endif // URP_COMPATIBILITY_MODE
