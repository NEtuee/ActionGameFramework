namespace PsdLayoutTool
{
    using System;
    using UnityEditor;
    using UnityEngine;

    /// <summary>
    /// Dedicated PSD Layout Tool window that avoids overriding the default Texture importer inspector.
    /// </summary>
    public class PsdLayoutToolWindow : EditorWindow
    {
        private static readonly GUIContent PsdAssetLabel = new GUIContent("PSD Asset", "Drag a .psd asset here.");
        private static readonly GUIContent MaximumDepthLabel = new GUIContent("Maximum Depth", "The Z value of the far back plane. The PSD will be laid out from here to 0.");
        private static readonly GUIContent PixelsToUnitsLabel = new GUIContent("Pixels to Unity Units", "The scale of the Sprite objects, in the number of pixels to Unity world units.");
        private static readonly GUIContent UseUnityUILabel = new GUIContent("Use Unity UI", "Create Unity UI elements instead of \"normal\" GameObjects.");

        private UnityEngine.Object psdAsset;

        [MenuItem("Tools/GameFramework/PSD Layout Tool")]
        private static void ShowWindow()
        {
            GetWindow<PsdLayoutToolWindow>("PSD Layout Tool");
        }

        private void OnEnable()
        {
            TryAssignSelectedPsd();
        }

        private void OnSelectionChange()
        {
            TryAssignSelectedPsd();
            Repaint();
        }

        private void OnGUI()
        {
            EditorGUILayout.LabelField("PSD Layout Tool", EditorStyles.boldLabel);
            EditorGUILayout.Space(4);

            EditorGUI.BeginChangeCheck();
            psdAsset = EditorGUILayout.ObjectField(PsdAssetLabel, psdAsset, typeof(UnityEngine.Object), false);
            if (EditorGUI.EndChangeCheck())
            {
                if (!IsPsdAsset(psdAsset))
                {
                    psdAsset = null;
                }
            }

            if (psdAsset == null)
            {
                EditorGUILayout.HelpBox("Select a .psd asset to enable actions.", MessageType.Info);
            }

            EditorGUILayout.Space(6);

            PsdImporter.MaximumDepth = EditorGUILayout.FloatField(MaximumDepthLabel, PsdImporter.MaximumDepth);
            PsdImporter.PixelsToUnits = EditorGUILayout.FloatField(PixelsToUnitsLabel, PsdImporter.PixelsToUnits);
            PsdImporter.UseUnityUI = EditorGUILayout.Toggle(UseUnityUILabel, PsdImporter.UseUnityUI);

            EditorGUILayout.Space(6);

            using (new EditorGUI.DisabledScope(psdAsset == null))
            {
                string assetPath = psdAsset != null ? AssetDatabase.GetAssetPath(psdAsset) : string.Empty;

                if (GUILayout.Button("Export Layers as Textures"))
                {
                    PsdImporter.ExportLayersAsTextures(assetPath);
                }

                if (GUILayout.Button("Layout in Current Scene"))
                {
                    PsdImporter.LayoutInCurrentScene(assetPath);
                }

                if (GUILayout.Button("Generate Prefab"))
                {
                    PsdImporter.GeneratePrefab(assetPath);
                }
            }
        }

        private void TryAssignSelectedPsd()
        {
            if (IsPsdAsset(Selection.activeObject))
            {
                psdAsset = Selection.activeObject;
            }
        }

        private static bool IsPsdAsset(UnityEngine.Object asset)
        {
            if (asset == null)
            {
                return false;
            }

            string assetPath = AssetDatabase.GetAssetPath(asset);
            return !string.IsNullOrEmpty(assetPath) && assetPath.EndsWith(".psd", StringComparison.OrdinalIgnoreCase);
        }
    }
}