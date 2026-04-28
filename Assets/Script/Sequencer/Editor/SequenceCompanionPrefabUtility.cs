using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace GameFramework.SequencerEditor
{
    internal static class SequenceCompanionPrefabUtility
    {
        internal const string SequencePrefabFolder = "Assets/SequencePrefab";
        private const string kOwnedPrefabSuffix = ".Sequence.prefab";

        private static bool _isSynchronizing = false;

        public static void EnsureCompanionPrefab(SequenceAsset sequenceAsset)
        {
            if (_isSynchronizing)
                return;
            if (sequenceAsset == null)
                return;

            string sequenceAssetPath = AssetDatabase.GetAssetPath(sequenceAsset);
            if (IsSequenceAssetPath(sequenceAssetPath) == false)
                return;

            _isSynchronizing = true;
            try
            {
                EnsureCompanionPrefabInternal(sequenceAsset, sequenceAssetPath);
            }
            finally
            {
                _isSynchronizing = false;
            }
        }

        public static void SyncImportedOrMovedSequenceAssets(
            string[] importedAssets,
            string[] movedAssets,
            string[] movedFromAssetPaths)
        {
            if (_isSynchronizing)
                return;

            _isSynchronizing = true;
            try
            {
                if (movedAssets != null && movedFromAssetPaths != null)
                {
                    int movedCount = Mathf.Min(movedAssets.Length, movedFromAssetPaths.Length);
                    for (int i = 0; i < movedCount; i++)
                    {
                        string movedAssetPath = movedAssets[i];
                        if (IsSequenceAssetPath(movedAssetPath) == false)
                            continue;

                        SequenceAsset movedSequenceAsset = AssetDatabase.LoadAssetAtPath<SequenceAsset>(movedAssetPath);
                        if (movedSequenceAsset == null)
                            continue;

                        MoveCompanionPrefabIfNeeded(movedSequenceAsset, movedFromAssetPaths[i], movedAssetPath);
                        EnsureCompanionPrefabInternal(movedSequenceAsset, movedAssetPath);
                    }
                }

                if (importedAssets == null)
                    return;

                for (int i = 0; i < importedAssets.Length; i++)
                {
                    string importedAssetPath = importedAssets[i];
                    if (IsSequenceAssetPath(importedAssetPath) == false)
                        continue;

                    SequenceAsset sequenceAsset = AssetDatabase.LoadAssetAtPath<SequenceAsset>(importedAssetPath);
                    if (sequenceAsset == null)
                        continue;

                    EnsureCompanionPrefabInternal(sequenceAsset, importedAssetPath);
                }
            }
            finally
            {
                _isSynchronizing = false;
            }
        }

        public static void DeleteCompanionPrefabForSequence(string sequenceAssetPath)
        {
            if (IsSequenceAssetPath(sequenceAssetPath) == false)
                return;

            string companionPrefabPath = GetCompanionPrefabPath(sequenceAssetPath);
            if (AssetDatabase.LoadAssetAtPath<GameObject>(companionPrefabPath) == null)
                return;

            AssetDatabase.DeleteAsset(companionPrefabPath);
        }

        private static void EnsureCompanionPrefabInternal(SequenceAsset sequenceAsset, string sequenceAssetPath)
        {
            EnsureFolderExists();

            string targetPrefabPath = GetCompanionPrefabPath(sequenceAssetPath);
            GameObject ownedPrefab = ResolveOwnedPrefab(sequenceAsset, targetPrefabPath);
            if (ownedPrefab == null)
                ownedPrefab = CreateOwnedPrefab(sequenceAsset, targetPrefabPath);

            if (ownedPrefab == null)
                return;

            UpdateOwnedPrefabRoot(sequenceAsset, ownedPrefab);
            AssignOwnedPrefab(sequenceAsset, ownedPrefab);
        }

        private static void MoveCompanionPrefabIfNeeded(SequenceAsset sequenceAsset, string previousSequenceAssetPath, string nextSequenceAssetPath)
        {
            if (string.IsNullOrWhiteSpace(previousSequenceAssetPath) || string.IsNullOrWhiteSpace(nextSequenceAssetPath))
                return;

            EnsureFolderExists();

            string previousPrefabPath = GetCompanionPrefabPath(previousSequenceAssetPath);
            string nextPrefabPath = GetCompanionPrefabPath(nextSequenceAssetPath);
            if (string.Equals(previousPrefabPath, nextPrefabPath, StringComparison.OrdinalIgnoreCase))
                return;

            GameObject currentOwnedPrefab = sequenceAsset != null ? sequenceAsset.OwnedPrefab : null;
            string currentOwnedPrefabPath = currentOwnedPrefab != null ? AssetDatabase.GetAssetPath(currentOwnedPrefab) : string.Empty;
            string sourcePrefabPath = string.IsNullOrWhiteSpace(currentOwnedPrefabPath) == false && IsOwnedPrefabLinkedToSequence(currentOwnedPrefab, sequenceAsset)
                ? currentOwnedPrefabPath
                : previousPrefabPath;

            GameObject sourcePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(sourcePrefabPath);
            if (sourcePrefab == null)
                return;
            if (IsOwnedPrefabLinkedToSequence(sourcePrefab, sequenceAsset) == false)
                return;

            if (AssetDatabase.LoadAssetAtPath<GameObject>(nextPrefabPath) != null)
                return;

            string moveError = AssetDatabase.MoveAsset(sourcePrefabPath, nextPrefabPath);
            if (string.IsNullOrEmpty(moveError) == false)
                Debug.LogError($"Sequence companion prefab move failed. Sequence: '{sequenceAssetPathOrName(sequenceAsset, nextSequenceAssetPath)}', Error: {moveError}");
        }

        private static GameObject ResolveOwnedPrefab(SequenceAsset sequenceAsset, string targetPrefabPath)
        {
            GameObject targetPathPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(targetPrefabPath);
            if (IsOwnedPrefabLinkedToSequence(targetPathPrefab, sequenceAsset))
                return targetPathPrefab;

            GameObject currentOwnedPrefab = sequenceAsset.OwnedPrefab;
            if (IsOwnedPrefabLinkedToSequence(currentOwnedPrefab, sequenceAsset) == false)
                return null;

            string currentOwnedPrefabPath = AssetDatabase.GetAssetPath(currentOwnedPrefab);
            if (string.Equals(currentOwnedPrefabPath, targetPrefabPath, StringComparison.OrdinalIgnoreCase))
                return currentOwnedPrefab;

            if (AssetDatabase.LoadAssetAtPath<GameObject>(targetPrefabPath) != null)
                return currentOwnedPrefab;

            string moveError = AssetDatabase.MoveAsset(currentOwnedPrefabPath, targetPrefabPath);
            if (string.IsNullOrEmpty(moveError) == false)
            {
                Debug.LogError($"Sequence companion prefab rename failed. Sequence: '{sequenceAsset.name}', Error: {moveError}");
                return currentOwnedPrefab;
            }

            return AssetDatabase.LoadAssetAtPath<GameObject>(targetPrefabPath);
        }

        private static GameObject CreateOwnedPrefab(SequenceAsset sequenceAsset, string prefabPath)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath) != null)
                return null;

            GameObject root = new GameObject(GetOwnedPrefabRootName(sequenceAsset));
            try
            {
                SequenceOwnedPrefabRoot ownedPrefabRoot = root.AddComponent<SequenceOwnedPrefabRoot>();
                ownedPrefabRoot._sequenceAsset = sequenceAsset;

                GameObject createdPrefab = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
                AssetDatabase.ImportAsset(prefabPath);
                return createdPrefab != null ? createdPrefab : AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void UpdateOwnedPrefabRoot(SequenceAsset sequenceAsset, GameObject ownedPrefab)
        {
            if (ownedPrefab == null)
                return;

            string prefabPath = AssetDatabase.GetAssetPath(ownedPrefab);
            if (string.IsNullOrWhiteSpace(prefabPath))
                return;

            GameObject prefabRoot = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                bool isDirty = false;

                string expectedRootName = GetOwnedPrefabRootName(sequenceAsset);
                if (string.Equals(prefabRoot.name, expectedRootName, StringComparison.Ordinal) == false)
                {
                    prefabRoot.name = expectedRootName;
                    isDirty = true;
                }

                SequenceOwnedPrefabRoot ownedPrefabRoot = prefabRoot.GetComponent<SequenceOwnedPrefabRoot>();
                if (ownedPrefabRoot == null)
                {
                    ownedPrefabRoot = prefabRoot.AddComponent<SequenceOwnedPrefabRoot>();
                    isDirty = true;
                }

                if (ownedPrefabRoot._sequenceAsset != sequenceAsset)
                {
                    ownedPrefabRoot._sequenceAsset = sequenceAsset;
                    isDirty = true;
                }

                if (isDirty)
                    PrefabUtility.SaveAsPrefabAsset(prefabRoot, prefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(prefabRoot);
            }
        }

        private static void AssignOwnedPrefab(SequenceAsset sequenceAsset, GameObject ownedPrefab)
        {
            if (sequenceAsset == null || sequenceAsset._ownedPrefab == ownedPrefab)
                return;

            sequenceAsset._ownedPrefab = ownedPrefab;
            EditorUtility.SetDirty(sequenceAsset);
            AssetDatabase.SaveAssetIfDirty(sequenceAsset);
        }

        private static bool IsOwnedPrefabLinkedToSequence(GameObject ownedPrefab, SequenceAsset sequenceAsset)
        {
            if (ownedPrefab == null || sequenceAsset == null)
                return false;

            SequenceOwnedPrefabRoot ownedPrefabRoot = ownedPrefab.GetComponent<SequenceOwnedPrefabRoot>();
            return ownedPrefabRoot != null && ownedPrefabRoot._sequenceAsset == sequenceAsset;
        }

        private static bool IsSequenceAssetPath(string assetPath)
        {
            if (string.IsNullOrWhiteSpace(assetPath) || assetPath.EndsWith(".asset", StringComparison.OrdinalIgnoreCase) == false)
                return false;

            return AssetDatabase.GetMainAssetTypeAtPath(assetPath) == typeof(SequenceAsset);
        }

        private static string GetCompanionPrefabPath(string sequenceAssetPath)
        {
            string fileNameWithoutExtension = Path.GetFileNameWithoutExtension(sequenceAssetPath);
            string sanitizedFileName = SanitizeFileName(fileNameWithoutExtension);
            return $"{SequencePrefabFolder}/{sanitizedFileName}{kOwnedPrefabSuffix}";
        }

        internal static string GetOwnedPrefabRootName(SequenceAsset sequenceAsset)
        {
            string displayName = sequenceAsset != null && string.IsNullOrWhiteSpace(sequenceAsset._name) == false
                ? sequenceAsset._name
                : sequenceAsset != null ? sequenceAsset.name : "Sequence";
            return displayName + " Owned Root";
        }

        private static string sequenceAssetPathOrName(SequenceAsset sequenceAsset, string sequenceAssetPath)
        {
            if (sequenceAsset != null)
                return sequenceAsset.name;

            return sequenceAssetPath;
        }

        private static void EnsureFolderExists()
        {
            if (AssetDatabase.IsValidFolder(SequencePrefabFolder))
                return;
            if (AssetDatabase.IsValidFolder("Assets") == false)
                return;

            AssetDatabase.CreateFolder("Assets", "SequencePrefab");
        }

        private static string SanitizeFileName(string fileName)
        {
            if (string.IsNullOrEmpty(fileName))
                return "SequenceAsset";

            for (int i = 0; i < Path.GetInvalidFileNameChars().Length; i++)
                fileName = fileName.Replace(Path.GetInvalidFileNameChars()[i], '_');

            fileName = fileName.Trim();
            return string.IsNullOrWhiteSpace(fileName) ? "SequenceAsset" : fileName;
        }
    }
}