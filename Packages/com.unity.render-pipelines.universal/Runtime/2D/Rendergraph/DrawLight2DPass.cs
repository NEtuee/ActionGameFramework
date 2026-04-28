using System;
using System.Collections.Generic;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Pool;
using CommonResourceData = UnityEngine.Rendering.Universal.UniversalResourceData;

namespace UnityEngine.Rendering.Universal
{
    internal class DrawLight2DPass : ScriptableRenderPass
    {
        static readonly string k_LightPass = "Light2D Pass";
        static readonly string k_LightSRTPass = "Light2D SRT Pass";
        static readonly string k_LightVolumetricPass = "Light2D Volumetric Pass";

        private static readonly ProfilingSampler m_ProfilingSampler = new ProfilingSampler(k_LightPass);
        private static readonly ProfilingSampler m_ProfilingSampleSRT = new ProfilingSampler(k_LightSRTPass);
        private static readonly ProfilingSampler m_ProfilingSamplerVolume = new ProfilingSampler(k_LightVolumetricPass);
        internal static readonly int k_InverseHDREmulationScaleID = Shader.PropertyToID("_InverseHDREmulationScale");
        internal static readonly string k_NormalMapID = "_NormalMap";
        internal static readonly string k_ShadowMapID = "_ShadowTex";

        TextureHandle[] intermediateTexture = new TextureHandle[1];

        internal static MaterialPropertyBlock s_PropertyBlock = new MaterialPropertyBlock();

        // GameFramework: Per-frame reusable pools to avoid managed allocations while building RenderGraph passes.
        private readonly List<RendererListHandle[]> m_RendererListArrayPool = new List<RendererListHandle[]>();
        private int m_RendererListArrayPoolUsed = 0;
        private int[] m_IntScratch = Array.Empty<int>();
        private short[] m_ShortScratchA = Array.Empty<short>();
        private short[] m_ShortScratchB = Array.Empty<short>();

        private RendererListHandle[] GetPooledRendererListArray(int minLength)
        {
            if (minLength <= 0)
                return Array.Empty<RendererListHandle>();

            if (m_RendererListArrayPoolUsed >= m_RendererListArrayPool.Count)
                m_RendererListArrayPool.Add(new RendererListHandle[minLength]);

            var arr = m_RendererListArrayPool[m_RendererListArrayPoolUsed];
            if (arr == null || arr.Length < minLength)
            {
                arr = new RendererListHandle[minLength];
                m_RendererListArrayPool[m_RendererListArrayPoolUsed] = arr;
            }

            m_RendererListArrayPoolUsed++;
            return arr;
        }

        private void EnsureScratchCapacity(int intCount, int shortCount)
        {
            if (m_IntScratch == null || m_IntScratch.Length < intCount)
                m_IntScratch = new int[Mathf.Max(intCount, (m_IntScratch?.Length ?? 0) * 2)];
            if (m_ShortScratchA == null || m_ShortScratchA.Length < shortCount)
                m_ShortScratchA = new short[Mathf.Max(shortCount, (m_ShortScratchA?.Length ?? 0) * 2)];
            if (m_ShortScratchB == null || m_ShortScratchB.Length < shortCount)
                m_ShortScratchB = new short[Mathf.Max(shortCount, (m_ShortScratchB?.Length ?? 0) * 2)];
        }

        // Avoid per-frame allocations when restoring MRT targets.
        private static readonly RenderTargetIdentifier[][] s_TempColorAttachmentIDs =
        {
            Array.Empty<RenderTargetIdentifier>(),
            new RenderTargetIdentifier[1],
            new RenderTargetIdentifier[2],
            new RenderTargetIdentifier[3],
            new RenderTargetIdentifier[4],
            new RenderTargetIdentifier[5],
            new RenderTargetIdentifier[6],
            new RenderTargetIdentifier[7],
            new RenderTargetIdentifier[8],
        };

        // GameFramework: fake projected sprite shadows (mask + multiply composite) for RenderGraph path
        private const string k_ProjectedSpriteShadowMaskShaderName = "GameFramework/ProjectedSpriteShadow";
        private const string k_ProjectedSpriteShadowMultiplyDstByMaskShaderName = "GameFramework/MultiplyDstByMask";

        // GameFramework: offset sprite shadows (mask + multiply composite) for RenderGraph path
        private const string k_OffsetSpriteShadowMaskShaderName = "GameFramework/OffsetSpriteShadow";

        // GameFramework: sprite depth-only shader (used for Z depth prepass / shadow occlusion)
        private const string k_SpriteDepthOnlyShaderName = "GameFramework/SpriteDepthOnly";

        private static Shader s_ProjectedSpriteShadowMaskShader;
        private static Material s_ProjectedSpriteShadowMaskMaterial;
        private static readonly List<Material> s_ProjectedSpriteShadowMaskMaterials = new List<Material>();
        private static Shader s_ProjectedSpriteShadowMultiplyDstByMaskShader;
        private static Material s_ProjectedSpriteShadowMultiplyDstByMaskMaterial;

        private static Shader s_OffsetSpriteShadowMaskShader;
        private static Material s_OffsetSpriteShadowMaskMaterial;
        private static readonly List<Material> s_OffsetSpriteShadowMaskMaterials = new List<Material>();

        private static Shader s_SpriteDepthOnlyShader;
        private static Material s_SpriteDepthOnlyMaterial;
        private static readonly int k_SpriteDepthAlphaCutoffID = Shader.PropertyToID("_AlphaCutoff");

        private static readonly int k_ProjectedShadowLightPosWSID = Shader.PropertyToID("_ProjectedShadowLightPosWS");
        private static readonly int k_OffsetShadowLightPosWSID = Shader.PropertyToID("_OffsetShadowLightPosWS");
        private static readonly int k_ShadowMaskTexID = Shader.PropertyToID("_ShadowMaskTex");
        private static readonly int k_ShadowMaskChannelID = Shader.PropertyToID("_ShadowMaskChannel");
        private static readonly int k_ShadowStrengthID = Shader.PropertyToID("_ShadowStrength");
        private static readonly int k_ShadowDistanceFadeParamsID = Shader.PropertyToID("_ShadowDistanceFadeParams");
        private static readonly int k_ShadowAlphaCutoffID = Shader.PropertyToID("_ShadowAlphaCutoff");
        private static readonly int k_ShadowFlattenYID = Shader.PropertyToID("_FlattenY");
        private static readonly int k_ShadowBaseOffsetID = Shader.PropertyToID("_BaseOffset");
        private static readonly int k_ShadowOffsetPerUnitID = Shader.PropertyToID("_OffsetPerUnit");
        private static readonly int k_ShadowMaxOffsetID = Shader.PropertyToID("_MaxOffset");

        // GameFramework: test toggles for offset-shadow distance fade behavior.
        private static readonly int k_OffsetShadowFadeUseXYDistanceID = Shader.PropertyToID("_OffsetShadowFadeUseXYDistance");
        private static readonly int k_OffsetShadowFadeLimitToXYRadiusID = Shader.PropertyToID("_OffsetShadowFadeLimitToXYRadius");
        private static readonly int k_OffsetShadowFadeXYRadiusID = Shader.PropertyToID("_OffsetShadowFadeXYRadius");

        private static Material GetOrCreateProjectedShadowMaskMaterial(int index)
        {
            while (s_ProjectedSpriteShadowMaskMaterials.Count <= index)
                s_ProjectedSpriteShadowMaskMaterials.Add(null);

            if (s_ProjectedSpriteShadowMaskMaterials[index] == null)
                s_ProjectedSpriteShadowMaskMaterials[index] = CoreUtils.CreateEngineMaterial(s_ProjectedSpriteShadowMaskShader);

            return s_ProjectedSpriteShadowMaskMaterials[index];
        }

        private static Material GetOrCreateOffsetShadowMaskMaterial(int index)
        {
            while (s_OffsetSpriteShadowMaskMaterials.Count <= index)
                s_OffsetSpriteShadowMaskMaterials.Add(null);

            if (s_OffsetSpriteShadowMaskMaterials[index] == null)
                s_OffsetSpriteShadowMaskMaterials[index] = CoreUtils.CreateEngineMaterial(s_OffsetSpriteShadowMaskShader);

            return s_OffsetSpriteShadowMaskMaterials[index];
        }

        private static readonly ShaderTagId k_CombinedRenderingPassName = new ShaderTagId("Universal2D");
        private static readonly ShaderTagId k_NormalsRenderingPassName = new ShaderTagId("NormalsRendering");
        private static readonly ShaderTagId k_LegacyPassName = new ShaderTagId("SRPDefaultUnlit");
        private static readonly List<ShaderTagId> k_ShadowCasterShaderTags = new List<ShaderTagId>() { k_NormalsRenderingPassName };
        private static readonly List<ShaderTagId> k_SpriteDepthShaderTags = new List<ShaderTagId>() { k_LegacyPassName, k_CombinedRenderingPassName };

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

        private static RenderTargetIdentifier[] GetTempColorAttachmentIDs(int count)
        {
            if ((uint)count < (uint)s_TempColorAttachmentIDs.Length)
                return s_TempColorAttachmentIDs[count];

            return new RenderTargetIdentifier[count];
        }

        private static void SetMrtRenderTarget(CommandBuffer cmd, TextureHandle[] lightTextures)
        {
            if (lightTextures == null || lightTextures.Length == 0)
                return;

            if (lightTextures.Length == 1)
            {
                cmd.SetRenderTarget(lightTextures[0], RenderBufferLoadAction.Load, RenderBufferStoreAction.Store);
                return;
            }

            var rts = GetTempColorAttachmentIDs(lightTextures.Length);
            for (int i = 0; i < lightTextures.Length; i++)
                rts[i] = lightTextures[i];
            cmd.SetRenderTarget(rts, new RenderTargetIdentifier(BuiltinRenderTextureType.None));
        }

        internal void Setup(RenderGraph renderGraph, ref Renderer2DData rendererData)
        {
            // Reset per-frame pools.
            m_RendererListArrayPoolUsed = 0;

            foreach (var light in rendererData.lightCullResult.visibleLights)
            {
                if (light.useCookieSprite && light.m_CookieSpriteTexture != null)
                    light.m_CookieSpriteTextureHandle = renderGraph.ImportTexture(light.m_CookieSpriteTexture);
            }
        }

        private static bool EnsureMultiplyDstByMaskMaterial()
        {
            if (s_ProjectedSpriteShadowMultiplyDstByMaskShader == null)
                s_ProjectedSpriteShadowMultiplyDstByMaskShader = Shader.Find(k_ProjectedSpriteShadowMultiplyDstByMaskShaderName);
            if (s_ProjectedSpriteShadowMultiplyDstByMaskShader == null)
                return false;

            if (s_ProjectedSpriteShadowMultiplyDstByMaskMaterial == null)
                s_ProjectedSpriteShadowMultiplyDstByMaskMaterial = CoreUtils.CreateEngineMaterial(s_ProjectedSpriteShadowMultiplyDstByMaskShader);

            return s_ProjectedSpriteShadowMultiplyDstByMaskMaterial != null;
        }

        class ProjectedShadowMaskPassData
        {
            internal Renderer2DData rendererData;
            internal RendererListHandle[] rendererLists;
            internal int rendererListCount;
            internal int viewportWidth;
            internal int viewportHeight;
            internal TextureHandle shadowMask;
        }

        class OffsetShadowMaskPassData
        {
            internal Renderer2DData rendererData;
            internal RendererListHandle[] rendererLists;
            internal int rendererListCount;
            internal int viewportWidth;
            internal int viewportHeight;
            internal TextureHandle shadowMask;
        }

        class OffsetShadowOccluderDepthPassData
        {
            internal RendererListHandle[] rendererLists;
            internal int rendererListCount;
            internal int viewportWidth;
            internal int viewportHeight;
        }

        private static bool TryGetSortingLayerBoundsIndex(int sortingLayerId, out short boundsIndex)
        {
            var sortingLayers = Light2DManager.GetCachedSortingLayer();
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

        internal void RenderProjectedSpriteShadows(RenderGraph graph, ContextContainer frameData, Renderer2DData rendererData, LayerBatch[] layerBatches, int batchCount)
        {
            if (!rendererData.enableProjectedSpriteShadows)
                return;

            if (!global::SpriteShadowSource2DRegistry.HasAny())
                return;

            if (!TryGetSortingLayerBoundsIndex(rendererData.projectedSpriteShadowCasterSortingLayer, out var casterLayerIndex))
                return;
            if (!TryGetSortingLayerBoundsIndex(rendererData.projectedSpriteShadowReceiverSortingLayer, out var receiverLayerIndex))
                return;

            if (s_ProjectedSpriteShadowMaskShader == null)
                s_ProjectedSpriteShadowMaskShader = Shader.Find(k_ProjectedSpriteShadowMaskShaderName);
            if (s_ProjectedSpriteShadowMaskShader == null)
                return;

            if (s_ProjectedSpriteShadowMaskMaterial == null)
                s_ProjectedSpriteShadowMaskMaterial = CoreUtils.CreateEngineMaterial(s_ProjectedSpriteShadowMaskShader);

            if (!EnsureMultiplyDstByMaskMaterial())
                return;

            UniversalRenderingData renderingData = frameData.Get<UniversalRenderingData>();
            UniversalCameraData cameraData = frameData.Get<UniversalCameraData>();
            UniversalLightData lightData = frameData.Get<UniversalLightData>();
            Universal2DResourceData universal2DResourceData = frameData.Get<Universal2DResourceData>();

            var renderTextureScale = Mathf.Clamp(rendererData.lightRenderTextureScale, 0.01f, 1.0f);
            var lightWidth = (int)(cameraData.cameraTargetDescriptor.width * renderTextureScale);
            var lightHeight = (int)(cameraData.cameraTargetDescriptor.height * renderTextureScale);

            var projectedShadowScale = Mathf.Clamp(rendererData.projectedSpriteShadowRenderTextureScale, 0.01f, 1.0f);
            var shadowMaskWidth = Mathf.Max(1, (int)(lightWidth * projectedShadowScale));
            var shadowMaskHeight = Mathf.Max(1, (int)(lightHeight * projectedShadowScale));

            RendererListHandle[] casterRendererLists;
            int casterRendererListCount;
            using (ListPool<global::SpriteShadowSource2D>.Get(out var shadowSources))
            {
                global::SpriteShadowSource2DRegistry.GetVisibleSources(shadowSources, cameraData.camera);
                if (shadowSources.Count == 0)
                    return;

                casterRendererLists = GetPooledRendererListArray(shadowSources.Count);
                casterRendererListCount = 0;

                var casterFilterSettings = FilteringSettings.defaultValue;
                casterFilterSettings.renderQueueRange = RenderQueueRange.all;
                casterFilterSettings.layerMask = -1;
                casterFilterSettings.renderingLayerMask = 0xFFFFFFFF;
                casterFilterSettings.sortingLayerRange = new SortingLayerRange(casterLayerIndex, casterLayerIndex);

                for (int i = 0; i < shadowSources.Count; i++)
                {
                    var src = shadowSources[i];
                    if (src == null)
                        continue;

                    var pos = src.transform.position;
                    var mat = GetOrCreateProjectedShadowMaskMaterial(casterRendererListCount);
                    mat.SetVector(k_ProjectedShadowLightPosWSID, new Vector4(pos.x, pos.y, pos.z, 1));
                    mat.SetFloat(k_ShadowStrengthID, rendererData.projectedSpriteShadowStrength);
                    mat.SetFloat(k_ShadowAlphaCutoffID, rendererData.projectedSpriteShadowAlphaCutoff);
                    mat.SetVector(k_ShadowDistanceFadeParamsID, new Vector4(rendererData.projectedSpriteShadowDistanceFadeStart, rendererData.projectedSpriteShadowDistanceFadeEnd, 0, 0));
                    mat.SetFloat(k_ShadowFlattenYID, rendererData.projectedSpriteShadowFlattenY);
                    mat.SetFloat(k_ShadowBaseOffsetID, rendererData.projectedSpriteShadowBaseOffset);
                    mat.SetFloat(k_ShadowOffsetPerUnitID, rendererData.projectedSpriteShadowOffsetPerUnit);
                    mat.SetFloat(k_ShadowMaxOffsetID, rendererData.projectedSpriteShadowMaxOffset);

                    var casterDrawSettings = CreateDrawingSettings(k_ShadowCasterShaderTags, renderingData, cameraData, lightData, SortingCriteria.CommonTransparent);
                    casterDrawSettings.enableDynamicBatching = true;
                    casterDrawSettings.enableInstancing = true;
                    var casterSortSettings = casterDrawSettings.sortingSettings;
                    RendererLighting.GetTransparencySortingMode(rendererData, cameraData.camera, ref casterSortSettings);
                    casterDrawSettings.sortingSettings = casterSortSettings;
                    casterDrawSettings.overrideMaterial = mat;
                    casterDrawSettings.overrideMaterialPassIndex = 0;

                    var casterRlParams = new RendererListParams(renderingData.cullResults, casterDrawSettings, casterFilterSettings);
                    casterRendererLists[casterRendererListCount] = graph.CreateRendererList(casterRlParams);
                    casterRendererListCount++;
                }

                if (casterRendererListCount == 0)
                    return;
            }

            for (int batchIndex = 0; batchIndex < batchCount; batchIndex++)
            {
                ref var layerBatch = ref layerBatches[batchIndex];
                if (receiverLayerIndex < layerBatch.layerRange.lowerBound || receiverLayerIndex > layerBatch.layerRange.upperBound)
                    continue;

                universal2DResourceData.projectedSpriteShadowMasks[batchIndex] = TextureHandle.nullHandle;

                var batchLightTextures = universal2DResourceData.lightTextures[batchIndex];
                if (batchLightTextures == null)
                    continue;

                var shadowMaskDesc = new TextureDesc(shadowMaskWidth, shadowMaskHeight)
                {
                    colorFormat = GraphicsFormat.R8G8B8A8_UNorm,
                    clearBuffer = true,
                    clearColor = Color.white,
                    depthBufferBits = DepthBits.None,
                    msaaSamples = MSAASamples.None,
                    name = "ProjectedSpriteShadowMask"
                };
                var shadowMask = graph.CreateTexture(shadowMaskDesc);

                using (var builder = graph.AddRasterRenderPass<ProjectedShadowMaskPassData>("ProjectedSpriteShadowMask", out var maskPassData, m_ProfilingSampler))
                {
                    maskPassData.rendererData = rendererData;
                    maskPassData.rendererLists = casterRendererLists;
                    maskPassData.rendererListCount = casterRendererListCount;
                    maskPassData.viewportWidth = shadowMaskWidth;
                    maskPassData.viewportHeight = shadowMaskHeight;
                    maskPassData.shadowMask = shadowMask;

                    builder.SetRenderAttachment(shadowMask, 0, AccessFlags.Write);
                    for (int i = 0; i < casterRendererListCount; i++)
                        builder.UseRendererList(casterRendererLists[i]);
                    builder.AllowGlobalStateModification(true);
                    builder.SetRenderFunc((ProjectedShadowMaskPassData data, RasterGraphContext context) =>
                    {
                        context.cmd.SetViewport(new Rect(0, 0, data.viewportWidth, data.viewportHeight));
                        context.cmd.ClearRenderTarget(false, true, Color.white);

                        for (int i = 0; i < data.rendererListCount; i++)
                            context.cmd.DrawRendererList(data.rendererLists[i]);
                    });
                }

                universal2DResourceData.projectedSpriteShadowMasks[batchIndex] = shadowMask;
            }
        }

        internal void RenderOffsetSpriteShadows(RenderGraph graph, ContextContainer frameData, Renderer2DData rendererData, LayerBatch[] layerBatches, int batchCount)
        {
            if (!rendererData.enableOffsetSpriteShadows)
                return;

            if (!global::SpriteShadowSource2DRegistry.HasAny())
                return;

            if (s_OffsetSpriteShadowMaskShader == null)
                s_OffsetSpriteShadowMaskShader = Shader.Find(k_OffsetSpriteShadowMaskShaderName);
            if (s_OffsetSpriteShadowMaskShader == null)
                return;

            if (s_OffsetSpriteShadowMaskMaterial == null)
                s_OffsetSpriteShadowMaskMaterial = CoreUtils.CreateEngineMaterial(s_OffsetSpriteShadowMaskShader);

            if (!EnsureMultiplyDstByMaskMaterial())
                return;

            UniversalRenderingData renderingData = frameData.Get<UniversalRenderingData>();
            UniversalCameraData cameraData = frameData.Get<UniversalCameraData>();
            UniversalLightData lightData = frameData.Get<UniversalLightData>();
            Universal2DResourceData universal2DResourceData = frameData.Get<Universal2DResourceData>();

            var renderTextureScale = Mathf.Clamp(rendererData.lightRenderTextureScale, 0.01f, 1.0f);
            var lightWidth = (int)(cameraData.cameraTargetDescriptor.width * renderTextureScale);
            var lightHeight = (int)(cameraData.cameraTargetDescriptor.height * renderTextureScale);

            var offsetShadowScale = Mathf.Clamp(rendererData.offsetSpriteShadowRenderTextureScale, 0.01f, 1.0f);
            var shadowMaskWidth = Mathf.Max(1, (int)(lightWidth * offsetShadowScale));
            var shadowMaskHeight = Mathf.Max(1, (int)(lightHeight * offsetShadowScale));

            bool hasCasterSortingLayers = rendererData.offsetSpriteShadowCasterSortingLayers != null && rendererData.offsetSpriteShadowCasterSortingLayers.Length > 0;
            bool useDepthOcclusion = rendererData.offsetSpriteShadowDepthOcclusion && hasCasterSortingLayers && EnsureSpriteDepthOnlyMaterial();
            TextureHandle occluderDepth = TextureHandle.nullHandle;
            TextureHandle occluderDummyColor = TextureHandle.nullHandle;
            RendererListHandle[] occluderDepthRendererLists = null;
            int occluderDepthRendererListCount = 0;

            if (useDepthOcclusion)
            {
                var occluderDepthDesc = new TextureDesc(shadowMaskWidth, shadowMaskHeight)
                {
                    colorFormat = GraphicsFormat.None,
                    depthBufferBits = DepthBits.Depth32,
                    clearBuffer = true,
                    clearColor = Color.clear,
                    msaaSamples = MSAASamples.None,
                    name = "OffsetSpriteShadowOccluderDepth"
                };
                occluderDepth = graph.CreateTexture(occluderDepthDesc);

                var occluderDummyDesc = new TextureDesc(shadowMaskWidth, shadowMaskHeight)
                {
                    colorFormat = GraphicsFormat.R8G8B8A8_UNorm,
                    clearBuffer = false,
                    depthBufferBits = DepthBits.None,
                    msaaSamples = MSAASamples.None,
                    name = "OffsetSpriteShadowOccluderDummyColor"
                };
                occluderDummyColor = graph.CreateTexture(occluderDummyDesc);

                s_SpriteDepthOnlyMaterial.SetFloat(k_SpriteDepthAlphaCutoffID, rendererData.offsetSpriteShadowAlphaCutoff);

                var occluderFilter = FilteringSettings.defaultValue;
                occluderFilter.renderQueueRange = RenderQueueRange.all;
                occluderFilter.layerMask = -1;
                occluderFilter.renderingLayerMask = 0xFFFFFFFF;

                var casterLayerIds = rendererData.offsetSpriteShadowCasterSortingLayers;
                EnsureScratchCapacity(casterLayerIds.Length, casterLayerIds.Length);
                var casterBounds = m_IntScratch;
                int casterBoundsCount = 0;
                for (int i = 0; i < casterLayerIds.Length; i++)
                {
                    if (TryGetSortingLayerBoundsIndex(casterLayerIds[i], out var boundsIndex))
                        casterBounds[casterBoundsCount++] = boundsIndex;
                }

                var occluderDrawSettings = CreateDrawingSettings(k_SpriteDepthShaderTags, renderingData, cameraData, lightData, SortingCriteria.CommonTransparent);
                occluderDrawSettings.enableDynamicBatching = true;
                occluderDrawSettings.enableInstancing = true;
                var sortSettings = occluderDrawSettings.sortingSettings;
                RendererLighting.GetTransparencySortingMode(rendererData, cameraData.camera, ref sortSettings);
                occluderDrawSettings.sortingSettings = sortSettings;
                occluderDrawSettings.overrideMaterial = s_SpriteDepthOnlyMaterial;
                occluderDrawSettings.overrideMaterialPassIndex = 0;

                if (casterBoundsCount > 0)
                {
                    Array.Sort(casterBounds, 0, casterBoundsCount);

                    EnsureScratchCapacity(casterLayerIds.Length, casterBoundsCount);
                    var rangeStarts = m_ShortScratchA;
                    var rangeEnds = m_ShortScratchB;
                    int rangeCount = 0;

                    int rangeStart = casterBounds[0];
                    int prev = casterBounds[0];
                    for (int i = 1; i <= casterBoundsCount; i++)
                    {
                        int current = (i < casterBoundsCount) ? casterBounds[i] : int.MaxValue;
                        if (i == casterBoundsCount || current > prev + 1)
                        {
                            rangeStarts[rangeCount] = (short)rangeStart;
                            rangeEnds[rangeCount] = (short)prev;
                            rangeCount++;

                            if (i == casterBoundsCount)
                                break;
                            rangeStart = current;
                        }

                        prev = current;
                    }

                    occluderDepthRendererLists = GetPooledRendererListArray(rangeCount);
                    occluderDepthRendererListCount = rangeCount;

                    for (int i = 0; i < rangeCount; i++)
                    {
                        occluderFilter.sortingLayerRange = new SortingLayerRange(rangeStarts[i], rangeEnds[i]);
                        var occluderRlParams = new RendererListParams(renderingData.cullResults, occluderDrawSettings, occluderFilter);
                        occluderDepthRendererLists[i] = graph.CreateRendererList(occluderRlParams);
                    }

                    using (var builder = graph.AddRasterRenderPass<OffsetShadowOccluderDepthPassData>("OffsetSpriteShadowOccluderDepth", out var depthPassData, m_ProfilingSampler))
                    {
                        depthPassData.rendererLists = occluderDepthRendererLists;
                        depthPassData.rendererListCount = occluderDepthRendererListCount;
                        depthPassData.viewportWidth = shadowMaskWidth;
                        depthPassData.viewportHeight = shadowMaskHeight;

                        builder.SetRenderAttachment(occluderDummyColor, 0, AccessFlags.Write);
                        builder.SetRenderAttachmentDepth(occluderDepth);
                        for (int i = 0; i < occluderDepthRendererListCount; i++)
                            builder.UseRendererList(occluderDepthRendererLists[i]);
                        builder.AllowGlobalStateModification(true);
                        builder.SetRenderFunc((OffsetShadowOccluderDepthPassData data, RasterGraphContext context) =>
                        {
                            context.cmd.SetViewport(new Rect(0, 0, data.viewportWidth, data.viewportHeight));
                            context.cmd.ClearRenderTarget(true, false, Color.clear);
                            for (int i = 0; i < data.rendererListCount; i++)
                                context.cmd.DrawRendererList(data.rendererLists[i]);
                        });
                    }
                }
            }

            using (ListPool<global::SpriteShadowSource2D>.Get(out var shadowSources))
            {
                global::SpriteShadowSource2DRegistry.GetVisibleSources(shadowSources, cameraData.camera);
                if (shadowSources.Count == 0)
                    return;

                for (int batchIndex = 0; batchIndex < batchCount; batchIndex++)
                {
                    ref var layerBatch = ref layerBatches[batchIndex];

                    if (!rendererData.IsOffsetSpriteShadowCasterLayer(layerBatch.startLayerID))
                    {
                        universal2DResourceData.offsetSpriteShadowMasks[batchIndex] = TextureHandle.nullHandle;
                        continue;
                    }

                    universal2DResourceData.offsetSpriteShadowMasks[batchIndex] = TextureHandle.nullHandle;

                    var batchLightTextures = universal2DResourceData.lightTextures[batchIndex];
                    if (batchLightTextures == null)
                        continue;

                    var casterRendererLists = GetPooledRendererListArray(shadowSources.Count);
                    int casterRendererListCount = 0;

                    var casterFilterSettings = FilteringSettings.defaultValue;
                    casterFilterSettings.renderQueueRange = RenderQueueRange.all;
                    casterFilterSettings.layerMask = -1;
                    casterFilterSettings.renderingLayerMask = 0xFFFFFFFF;
                    casterFilterSettings.sortingLayerRange = layerBatch.layerRange;

                    for (int i = 0; i < shadowSources.Count; i++)
                    {
                        var src = shadowSources[i];
                        if (src == null)
                            continue;

                        var pos = src.transform.position;
                        var mat = GetOrCreateOffsetShadowMaskMaterial(casterRendererListCount);
                        mat.SetVector(k_OffsetShadowLightPosWSID, new Vector4(pos.x, pos.y, pos.z, 1));
                        mat.SetFloat(k_ShadowStrengthID, rendererData.offsetSpriteShadowStrength);
                        mat.SetFloat(k_ShadowAlphaCutoffID, rendererData.offsetSpriteShadowAlphaCutoff);
                        mat.SetVector(k_ShadowDistanceFadeParamsID, new Vector4(rendererData.offsetSpriteShadowDistanceFadeStart, rendererData.offsetSpriteShadowDistanceFadeEnd, 0, 0));
                        mat.SetFloat(k_OffsetShadowFadeUseXYDistanceID, rendererData.offsetSpriteShadowDistanceFadeUseXY ? 1.0f : 0.0f);
                        mat.SetFloat(k_OffsetShadowFadeLimitToXYRadiusID, rendererData.offsetSpriteShadowDistanceFadeLimitToXYRadius ? 1.0f : 0.0f);
                        mat.SetFloat(k_OffsetShadowFadeXYRadiusID, rendererData.offsetSpriteShadowDistanceFadeXYRadius);
                        mat.SetFloat(k_ShadowBaseOffsetID, rendererData.offsetSpriteShadowBaseOffset);
                        mat.SetFloat(k_ShadowOffsetPerUnitID, rendererData.offsetSpriteShadowOffsetPerUnit);
                        mat.SetFloat(k_ShadowMaxOffsetID, rendererData.offsetSpriteShadowMaxOffset);

                        var casterDrawSettings = CreateDrawingSettings(k_ShadowCasterShaderTags, renderingData, cameraData, lightData, SortingCriteria.CommonTransparent);
                        casterDrawSettings.enableDynamicBatching = true;
                        casterDrawSettings.enableInstancing = true;
                        var casterSortSettings = casterDrawSettings.sortingSettings;
                        RendererLighting.GetTransparencySortingMode(rendererData, cameraData.camera, ref casterSortSettings);
                        casterDrawSettings.sortingSettings = casterSortSettings;
                        casterDrawSettings.overrideMaterial = mat;
                        casterDrawSettings.overrideMaterialPassIndex = useDepthOcclusion ? 2 : 0;

                        var casterRlParams = new RendererListParams(renderingData.cullResults, casterDrawSettings, casterFilterSettings);
                        casterRendererLists[casterRendererListCount] = graph.CreateRendererList(casterRlParams);
                        casterRendererListCount++;
                    }

                    if (casterRendererListCount == 0)
                        continue;

                    var shadowMaskDesc = new TextureDesc(shadowMaskWidth, shadowMaskHeight)
                    {
                        colorFormat = GraphicsFormat.R8G8B8A8_UNorm,
                        clearBuffer = true,
                        clearColor = Color.white,
                        depthBufferBits = DepthBits.None,
                        msaaSamples = MSAASamples.None,
                        name = "OffsetSpriteShadowMask"
                    };
                    var shadowMask = graph.CreateTexture(shadowMaskDesc);

                    using (var builder = graph.AddRasterRenderPass<OffsetShadowMaskPassData>("OffsetSpriteShadowMask", out var maskPassData, m_ProfilingSampler))
                    {
                        maskPassData.rendererData = rendererData;
                        maskPassData.rendererLists = casterRendererLists;
                        maskPassData.rendererListCount = casterRendererListCount;
                        maskPassData.viewportWidth = shadowMaskWidth;
                        maskPassData.viewportHeight = shadowMaskHeight;
                        maskPassData.shadowMask = shadowMask;

                        builder.SetRenderAttachment(shadowMask, 0, AccessFlags.Write);
                        if (useDepthOcclusion && occluderDepth.IsValid())
                            builder.SetRenderAttachmentDepth(occluderDepth);
                        for (int i = 0; i < casterRendererListCount; i++)
                            builder.UseRendererList(casterRendererLists[i]);
                        builder.AllowGlobalStateModification(true);
                        builder.SetRenderFunc((OffsetShadowMaskPassData data, RasterGraphContext context) =>
                        {
                            context.cmd.SetViewport(new Rect(0, 0, data.viewportWidth, data.viewportHeight));
                            context.cmd.ClearRenderTarget(false, true, Color.white);

                            for (int i = 0; i < data.rendererListCount; i++)
                                context.cmd.DrawRendererList(data.rendererLists[i]);
                        });
                    }

                    universal2DResourceData.offsetSpriteShadowMasks[batchIndex] = shadowMask;
                }
            }
        }

        static bool TryGetShadowIndex(ref LayerBatch layerBatch, int lightIndex, out int shadowIndex)
        {
            shadowIndex = 0;

            for (int i = 0; i < layerBatch.shadowIndices.Count; ++i)
            {
                if (layerBatch.shadowIndices[i] == lightIndex)
                {
                    shadowIndex = i;
                    return true;
                }
            }

            return false;
        }

#if URP_COMPATIBILITY_MODE
        [Obsolete(DeprecationMessage.CompatibilityScriptingAPIObsoleteFrom2023_3)]
        public override void Execute(ScriptableRenderContext context, ref RenderingData renderingData)
        {
            throw new NotImplementedException();
        }
#endif

        private static void Execute(CommandBuffer cmd, PassData passData, ref LayerBatch layerBatch, int lightTextureIndex)
        {
            cmd.SetGlobalFloat(k_InverseHDREmulationScaleID, 1.0f / passData.rendererData.hdrEmulationScale);

            var blendStyleIndex = layerBatch.activeBlendStylesIndices[lightTextureIndex];
            var blendOpName = passData.rendererData.lightBlendStyles[blendStyleIndex].name;
            cmd.BeginSample(blendOpName);

            var indicesIndex = Renderer2D.supportsMRT ? lightTextureIndex : 0;
            var rasterCmd = CommandBufferHelpers.GetRasterCommandBuffer(cmd);

            if (!passData.isVolumetric)
                RendererLighting.EnableBlendStyle(rasterCmd, indicesIndex, true);

            var lights = passData.layerBatch.lights;

            using (ListPool<global::MeshLight2D>.Get(out var meshLights))
            {
                MeshLight2DRegistry.GetSortedVisibleLights(meshLights, layerBatch.startLayerID, passData.camera);
                int meshIndex = 0;

            bool hasProjectedShadowMask = passData.projectedSpriteShadowMask.IsValid();
            bool insertedProjectedPositive = false;
            bool insertedProjectedNegative = false;
            int projectedPositiveOrder = passData.rendererData.projectedSpriteShadowLightOrder;
            int projectedNegativeOrder = passData.rendererData.projectedSpriteShadowNegativeLightOrder;

            bool hasOffsetShadowMask = passData.offsetSpriteShadowMask.IsValid();
            bool insertedOffsetPositive = false;
            bool insertedOffsetNegative = false;
            int offsetPositiveOrder = passData.rendererData.offsetSpriteShadowPositiveLightOrder;
            int offsetNegativeOrder = passData.rendererData.offsetSpriteShadowNegativeLightOrder;

            static Vector4 ChannelR() => new Vector4(1, 0, 0, 0);
            static Vector4 ChannelG() => new Vector4(0, 1, 0, 0);

            TextureHandle CurrentLightTexture()
            {
                return passData.useSingleLightTexture ? passData.singleLightTexture : passData.lightTextures[lightTextureIndex];
            }

            void RestoreLightTargets()
            {
                if (passData.useSingleLightTexture)
                {
                    cmd.SetRenderTarget(passData.singleLightTexture, RenderBufferLoadAction.Load, RenderBufferStoreAction.Store);
                    return;
                }

                if (passData.lightTextures.Length > 1)
                    SetMrtRenderTarget(cmd, passData.lightTextures);
                else
                    cmd.SetRenderTarget(passData.lightTextures[lightTextureIndex], RenderBufferLoadAction.Load, RenderBufferStoreAction.Store);
            }

            void CompositeShadowMaskIntoCurrentLightTexture(TextureHandle shadowMask, Vector4 channel)
            {
                if (!shadowMask.IsValid())
                    return;
                if (s_ProjectedSpriteShadowMultiplyDstByMaskMaterial == null)
                    return;

                cmd.SetRenderTarget(CurrentLightTexture(), RenderBufferLoadAction.Load, RenderBufferStoreAction.Store);
                cmd.SetViewport(new Rect(0, 0, passData.descriptor.width, passData.descriptor.height));

                s_PropertyBlock.Clear();
                s_PropertyBlock.SetTexture(k_ShadowMaskTexID, shadowMask);
                s_PropertyBlock.SetVector(k_ShadowMaskChannelID, channel);
                CoreUtils.DrawFullScreen(cmd, s_ProjectedSpriteShadowMultiplyDstByMaskMaterial, s_PropertyBlock, 0);

                RestoreLightTargets();
            }

            void CompositeProjectedShadowPositiveIntoCurrentLightTexture()
            {
                if (insertedProjectedPositive)
                    return;
                if (hasProjectedShadowMask)
                    CompositeShadowMaskIntoCurrentLightTexture(passData.projectedSpriteShadowMask, ChannelR());
                insertedProjectedPositive = true;
            }

            void CompositeProjectedShadowNegativeIntoCurrentLightTexture()
            {
                if (insertedProjectedNegative)
                    return;
                if (hasProjectedShadowMask)
                    CompositeShadowMaskIntoCurrentLightTexture(passData.projectedSpriteShadowMask, ChannelG());
                insertedProjectedNegative = true;
            }

            void CompositeOffsetShadowPositiveIntoCurrentLightTexture()
            {
                if (!hasOffsetShadowMask || insertedOffsetPositive)
                    return;
                CompositeShadowMaskIntoCurrentLightTexture(passData.offsetSpriteShadowMask, ChannelR());
                insertedOffsetPositive = true;
            }

            void CompositeOffsetShadowNegativeIntoCurrentLightTexture()
            {
                if (!hasOffsetShadowMask || insertedOffsetNegative)
                    return;
                CompositeShadowMaskIntoCurrentLightTexture(passData.offsetSpriteShadowMask, ChannelG());
                insertedOffsetNegative = true;
            }

            for (int j = 0; j < lights.Count; ++j)
            {
                var light = lights[j];

                bool isCandidate = light != null &&
                                   light.lightType != Light2D.LightType.Global &&
                                   light.blendStyleIndex == blendStyleIndex;

                if (isCandidate && passData.isVolumetric)
                    isCandidate = (light.volumeIntensity > 0.0f && light.volumetricEnabled && layerBatch.endLayerValue == light.GetTopMostLitLayer());

                if (isCandidate)
                {
                    int currentOrder = light.lightOrder;
                    while (meshIndex < meshLights.Count && meshLights[meshIndex] != null && meshLights[meshIndex]._lightOrder < currentOrder)
                    {
                        int meshOrder = meshLights[meshIndex]._lightOrder;

                        while (true)
                        {
                            bool shouldInsertProjectedPos = hasProjectedShadowMask && !insertedProjectedPositive && meshOrder >= projectedPositiveOrder;
                            bool shouldInsertProjectedNeg = hasProjectedShadowMask && !insertedProjectedNegative && meshOrder >= projectedNegativeOrder;
                            bool shouldInsertOffsetPos = hasOffsetShadowMask && !insertedOffsetPositive && meshOrder >= offsetPositiveOrder;
                            bool shouldInsertOffsetNeg = hasOffsetShadowMask && !insertedOffsetNegative && meshOrder >= offsetNegativeOrder;

                            if (!shouldInsertProjectedPos && !shouldInsertProjectedNeg && !shouldInsertOffsetPos && !shouldInsertOffsetNeg)
                                break;

                            int nextOrder = int.MaxValue;
                            if (shouldInsertProjectedPos) nextOrder = Mathf.Min(nextOrder, projectedPositiveOrder);
                            if (shouldInsertProjectedNeg) nextOrder = Mathf.Min(nextOrder, projectedNegativeOrder);
                            if (shouldInsertOffsetPos) nextOrder = Mathf.Min(nextOrder, offsetPositiveOrder);
                            if (shouldInsertOffsetNeg) nextOrder = Mathf.Min(nextOrder, offsetNegativeOrder);

                            if (shouldInsertProjectedPos && projectedPositiveOrder == nextOrder)
                                CompositeProjectedShadowPositiveIntoCurrentLightTexture();
                            else if (shouldInsertProjectedNeg && projectedNegativeOrder == nextOrder)
                                CompositeProjectedShadowNegativeIntoCurrentLightTexture();
                            else if (shouldInsertOffsetPos && offsetPositiveOrder == nextOrder)
                                CompositeOffsetShadowPositiveIntoCurrentLightTexture();
                            else
                                CompositeOffsetShadowNegativeIntoCurrentLightTexture();
                        }

                        cmd.SetRenderTarget(passData.lightTextures[lightTextureIndex], RenderBufferLoadAction.Load, RenderBufferStoreAction.Store);
                        MeshLight2DRegistry.Draw(cmd, layerBatch.startLayerID, meshOrder, passData.camera);

                        while (meshIndex < meshLights.Count && meshLights[meshIndex] != null && meshLights[meshIndex]._lightOrder == meshOrder)
                            meshIndex++;
                    }

                    while (true)
                    {
                        bool shouldInsertProjectedPos = hasProjectedShadowMask && !insertedProjectedPositive && light.lightOrder >= projectedPositiveOrder;
                        bool shouldInsertProjectedNeg = hasProjectedShadowMask && !insertedProjectedNegative && light.lightOrder >= projectedNegativeOrder;
                        bool shouldInsertOffsetPos = hasOffsetShadowMask && !insertedOffsetPositive && light.lightOrder >= offsetPositiveOrder;
                        bool shouldInsertOffsetNeg = hasOffsetShadowMask && !insertedOffsetNegative && light.lightOrder >= offsetNegativeOrder;

                        if (!shouldInsertProjectedPos && !shouldInsertProjectedNeg && !shouldInsertOffsetPos && !shouldInsertOffsetNeg)
                            break;

                        int nextOrder = int.MaxValue;
                        if (shouldInsertProjectedPos) nextOrder = Mathf.Min(nextOrder, projectedPositiveOrder);
                        if (shouldInsertProjectedNeg) nextOrder = Mathf.Min(nextOrder, projectedNegativeOrder);
                        if (shouldInsertOffsetPos) nextOrder = Mathf.Min(nextOrder, offsetPositiveOrder);
                        if (shouldInsertOffsetNeg) nextOrder = Mathf.Min(nextOrder, offsetNegativeOrder);

                        if (shouldInsertProjectedPos && projectedPositiveOrder == nextOrder)
                            CompositeProjectedShadowPositiveIntoCurrentLightTexture();
                        else if (shouldInsertProjectedNeg && projectedNegativeOrder == nextOrder)
                            CompositeProjectedShadowNegativeIntoCurrentLightTexture();
                        else if (shouldInsertOffsetPos && offsetPositiveOrder == nextOrder)
                            CompositeOffsetShadowPositiveIntoCurrentLightTexture();
                        else
                            CompositeOffsetShadowNegativeIntoCurrentLightTexture();
                    }
                }

                // Check if light is valid
                if (light == null ||
                    light.lightType == Light2D.LightType.Global ||
                    light.blendStyleIndex != blendStyleIndex)
                    continue;

                // Check if light is volumetric
                if (passData.isVolumetric &&
                    (light.volumeIntensity <= 0.0f ||
                    !light.volumetricEnabled ||
                    layerBatch.endLayerValue != light.GetTopMostLitLayer()))
                    continue;

                var useShadows = passData.layerBatch.lightStats.useShadows && layerBatch.shadowIndices.Contains(j);
                var lightMaterial = passData.rendererData.GetLightMaterial(light, passData.isVolumetric, useShadows);
                var lightMesh = light.lightMesh;

                // For Batching.
                var index = light.batchSlotIndex;
                var slotIndex = RendererLighting.lightBatch.SlotIndex(index);
                bool canBatch = RendererLighting.lightBatch.CanBatch(light, lightMaterial, index, out int lightHash);

                bool breakBatch = !canBatch;
                if (breakBatch && LightBatch.isBatchingSupported)
                    RendererLighting.lightBatch.Flush(rasterCmd);

                if (passData.layerBatch.lightStats.useNormalMap)
                    s_PropertyBlock.SetTexture(k_NormalMapID, passData.normalMap);

                if (useShadows && TryGetShadowIndex(ref layerBatch, j, out var shadowIndex))
                    s_PropertyBlock.SetTexture(k_ShadowMapID, passData.shadowTextures[shadowIndex]);

                if (!passData.isVolumetric || (passData.isVolumetric && light.volumetricEnabled))
                    RendererLighting.SetCookieShaderProperties(light, s_PropertyBlock);

                // Set shader global properties
                RendererLighting.SetPerLightShaderGlobals(rasterCmd, light, slotIndex, passData.isVolumetric, useShadows, LightBatch.isBatchingSupported);

                if (light.normalMapQuality != Light2D.NormalMapQuality.Disabled || light.lightType == Light2D.LightType.Point)
                    RendererLighting.SetPerPointLightShaderGlobals(rasterCmd, light, slotIndex, LightBatch.isBatchingSupported);

                if (LightBatch.isBatchingSupported)
                {
                    RendererLighting.lightBatch.AddBatch(light, lightMaterial, light.GetMatrix(), lightMesh, 0, lightHash, index);
                    RendererLighting.lightBatch.Flush(rasterCmd);
                }
                else
                {
                    cmd.DrawMesh(lightMesh, light.GetMatrix(), lightMaterial, 0, 0, s_PropertyBlock);
                }
            }

            // Draw any remaining mesh lights after the last built-in light.
            while (meshIndex < meshLights.Count && meshLights[meshIndex] != null)
            {
                int meshOrder = meshLights[meshIndex]._lightOrder;

                while (true)
                {
                    bool shouldInsertProjectedPos = hasProjectedShadowMask && !insertedProjectedPositive && meshOrder >= projectedPositiveOrder;
                    bool shouldInsertProjectedNeg = hasProjectedShadowMask && !insertedProjectedNegative && meshOrder >= projectedNegativeOrder;
                    bool shouldInsertOffsetPos = hasOffsetShadowMask && !insertedOffsetPositive && meshOrder >= offsetPositiveOrder;
                    bool shouldInsertOffsetNeg = hasOffsetShadowMask && !insertedOffsetNegative && meshOrder >= offsetNegativeOrder;

                    if (!shouldInsertProjectedPos && !shouldInsertProjectedNeg && !shouldInsertOffsetPos && !shouldInsertOffsetNeg)
                        break;

                    int nextOrder = int.MaxValue;
                    if (shouldInsertProjectedPos) nextOrder = Mathf.Min(nextOrder, projectedPositiveOrder);
                    if (shouldInsertProjectedNeg) nextOrder = Mathf.Min(nextOrder, projectedNegativeOrder);
                    if (shouldInsertOffsetPos) nextOrder = Mathf.Min(nextOrder, offsetPositiveOrder);
                    if (shouldInsertOffsetNeg) nextOrder = Mathf.Min(nextOrder, offsetNegativeOrder);

                    if (shouldInsertProjectedPos && projectedPositiveOrder == nextOrder)
                        CompositeProjectedShadowPositiveIntoCurrentLightTexture();
                    else if (shouldInsertProjectedNeg && projectedNegativeOrder == nextOrder)
                        CompositeProjectedShadowNegativeIntoCurrentLightTexture();
                    else if (shouldInsertOffsetPos && offsetPositiveOrder == nextOrder)
                        CompositeOffsetShadowPositiveIntoCurrentLightTexture();
                    else
                        CompositeOffsetShadowNegativeIntoCurrentLightTexture();
                }

                cmd.SetRenderTarget(passData.lightTextures[lightTextureIndex], RenderBufferLoadAction.Load, RenderBufferStoreAction.Store);
                MeshLight2DRegistry.Draw(cmd, layerBatch.startLayerID, meshOrder, passData.camera);

                while (meshIndex < meshLights.Count && meshLights[meshIndex] != null && meshLights[meshIndex]._lightOrder == meshOrder)
                    meshIndex++;
            }

            // If the virtual order is after all lights, insert at the end.
            if ((hasProjectedShadowMask && (!insertedProjectedPositive || !insertedProjectedNegative)) ||
                (hasOffsetShadowMask && (!insertedOffsetPositive || !insertedOffsetNegative)))
            {
                bool projectedPosPending = hasProjectedShadowMask && !insertedProjectedPositive;
                bool projectedNegPending = hasProjectedShadowMask && !insertedProjectedNegative;
                bool offsetPosPending = hasOffsetShadowMask && !insertedOffsetPositive;
                bool offsetNegPending = hasOffsetShadowMask && !insertedOffsetNegative;

                while (projectedPosPending || projectedNegPending || offsetPosPending || offsetNegPending)
                {
                    int nextOrder = int.MaxValue;
                    if (projectedPosPending) nextOrder = Mathf.Min(nextOrder, projectedPositiveOrder);
                    if (projectedNegPending) nextOrder = Mathf.Min(nextOrder, projectedNegativeOrder);
                    if (offsetPosPending) nextOrder = Mathf.Min(nextOrder, offsetPositiveOrder);
                    if (offsetNegPending) nextOrder = Mathf.Min(nextOrder, offsetNegativeOrder);

                    if (projectedPosPending && projectedPositiveOrder == nextOrder)
                    {
                        CompositeProjectedShadowPositiveIntoCurrentLightTexture();
                        projectedPosPending = false;
                    }
                    else if (projectedNegPending && projectedNegativeOrder == nextOrder)
                    {
                        CompositeProjectedShadowNegativeIntoCurrentLightTexture();
                        projectedNegPending = false;
                    }
                    else if (offsetPosPending && offsetPositiveOrder == nextOrder)
                    {
                        CompositeOffsetShadowPositiveIntoCurrentLightTexture();
                        offsetPosPending = false;
                    }
                    else
                    {
                        CompositeOffsetShadowNegativeIntoCurrentLightTexture();
                        offsetNegPending = false;
                    }
                }
            }

            }

            RendererLighting.EnableBlendStyle(rasterCmd, indicesIndex, false);
            cmd.EndSample(blendOpName);
        }

        class AfterAllLightModificationsPassData
        {
            internal Renderer2DData rendererData;
            internal Camera camera;
            internal int sortingLayerId;
            internal RenderTextureDescriptor descriptor;
            internal TextureHandle target;
        }

        internal void RenderAfterAllLightModifications(RenderGraph graph, ContextContainer frameData, Renderer2DData rendererData, LayerBatch[] layerBatches, int batchCount)
        {
            Universal2DResourceData universal2DResourceData = frameData.Get<Universal2DResourceData>();
            UniversalCameraData cameraData = frameData.Get<UniversalCameraData>();

            var renderTextureScale = Mathf.Clamp(rendererData.lightRenderTextureScale, 0.01f, 1.0f);
            var width = (int)(cameraData.cameraTargetDescriptor.width * renderTextureScale);
            var height = (int)(cameraData.cameraTargetDescriptor.height * renderTextureScale);

            var descriptor = new RenderTextureDescriptor(width, height);
            descriptor.graphicsFormat = RendererLighting.GetRenderTextureFormat();
            descriptor.useMipMap = false;
            descriptor.autoGenerateMips = false;
            descriptor.depthStencilFormat = UnityEngine.Experimental.Rendering.GraphicsFormat.None;
            descriptor.msaaSamples = 1;
            descriptor.dimension = UnityEngine.Rendering.TextureDimension.Tex2D;

            for (int batchIndex = 0; batchIndex < batchCount; batchIndex++)
            {
                ref var layerBatch = ref layerBatches[batchIndex];
                if (!layerBatch.lightStats.useLights)
                    continue;

                var batchLightTextures = universal2DResourceData.lightTextures[batchIndex];
                if (batchLightTextures == null)
                    continue;

                for (int lightTexIndex = 0; lightTexIndex < batchLightTextures.Length; lightTexIndex++)
                {
                    var lightTex = batchLightTextures[lightTexIndex];
                    if (!lightTex.IsValid())
                        continue;

                    using (var builder = graph.AddUnsafePass<AfterAllLightModificationsPassData>("LightModificationsAfterAll", out var passData, m_ProfilingSampler))
                    {
                        passData.rendererData = rendererData;
                        passData.camera = cameraData.camera;
                        passData.sortingLayerId = layerBatch.startLayerID;
                        passData.descriptor = descriptor;
                        passData.target = lightTex;

                        builder.UseTexture(lightTex, AccessFlags.ReadWrite);
                        builder.AllowGlobalStateModification(true);
                        builder.SetRenderFunc((AfterAllLightModificationsPassData data, UnsafeGraphContext context) =>
                        {
                            var cmd = CommandBufferHelpers.GetNativeCommandBuffer(context.cmd);
                            cmd.SetRenderTarget(data.target, RenderBufferLoadAction.Load, RenderBufferStoreAction.Store);
                            RendererLighting.ApplyLightModifications(data.rendererData, cmd, data.camera, data.sortingLayerId, data.target, data.descriptor);
                        });
                    }
                }
            }
        }

        internal class PassData
        {
            internal LayerBatch layerBatch;
            internal Renderer2DData rendererData;
            internal bool isVolumetric;
            internal Camera camera;

            internal TextureHandle normalMap;
            internal TextureHandle[] shadowTextures;

            internal int lightTextureIndex;
            internal TextureHandle[] lightTextures;
            internal bool useSingleLightTexture;
            internal TextureHandle singleLightTexture;
            internal RenderTextureDescriptor descriptor;

            internal TextureHandle projectedSpriteShadowMask;
            internal TextureHandle offsetSpriteShadowMask;
        }

        void InitializeRenderPass(IUnsafeRenderGraphBuilder builder, ContextContainer frameData, PassData passData, Renderer2DData rendererData, ref LayerBatch layerBatch, int batchIndex, bool isVolumetric = false)
        {
            Universal2DResourceData universal2DResourceData = frameData.Get<Universal2DResourceData>();
            CommonResourceData commonResourceData = frameData.Get<CommonResourceData>();
            UniversalCameraData cameraData = frameData.Get<UniversalCameraData>();

            intermediateTexture[0] = commonResourceData.activeColorTexture;

            if (layerBatch.lightStats.useNormalMap)
                builder.UseTexture(universal2DResourceData.normalsTexture[batchIndex], AccessFlags.Read);

            if (layerBatch.lightStats.useShadows)
            {
                passData.shadowTextures = universal2DResourceData.shadowTextures[batchIndex];
                for (var i = 0; i < passData.shadowTextures.Length; i++)
                    builder.UseTexture(passData.shadowTextures[i]);
            }

            foreach (var light in layerBatch.lights)
            {
                if (light == null || !light.m_CookieSpriteTextureHandle.IsValid())
                    continue;

                if (!isVolumetric || (isVolumetric && light.volumetricEnabled))
                    builder.UseTexture(light.m_CookieSpriteTextureHandle);
            }

            passData.layerBatch = layerBatch;
            passData.rendererData = rendererData;
            passData.isVolumetric = isVolumetric;
            passData.camera = cameraData.camera;
            passData.normalMap = layerBatch.lightStats.useNormalMap ? universal2DResourceData.normalsTexture[batchIndex] : TextureHandle.nullHandle;

            passData.projectedSpriteShadowMask = (universal2DResourceData.projectedSpriteShadowMasks != null && batchIndex < universal2DResourceData.projectedSpriteShadowMasks.Length)
                ? universal2DResourceData.projectedSpriteShadowMasks[batchIndex]
                : TextureHandle.nullHandle;

            if (passData.projectedSpriteShadowMask.IsValid())
                builder.UseTexture(passData.projectedSpriteShadowMask, AccessFlags.Read);

            passData.offsetSpriteShadowMask = (universal2DResourceData.offsetSpriteShadowMasks != null && batchIndex < universal2DResourceData.offsetSpriteShadowMasks.Length)
                ? universal2DResourceData.offsetSpriteShadowMasks[batchIndex]
                : TextureHandle.nullHandle;

            if (passData.offsetSpriteShadowMask.IsValid())
                builder.UseTexture(passData.offsetSpriteShadowMask, AccessFlags.Read);

            var renderTextureScale = Mathf.Clamp(rendererData.lightRenderTextureScale, 0.01f, 1.0f);
            var width = (int)(cameraData.cameraTargetDescriptor.width * renderTextureScale);
            var height = (int)(cameraData.cameraTargetDescriptor.height * renderTextureScale);

            var descriptor = new RenderTextureDescriptor(width, height);
            descriptor.graphicsFormat = RendererLighting.GetRenderTextureFormat();
            descriptor.useMipMap = false;
            descriptor.autoGenerateMips = false;
            descriptor.depthStencilFormat = UnityEngine.Experimental.Rendering.GraphicsFormat.None;
            descriptor.msaaSamples = 1;
            descriptor.dimension = UnityEngine.Rendering.TextureDimension.Tex2D;
            passData.descriptor = descriptor;

            builder.AllowGlobalStateModification(true);
        }

        internal void Render(RenderGraph graph, ContextContainer frameData, Renderer2DData rendererData, ref LayerBatch layerBatch, int batchIndex, bool isVolumetric = false)
        {
            Universal2DResourceData universal2DResourceData = frameData.Get<Universal2DResourceData>();
            UniversalCameraData cameraData = frameData.Get<UniversalCameraData>();

            DebugHandler debugHandler = ScriptableRenderPass.GetActiveDebugHandler(cameraData);
            var isDebugLightingActive = debugHandler?.IsLightingActive ?? true;

#if UNITY_EDITOR
            if (cameraData.isSceneViewCamera && UnityEditor.SceneView.currentDrawingSceneView != null)
                isDebugLightingActive &= UnityEditor.SceneView.currentDrawingSceneView.sceneLighting;

            if (cameraData.camera.cameraType == CameraType.Preview)
                isDebugLightingActive = false;
#endif

            var hasAnyMesh = MeshLight2DRegistry.HasAny(layerBatch.startLayerID);

            if ((!layerBatch.lightStats.useLights && !hasAnyMesh) ||
                isVolumetric && !layerBatch.lightStats.useVolumetricLights ||
                !isDebugLightingActive)
                return;

            // Render single RTs for apis that don't support MRTs
            if (!isVolumetric && !Renderer2D.supportsMRT)
            {
                for (var i = 0; i < layerBatch.activeBlendStylesIndices.Length; ++i)
                {
                    using (var builder = graph.AddUnsafePass<PassData>(k_LightSRTPass, out var passData, m_ProfilingSampleSRT))
                    {
                        InitializeRenderPass(builder, frameData, passData, rendererData, ref layerBatch, batchIndex, isVolumetric);

                        var lightTextures = universal2DResourceData.lightTextures[batchIndex];
                        builder.UseTexture(lightTextures[i], AccessFlags.ReadWrite);

                        passData.useSingleLightTexture = true;
                        passData.singleLightTexture = lightTextures[i];

                        passData.lightTextureIndex = i;

                        builder.SetRenderFunc((PassData data, UnsafeGraphContext context) =>
                        {
                            var cmd = CommandBufferHelpers.GetNativeCommandBuffer(context.cmd);
                            cmd.SetRenderTarget(data.singleLightTexture, RenderBufferLoadAction.Load, RenderBufferStoreAction.Store);
                            Execute(cmd, data, ref data.layerBatch, data.lightTextureIndex);
                        });
                    }
                }
            }
            else
            {
                // Default Pass with MRTs (uses UnsafePass for SetRenderTarget flexibility)
                using (var builder = graph.AddUnsafePass<PassData>(!isVolumetric ? k_LightPass : k_LightVolumetricPass, out var passData, !isVolumetric ? m_ProfilingSampler : m_ProfilingSamplerVolume))
                {
                    InitializeRenderPass(builder, frameData, passData, rendererData, ref layerBatch, batchIndex, isVolumetric);

                    var lightTextures = !isVolumetric ? universal2DResourceData.lightTextures[batchIndex] : intermediateTexture;
                    passData.lightTextures = lightTextures;

                    for (var i = 0; i < lightTextures.Length; i++)
                        builder.UseTexture(lightTextures[i], AccessFlags.ReadWrite);

                    builder.SetRenderFunc((PassData data, UnsafeGraphContext context) =>
                    {
                        var cmd = CommandBufferHelpers.GetNativeCommandBuffer(context.cmd);

                        SetMrtRenderTarget(cmd, data.lightTextures);

                        for (var i = 0; i < data.layerBatch.activeBlendStylesIndices.Length; ++i)
                            Execute(cmd, data, ref data.layerBatch, i);
                    });
                }
            }
        }
    }
}
