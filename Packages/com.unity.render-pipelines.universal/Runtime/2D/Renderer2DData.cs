using System;
using System.Collections.Generic;
using UnityEngine.Scripting.APIUpdating;
using UnityEngine.Serialization;

#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.ProjectWindowCallback;
#endif

namespace UnityEngine.Rendering.Universal
{
    /// <summary>
    /// Class <c>Renderer2DData</c> contains resources for a <c>Renderer2D</c>.
    /// </summary>
    [Serializable, ReloadGroup, ExcludeFromPreset]
    [MovedFrom(true, "UnityEngine.Experimental.Rendering.Universal", "Unity.RenderPipelines.Universal.Runtime")]
    [HelpURL("https://docs.unity3d.com/Packages/com.unity.render-pipelines.universal@latest/index.html?subfolder=/manual/2DRendererData-overview.html")]
    public partial class Renderer2DData : ScriptableRendererData
    {
        internal enum Renderer2DDefaultMaterialType
        {
            Lit,
            Unlit,
            Custom
        }

        [SerializeField]
        LayerMask m_LayerMask = -1;

        [SerializeField]
        TransparencySortMode m_TransparencySortMode = TransparencySortMode.Default;

        [SerializeField]
        Vector3 m_TransparencySortAxis = Vector3.up;

        [SerializeField]
        float m_HDREmulationScale = 1;

        [SerializeField, Range(0.01f, 1.0f)]
        float m_LightRenderTextureScale = 0.5f;

        [SerializeField, FormerlySerializedAs("m_LightOperations")]
        Light2DBlendStyle[] m_LightBlendStyles = null;

        [SerializeField]
        bool m_UseDepthStencilBuffer = true;

        [SerializeField]
        bool m_UseCameraSortingLayersTexture = false;

        [SerializeField]
        int m_CameraSortingLayersTextureBound = 0;

        [SerializeField]
        Downsampling m_CameraSortingLayerDownsamplingMethod = Downsampling.None;

        [SerializeField]
        uint m_MaxLightRenderTextureCount = 16;

        [SerializeField]
        uint m_MaxShadowRenderTextureCount = 1;

        [Serializable]
        public struct LightModificationSettings
        {
            public bool enabled;
            public int[] sortingLayers;
            public bool generateSDF;
            public bool outsideOnlyDF;
            [Range(0.01f, 1.0f)]
            public float sdfScale;

            [Range(0f, 1f)]
            public float sdfLightThreshold;
            public Material[] modificationMaterials;
        }

        // Light modifications (each entry can target different sorting layers).
        [SerializeField]
        List<LightModificationSettings> m_AfterAllSettingsList = new List<LightModificationSettings>();

        [Header("Projected Sprite Shadows")]
        [SerializeField]
        bool m_EnableProjectedSpriteShadows = false;

        [SerializeField]
        int m_ProjectedSpriteShadowCasterSortingLayer = 0;

        [SerializeField]
        int m_ProjectedSpriteShadowReceiverSortingLayer = 0;

        // GameFramework: order to insert the projected shadow composite into the light rendering sequence.
        // Matches Light2D.lightOrder semantics.
        [SerializeField]
        int m_ProjectedSpriteShadowLightOrder = 0; // dz >= 0 (packed R channel)

        // GameFramework: order to insert the projected shadow composite for dz < 0 (packed G channel)
        [SerializeField]
        int m_ProjectedSpriteShadowNegativeLightOrder = 0;

        // GameFramework: shadow mask texture resolution relative to the light texture resolution.
        // 0.5 = half-res, 1.0 = full-res.
        [SerializeField, Range(0.01f, 1.0f)]
        float m_ProjectedSpriteShadowRenderTextureScale = 0.5f;

        [SerializeField, Range(0f, 1f)]
        float m_ProjectedSpriteShadowStrength = 0.65f;

        [SerializeField, Range(0f, 1f)]
        float m_ProjectedSpriteShadowAlphaCutoff = 0f;

        // GameFramework: shadow strength fade based on distance from shadow source to caster pivot (world units).
        // Disabled when end <= start.
        [SerializeField, Min(0f)]
        float m_ProjectedSpriteShadowDistanceFadeStart = 0f;

        [SerializeField, Min(0f)]
        float m_ProjectedSpriteShadowDistanceFadeEnd = 0f;

        // 0 = fully flattened onto local Y=0, 1 = original sprite shape.
        [SerializeField, Range(0f, 1f)]
        float m_ProjectedSpriteShadowFlattenY = 0.0f;

        [SerializeField]
        float m_ProjectedSpriteShadowBaseOffset = 0.05f;

        [SerializeField]
        float m_ProjectedSpriteShadowOffsetPerUnit = 0.10f;

        [SerializeField]
        float m_ProjectedSpriteShadowMaxOffset = 2.0f;

        [Header("Offset Sprite Shadows")]
        [SerializeField]
        bool m_EnableOffsetSpriteShadows = false;

        [SerializeField]
        bool m_OffsetSpriteShadowDepthOcclusion = true;

        [SerializeField]
        int[] m_OffsetSpriteShadowCasterSortingLayers = Array.Empty<int>();

        // GameFramework: order to insert the offset shadow composite into the light rendering sequence.
        // Matches Light2D.lightOrder semantics.
        [SerializeField]
        int m_OffsetSpriteShadowLightOrder = 0; // dz >= 0 (packed R channel)

        // GameFramework: order to insert the offset shadow composite for dz < 0 (packed G channel)
        [SerializeField]
        int m_OffsetSpriteShadowNegativeLightOrder = 0;

        // GameFramework: shadow mask texture resolution relative to the light texture resolution.
        // 0.5 = half-res, 1.0 = full-res.
        [SerializeField, Range(0.01f, 1.0f)]
        float m_OffsetSpriteShadowRenderTextureScale = 0.5f;

        [SerializeField, Range(0f, 1f)]
        float m_OffsetSpriteShadowStrength = 0.65f;

        [SerializeField, Range(0f, 1f)]
        float m_OffsetSpriteShadowAlphaCutoff = 0f;

        // GameFramework: shadow strength fade based on distance from shadow source to caster pivot (world units).
        // Disabled when end <= start.
        [SerializeField, Min(0f)]
        float m_OffsetSpriteShadowDistanceFadeStart = 0f;

        [SerializeField, Min(0f)]
        float m_OffsetSpriteShadowDistanceFadeEnd = 0f;

        [SerializeField]
        bool m_OffsetSpriteShadowDistanceFadeUseXY = false;

        [SerializeField]
        bool m_OffsetSpriteShadowDistanceFadeLimitToXYRadius = false;

        [SerializeField, Min(0f)]
        float m_OffsetSpriteShadowDistanceFadeXYRadius = 0f;

        [SerializeField]
        float m_OffsetSpriteShadowBaseOffset = 0.05f;

        [SerializeField]
        float m_OffsetSpriteShadowOffsetPerUnit = 0.10f;

        [SerializeField]
        // GameFramework: max offset is derived from renderer bounds size X in world units.
        // Final max offset (world units) = boundsSizeX * m_OffsetSpriteShadowMaxOffset.
        float m_OffsetSpriteShadowMaxOffset = 1.0f;

        [SerializeField]
        PostProcessData m_PostProcessData = null;

        /// <summary>
        /// HDR Emulation Scale allows platforms to use HDR lighting by compressing the number of expressible colors in exchange for extra intensity range.
        /// Scale describes this extra intensity range. Increasing this value too high may cause undesirable banding to occur.
        /// </summary>
        public float hdrEmulationScale => m_HDREmulationScale;
        internal float lightRenderTextureScale => m_LightRenderTextureScale;
        /// <summary>
        /// Returns a list Light2DBlendStyle
        /// </summary>
        public Light2DBlendStyle[] lightBlendStyles => m_LightBlendStyles;
        internal bool useDepthStencilBuffer => m_UseDepthStencilBuffer;
        
        public IReadOnlyList<LightModificationSettings> afterAllSettingsList => m_AfterAllSettingsList;

        internal bool enableProjectedSpriteShadows => m_EnableProjectedSpriteShadows;
        internal int projectedSpriteShadowCasterSortingLayer => m_ProjectedSpriteShadowCasterSortingLayer;
        internal int projectedSpriteShadowReceiverSortingLayer => m_ProjectedSpriteShadowReceiverSortingLayer;
        internal int projectedSpriteShadowLightOrder => m_ProjectedSpriteShadowLightOrder;
        internal int projectedSpriteShadowNegativeLightOrder => m_ProjectedSpriteShadowNegativeLightOrder;
        internal float projectedSpriteShadowRenderTextureScale => m_ProjectedSpriteShadowRenderTextureScale;
        internal float projectedSpriteShadowStrength => m_ProjectedSpriteShadowStrength;
        internal float projectedSpriteShadowAlphaCutoff => m_ProjectedSpriteShadowAlphaCutoff;
        internal float projectedSpriteShadowDistanceFadeStart => m_ProjectedSpriteShadowDistanceFadeStart;
        internal float projectedSpriteShadowDistanceFadeEnd => m_ProjectedSpriteShadowDistanceFadeEnd;
        internal float projectedSpriteShadowFlattenY => m_ProjectedSpriteShadowFlattenY;
        internal float projectedSpriteShadowBaseOffset => m_ProjectedSpriteShadowBaseOffset;
        internal float projectedSpriteShadowOffsetPerUnit => m_ProjectedSpriteShadowOffsetPerUnit;
        internal float projectedSpriteShadowMaxOffset => m_ProjectedSpriteShadowMaxOffset;

        internal bool enableOffsetSpriteShadows => m_EnableOffsetSpriteShadows;
        internal bool offsetSpriteShadowDepthOcclusion => m_OffsetSpriteShadowDepthOcclusion;
        internal int[] offsetSpriteShadowCasterSortingLayers => m_OffsetSpriteShadowCasterSortingLayers;
        internal int offsetSpriteShadowPositiveLightOrder => m_OffsetSpriteShadowLightOrder;
        internal int offsetSpriteShadowNegativeLightOrder => m_OffsetSpriteShadowNegativeLightOrder;
        internal float offsetSpriteShadowRenderTextureScale => m_OffsetSpriteShadowRenderTextureScale;
        internal float offsetSpriteShadowStrength => m_OffsetSpriteShadowStrength;
        internal float offsetSpriteShadowAlphaCutoff => m_OffsetSpriteShadowAlphaCutoff;
        internal float offsetSpriteShadowDistanceFadeStart => m_OffsetSpriteShadowDistanceFadeStart;
        internal float offsetSpriteShadowDistanceFadeEnd => m_OffsetSpriteShadowDistanceFadeEnd;
        internal bool offsetSpriteShadowDistanceFadeUseXY => m_OffsetSpriteShadowDistanceFadeUseXY;
        internal bool offsetSpriteShadowDistanceFadeLimitToXYRadius => m_OffsetSpriteShadowDistanceFadeLimitToXYRadius;
        internal float offsetSpriteShadowDistanceFadeXYRadius => m_OffsetSpriteShadowDistanceFadeXYRadius;
        internal float offsetSpriteShadowBaseOffset => m_OffsetSpriteShadowBaseOffset;
        internal float offsetSpriteShadowOffsetPerUnit => m_OffsetSpriteShadowOffsetPerUnit;
        internal float offsetSpriteShadowMaxOffset => m_OffsetSpriteShadowMaxOffset;

        internal bool IsOffsetSpriteShadowCasterLayer(int sortingLayerId)
        {
            if (m_OffsetSpriteShadowCasterSortingLayers == null || m_OffsetSpriteShadowCasterSortingLayers.Length == 0)
                return false;

            for (int i = 0; i < m_OffsetSpriteShadowCasterSortingLayers.Length; i++)
            {
                if (m_OffsetSpriteShadowCasterSortingLayers[i] == sortingLayerId)
                    return true;
            }

            return false;
        }

        internal PostProcessData postProcessData { get => m_PostProcessData; set { m_PostProcessData = value; } }
        internal TransparencySortMode transparencySortMode => m_TransparencySortMode;
        internal Vector3 transparencySortAxis => m_TransparencySortAxis;
        internal uint lightRenderTextureMemoryBudget => m_MaxLightRenderTextureCount;
        internal uint shadowRenderTextureMemoryBudget => m_MaxShadowRenderTextureCount;
        internal bool useCameraSortingLayerTexture => m_UseCameraSortingLayersTexture;
        internal int cameraSortingLayerTextureBound => m_CameraSortingLayersTextureBound;
        internal Downsampling cameraSortingLayerDownsamplingMethod => m_CameraSortingLayerDownsamplingMethod;
        internal LayerMask layerMask => m_LayerMask;

        /// <summary>
        /// Creates the instance of the Renderer2D.
        /// </summary>
        /// <returns>The instance of Renderer2D</returns>
        protected override ScriptableRenderer Create()
        {
#if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                ReloadAllNullProperties();
            }
#endif
            UnityEngine.RenderAs2DUtil.InitializeCanRenderAs2D();
            return new Renderer2D(this);
        }

        internal void Dispose()
        {
            UnityEngine.RenderAs2DUtil.DisposeCanRenderAs2D();

#if URP_COMPATIBILITY_MODE
            for (var i = 0; i < m_LightBlendStyles.Length; ++i)
                m_LightBlendStyles[i].renderTargetHandle?.Release();
#endif

            foreach(var mat in lightMaterials)
                CoreUtils.Destroy(mat.Value);

            lightMaterials.Clear();

            CoreUtils.Destroy(spriteSelfShadowMaterial);
            CoreUtils.Destroy(spriteUnshadowMaterial);
            CoreUtils.Destroy(geometrySelfShadowMaterial);
            CoreUtils.Destroy(geometryUnshadowMaterial);
            CoreUtils.Destroy(projectedShadowMaterial);
            CoreUtils.Destroy(projectedUnshadowMaterial);
        }

        /// <summary>
        /// OnEnable implementation.
        /// </summary>
        protected override void OnEnable()
        {
            base.OnEnable();

#if URP_COMPATIBILITY_MODE
            for (var i = 0; i < m_LightBlendStyles.Length; ++i)
            {
                m_LightBlendStyles[i].renderTargetHandleId = Shader.PropertyToID($"_ShapeLightTexture{i}");
                m_LightBlendStyles[i].renderTargetHandle = RTHandles.Alloc(m_LightBlendStyles[i].renderTargetHandleId, $"_ShapeLightTexture{i}");
            }
#endif

            geometrySelfShadowMaterial = null;
            geometryUnshadowMaterial = null;

            spriteSelfShadowMaterial = null;
            spriteUnshadowMaterial = null;
            projectedShadowMaterial = null;
            projectedUnshadowMaterial = null;
        }

        // transient data
        internal Dictionary<uint, Material> lightMaterials { get; } = new Dictionary<uint, Material>();
        internal Material spriteSelfShadowMaterial { get; set; }
        internal Material spriteUnshadowMaterial { get; set; }
        internal Material geometrySelfShadowMaterial { get; set; }
        internal Material geometryUnshadowMaterial { get; set; }
        internal Material projectedShadowMaterial { get; set; }
        internal Material projectedUnshadowMaterial { get; set; }

        internal RTHandle normalsRenderTarget;
        internal RTHandle cameraSortingLayerRenderTarget;
        internal RTHandle sdfRenderTarget;

        // JFA SDF intermediates (cached to avoid per-batch temp RT alloc/release overhead).
        internal RTHandle jfaSeedA;
        internal RTHandle jfaSeedB;
        internal RTHandle jfaDistOutside;
        internal RTHandle jfaDistInside;

        // this shouldn've been in RenderingData along with other cull results
        internal ILight2DCullResult lightCullResult { get; set; }
    }
}
