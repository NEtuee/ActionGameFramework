using UnityEngine;
using UnityEngine.Rendering.Universal;
using System.Collections.Generic;
using System.Linq;

namespace UnityEditor.Rendering.Universal
{
    [CustomEditor(typeof(Renderer2DData), true)]
    internal class Renderer2DDataEditor : ScriptableRendererDataEditor
    {
        class Styles
        {
            public static readonly GUIContent generalHeader = EditorGUIUtility.TrTextContent("General");
            public static readonly GUIContent lightRenderTexturesHeader = EditorGUIUtility.TrTextContent("Light Render Textures");
            public static readonly GUIContent lightBlendStylesHeader = EditorGUIUtility.TrTextContent("Light Blend Styles", "A Light Blend Style is a collection of properties that describe a particular way of applying lighting.");
            public static readonly GUIContent postProcessHeader = EditorGUIUtility.TrTextContent("Post-processing");

            public static readonly GUIContent filteringSectionLabel = EditorGUIUtility.TrTextContent("Filtering", "Settings that controls and define which layers the renderer draws.");
            public static readonly GUIContent layerMask = EditorGUIUtility.TrTextContent("Layer Mask", "Controls which transparent layers this renderer draws.");

            public static readonly GUIContent transparencySortMode = EditorGUIUtility.TrTextContent("Transparency Sort Mode", "Default sorting mode used for transparent objects");
            public static readonly GUIContent transparencySortAxis = EditorGUIUtility.TrTextContent("Transparency Sort Axis", "Axis used for custom axis sorting mode");
            public static readonly GUIContent hdrEmulationScale = EditorGUIUtility.TrTextContent("HDR Emulation Scale", "Describes the scaling used by lighting to remap dynamic range between LDR and HDR");
            public static readonly GUIContent lightRTScale = EditorGUIUtility.TrTextContent("Render Scale", "The resolution of intermediate light render textures, in relation to the screen resolution. 1.0 means full-screen size.");
            public static readonly GUIContent maxLightRTCount = EditorGUIUtility.TrTextContent("Max Light Render Textures", "How many intermediate light render textures can be created and utilized concurrently. Higher value usually leads to better performance on mobile hardware at the cost of more memory.");
            public static readonly GUIContent maxShadowRTCount = EditorGUIUtility.TrTextContent("Max Shadow Render Textures", "How many intermediate shadow render textures can be created and utilized concurrently. Higher value usually leads to better performance on mobile hardware at the cost of more memory.");
            public static readonly GUIContent defaultMaterialType = EditorGUIUtility.TrTextContent("Default Material Type", "Material to use when adding new objects to a scene");
            public static readonly GUIContent defaultCustomMaterial = EditorGUIUtility.TrTextContent("Default Custom Material", "Material to use when adding new objects to a scene");

            public static readonly GUIContent name = EditorGUIUtility.TrTextContent("Name");
            public static readonly GUIContent maskTextureChannel = EditorGUIUtility.TrTextContent("Mask Texture Channel", "Which channel of the mask texture will affect this Light Blend Style.");
            public static readonly GUIContent blendMode = EditorGUIUtility.TrTextContent("Blend Mode", "How the lighting should be blended with the main color of the objects.");
            public static readonly GUIContent useDepthStencilBuffer = EditorGUIUtility.TrTextContent("Depth/Stencil Buffer", "Uncheck this when you are certain you don't use any feature that requires the depth/stencil buffer (e.g. Sprite Mask). Not using the depth/stencil buffer may improve performance, especially on mobile platforms.");
            public static readonly GUIContent postProcessIncluded = EditorGUIUtility.TrTextContent("Enabled", "Turns post-processing on (check box selected) or off (check box cleared). If you clear this check box, Unity excludes post-processing render Passes, shaders, and textures from the build.");
            public static readonly GUIContent postProcessData = EditorGUIUtility.TrTextContent("Data", "The asset containing references to shaders and Textures that the Renderer uses for post-processing.");

            public static readonly GUIContent cameraSortingLayerTextureHeader = EditorGUIUtility.TrTextContent("Camera Sorting Layer Texture", "Layers from back most to selected bounds will be rendered to _CameraSortingLayerTexture");
            public static readonly GUIContent cameraSortingLayerTextureBound = EditorGUIUtility.TrTextContent("Foremost Sorting Layer", "Layers from back most to selected bounds will be rendered to _CameraSortingLayerTexture");
            public static readonly GUIContent cameraSortingLayerDownsampling = EditorGUIUtility.TrTextContent("Downsampling Method", "Method used to copy _CameraSortingLayerTexture");

            public static readonly GUIContent TargetSortingLayers = EditorGUIUtility.TrTextContent(
                "Target Sorting Layers",
                "Determines which sorting layers this mesh light affects. Empty = Everything.");

            public static readonly GUIContent sdfLightThreshold = EditorGUIUtility.TrTextContent(
                "SDF Light Threshold",
                "JFA SDF: classify a pixel as light when max(R,G,B) > threshold. 0 = default (0.5). Alpha is ignored.");

            public static readonly GUIContent SortingLayerAll = EditorGUIUtility.TrTextContent("Everything");
            public static readonly GUIContent SortingLayerMixed = EditorGUIUtility.TrTextContent("Mixed...");
        }

        struct LightBlendStyleProps
        {
            public SerializedProperty name;
            public SerializedProperty maskTextureChannel;
            public SerializedProperty blendMode;
            public SerializedProperty blendFactorMultiplicative;
            public SerializedProperty blendFactorAdditive;
        }

        SerializedProperty m_LayerMask;
        SerializedProperty m_TransparencySortMode;
        SerializedProperty m_TransparencySortAxis;
        SerializedProperty m_HDREmulationScale;
        SerializedProperty m_LightRenderTextureScale;
        SerializedProperty m_LightBlendStyles;
        LightBlendStyleProps[] m_LightBlendStylePropsArray;
        SerializedProperty m_UseDepthStencilBuffer;
        SerializedProperty m_DefaultMaterialType;
        SerializedProperty m_DefaultCustomMaterial;
        SerializedProperty m_MaxLightRenderTextureCount;
        SerializedProperty m_MaxShadowRenderTextureCount;

        SerializedProperty m_PostProcessData;

        SerializedProperty m_EnableProjectedSpriteShadows;
        SerializedProperty m_ProjectedSpriteShadowCasterSortingLayer;
        SerializedProperty m_ProjectedSpriteShadowReceiverSortingLayer;
        SerializedProperty m_ProjectedSpriteShadowLightOrder;
        SerializedProperty m_ProjectedSpriteShadowNegativeLightOrder;
        SerializedProperty m_ProjectedSpriteShadowRenderTextureScale;
        SerializedProperty m_ProjectedSpriteShadowStrength;
        SerializedProperty m_ProjectedSpriteShadowAlphaCutoff;
        SerializedProperty m_ProjectedSpriteShadowDistanceFadeStart;
        SerializedProperty m_ProjectedSpriteShadowDistanceFadeEnd;
        SerializedProperty m_ProjectedSpriteShadowFlattenY;
        SerializedProperty m_ProjectedSpriteShadowBaseOffset;
        SerializedProperty m_ProjectedSpriteShadowOffsetPerUnit;
        SerializedProperty m_ProjectedSpriteShadowMaxOffset;

        SerializedProperty m_EnableOffsetSpriteShadows;
        SerializedProperty m_OffsetSpriteShadowDepthOcclusion;
        SerializedProperty m_OffsetSpriteShadowCasterSortingLayers;
        SerializedProperty m_OffsetSpriteShadowLightOrder;
        SerializedProperty m_OffsetSpriteShadowNegativeLightOrder;
        SerializedProperty m_OffsetSpriteShadowRenderTextureScale;
        SerializedProperty m_OffsetSpriteShadowStrength;
        SerializedProperty m_OffsetSpriteShadowAlphaCutoff;
        SerializedProperty m_OffsetSpriteShadowDistanceFadeStart;
        SerializedProperty m_OffsetSpriteShadowDistanceFadeEnd;
        SerializedProperty m_OffsetSpriteShadowDistanceFadeUseXY;
        SerializedProperty m_OffsetSpriteShadowDistanceFadeLimitToXYRadius;
        SerializedProperty m_OffsetSpriteShadowDistanceFadeXYRadius;
        SerializedProperty m_OffsetSpriteShadowBaseOffset;
        SerializedProperty m_OffsetSpriteShadowOffsetPerUnit;
        SerializedProperty m_OffsetSpriteShadowMaxOffset;

        SerializedProperty m_UseCameraSortingLayersTexture;
        SerializedProperty m_CameraSortingLayersTextureBound;
        SerializedProperty m_CameraSortingLayerDownsamplingMethod;
        
        SerializedProperty m_AfterAllSettingsList;

        SavedBool m_FilteringFoldout;
        SavedBool m_GeneralFoldout;
        SavedBool m_LightRenderTexturesFoldout;
        SavedBool m_LightBlendStylesFoldout;
        SavedBool m_CameraSortingLayerTextureFoldout;
        SavedBool m_PostProcessingFoldout;
        SavedBool m_LightModificationFoldout;

        SortingLayer[] m_AllSortingLayers;
        GUIContent[] m_AllSortingLayerNames;

        Analytics.Renderer2DAnalytics m_Analytics = Analytics.Renderer2DAnalytics.instance;
        Renderer2DData m_Renderer2DData;
        bool m_WasModified;

        void SendModifiedAnalytics(Analytics.IAnalytics analytics)
        {
            if (m_WasModified)
            {
                Analytics.RenderAssetAnalytic modifiedData = new Analytics.RenderAssetAnalytic(m_Renderer2DData.GetInstanceID(), false, 0, 0);
                analytics.SendData(modifiedData);
            }
        }

        void OnEnable()
        {
            m_WasModified = false;
            m_Renderer2DData = (Renderer2DData)serializedObject.targetObject;

            m_LayerMask = serializedObject.FindProperty("m_LayerMask");
            m_TransparencySortMode = serializedObject.FindProperty("m_TransparencySortMode");
            m_TransparencySortAxis = serializedObject.FindProperty("m_TransparencySortAxis");
            m_HDREmulationScale = serializedObject.FindProperty("m_HDREmulationScale");
            m_LightRenderTextureScale = serializedObject.FindProperty("m_LightRenderTextureScale");
            m_LightBlendStyles = serializedObject.FindProperty("m_LightBlendStyles");
            m_MaxLightRenderTextureCount = serializedObject.FindProperty("m_MaxLightRenderTextureCount");
            m_MaxShadowRenderTextureCount = serializedObject.FindProperty("m_MaxShadowRenderTextureCount");

            m_PostProcessData = serializedObject.FindProperty("m_PostProcessData");

            m_EnableProjectedSpriteShadows = serializedObject.FindProperty("m_EnableProjectedSpriteShadows");
            m_ProjectedSpriteShadowCasterSortingLayer = serializedObject.FindProperty("m_ProjectedSpriteShadowCasterSortingLayer");
            m_ProjectedSpriteShadowReceiverSortingLayer = serializedObject.FindProperty("m_ProjectedSpriteShadowReceiverSortingLayer");
            m_ProjectedSpriteShadowLightOrder = serializedObject.FindProperty("m_ProjectedSpriteShadowLightOrder");
            m_ProjectedSpriteShadowNegativeLightOrder = serializedObject.FindProperty("m_ProjectedSpriteShadowNegativeLightOrder");
            m_ProjectedSpriteShadowRenderTextureScale = serializedObject.FindProperty("m_ProjectedSpriteShadowRenderTextureScale");
            m_ProjectedSpriteShadowStrength = serializedObject.FindProperty("m_ProjectedSpriteShadowStrength");
            m_ProjectedSpriteShadowAlphaCutoff = serializedObject.FindProperty("m_ProjectedSpriteShadowAlphaCutoff");
            m_ProjectedSpriteShadowDistanceFadeStart = serializedObject.FindProperty("m_ProjectedSpriteShadowDistanceFadeStart");
            m_ProjectedSpriteShadowDistanceFadeEnd = serializedObject.FindProperty("m_ProjectedSpriteShadowDistanceFadeEnd");
            m_ProjectedSpriteShadowFlattenY = serializedObject.FindProperty("m_ProjectedSpriteShadowFlattenY");
            m_ProjectedSpriteShadowBaseOffset = serializedObject.FindProperty("m_ProjectedSpriteShadowBaseOffset");
            m_ProjectedSpriteShadowOffsetPerUnit = serializedObject.FindProperty("m_ProjectedSpriteShadowOffsetPerUnit");
            m_ProjectedSpriteShadowMaxOffset = serializedObject.FindProperty("m_ProjectedSpriteShadowMaxOffset");

            m_EnableOffsetSpriteShadows = serializedObject.FindProperty("m_EnableOffsetSpriteShadows");
            m_OffsetSpriteShadowDepthOcclusion = serializedObject.FindProperty("m_OffsetSpriteShadowDepthOcclusion");
            m_OffsetSpriteShadowCasterSortingLayers = serializedObject.FindProperty("m_OffsetSpriteShadowCasterSortingLayers");
            m_OffsetSpriteShadowLightOrder = serializedObject.FindProperty("m_OffsetSpriteShadowLightOrder");
            m_OffsetSpriteShadowNegativeLightOrder = serializedObject.FindProperty("m_OffsetSpriteShadowNegativeLightOrder");
            m_OffsetSpriteShadowRenderTextureScale = serializedObject.FindProperty("m_OffsetSpriteShadowRenderTextureScale");
            m_OffsetSpriteShadowStrength = serializedObject.FindProperty("m_OffsetSpriteShadowStrength");
            m_OffsetSpriteShadowAlphaCutoff = serializedObject.FindProperty("m_OffsetSpriteShadowAlphaCutoff");
            m_OffsetSpriteShadowDistanceFadeStart = serializedObject.FindProperty("m_OffsetSpriteShadowDistanceFadeStart");
            m_OffsetSpriteShadowDistanceFadeEnd = serializedObject.FindProperty("m_OffsetSpriteShadowDistanceFadeEnd");
            m_OffsetSpriteShadowDistanceFadeUseXY = serializedObject.FindProperty("m_OffsetSpriteShadowDistanceFadeUseXY");
            m_OffsetSpriteShadowDistanceFadeLimitToXYRadius = serializedObject.FindProperty("m_OffsetSpriteShadowDistanceFadeLimitToXYRadius");
            m_OffsetSpriteShadowDistanceFadeXYRadius = serializedObject.FindProperty("m_OffsetSpriteShadowDistanceFadeXYRadius");
            m_OffsetSpriteShadowBaseOffset = serializedObject.FindProperty("m_OffsetSpriteShadowBaseOffset");
            m_OffsetSpriteShadowOffsetPerUnit = serializedObject.FindProperty("m_OffsetSpriteShadowOffsetPerUnit");
            m_OffsetSpriteShadowMaxOffset = serializedObject.FindProperty("m_OffsetSpriteShadowMaxOffset");
            
            m_AfterAllSettingsList = serializedObject.FindProperty("m_AfterAllSettingsList");

            m_CameraSortingLayersTextureBound = serializedObject.FindProperty("m_CameraSortingLayersTextureBound");
            m_UseCameraSortingLayersTexture = serializedObject.FindProperty("m_UseCameraSortingLayersTexture");
            m_CameraSortingLayerDownsamplingMethod = serializedObject.FindProperty("m_CameraSortingLayerDownsamplingMethod");

            int numBlendStyles = m_LightBlendStyles.arraySize;
            m_LightBlendStylePropsArray = new LightBlendStyleProps[numBlendStyles];

            for (int i = 0; i < numBlendStyles; ++i)
            {
                SerializedProperty blendStyleProp = m_LightBlendStyles.GetArrayElementAtIndex(i);
                ref LightBlendStyleProps props = ref m_LightBlendStylePropsArray[i];

                props.name = blendStyleProp.FindPropertyRelative("name");
                props.maskTextureChannel = blendStyleProp.FindPropertyRelative("maskTextureChannel");
                props.blendMode = blendStyleProp.FindPropertyRelative("blendMode");
                props.blendFactorMultiplicative = blendStyleProp.FindPropertyRelative("customBlendFactors.multiplicative");
                props.blendFactorAdditive = blendStyleProp.FindPropertyRelative("customBlendFactors.additive");

                if (props.blendFactorMultiplicative == null)
                    props.blendFactorMultiplicative = blendStyleProp.FindPropertyRelative("customBlendFactors.modulate");
                if (props.blendFactorAdditive == null)
                    props.blendFactorAdditive = blendStyleProp.FindPropertyRelative("customBlendFactors.additve");
            }

            m_UseDepthStencilBuffer = serializedObject.FindProperty("m_UseDepthStencilBuffer");
            m_DefaultMaterialType = serializedObject.FindProperty("m_DefaultMaterialType");
            m_DefaultCustomMaterial = serializedObject.FindProperty("m_DefaultCustomMaterial");

            m_FilteringFoldout = new SavedBool($"{target.GetType()}.FilteringFoldout", true);
            m_GeneralFoldout = new SavedBool($"{target.GetType()}.GeneralFoldout", true);
            m_LightRenderTexturesFoldout = new SavedBool($"{target.GetType()}.LightRenderTexturesFoldout", true);
            m_LightBlendStylesFoldout = new SavedBool($"{target.GetType()}.LightBlendStylesFoldout", true);
            m_CameraSortingLayerTextureFoldout = new SavedBool($"{target.GetType()}.CameraSortingLayerTextureFoldout", true);
            m_PostProcessingFoldout = new SavedBool($"{target.GetType()}.PostProcessingFoldout", true);
            m_LightModificationFoldout = new SavedBool($"{target.GetType()}.LightModificationFoldout", true);

            m_AllSortingLayers = SortingLayer.layers;
            m_AllSortingLayerNames = m_AllSortingLayers.Select(x => new GUIContent(x.name)).ToArray();
        }

        private void OnDestroy()
        {
            SendModifiedAnalytics(m_Analytics);
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            DrawFiltering();
            DrawGeneral();
            DrawLightRenderTextures();
            DrawLightBlendStyles();
            DrawCameraSortingLayerTexture();
            DrawPostProcessing();
            DrawLightModifications();

            m_WasModified |= serializedObject.hasModifiedProperties;
            serializedObject.ApplyModifiedProperties();

            EditorGUILayout.Space();
            base.OnInspectorGUI(); // Draw the base UI, contains ScriptableRenderFeatures list
        }

        public void DrawCameraSortingLayerTexture()
        {
            CoreEditorUtils.DrawSplitter();
            m_CameraSortingLayerTextureFoldout.value = CoreEditorUtils.DrawHeaderFoldout(Styles.cameraSortingLayerTextureHeader, m_CameraSortingLayerTextureFoldout.value);
            if (!m_CameraSortingLayerTextureFoldout.value)
                return;

            SortingLayer[] sortingLayers = SortingLayer.layers;
            string[] optionNames = new string[sortingLayers.Length + 1];
            int[] optionIds = new int[sortingLayers.Length + 1];
            optionNames[0] = "Disabled";
            optionIds[0] = -1;

            int currentOptionIndex = 0;
            for (int i = 0; i < sortingLayers.Length; i++)
            {
                optionNames[i + 1] = sortingLayers[i].name;
                optionIds[i + 1] = sortingLayers[i].id;
                if (sortingLayers[i].id == m_CameraSortingLayersTextureBound.intValue)
                    currentOptionIndex = i + 1;
            }


            int selectedOptionIndex = !m_UseCameraSortingLayersTexture.boolValue ? 0 : currentOptionIndex;
            selectedOptionIndex = EditorGUILayout.Popup(Styles.cameraSortingLayerTextureBound, selectedOptionIndex, optionNames);

            m_UseCameraSortingLayersTexture.boolValue = selectedOptionIndex != 0;
            m_CameraSortingLayersTextureBound.intValue = optionIds[selectedOptionIndex];

            EditorGUI.BeginDisabledGroup(!m_UseCameraSortingLayersTexture.boolValue);
            EditorGUILayout.PropertyField(m_CameraSortingLayerDownsamplingMethod, Styles.cameraSortingLayerDownsampling);
            EditorGUI.EndDisabledGroup();
        }

        private void DrawFiltering()
        {
            CoreEditorUtils.DrawSplitter();
            m_FilteringFoldout.value = CoreEditorUtils.DrawHeaderFoldout(Styles.filteringSectionLabel, m_FilteringFoldout.value);
            if (!m_FilteringFoldout.value)
                return;

            EditorGUILayout.PropertyField(m_LayerMask, Styles.layerMask);

            EditorGUILayout.Space();
        }

        private void DrawGeneral()
        {
            CoreEditorUtils.DrawSplitter();
            m_GeneralFoldout.value = CoreEditorUtils.DrawHeaderFoldout(Styles.generalHeader, m_GeneralFoldout.value);
            if (!m_GeneralFoldout.value)
                return;

            EditorGUILayout.PropertyField(m_TransparencySortMode, Styles.transparencySortMode);

            using (new EditorGUI.DisabledGroupScope(m_TransparencySortMode.intValue != (int)TransparencySortMode.CustomAxis))
                EditorGUILayout.PropertyField(m_TransparencySortAxis, Styles.transparencySortAxis);

            EditorGUILayout.PropertyField(m_DefaultMaterialType, Styles.defaultMaterialType);
            if (m_DefaultMaterialType.intValue == (int)Renderer2DData.Renderer2DDefaultMaterialType.Custom)
                EditorGUILayout.PropertyField(m_DefaultCustomMaterial, Styles.defaultCustomMaterial);

            EditorGUILayout.PropertyField(m_UseDepthStencilBuffer, Styles.useDepthStencilBuffer);

            // GameFramework: projected sprite shadows (fake 3D-like).
            if (m_EnableProjectedSpriteShadows != null)
            {
                EditorGUILayout.Space();
                EditorGUILayout.PropertyField(m_EnableProjectedSpriteShadows, EditorGUIUtility.TrTextContent("Enabled"));
                using (new EditorGUI.DisabledGroupScope(!m_EnableProjectedSpriteShadows.boolValue))
                {
                    SortingLayerField(EditorGUIUtility.TrTextContent("Caster Sorting Layer"), m_ProjectedSpriteShadowCasterSortingLayer);
                    SortingLayerField(EditorGUIUtility.TrTextContent("Receiver Sorting Layer"), m_ProjectedSpriteShadowReceiverSortingLayer);
                    if (m_ProjectedSpriteShadowLightOrder != null)
                        EditorGUILayout.PropertyField(m_ProjectedSpriteShadowLightOrder, EditorGUIUtility.TrTextContent("Positive Z Light Order (R)"));
                    if (m_ProjectedSpriteShadowNegativeLightOrder != null)
                        EditorGUILayout.PropertyField(m_ProjectedSpriteShadowNegativeLightOrder, EditorGUIUtility.TrTextContent("Negative Z Light Order (G)"));
                    if (m_ProjectedSpriteShadowRenderTextureScale != null)
                        EditorGUILayout.PropertyField(m_ProjectedSpriteShadowRenderTextureScale, EditorGUIUtility.TrTextContent("Shadow Render Scale", "Shadow mask texture resolution relative to the light texture resolution. 0.5 = half-res, 1.0 = full-res."));
                    EditorGUILayout.PropertyField(m_ProjectedSpriteShadowStrength, EditorGUIUtility.TrTextContent("Strength"));
                    if (m_ProjectedSpriteShadowAlphaCutoff != null)
                        EditorGUILayout.PropertyField(m_ProjectedSpriteShadowAlphaCutoff, EditorGUIUtility.TrTextContent("Alpha Cutoff (0=off)", "When > 0, caster alpha is treated as a cutout for shadow casting, making semi-transparent sprites cast solid silhouettes."));
                    if (m_ProjectedSpriteShadowDistanceFadeStart != null && m_ProjectedSpriteShadowDistanceFadeEnd != null)
                    {
                        EditorGUILayout.PropertyField(m_ProjectedSpriteShadowDistanceFadeStart, EditorGUIUtility.TrTextContent("Distance Fade Start", "XZ world distance from Shadow Source to caster pivot where shadow is still full strength. Disabled when End <= Start."));
                        EditorGUILayout.PropertyField(m_ProjectedSpriteShadowDistanceFadeEnd, EditorGUIUtility.TrTextContent("Distance Fade End", "XZ world distance from Shadow Source to caster pivot where shadow becomes fully faded out. Disabled when End <= Start."));
                        if (m_ProjectedSpriteShadowDistanceFadeEnd.floatValue < m_ProjectedSpriteShadowDistanceFadeStart.floatValue)
                            m_ProjectedSpriteShadowDistanceFadeEnd.floatValue = m_ProjectedSpriteShadowDistanceFadeStart.floatValue;
                    }
                    EditorGUILayout.PropertyField(m_ProjectedSpriteShadowFlattenY, EditorGUIUtility.TrTextContent("Flatten Y (0=flat)"));
                    EditorGUILayout.PropertyField(m_ProjectedSpriteShadowBaseOffset, EditorGUIUtility.TrTextContent("Base Offset"));
                    EditorGUILayout.PropertyField(m_ProjectedSpriteShadowOffsetPerUnit, EditorGUIUtility.TrTextContent("Offset Per Unit"));
                    EditorGUILayout.PropertyField(m_ProjectedSpriteShadowMaxOffset, EditorGUIUtility.TrTextContent("Max Offset"));
                }
            }

            // GameFramework: offset sprite shadows (simple offset-only mask).
            if (m_EnableOffsetSpriteShadows != null)
            {
                EditorGUILayout.Space();
                EditorGUILayout.PropertyField(m_EnableOffsetSpriteShadows, EditorGUIUtility.TrTextContent("Enabled"));
                using (new EditorGUI.DisabledGroupScope(!m_EnableOffsetSpriteShadows.boolValue))
                {
                    if (m_OffsetSpriteShadowDepthOcclusion != null)
                        EditorGUILayout.PropertyField(m_OffsetSpriteShadowDepthOcclusion, EditorGUIUtility.TrTextContent("Depth Occlusion", "When enabled, offset sprite shadows are Z-tested against sprites, so shadows won't appear on sprites that are in front of the caster."));
                    if (m_OffsetSpriteShadowCasterSortingLayers != null)
                        DrawSortingLayersDropdown(m_OffsetSpriteShadowCasterSortingLayers, EditorGUIUtility.TrTextContent("Caster Sorting Layers", "Offset sprite shadows apply only within the same sorting layer. Select which sorting layers will cast & receive offset shadows."));
                    if (m_OffsetSpriteShadowLightOrder != null)
                        EditorGUILayout.PropertyField(m_OffsetSpriteShadowLightOrder, EditorGUIUtility.TrTextContent("Positive Z Light Order (R)"));
                    if (m_OffsetSpriteShadowNegativeLightOrder != null)
                        EditorGUILayout.PropertyField(m_OffsetSpriteShadowNegativeLightOrder, EditorGUIUtility.TrTextContent("Negative Z Light Order (G)"));
                    if (m_OffsetSpriteShadowRenderTextureScale != null)
                        EditorGUILayout.PropertyField(m_OffsetSpriteShadowRenderTextureScale, EditorGUIUtility.TrTextContent("Shadow Render Scale", "Shadow mask texture resolution relative to the light texture resolution. 0.5 = half-res, 1.0 = full-res."));
                    EditorGUILayout.PropertyField(m_OffsetSpriteShadowStrength, EditorGUIUtility.TrTextContent("Strength"));
                    if (m_OffsetSpriteShadowAlphaCutoff != null)
                        EditorGUILayout.PropertyField(m_OffsetSpriteShadowAlphaCutoff, EditorGUIUtility.TrTextContent("Alpha Cutoff (0=off)", "When > 0, caster alpha is treated as a cutout for shadow casting, making semi-transparent sprites cast solid silhouettes."));
                    if (m_OffsetSpriteShadowDistanceFadeStart != null && m_OffsetSpriteShadowDistanceFadeEnd != null)
                    {
                        EditorGUILayout.PropertyField(m_OffsetSpriteShadowDistanceFadeStart, EditorGUIUtility.TrTextContent("Distance Fade Start", "XZ world distance from Shadow Source to caster pivot where shadow is still full strength. Disabled when End <= Start."));
                        EditorGUILayout.PropertyField(m_OffsetSpriteShadowDistanceFadeEnd, EditorGUIUtility.TrTextContent("Distance Fade End", "XZ world distance from Shadow Source to caster pivot where shadow becomes fully faded out. Disabled when End <= Start."));
                        if (m_OffsetSpriteShadowDistanceFadeEnd.floatValue < m_OffsetSpriteShadowDistanceFadeStart.floatValue)
                            m_OffsetSpriteShadowDistanceFadeEnd.floatValue = m_OffsetSpriteShadowDistanceFadeStart.floatValue;

                        if (m_OffsetSpriteShadowDistanceFadeUseXY != null)
                            EditorGUILayout.PropertyField(m_OffsetSpriteShadowDistanceFadeUseXY, EditorGUIUtility.TrTextContent("Use XY Distance", "When enabled, Distance Fade uses XY-plane world distance (instead of XZ). Useful for 2D gameplay where Z is depth."));

                        if (m_OffsetSpriteShadowDistanceFadeLimitToXYRadius != null)
                        {
                            EditorGUILayout.PropertyField(m_OffsetSpriteShadowDistanceFadeLimitToXYRadius, EditorGUIUtility.TrTextContent("Limit Fade To XY Radius", "When enabled, Distance Fade only applies when the XY distance from Shadow Source to caster pivot is within Radius."));
                            using (new EditorGUI.DisabledGroupScope(!m_OffsetSpriteShadowDistanceFadeLimitToXYRadius.boolValue))
                            {
                                if (m_OffsetSpriteShadowDistanceFadeXYRadius != null)
                                    EditorGUILayout.PropertyField(m_OffsetSpriteShadowDistanceFadeXYRadius, EditorGUIUtility.TrTextContent("Fade XY Radius", "XY world radius within which distance fade is applied. Outside this radius, fade is disabled (full strength)."));
                            }
                        }
                    }
                    EditorGUILayout.PropertyField(m_OffsetSpriteShadowBaseOffset, EditorGUIUtility.TrTextContent("Base Offset"));
                    EditorGUILayout.PropertyField(m_OffsetSpriteShadowOffsetPerUnit, EditorGUIUtility.TrTextContent("Offset Per Unit (1/dist)"));
                    EditorGUILayout.PropertyField(m_OffsetSpriteShadowMaxOffset, EditorGUIUtility.TrTextContent("Max Offset Ratio", "Final max offset (world units) = (renderer bounds size X) * ratio."));
                }
            }

            EditorGUILayout.Space();

            EditorGUI.BeginChangeCheck();
            EditorGUILayout.PropertyField(m_HDREmulationScale, Styles.hdrEmulationScale);
            if (EditorGUI.EndChangeCheck() && m_HDREmulationScale.floatValue < 1.0f)
                m_HDREmulationScale.floatValue = 1.0f;

            EditorGUILayout.Space();
        }

        private void DrawLightRenderTextures()
        {
            CoreEditorUtils.DrawSplitter();
            m_LightRenderTexturesFoldout.value = CoreEditorUtils.DrawHeaderFoldout(Styles.lightRenderTexturesHeader, m_LightRenderTexturesFoldout.value);
            if (!m_LightRenderTexturesFoldout.value)
                return;

            EditorGUILayout.PropertyField(m_LightRenderTextureScale, Styles.lightRTScale);
            EditorGUILayout.PropertyField(m_MaxLightRenderTextureCount, Styles.maxLightRTCount);
            EditorGUILayout.PropertyField(m_MaxShadowRenderTextureCount, Styles.maxShadowRTCount);

            EditorGUILayout.Space();
        }

        private void DrawLightBlendStyles()
        {
            CoreEditorUtils.DrawSplitter();
            m_LightBlendStylesFoldout.value = CoreEditorUtils.DrawHeaderFoldout(Styles.lightBlendStylesHeader, m_LightBlendStylesFoldout.value);
            if (!m_LightBlendStylesFoldout.value)
                return;

            int numBlendStyles = m_LightBlendStyles.arraySize;
            for (int i = 0; i < numBlendStyles; ++i)
            {
                ref LightBlendStyleProps props = ref m_LightBlendStylePropsArray[i];

                EditorGUILayout.PropertyField(props.name, Styles.name);
                EditorGUILayout.PropertyField(props.maskTextureChannel, Styles.maskTextureChannel);
                EditorGUILayout.PropertyField(props.blendMode, Styles.blendMode);

                EditorGUILayout.Space();
                EditorGUILayout.Space();
            }

            EditorGUILayout.Space();
        }

        private void DrawPostProcessing()
        {
            CoreEditorUtils.DrawSplitter();
            m_PostProcessingFoldout.value = CoreEditorUtils.DrawHeaderFoldout(Styles.postProcessHeader, m_PostProcessingFoldout.value);
            if (!m_PostProcessingFoldout.value)
                return;

            EditorGUI.BeginChangeCheck();
            var postProcessIncluded = EditorGUILayout.Toggle(Styles.postProcessIncluded, m_PostProcessData.objectReferenceValue != null);
            if (EditorGUI.EndChangeCheck())
            {
                m_PostProcessData.objectReferenceValue = postProcessIncluded ? UnityEngine.Rendering.Universal.PostProcessData.GetDefaultPostProcessData() : null;
            }

            EditorGUI.indentLevel++;
            EditorGUILayout.PropertyField(m_PostProcessData, Styles.postProcessData);
            EditorGUI.indentLevel--;

            EditorGUILayout.Space();
        }

        private void DrawLightModifications()
        {
            CoreEditorUtils.DrawSplitter();
            m_LightModificationFoldout.value = CoreEditorUtils.DrawHeaderFoldout(EditorGUIUtility.TrTextContent("Light Modifications"), m_LightModificationFoldout.value);
            if (!m_LightModificationFoldout.value)
                return;

            EditorGUI.indentLevel++;
            DrawLightModificationSettingsList(m_AfterAllSettingsList, "After All");
            EditorGUI.indentLevel--;
            
            EditorGUILayout.Space();
        }

        private void DrawLightModificationSettingsList(SerializedProperty settingsListProp, string label)
        {
            if (settingsListProp == null)
                return;

            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField(label, EditorStyles.boldLabel);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Add Rule", EditorStyles.miniButton, GUILayout.ExpandWidth(false)))
            {
                int newIndex = settingsListProp.arraySize;
                settingsListProp.arraySize += 1;

                SerializedProperty newSettingsProp = settingsListProp.GetArrayElementAtIndex(newIndex);
                SerializedProperty thresholdProp = newSettingsProp?.FindPropertyRelative("sdfLightThreshold");
                if (thresholdProp != null)
                    thresholdProp.floatValue = 0.5f;

                settingsListProp.serializedObject.ApplyModifiedProperties();
            }
            EditorGUILayout.EndHorizontal();
            EditorGUI.indentLevel++;

            int removeIndex = -1;
            for (int i = 0; i < settingsListProp.arraySize; i++)
            {
                SerializedProperty settingsProp = settingsListProp.GetArrayElementAtIndex(i);
                SerializedProperty enabledProp = settingsProp.FindPropertyRelative("enabled");

                EditorGUILayout.BeginHorizontal();
                settingsProp.isExpanded = EditorGUILayout.Foldout(settingsProp.isExpanded, $"Rule {i}", true);
                if (GUILayout.Button("-", GUILayout.Width(22)))
                    removeIndex = i;
                EditorGUILayout.EndHorizontal();

                if (!settingsProp.isExpanded)
                    continue;

                EditorGUI.indentLevel++;
                EditorGUILayout.PropertyField(enabledProp);

                SerializedProperty sortingLayersProp = settingsProp.FindPropertyRelative("sortingLayers");
                DrawSortingLayersDropdown(sortingLayersProp);

                SerializedProperty generateSDFProp = settingsProp.FindPropertyRelative("generateSDF");
                EditorGUILayout.PropertyField(generateSDFProp);

                if (generateSDFProp.boolValue)
                {
                    SerializedProperty outsideOnlySDFProp = settingsProp.FindPropertyRelative("outsideOnlyDF");
                    EditorGUILayout.PropertyField(outsideOnlySDFProp);

                    SerializedProperty sdfScaleProp = settingsProp.FindPropertyRelative("sdfScale");
                    EditorGUILayout.PropertyField(sdfScaleProp);

                    SerializedProperty sdfLightThresholdProp = settingsProp.FindPropertyRelative("sdfLightThreshold");
                    if (sdfLightThresholdProp != null)
                        EditorGUILayout.PropertyField(sdfLightThresholdProp, Styles.sdfLightThreshold);
                }

                SerializedProperty materialsProp = settingsProp.FindPropertyRelative("modificationMaterials");
                EditorGUILayout.PropertyField(materialsProp, true);
                EditorGUI.indentLevel--;
            }

            if (removeIndex >= 0)
                settingsListProp.DeleteArrayElementAtIndex(removeIndex);

            EditorGUI.indentLevel--;
        }

        private void DrawSortingLayersDropdown(SerializedProperty sortingLayersProp, GUIContent labelOverride = null)
        {
            Rect totalPosition = EditorGUILayout.GetControlRect();
            GUIContent label = labelOverride ?? Styles.TargetSortingLayers;
            GUIContent actualLabel = EditorGUI.BeginProperty(totalPosition, label, sortingLayersProp);
            Rect position = EditorGUI.PrefixLabel(totalPosition, actualLabel);

            var selected = new List<int>(sortingLayersProp.arraySize);
            for (int i = 0; i < sortingLayersProp.arraySize; ++i)
            {
                int layerId = sortingLayersProp.GetArrayElementAtIndex(i).intValue;
                if (SortingLayer.IsValid(layerId) && !selected.Contains(layerId))
                    selected.Add(layerId);
            }

            // Semantics for MeshLight2D:
            // - Empty array => Everything.
            GUIContent selectedLayers;
            if (selected.Count == 0)
                selectedLayers = Styles.SortingLayerAll;
            else if (selected.Count == 1)
                selectedLayers = new GUIContent(SortingLayer.IDToName(selected[0]));
            else
                selectedLayers = Styles.SortingLayerMixed;

            if (EditorGUI.DropdownButton(position, selectedLayers, FocusType.Keyboard, EditorStyles.popup))
            {
                var menu = new GenericMenu { allowDuplicateNames = true };

                menu.AddItem(Styles.SortingLayerAll, selected.Count == 0, () =>
                {
                    sortingLayersProp.ClearArray();
                    sortingLayersProp.serializedObject.ApplyModifiedProperties();
                });

                menu.AddSeparator(string.Empty);

                for (int i = 0; i < m_AllSortingLayers.Length; ++i)
                {
                    var sortingLayer = m_AllSortingLayers[i];
                    bool isOn = selected.Contains(sortingLayer.id);
                    int capturedId = sortingLayer.id;

                    menu.AddItem(m_AllSortingLayerNames[i], isOn, () =>
                    {
                        // If we were in "Everything" mode (empty array), start from a single selection.
                        var next = new List<int>(selected);
                        if (next.Count == 0)
                            next.Add(capturedId);
                        else if (next.Contains(capturedId))
                            next.RemoveAll(id => id == capturedId);
                        else
                            next.Add(capturedId);

                        // Normalize: remove invalids, de-dup.
                        next = next.Where(SortingLayer.IsValid).Distinct().ToList();

                        sortingLayersProp.ClearArray();
                        for (int n = 0; n < next.Count; ++n)
                        {
                            sortingLayersProp.InsertArrayElementAtIndex(n);
                            sortingLayersProp.GetArrayElementAtIndex(n).intValue = next[n];
                        }

                        sortingLayersProp.serializedObject.ApplyModifiedProperties();
                    });
                }

                menu.DropDown(position);
            }

            EditorGUI.EndProperty();
        }

        private void SortingLayerField(GUIContent label, SerializedProperty layerIdProp)
        {
            SortingLayer[] sortingLayers = SortingLayer.layers;
            string[] optionNames = new string[sortingLayers.Length];
            int[] optionIds = new int[sortingLayers.Length];

            int currentOptionIndex = 0;
            for (int i = 0; i < sortingLayers.Length; i++)
            {
                optionNames[i] = sortingLayers[i].name;
                optionIds[i] = sortingLayers[i].id;
                if (sortingLayers[i].id == layerIdProp.intValue)
                    currentOptionIndex = i;
            }

            int selectedOptionIndex = EditorGUILayout.Popup(label, currentOptionIndex, optionNames);
            layerIdProp.intValue = optionIds[selectedOptionIndex];
        }
    }
}
