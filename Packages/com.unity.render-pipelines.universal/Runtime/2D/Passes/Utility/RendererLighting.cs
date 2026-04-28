using System.Collections.Generic;
using UnityEngine.Experimental.Rendering;
using Unity.Collections;
using System;
using Unity.Mathematics;
using UnityEngine.Pool;

namespace UnityEngine.Rendering.Universal
{
    internal static class RendererLighting
    {
        // GameFramework: camera/view parameters for light modification materials.
        private static readonly int k_CameraSize = Shader.PropertyToID("_CameraSize");
        private static readonly ProfilingSampler m_ProfilingSampler = new ProfilingSampler("Draw Normals");
        private static readonly ShaderTagId k_NormalsRenderingPassName = new ShaderTagId("NormalsRendering");
        public static readonly Color k_NormalClearColor = new Color(0.5f, 0.5f, 0.5f, 1.0f);
        private static readonly string k_UsePointLightCookiesKeyword = "USE_POINT_LIGHT_COOKIES";
        private static readonly string k_LightQualityFastKeyword = "LIGHT_QUALITY_FAST";
        private static readonly string k_UseNormalMap = "USE_NORMAL_MAP";
        private static readonly string k_UseShadowMap = "USE_SHADOW_MAP";
        private static readonly string k_UseAdditiveBlendingKeyword = "USE_ADDITIVE_BLENDING";
        private static readonly string k_UseVolumetric = "USE_VOLUMETRIC";

        private static readonly string[] k_UseBlendStyleKeywords =
        {
            "USE_SHAPE_LIGHT_TYPE_0", "USE_SHAPE_LIGHT_TYPE_1", "USE_SHAPE_LIGHT_TYPE_2", "USE_SHAPE_LIGHT_TYPE_3"
        };

        private static readonly int[] k_BlendFactorsPropIDs =
        {
            Shader.PropertyToID("_ShapeLightBlendFactors0"),
            Shader.PropertyToID("_ShapeLightBlendFactors1"),
            Shader.PropertyToID("_ShapeLightBlendFactors2"),
            Shader.PropertyToID("_ShapeLightBlendFactors3")
        };

        private static readonly int[] k_MaskFilterPropIDs =
        {
            Shader.PropertyToID("_ShapeLightMaskFilter0"),
            Shader.PropertyToID("_ShapeLightMaskFilter1"),
            Shader.PropertyToID("_ShapeLightMaskFilter2"),
            Shader.PropertyToID("_ShapeLightMaskFilter3")
        };

        private static readonly int[] k_InvertedFilterPropIDs =
        {
            Shader.PropertyToID("_ShapeLightInvertedFilter0"),
            Shader.PropertyToID("_ShapeLightInvertedFilter1"),
            Shader.PropertyToID("_ShapeLightInvertedFilter2"),
            Shader.PropertyToID("_ShapeLightInvertedFilter3")
        };

        public static readonly string[] k_ShapeLightTextureIDs =
        {
            "_ShapeLightTexture0",
            "_ShapeLightTexture1",
            "_ShapeLightTexture2",
            "_ShapeLightTexture3"
        };

        private static GraphicsFormat s_RenderTextureFormatToUse = GraphicsFormat.R8G8B8A8_UNorm;
        private static bool s_HasSetupRenderTextureFormatToUse;

        private static readonly int k_SrcBlendID = Shader.PropertyToID("_SrcBlend");
        private static readonly int k_DstBlendID = Shader.PropertyToID("_DstBlend");
        private static readonly int k_CookieTexID = Shader.PropertyToID("_CookieTex");
        private static readonly int k_PointLightCookieTexID = Shader.PropertyToID("_PointLightCookieTex");

        private static readonly int k_L2DInvMatrix = Shader.PropertyToID("L2DInvMatrix");
        private static readonly int k_L2DColor = Shader.PropertyToID("L2DColor");
        private static readonly int k_L2DPosition = Shader.PropertyToID("L2DPosition");
        private static readonly int k_L2DFalloffIntensity = Shader.PropertyToID("L2DFalloffIntensity");
        private static readonly int k_L2DFalloffDistance = Shader.PropertyToID("L2DFalloffDistance");
        private static readonly int k_L2DOuterAngle = Shader.PropertyToID("L2DOuterAngle");
        private static readonly int k_L2DInnerAngle = Shader.PropertyToID("L2DInnerAngle");
        private static readonly int k_L2DInnerRadiusMult = Shader.PropertyToID("L2DInnerRadiusMult");
        private static readonly int k_L2DVolumeOpacity = Shader.PropertyToID("L2DVolumeOpacity");
        private static readonly int k_L2DShadowIntensity = Shader.PropertyToID("L2DShadowIntensity");
        private static readonly int k_L2DLightType = Shader.PropertyToID("L2DLightType");

        private const string k_JfaSdfShaderName = "Hidden/Universal Render Pipeline/2D/JFA_SDF";
        private static Shader s_JfaSdfShader;
        private static Material s_JfaSdfMaterial;

        // GameFramework: projected sprite shadow virtual-light blend.
        private const string k_ProjectedSpriteShadowMultiplyDstByMaskShaderName = "GameFramework/MultiplyDstByMask";
        private static Shader s_ProjectedSpriteShadowMultiplyDstByMaskShader;
        private static Material s_ProjectedSpriteShadowMultiplyDstByMaskMaterial;
        private static bool s_ProjectedSpriteShadowMaskActive;
        private static int s_ProjectedSpriteShadowMaskTexId;

        // GameFramework: offset sprite shadow virtual-light blend.
        private static bool s_OffsetSpriteShadowMaskActive;
        private static int s_OffsetSpriteShadowMaskTexId;

        private static readonly int k_SDFTextureID = Shader.PropertyToID("_SDFTexture");
        private static readonly int k_StepSizeID = Shader.PropertyToID("_StepSize");
        private static readonly int k_InvertMaskID = Shader.PropertyToID("_InvertMask");
        private static readonly int k_LightThresholdID = Shader.PropertyToID("_LightThreshold");
        private static readonly int k_InsideDistTexID = Shader.PropertyToID("_InsideDistTex");
        private static readonly int k_MaskTexID = Shader.PropertyToID("_MaskTex");

        // GameFramework: shared global name used by MultiplyDstByMask.
        private static readonly int k_ShadowMaskTexID = Shader.PropertyToID("_ShadowMaskTex");
        private static readonly int k_ShadowMaskChannelID = Shader.PropertyToID("_ShadowMaskChannel");

        private static readonly int k_SpriteShadowSourcePositionID = Shader.PropertyToID("_SpriteShadowSourcePosition");

        // Light Batcher.
        internal static LightBatch lightBatch = new LightBatch();

        // GameFramework: set by Render2DLightingPass when it has created a projected sprite shadow mask for the current layer batch.
        internal static void SetProjectedSpriteShadowMaskActive(bool active)
        {
            s_ProjectedSpriteShadowMaskActive = active;
        }

        internal static void SetProjectedSpriteShadowMaskTexId(int shadowMaskTexId)
        {
            s_ProjectedSpriteShadowMaskTexId = shadowMaskTexId;
        }

        // GameFramework: set by Render2DLightingPass when it has created an offset sprite shadow mask for the current layer batch.
        internal static void SetOffsetSpriteShadowMaskActive(bool active)
        {
            s_OffsetSpriteShadowMaskActive = active;
        }

        internal static void SetOffsetSpriteShadowMaskTexId(int shadowMaskTexId)
        {
            s_OffsetSpriteShadowMaskTexId = shadowMaskTexId;
        }

        private static bool EnsureProjectedSpriteShadowMultiplyMaterial()
        {
            if (s_ProjectedSpriteShadowMultiplyDstByMaskShader == null)
                s_ProjectedSpriteShadowMultiplyDstByMaskShader = Shader.Find(k_ProjectedSpriteShadowMultiplyDstByMaskShaderName);
            if (s_ProjectedSpriteShadowMultiplyDstByMaskShader == null)
                return false;

            if (s_ProjectedSpriteShadowMultiplyDstByMaskMaterial == null)
                s_ProjectedSpriteShadowMultiplyDstByMaskMaterial = CoreUtils.CreateEngineMaterial(s_ProjectedSpriteShadowMultiplyDstByMaskShader);

            return s_ProjectedSpriteShadowMultiplyDstByMaskMaterial != null;
        }

        // GameFramework: allow other passes to reuse the fullscreen multiply material.
        internal static bool TryGetProjectedSpriteShadowMultiplyMaterial(out Material material)
        {
            material = null;
            if (!EnsureProjectedSpriteShadowMultiplyMaterial())
                return false;
            material = s_ProjectedSpriteShadowMultiplyDstByMaskMaterial;
            return material != null;
        }

        private static void TryDrawMeshLight2D(CommandBuffer cmd, int sortingLayerId, int lightOrder, Camera camera)
        {
            try
            {
                MeshLight2DRegistry.Draw(cmd, sortingLayerId, lightOrder, camera);
            }
            catch
            {
                // Never break rendering if user hook throws.
            }
        }

        internal static GraphicsFormat GetRenderTextureFormat()
        {
            if (!s_HasSetupRenderTextureFormatToUse)
            {
                // UUM-41070: We require `Linear | Render` but with the deprecated FormatUsage this was checking `Blend`
                // For now, we keep checking for `Blend` until the performance hit of doing the correct checks is evaluated
                if (SystemInfo.IsFormatSupported(GraphicsFormat.B10G11R11_UFloatPack32, GraphicsFormatUsage.Blend))
                    s_RenderTextureFormatToUse = GraphicsFormat.B10G11R11_UFloatPack32;
                else if (SystemInfo.IsFormatSupported(GraphicsFormat.R16G16B16A16_SFloat, GraphicsFormatUsage.Blend))
                    s_RenderTextureFormatToUse = GraphicsFormat.R16G16B16A16_SFloat;

                s_HasSetupRenderTextureFormatToUse = true;
            }

            return s_RenderTextureFormatToUse;
        }

#if URP_COMPATIBILITY_MODE
        public static void CreateNormalMapRenderTexture(this IRenderPass2D pass, RenderingData renderingData, CommandBuffer cmd, float renderScale)
        {
            var descriptor = new RenderTextureDescriptor(
                (int)(renderingData.cameraData.cameraTargetDescriptor.width * renderScale),
                (int)(renderingData.cameraData.cameraTargetDescriptor.height * renderScale));

            descriptor.graphicsFormat = GetRenderTextureFormat();
            descriptor.useMipMap = false;
            descriptor.autoGenerateMips = false;
            descriptor.depthStencilFormat = GraphicsFormat.None;
            descriptor.msaaSamples = renderingData.cameraData.cameraTargetDescriptor.msaaSamples;
            descriptor.dimension = TextureDimension.Tex2D;

            RenderingUtils.ReAllocateHandleIfNeeded(ref pass.rendererData.normalsRenderTarget, descriptor, FilterMode.Bilinear, TextureWrapMode.Clamp, name: "_NormalMap");
            cmd.SetGlobalTexture(pass.rendererData.normalsRenderTarget.name, pass.rendererData.normalsRenderTarget.nameID);
        }

        public static RenderTextureDescriptor GetBlendStyleRenderTextureDesc(this IRenderPass2D pass, RenderingData renderingData)
        {
            var renderTextureScale = Mathf.Clamp(pass.rendererData.lightRenderTextureScale, 0.01f, 1.0f);
            var width = (int)(renderingData.cameraData.cameraTargetDescriptor.width * renderTextureScale);
            var height = (int)(renderingData.cameraData.cameraTargetDescriptor.height * renderTextureScale);

            var descriptor = new RenderTextureDescriptor(width, height);
            descriptor.graphicsFormat = GetRenderTextureFormat();
            descriptor.useMipMap = false;
            descriptor.autoGenerateMips = false;
            descriptor.depthStencilFormat = GraphicsFormat.None;
            descriptor.msaaSamples = 1;
            descriptor.dimension = TextureDimension.Tex2D;

            return descriptor;
        }

        public static void CreateCameraSortingLayerRenderTexture(this IRenderPass2D pass, RenderingData renderingData, CommandBuffer cmd, Downsampling downsamplingMethod)
        {
            var renderTextureScale = 1.0f;
            if (downsamplingMethod == Downsampling._2xBilinear)
                renderTextureScale = 0.5f;
            else if (downsamplingMethod == Downsampling._4xBox || downsamplingMethod == Downsampling._4xBilinear)
                renderTextureScale = 0.25f;

            var width = (int)(renderingData.cameraData.cameraTargetDescriptor.width * renderTextureScale);
            var height = (int)(renderingData.cameraData.cameraTargetDescriptor.height * renderTextureScale);

            var descriptor = new RenderTextureDescriptor(width, height);
            descriptor.graphicsFormat = renderingData.cameraData.cameraTargetDescriptor.graphicsFormat;
            descriptor.useMipMap = false;
            descriptor.autoGenerateMips = false;
            descriptor.depthStencilFormat = GraphicsFormat.None;
            descriptor.msaaSamples = 1;

            RenderingUtils.ReAllocateHandleIfNeeded(ref pass.rendererData.cameraSortingLayerRenderTarget, descriptor, FilterMode.Bilinear, TextureWrapMode.Clamp, name: "_CameraSortingLayerTexture");
            cmd.SetGlobalTexture(pass.rendererData.cameraSortingLayerRenderTarget.name, pass.rendererData.cameraSortingLayerRenderTarget.nameID);
        }
#endif

        internal static void EnableBlendStyle(IRasterCommandBuffer cmd, int blendStyleIndex, bool enabled)
        {
            var keyword = k_UseBlendStyleKeywords[blendStyleIndex];

            if (enabled)
                cmd.EnableShaderKeyword(keyword);
            else
                cmd.DisableShaderKeyword(keyword);
        }

        internal static void DisableAllKeywords(IRasterCommandBuffer cmd)
        {
            foreach (var keyword in k_UseBlendStyleKeywords)
            {
                cmd.DisableShaderKeyword(keyword);
            }
        }

        internal static void GetTransparencySortingMode(Renderer2DData rendererData, Camera camera, ref SortingSettings sortingSettings)
        {
            var mode = rendererData.transparencySortMode;

            if (mode == TransparencySortMode.Default)
            {
                mode = camera.orthographic ? TransparencySortMode.Orthographic : TransparencySortMode.Perspective;
            }

            switch (mode)
            {
                case TransparencySortMode.Perspective:
                    sortingSettings.distanceMetric = DistanceMetric.Perspective;
                    break;
                case TransparencySortMode.Orthographic:
                    sortingSettings.distanceMetric = DistanceMetric.Orthographic;
                    break;
                default:
                    sortingSettings.distanceMetric = DistanceMetric.CustomAxis;
                    sortingSettings.customAxis = rendererData.transparencySortAxis;
                    break;
            }
        }

#if URP_COMPATIBILITY_MODE
        private static bool CanRenderLight(IRenderPass2D pass, Light2D light, int blendStyleIndex, int layerToRender, bool isVolume, bool hasShadows, ref Mesh lightMesh, ref Material lightMaterial)
        {
            if (light != null && light.lightType != Light2D.LightType.Global && light.blendStyleIndex == blendStyleIndex && light.IsLitLayer(layerToRender))
            {
                lightMesh = light.lightMesh;
                if (lightMesh == null)
                    return false;
                lightMaterial = pass.rendererData.GetLightMaterial(light, isVolume, hasShadows);
                if (lightMaterial == null)
                    return false;
                return true;
            }
            return false;
        }
#endif

        internal static bool CanCastShadows(Light2D light, int layerToRender)
        {
            return light.shadowsEnabled && light.shadowIntensity > 0 && light.IsLitLayer(layerToRender);
        }

#if URP_COMPATIBILITY_MODE
        private static bool CanCastVolumetricShadows(Light2D light, int endLayerValue)
        {
            var topMostLayerValue = light.GetTopMostLitLayer();
            return light.volumetricShadowsEnabled && light.shadowVolumeIntensity > 0 && topMostLayerValue == endLayerValue;
        }

        internal static void RenderLight(IRenderPass2D pass, CommandBuffer cmd, Light2D light, bool isVolume, int blendStyleIndex, int layerToRender, bool hasShadows, bool batchingSupported, ref int shadowLightCount)
        {
            Mesh lightMesh = null;
            Material lightMaterial = null;
            if (!CanRenderLight(pass, light, blendStyleIndex, layerToRender, isVolume, hasShadows, ref lightMesh, ref lightMaterial))
                return;

            // For Batching.
            bool canBatch = lightBatch.CanBatch(light, lightMaterial, light.batchSlotIndex, out int lightHash);
            bool hasCookies = SetCookieShaderGlobals(cmd, light);

            // Flush on Break.
            bool breakBatch = hasShadows || hasCookies || !canBatch;
            if (breakBatch && batchingSupported)
                lightBatch.Flush(CommandBufferHelpers.GetRasterCommandBuffer(cmd));

            // Set the shadow texture to read from
            if (hasShadows)
                ShadowRendering.SetGlobalShadowTexture(cmd, light, shadowLightCount++);

            var slotIndex = lightBatch.SlotIndex(light.batchSlotIndex);
            SetPerLightShaderGlobals(CommandBufferHelpers.GetRasterCommandBuffer(cmd), light, slotIndex, isVolume, hasShadows, batchingSupported);

            if (light.lightType == Light2D.LightType.Point)
                SetPerPointLightShaderGlobals(CommandBufferHelpers.GetRasterCommandBuffer(cmd), light, slotIndex, batchingSupported);

            // Check if StructuredBuffer is supported, if not fallback.
            if (batchingSupported)
            {
                lightBatch.AddBatch(light, lightMaterial, light.GetMatrix(), lightMesh, 0, lightHash, light.batchSlotIndex);
            }
            else
            {
                cmd.DrawMesh(lightMesh, light.GetMatrix(), lightMaterial);
            }
        }

        private static void RenderLightSet(IRenderPass2D pass, RenderingData renderingData, int blendStyleIndex, CommandBuffer cmd, ref LayerBatch layer, RenderTargetIdentifier renderTexture, List<Light2D> lights)
        {
            var maxShadowLightCount = ShadowRendering.maxTextureCount;
            var requiresRTInit = true;

            // This case should never happen, but if it does it may cause an infinite loop later.
            if (maxShadowLightCount < 1)
            {
                Debug.LogError("maxShadowTextureCount cannot be less than 1");
                return;
            }

            NativeArray<bool> doesLightAtIndexHaveShadows = new NativeArray<bool>(lights.Count, Allocator.Temp);

            // Break up light rendering into batches for the purpose of shadow casting
            var lightIndex = 0;
            while (lightIndex < lights.Count)
            {
                var remainingLights = (uint)lights.Count - lightIndex;
                var batchedLights = 0;

                // Add lights to our batch until the number of shadow textures reach the maxShadowTextureCount
                int shadowLightCount = 0;
                while (batchedLights < remainingLights && shadowLightCount < maxShadowLightCount)
                {
                    int curLightIndex = lightIndex + batchedLights;
                    var light = lights[curLightIndex];
                    if (CanCastShadows(light, layer.startLayerID))
                    {
                        doesLightAtIndexHaveShadows[curLightIndex] = false;
                        if (ShadowRendering.PrerenderShadows(pass, renderingData, cmd, ref layer, light, shadowLightCount, light.shadowIntensity))
                        {
                            doesLightAtIndexHaveShadows[curLightIndex] = true;
                            shadowLightCount++;
                        }
                    }
                    batchedLights++;
                }


                // Set the current RT to the light RT
                if (shadowLightCount > 0 || requiresRTInit)
                {
                    cmd.SetRenderTarget(renderTexture, RenderBufferLoadAction.Load, RenderBufferStoreAction.Store, RenderBufferLoadAction.DontCare, RenderBufferStoreAction.DontCare);
                    requiresRTInit = false;
                }

                // Render all the lights.
                shadowLightCount = 0;
                for (var lightIndexOffset = 0; lightIndexOffset < batchedLights; lightIndexOffset++)
                {
                    var arrayIndex = (int)(lightIndex + lightIndexOffset);
                    RenderLight(pass, cmd, lights[arrayIndex], false, blendStyleIndex, layer.startLayerID, doesLightAtIndexHaveShadows[arrayIndex], LightBatch.isBatchingSupported, ref shadowLightCount);
                }
                lightBatch.Flush(CommandBufferHelpers.GetRasterCommandBuffer(cmd));

                // Release all of the temporary shadow textures
                for (var releaseIndex = shadowLightCount - 1; releaseIndex >= 0; releaseIndex--)
                    ShadowRendering.ReleaseShadowRenderTexture(cmd, releaseIndex);

                lightIndex += batchedLights;
            }

            doesLightAtIndexHaveShadows.Dispose();
        }

        public static void RenderLightVolumes(this IRenderPass2D pass, RenderingData renderingData, CommandBuffer cmd, ref LayerBatch layer,
            RenderTargetIdentifier renderTexture, RenderTargetIdentifier depthTexture, RenderBufferStoreAction intermediateStoreAction,
            RenderBufferStoreAction finalStoreAction, bool requiresRTInit, List<Light2D> lights)
        {
            var maxShadowLightCount = ShadowRendering.maxTextureCount;  // Now encodes shadows into RG,BA as well as seperate textures

            NativeArray<bool> doesLightAtIndexHaveShadows = new NativeArray<bool>(lights.Count, Allocator.Temp);

            // This case should never happen, but if it does it may cause an infinite loop later.
            if (maxShadowLightCount < 1)
            {
                Debug.LogError("maxShadowLightCount cannot be less than 1");
                return;
            }

            // Determine last light with volumetric shadows to be rendered if we want to use a different store action after using rendering its volumetric shadows
            int useFinalStoreActionAfter = lights.Count;
            if (intermediateStoreAction != finalStoreAction)
            {
                for (int i = lights.Count - 1; i >= 0; i--)
                {
                    if (lights[i].renderVolumetricShadows)
                    {
                        useFinalStoreActionAfter = i;
                        break;
                    }
                }
            }

            // Break up light rendering into batches for the purpose of shadow casting
            var lightIndex = 0;
            while (lightIndex < lights.Count)
            {
                var remainingLights = (uint)lights.Count - lightIndex;
                var batchedLights = 0;

                // Add lights to our batch until the number of shadow textures reach the maxShadowTextureCount
                var shadowLightCount = 0;
                while (batchedLights < remainingLights && shadowLightCount < maxShadowLightCount)
                {
                    int curLightIndex = lightIndex + batchedLights;
                    var light = lights[curLightIndex];

                    if (CanCastVolumetricShadows(light, layer.endLayerValue))
                    {
                        doesLightAtIndexHaveShadows[curLightIndex] = false;
                        if (ShadowRendering.PrerenderShadows(pass, renderingData, cmd, ref layer, light, shadowLightCount, light.shadowVolumeIntensity))
                        {
                            doesLightAtIndexHaveShadows[curLightIndex] = true;
                            shadowLightCount++;
                        }
                    }
                    batchedLights++;
                }

                // Set the current RT to the light RT
                if (shadowLightCount > 0 || requiresRTInit)
                {
                    var storeAction = lightIndex + batchedLights >= useFinalStoreActionAfter ? finalStoreAction : intermediateStoreAction;
                    cmd.SetRenderTarget(renderTexture, RenderBufferLoadAction.Load, storeAction, depthTexture, RenderBufferLoadAction.Load, storeAction);
                    requiresRTInit = false;
                }

                // Render all the lights.
                shadowLightCount = 0;
                for (var lightIndexOffset = 0; lightIndexOffset < batchedLights; lightIndexOffset++)
                {
                    var arrayIndex = (int)(lightIndex + lightIndexOffset);
                    var light = lights[arrayIndex];

                    if (light.volumeIntensity <= 0.0f || !light.volumetricEnabled)
                        continue;

                    if (layer.endLayerValue == light.GetTopMostLitLayer()) // this implies the layer is correct
                        RenderLight(pass, cmd, light, true, light.blendStyleIndex, layer.startLayerID, doesLightAtIndexHaveShadows[arrayIndex], LightBatch.isBatchingSupported, ref shadowLightCount);
                }
                lightBatch.Flush(CommandBufferHelpers.GetRasterCommandBuffer(cmd));

                // Release all of the temporary shadow textures
                for (var releaseIndex = shadowLightCount - 1; releaseIndex >= 0; releaseIndex--)
                    ShadowRendering.ReleaseShadowRenderTexture(cmd, releaseIndex);

                lightIndex += batchedLights;
            }

            doesLightAtIndexHaveShadows.Dispose();
        }

        // TODO: Remove once Rendergraph becomes default pipeline
        internal static void SetLightShaderGlobals(Renderer2DData rendererData, RasterCommandBuffer cmd)
        {
            for (var i = 0; i < rendererData.lightBlendStyles.Length; i++)
            {
                var blendStyle = rendererData.lightBlendStyles[i];
                if (i >= k_BlendFactorsPropIDs.Length)
                    break;

                cmd.SetGlobalVector(k_BlendFactorsPropIDs[i], blendStyle.blendFactors);
                cmd.SetGlobalVector(k_MaskFilterPropIDs[i], blendStyle.maskTextureChannelFilter.mask);
                cmd.SetGlobalVector(k_InvertedFilterPropIDs[i], blendStyle.maskTextureChannelFilter.inverted);
            }
        }
#endif

        internal static void SetLightShaderGlobals(IRasterCommandBuffer cmd, Light2DBlendStyle[] lightBlendStyles, int[] blendStyleIndices)
        {
            for (var i = 0; i < blendStyleIndices.Length; i++)
            {
                var blendStyleIndex = blendStyleIndices[i];
                if (blendStyleIndex >= k_BlendFactorsPropIDs.Length)
                    break;

                var blendStyle = lightBlendStyles[blendStyleIndex];
                cmd.SetGlobalVector(k_BlendFactorsPropIDs[blendStyleIndex], blendStyle.blendFactors);
                cmd.SetGlobalVector(k_MaskFilterPropIDs[blendStyleIndex], blendStyle.maskTextureChannelFilter.mask);
                cmd.SetGlobalVector(k_InvertedFilterPropIDs[blendStyleIndex], blendStyle.maskTextureChannelFilter.inverted);
            }
        }

        private static float GetNormalizedInnerRadius(Light2D light)
        {
            return light.pointLightInnerRadius / light.pointLightOuterRadius;
        }

        private static float GetNormalizedAngle(float angle)
        {
            return (angle / 360.0f);
        }

        private static void GetScaledLightInvMatrix(Light2D light, out Matrix4x4 retMatrix)
        {
            var outerRadius = light.pointLightOuterRadius;
            var lightScale = Vector3.one;
            var outerRadiusScale = new Vector3(lightScale.x * outerRadius, lightScale.y * outerRadius, lightScale.z * outerRadius);

            var transform = light.transform;

            var scaledLightMat = Matrix4x4.TRS(transform.position, transform.rotation, outerRadiusScale);
            retMatrix = Matrix4x4.Inverse(scaledLightMat);
        }

        internal static void SetPerLightShaderGlobals(IRasterCommandBuffer cmd, Light2D light, int slot, bool isVolumetric, bool hasShadows, bool batchingSupported)
        {
            float intensity = light.intensity * light.color.a;
            Color color = intensity * light.color;
            color.a = 1.0f;

            float volumeIntensity = light.volumetricEnabled ? light.volumeIntensity : 1.0f;

            if (batchingSupported)
            {
                // Batched Params.
                PerLight2D perLight = lightBatch.GetLight(slot);
                perLight.Position = new float4(light.transform.position, light.normalMapDistance);
                perLight.FalloffIntensity = light.falloffIntensity;
                perLight.FalloffDistance = light.shapeLightFalloffSize;
                perLight.Color = new float4(color.r, color.g, color.b, color.a);
                perLight.VolumeOpacity = volumeIntensity;
                perLight.LightType = (int)light.lightType;
                perLight.ShadowIntensity = 1.0f;
                if (hasShadows)
                    perLight.ShadowIntensity = isVolumetric ? (1 - light.shadowVolumeIntensity) : (1 - light.shadowIntensity);
                lightBatch.SetLight(slot, perLight);
            }
            else
            {
                cmd.SetGlobalVector(k_L2DPosition, new float4(light.transform.position, light.normalMapDistance));
                cmd.SetGlobalFloat(k_L2DFalloffIntensity, light.falloffIntensity);
                cmd.SetGlobalFloat(k_L2DFalloffDistance, light.shapeLightFalloffSize);
                cmd.SetGlobalColor(k_L2DColor, color);
                cmd.SetGlobalFloat(k_L2DVolumeOpacity, volumeIntensity);
                cmd.SetGlobalInt(k_L2DLightType, (int)light.lightType);
                cmd.SetGlobalFloat(k_L2DShadowIntensity, hasShadows ? (isVolumetric ? (1 - light.shadowVolumeIntensity) : (1 - light.shadowIntensity)) : 1);
            }

            if (hasShadows)
                ShadowRendering.SetGlobalShadowProp(cmd);
        }

        internal static void SetPerPointLightShaderGlobals(IRasterCommandBuffer cmd, Light2D light, int slot, bool batchingSupported)
        {
            // This is used for the lookup texture
            GetScaledLightInvMatrix(light, out var lightInverseMatrix);

            var innerRadius = GetNormalizedInnerRadius(light);
            var innerAngle = GetNormalizedAngle(light.pointLightInnerAngle);
            var outerAngle = GetNormalizedAngle(light.pointLightOuterAngle);
            var innerRadiusMult = 1 / (1 - innerRadius);

            if (batchingSupported)
            {
                // Batched Params.
                PerLight2D perLight = lightBatch.GetLight(slot);
                perLight.InvMatrix = new float4x4(lightInverseMatrix.GetColumn(0), lightInverseMatrix.GetColumn(1), lightInverseMatrix.GetColumn(2), lightInverseMatrix.GetColumn(3));
                perLight.InnerRadiusMult = innerRadiusMult;
                perLight.InnerAngle = innerAngle;
                perLight.OuterAngle = outerAngle;
                lightBatch.SetLight(slot, perLight);
            }
            else
            {
                cmd.SetGlobalMatrix(k_L2DInvMatrix, lightInverseMatrix);
                cmd.SetGlobalFloat(k_L2DInnerRadiusMult, innerRadiusMult);
                cmd.SetGlobalFloat(k_L2DInnerAngle, innerAngle);
                cmd.SetGlobalFloat(k_L2DOuterAngle, outerAngle);
            }
        }

#if URP_COMPATIBILITY_MODE
        // TODO: Remove once Rendergraph becomes default pipeline
        internal static bool SetCookieShaderGlobals(CommandBuffer cmd, Light2D light)
        {
            if (light.useCookieSprite)
                cmd.SetGlobalTexture(light.lightType == Light2D.LightType.Sprite ? k_CookieTexID : k_PointLightCookieTexID, light.lightCookieSprite.texture);

            return light.useCookieSprite;
        }
#endif

        internal static void SetCookieShaderProperties(Light2D light, MaterialPropertyBlock properties)
        {
            if (light.useCookieSprite && light.m_CookieSpriteTextureHandle.IsValid())
                properties.SetTexture(light.lightType == Light2D.LightType.Sprite ? k_CookieTexID : k_PointLightCookieTexID, light.m_CookieSpriteTextureHandle);
        }

#if URP_COMPATIBILITY_MODE
        public static void ClearDirtyLighting(this IRenderPass2D pass, CommandBuffer cmd, uint blendStylesUsed)
        {
            for (var i = 0; i < pass.rendererData.lightBlendStyles.Length; ++i)
            {
                if ((blendStylesUsed & (uint)(1 << i)) == 0)
                    continue;

                if (!pass.rendererData.lightBlendStyles[i].isDirty)
                    continue;

                CoreUtils.SetRenderTarget(cmd, pass.rendererData.lightBlendStyles[i].renderTargetHandle, ClearFlag.Color, Color.black);
                pass.rendererData.lightBlendStyles[i].isDirty = false;
            }
        }

        internal static void RenderNormals(this IRenderPass2D pass, ScriptableRenderContext context, RenderingData renderingData, DrawingSettings drawSettings, FilteringSettings filterSettings, RTHandle depthTarget, bool bFirstClear)
        {
            var cmd = renderingData.commandBuffer;

            using (new ProfilingScope(cmd, m_ProfilingSampler))
            {
                // figure out the scale
                var normalRTScale = 0.0f;

                if (depthTarget != null)
                    normalRTScale = 1.0f;
                else
                    normalRTScale = Mathf.Clamp(pass.rendererData.lightRenderTextureScale, 0.01f, 1.0f);

                pass.CreateNormalMapRenderTexture(renderingData, cmd, normalRTScale);

                var msaaEnabled = renderingData.cameraData.cameraTargetDescriptor.msaaSamples > 1;
                var storeAction = msaaEnabled ? RenderBufferStoreAction.Resolve : RenderBufferStoreAction.Store;
                var clearFlag = pass.rendererData.useDepthStencilBuffer && bFirstClear ? ClearFlag.All : ClearFlag.Color;

                if (depthTarget != null)
                {
                    CoreUtils.SetRenderTarget(cmd,
                        pass.rendererData.normalsRenderTarget, RenderBufferLoadAction.DontCare, storeAction,
                        depthTarget, RenderBufferLoadAction.Load, RenderBufferStoreAction.Store,
                        clearFlag, k_NormalClearColor);
                }
                else
                    CoreUtils.SetRenderTarget(cmd, pass.rendererData.normalsRenderTarget, RenderBufferLoadAction.DontCare, storeAction, clearFlag, k_NormalClearColor);

                context.ExecuteCommandBuffer(cmd);
                cmd.Clear();

                drawSettings.SetShaderPassName(0, k_NormalsRenderingPassName);

                var param = new RendererListParams(renderingData.cullResults, drawSettings, filterSettings);
                var rl = context.CreateRendererList(ref param);
                cmd.DrawRendererList(rl);
            }
        }

        public static void RenderLights(this IRenderPass2D pass, RenderingData renderingData, CommandBuffer cmd, ref LayerBatch layerBatch, ref RenderTextureDescriptor rtDesc)
        {
            // Before rendering the lights cache some values that are expensive to get/calculate
            var culledLights = pass.rendererData.lightCullResult.visibleLights;
            for (var i = 0; i < culledLights.Count; i++)
            {
                culledLights[i].CacheValues();
            }

            ShadowCasterGroup2DManager.CacheValues();

            var hasAnyMesh = MeshLight2DRegistry.HasAny(layerBatch.startLayerID);
            var blendStyles = pass.rendererData.lightBlendStyles;

            for (var i = 0; i < blendStyles.Length; ++i)
            {
                var blendStyleBit = (uint)(1 << i);
                var hasAnyBuiltinForStyle = (layerBatch.lightStats.blendStylesUsed & blendStyleBit) != 0;

                // If there are no built-in lights (or global) for this style AND no custom mesh lights,
                // there's nothing to render for this blend style.
                if (!hasAnyBuiltinForStyle && !hasAnyMesh)
                    continue;

                var sampleName = blendStyles[i].name;
                cmd.BeginSample(sampleName);

                if (!Light2DManager.GetGlobalColor(layerBatch.startLayerID, i, out var clearColor))
                    clearColor = Color.black;

                var anyBuiltinLights = (layerBatch.lightStats.blendStylesWithLights & blendStyleBit) != 0;
                var anyLights = anyBuiltinLights || hasAnyMesh;

                var desc = rtDesc;
                if (!anyLights) // No lights -- create tiny texture
                    desc.width = desc.height = 4;
                var identifier = layerBatch.GetRTId(cmd, desc, i);

                cmd.SetRenderTarget(identifier,
                    RenderBufferLoadAction.DontCare,
                    RenderBufferStoreAction.Store,
                    RenderBufferLoadAction.DontCare,
                    RenderBufferStoreAction.DontCare);
                cmd.ClearRenderTarget(false, true, clearColor);

                using (ListPool<global::MeshLight2D>.Get(out var meshLights))
                using (ListPool<Light2D>.Get(out List<Light2D> orderedBuiltinLights))
                using (ListPool<Light2D>.Get(out List<Light2D> sameOrderBuiltinLights))
                {
                    if (hasAnyMesh)
                        MeshLight2DRegistry.GetSortedVisibleLights(meshLights, layerBatch.startLayerID, renderingData.cameraData.camera);

                    // Build ordered list of built-in lights for this blend style.
                    var allLights = pass.rendererData.lightCullResult.visibleLights;
                    for (int l = 0; l < allLights.Count; l++)
                    {
                        var light = allLights[l];
                        if (light == null)
                            continue;
                        if (light.lightType == Light2D.LightType.Global)
                            continue;
                        if (light.blendStyleIndex != i)
                            continue;
                        orderedBuiltinLights.Add(light);
                    }

                    orderedBuiltinLights.Sort(static (a, b) => a.lightOrder.CompareTo(b.lightOrder));

                    bool useProjected = s_ProjectedSpriteShadowMaskActive && s_ProjectedSpriteShadowMaskTexId != 0;
                    bool useOffset = s_OffsetSpriteShadowMaskActive && s_OffsetSpriteShadowMaskTexId != 0;
                    bool canComposite = (useProjected || useOffset) && EnsureProjectedSpriteShadowMultiplyMaterial();

                    int projectedPositiveOrder = pass.rendererData.projectedSpriteShadowLightOrder;
                    int projectedNegativeOrder = pass.rendererData.projectedSpriteShadowNegativeLightOrder;
                    int offsetPositiveOrder = pass.rendererData.offsetSpriteShadowPositiveLightOrder;
                    int offsetNegativeOrder = pass.rendererData.offsetSpriteShadowNegativeLightOrder;

                    // Channel selectors for MultiplyDstByMask.
                    static Vector4 ChannelR() => new Vector4(1, 0, 0, 0);
                    static Vector4 ChannelG() => new Vector4(0, 1, 0, 0);

                    void CompositeMask(int maskTexId, Vector4 channel)
                    {
                        cmd.SetGlobalTexture(k_ShadowMaskTexID, maskTexId);
                        cmd.SetGlobalVector(k_ShadowMaskChannelID, channel);
                        cmd.SetRenderTarget(identifier, RenderBufferLoadAction.Load, RenderBufferStoreAction.Store);
                        cmd.SetViewport(new Rect(0, 0, desc.width, desc.height));
                        CoreUtils.DrawFullScreen(cmd, s_ProjectedSpriteShadowMultiplyDstByMaskMaterial);
                    }

                    void CompositeAllAtBoundary(int boundary)
                    {
                        if (!canComposite)
                            return;

                        // Deterministic tie ordering.
                        if (useProjected)
                        {
                            if (projectedPositiveOrder == boundary)
                                CompositeMask(s_ProjectedSpriteShadowMaskTexId, ChannelR());
                            if (projectedNegativeOrder == boundary)
                                CompositeMask(s_ProjectedSpriteShadowMaskTexId, ChannelG());
                        }

                        if (useOffset)
                        {
                            if (offsetPositiveOrder == boundary)
                                CompositeMask(s_OffsetSpriteShadowMaskTexId, ChannelR());
                            if (offsetNegativeOrder == boundary)
                                CompositeMask(s_OffsetSpriteShadowMaskTexId, ChannelG());
                        }
                    }

                    bool insertedProjectedPos = !useProjected;
                    bool insertedProjectedNeg = !useProjected;
                    bool insertedOffsetPos = !useOffset;
                    bool insertedOffsetNeg = !useOffset;

                    int meshIndex = 0;
                    int builtIndex = 0;

                    while (true)
                    {
                        int nextBuiltOrder = builtIndex < orderedBuiltinLights.Count ? orderedBuiltinLights[builtIndex].lightOrder : int.MaxValue;
                        int nextMeshOrder = (meshIndex < meshLights.Count && meshLights[meshIndex] != null) ? meshLights[meshIndex]._lightOrder : int.MaxValue;

                        int nextCompositeOrder = int.MaxValue;
                        if (canComposite)
                        {
                            if (!insertedProjectedPos) nextCompositeOrder = Mathf.Min(nextCompositeOrder, projectedPositiveOrder);
                            if (!insertedProjectedNeg) nextCompositeOrder = Mathf.Min(nextCompositeOrder, projectedNegativeOrder);
                            if (!insertedOffsetPos) nextCompositeOrder = Mathf.Min(nextCompositeOrder, offsetPositiveOrder);
                            if (!insertedOffsetNeg) nextCompositeOrder = Mathf.Min(nextCompositeOrder, offsetNegativeOrder);
                        }

                        int nextOrder = Mathf.Min(nextBuiltOrder, Mathf.Min(nextMeshOrder, nextCompositeOrder));
                        if (nextOrder == int.MaxValue)
                            break;

                        // Composites happen before any lights at the same order.
                        if (nextCompositeOrder == nextOrder)
                        {
                            CompositeAllAtBoundary(nextOrder);
                            if (!insertedProjectedPos && projectedPositiveOrder == nextOrder) insertedProjectedPos = true;
                            if (!insertedProjectedNeg && projectedNegativeOrder == nextOrder) insertedProjectedNeg = true;
                            if (!insertedOffsetPos && offsetPositiveOrder == nextOrder) insertedOffsetPos = true;
                            if (!insertedOffsetNeg && offsetNegativeOrder == nextOrder) insertedOffsetNeg = true;
                        }

                        // Mesh lights at this order.
                        if (nextMeshOrder == nextOrder)
                        {
                            cmd.SetRenderTarget(identifier, RenderBufferLoadAction.Load, RenderBufferStoreAction.Store);
                            TryDrawMeshLight2D(cmd, layerBatch.startLayerID, nextOrder, renderingData.cameraData.camera);

                            while (meshIndex < meshLights.Count && meshLights[meshIndex] != null && meshLights[meshIndex]._lightOrder == nextOrder)
                                meshIndex++;
                        }

                        // Built-in lights at this order.
                        if (nextBuiltOrder == nextOrder)
                        {
                            sameOrderBuiltinLights.Clear();
                            while (builtIndex < orderedBuiltinLights.Count && orderedBuiltinLights[builtIndex].lightOrder == nextOrder)
                            {
                                sameOrderBuiltinLights.Add(orderedBuiltinLights[builtIndex]);
                                builtIndex++;
                            }

                            if (sameOrderBuiltinLights.Count > 0)
                                RenderLightSet(pass, renderingData, i, cmd, ref layerBatch, identifier, sameOrderBuiltinLights);
                        }

                        // Ensure forward progress if multiple event types share the same order.
                        if (nextBuiltOrder != nextOrder && nextMeshOrder != nextOrder && nextCompositeOrder != nextOrder)
                            break;
                    }

                    // If there are no built-in lights for this style, but there are mesh lights, they'll be rendered above.
                }

                cmd.EndSample(sampleName);
            }
        }
#endif

        private static void SetBlendModes(Material material, BlendMode src, BlendMode dst)
        {
            material.SetFloat(k_SrcBlendID, (float)src);
            material.SetFloat(k_DstBlendID, (float)dst);
        }

        private static uint GetLightMaterialIndex(Light2D light, bool isVolume, bool useShadows)
        {
            var isPoint = light.isPointLight;
            var bitIndex = 0;
            var volumeBit = isVolume ? 1u << bitIndex : 0u;
            bitIndex++;
            var shapeBit = (isVolume && !isPoint) ? 1u << bitIndex : 0u;
            bitIndex++;
            var additiveBit = light.overlapOperation == Light2D.OverlapOperation.AlphaBlend ? 0u : 1u << bitIndex;
            bitIndex++;
            var pointCookieBit = (isPoint && light.lightCookieSprite != null && light.lightCookieSprite.texture != null) ? 1u << bitIndex : 0u;
            bitIndex++;
            var fastQualityBit = (light.normalMapQuality == Light2D.NormalMapQuality.Fast) ? 1u << bitIndex : 0u;
            bitIndex++;
            var useNormalMap = light.normalMapQuality != Light2D.NormalMapQuality.Disabled ? 1u << bitIndex : 0u;
            bitIndex++;
            var useShadowMap = useShadows ? 1u << bitIndex : 0u;

            return fastQualityBit | pointCookieBit | additiveBit | shapeBit | volumeBit | useNormalMap | useShadowMap;
        }

        private static Material CreateLightMaterial(Renderer2DData rendererData, Light2D light, bool isVolume, bool useShadows)
        {
            if (!GraphicsSettings.TryGetRenderPipelineSettings<Renderer2DResources>(out var resources))
                return null;

            var isPoint = light.isPointLight;

            Material material = CoreUtils.CreateEngineMaterial(resources.lightShader);

            if (!isVolume)
            {
                if (light.overlapOperation == Light2D.OverlapOperation.Additive)
                {
                    SetBlendModes(material, BlendMode.One, BlendMode.One);
                    material.EnableKeyword(k_UseAdditiveBlendingKeyword);
                }
                else
                    SetBlendModes(material, BlendMode.SrcAlpha, BlendMode.OneMinusSrcAlpha);
            }
            else
            {
                material.EnableKeyword(k_UseVolumetric);

                if (light.lightType == Light2D.LightType.Point)
                    SetBlendModes(material, BlendMode.One, BlendMode.One);
                else
                    SetBlendModes(material, BlendMode.SrcAlpha, BlendMode.One);
            }

            if (isPoint && light.lightCookieSprite != null && light.lightCookieSprite.texture != null)
                material.EnableKeyword(k_UsePointLightCookiesKeyword);

            if (light.normalMapQuality == Light2D.NormalMapQuality.Fast)
                material.EnableKeyword(k_LightQualityFastKeyword);

            if (light.normalMapQuality != Light2D.NormalMapQuality.Disabled)
                material.EnableKeyword(k_UseNormalMap);

            if (useShadows)
                material.EnableKeyword(k_UseShadowMap);

            return material;
        }

        internal static Material GetLightMaterial(this Renderer2DData rendererData, Light2D light, bool isVolume, bool useShadows)
        {
            var materialIndex = GetLightMaterialIndex(light, isVolume, useShadows);

            if (!rendererData.lightMaterials.TryGetValue(materialIndex, out var material))
            {
                material = CreateLightMaterial(rendererData, light, isVolume, useShadows);
                rendererData.lightMaterials[materialIndex] = material;
            }

            return material;
        }

        internal static short GetCameraSortingLayerBoundsIndex(this Renderer2DData rendererData)
        {
            SortingLayer[] sortingLayers = Light2DManager.GetCachedSortingLayer();
            for (short i = 0; i < sortingLayers.Length; i++)
            {
                if (sortingLayers[i].id == rendererData.cameraSortingLayerTextureBound)
                    return (short)sortingLayers[i].value;
            }

            return short.MinValue;
        }

        internal static void GenerateSDF(Renderer2DData rendererData, CommandBuffer cmd, RenderTargetIdentifier source, RenderTextureDescriptor desc, float scale, bool outsideOnly, float lightThreshold)
        {
            if (s_JfaSdfShader == null)
                s_JfaSdfShader = Shader.Find(k_JfaSdfShaderName);

            if (s_JfaSdfShader == null)
            {
                Debug.LogError("JFA_SDF Shader not found! Make sure '" + k_JfaSdfShaderName + "' is included.");
                return;
            }

            if (s_JfaSdfMaterial == null)
               s_JfaSdfMaterial = CoreUtils.CreateEngineMaterial(s_JfaSdfShader);

            var material = s_JfaSdfMaterial;

            float threshold = Mathf.Clamp01(lightThreshold);
            if (threshold <= 0.0f)
                threshold = 0.0001f;
                
            material.SetFloat(k_LightThresholdID, threshold);

            scale = Mathf.Clamp(scale, 0.01f, 1.0f);
            
            int width = Mathf.Max(1, (int)(desc.width * scale));
            int height = Mathf.Max(1, (int)(desc.height * scale));
            
            var jfaDesc = desc;
            jfaDesc.width = width;
            jfaDesc.height = height;
            jfaDesc.graphicsFormat = GraphicsFormat.R16G16_SFloat;
            jfaDesc.depthBufferBits = 0;
            jfaDesc.useMipMap = false;
            jfaDesc.msaaSamples = 1;

            var distDesc = desc;
            distDesc.width = width;
            distDesc.height = height;
            distDesc.graphicsFormat = GraphicsFormat.R16_SFloat;
            distDesc.depthBufferBits = 0;
            distDesc.useMipMap = false;
            distDesc.autoGenerateMips = false;
            distDesc.msaaSamples = 1;

            // Cached RTHandles: avoids per-call temp RT alloc/release overhead when SDF runs for many batches.
            RenderingUtils.ReAllocateHandleIfNeeded(ref rendererData.jfaSeedA, jfaDesc, FilterMode.Point, TextureWrapMode.Clamp, name: "_JFA_RT_A");
            RenderingUtils.ReAllocateHandleIfNeeded(ref rendererData.jfaSeedB, jfaDesc, FilterMode.Point, TextureWrapMode.Clamp, name: "_JFA_RT_B");

            if (outsideOnly)
            {
                RenderingUtils.ReAllocateHandleIfNeeded(ref rendererData.sdfRenderTarget, distDesc, FilterMode.Bilinear, TextureWrapMode.Clamp, name: "_SDFTexture");
            }
            else
            {
                RenderingUtils.ReAllocateHandleIfNeeded(ref rendererData.jfaDistOutside, distDesc, FilterMode.Point, TextureWrapMode.Clamp, name: "_JFA_DistOutside");
                RenderingUtils.ReAllocateHandleIfNeeded(ref rendererData.jfaDistInside, distDesc, FilterMode.Point, TextureWrapMode.Clamp, name: "_JFA_DistInside");
            }
            
            int maxDim = Mathf.Max(width, height);

            // Pass 0/1/2 (A): distance-to-light (outside distance)
            cmd.SetGlobalFloat(k_InvertMaskID, 0.0f);
            cmd.Blit(source, rendererData.jfaSeedA.nameID, material, 0);

            int step = maxDim / 2;
            bool swap = false;
            while (step >= 1)
            {
                cmd.SetGlobalFloat(k_StepSizeID, step);
                if (!swap)
                    cmd.Blit(rendererData.jfaSeedA.nameID, rendererData.jfaSeedB.nameID, material, 1);
                else
                    cmd.Blit(rendererData.jfaSeedB.nameID, rendererData.jfaSeedA.nameID, material, 1);

                swap = !swap;
                step /= 2;
            }

            if (outsideOnly)
            {
                cmd.Blit(swap ? rendererData.jfaSeedB.nameID : rendererData.jfaSeedA.nameID, rendererData.sdfRenderTarget.nameID, material, 2);
                cmd.SetGlobalTexture(k_SDFTextureID, rendererData.sdfRenderTarget.nameID);
                return;
            }

            cmd.Blit(swap ? rendererData.jfaSeedB.nameID : rendererData.jfaSeedA.nameID, rendererData.jfaDistOutside.nameID, material, 2);

            // Pass 0/1/2 (B): distance-to-nonlight (inside distance)
            cmd.SetGlobalFloat(k_InvertMaskID, 1.0f);
            cmd.Blit(source, rendererData.jfaSeedA.nameID, material, 0);

            step = maxDim / 2;
            swap = false;
            while (step >= 4)
            {
                cmd.SetGlobalFloat(k_StepSizeID, step);
                if (!swap)
                    cmd.Blit(rendererData.jfaSeedA.nameID, rendererData.jfaSeedB.nameID, material, 1);
                else
                    cmd.Blit(rendererData.jfaSeedB.nameID, rendererData.jfaSeedA.nameID, material, 1);

                swap = !swap;
                step /= 2;
            }

            cmd.Blit(swap ? rendererData.jfaSeedB.nameID : rendererData.jfaSeedA.nameID, rendererData.jfaDistInside.nameID, material, 2);

            // Pass 3: Combine to signed distance field (persistent RTHandle)
            RenderingUtils.ReAllocateHandleIfNeeded(ref rendererData.sdfRenderTarget, distDesc, FilterMode.Bilinear, TextureWrapMode.Clamp, name: "_SDFTexture");
            cmd.SetGlobalTexture(k_InsideDistTexID, rendererData.jfaDistInside.nameID);
            cmd.SetGlobalTexture(k_MaskTexID, source);
            cmd.Blit(rendererData.jfaDistOutside.nameID, rendererData.sdfRenderTarget.nameID, material, 3);

            // Bind result for modification materials / shader graph
            cmd.SetGlobalTexture(k_SDFTextureID, rendererData.sdfRenderTarget.nameID);
        }

        internal static void ApplyLightModifications(Renderer2DData rendererData, CommandBuffer cmd, Camera camera, int sortingLayerID, RenderTargetIdentifier target, RenderTextureDescriptor desc)
        {
            IReadOnlyList<Renderer2DData.LightModificationSettings> settingsList = rendererData.afterAllSettingsList;

            if (settingsList == null || settingsList.Count == 0)
                return;

            float orthoSize = 0.0f;
            if (camera != null && camera.orthographic)
                orthoSize = camera.orthographicSize;
                
            cmd.SetGlobalFloat(k_CameraSize, orthoSize);

            if (global::SpriteShadowSource2DRegistry.TryGetFirstActivePosition(out var spriteShadowSourcePos))
                cmd.SetGlobalVector(k_SpriteShadowSourcePositionID, new Vector4(spriteShadowSourcePos.x, spriteShadowSourcePos.y, spriteShadowSourcePos.z, 1f));
            else
                cmd.SetGlobalVector(k_SpriteShadowSourcePositionID, Vector4.zero);

            int tempAId = Shader.PropertyToID("_TempLightModRT_A");
            int tempBId = Shader.PropertyToID("_TempLightModRT_B");
            bool tempsAllocated = false;
            bool anyApplied = false;

            cmd.SetGlobalTexture(k_SDFTextureID, Texture2D.blackTexture);
            cmd.SetGlobalTexture(k_InsideDistTexID, Texture2D.blackTexture);
            cmd.SetGlobalTexture(k_MaskTexID, Texture2D.blackTexture);

            bool hasCachedSdf = false;
            int cachedSourceHash = 0;
            int cachedDescWidth = 0;
            int cachedDescHeight = 0;
            int cachedScaleQ = 0;
            int cachedThresholdQ = 0;
            bool cachedOutsideOnly = false;

            for (int s = 0; s < settingsList.Count; s++)
            {
                var settings = settingsList[s];
                if (!settings.enabled)
                    continue;

                bool layerMatch = false;
                if (settings.sortingLayers == null || settings.sortingLayers.Length == 0)
                {
                    layerMatch = true;
                }
                else
                {
                    for (int j = 0; j < settings.sortingLayers.Length; j++)
                    {
                        if (settings.sortingLayers[j] == sortingLayerID)
                        {
                            layerMatch = true;
                            break;
                        }
                    }
                }

                if (!layerMatch || settings.modificationMaterials == null || settings.modificationMaterials.Length == 0)
                    continue;

                bool sdfBoundForRule = false;
                if (settings.generateSDF)
                {
                    int sourceHash = target.GetHashCode();
                    int descWidth = desc.width;
                    int descHeight = desc.height;
                    int scaleQ = Mathf.RoundToInt(Mathf.Clamp(settings.sdfScale, 0.01f, 1.0f) * 10000.0f);

                    float threshold = Mathf.Clamp01(settings.sdfLightThreshold);
                    if (threshold <= 0.0f)
                        threshold = 0.0001f;
                    int thresholdQ = Mathf.RoundToInt(threshold * 10000.0f);

                    bool outsideOnly = settings.outsideOnlyDF;

                    bool cacheHit = hasCachedSdf &&
                        cachedSourceHash == sourceHash &&
                        cachedDescWidth == descWidth &&
                        cachedDescHeight == descHeight &&
                        cachedScaleQ == scaleQ &&
                        cachedThresholdQ == thresholdQ &&
                        cachedOutsideOnly == outsideOnly &&
                        rendererData.sdfRenderTarget != null;

                    if (!cacheHit)
                    {
                        GenerateSDF(rendererData, cmd, target, desc, settings.sdfScale, outsideOnly, settings.sdfLightThreshold);
                        hasCachedSdf = true;
                        cachedSourceHash = sourceHash;
                        cachedDescWidth = descWidth;
                        cachedDescHeight = descHeight;
                        cachedScaleQ = scaleQ;
                        cachedThresholdQ = thresholdQ;
                        cachedOutsideOnly = outsideOnly;
                    }
                    else
                    {
                        cmd.SetGlobalTexture(k_SDFTextureID, rendererData.sdfRenderTarget.nameID);
                    }

                    sdfBoundForRule = true;
                }
                else
                {
                    cmd.SetGlobalTexture(k_SDFTextureID, Texture2D.blackTexture);
                    cmd.SetGlobalTexture(k_InsideDistTexID, Texture2D.blackTexture);
                    cmd.SetGlobalTexture(k_MaskTexID, Texture2D.blackTexture);
                }

                if (!tempsAllocated)
                {
                    cmd.GetTemporaryRT(tempAId, desc);
                    cmd.GetTemporaryRT(tempBId, desc);
                    tempsAllocated = true;
                }

                cmd.Blit(target, tempAId);
                int srcId = tempAId;
                int dstId = tempBId;
                bool anyMatAppliedInRule = false;

                for (int i = 0; i < settings.modificationMaterials.Length; i++)
                {
                    var mat = settings.modificationMaterials[i];
                    if (mat == null)
                        continue;

                    cmd.Blit(srcId, dstId, mat);
                    anyMatAppliedInRule = true;

                    int tmp = srcId;
                    srcId = dstId;
                    dstId = tmp;
                }

                if (anyMatAppliedInRule)
                {
                    cmd.Blit(srcId, target);
                    anyApplied = true;
                }

                if (sdfBoundForRule)
                {
                    cmd.SetGlobalTexture(k_SDFTextureID, Texture2D.blackTexture);
                    cmd.SetGlobalTexture(k_InsideDistTexID, Texture2D.blackTexture);
                    cmd.SetGlobalTexture(k_MaskTexID, Texture2D.blackTexture);
                }
            }

            if (tempsAllocated)
            {
                cmd.ReleaseTemporaryRT(tempAId);
                cmd.ReleaseTemporaryRT(tempBId);
            }

            if (anyApplied)
            {
                cmd.SetRenderTarget(target, RenderBufferLoadAction.Load, RenderBufferStoreAction.Store);
            }

            cmd.SetGlobalTexture(k_SDFTextureID, Texture2D.blackTexture);
            cmd.SetGlobalTexture(k_InsideDistTexID, Texture2D.blackTexture);
            cmd.SetGlobalTexture(k_MaskTexID, Texture2D.blackTexture);
        }
    }
}
