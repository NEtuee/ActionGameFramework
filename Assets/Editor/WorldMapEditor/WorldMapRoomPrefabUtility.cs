using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using GameFramework;

namespace GameFramework.EditorTools
{
    internal static class WorldMapRoomPrefabUtility
    {
        internal const string TemplatePrefabPath = "Assets/Editor Default Resources/Room/RoomData.prefab";
        internal const string RoomPrefabFolder = "Assets/RoomPrefab";

        internal static bool IsRoomNameUnique(WorldMapData data, string roomName, RoomData exclude)
        {
            if (data == null || data._rooms == null)
                return true;

            for (int i = 0; i < data._rooms.Length; i++)
            {
                var r = data._rooms[i];
                if (r == null || ReferenceEquals(r, exclude))
                    continue;

                if (string.Equals(r._roomName, roomName, StringComparison.Ordinal))
                    return false;
            }

            return true;
        }

        internal static string GetAvailableRoomName(WorldMapData data, int baseId)
        {
            string baseName = $"Room_{baseId}";

            for (int suffix = 0; suffix < 10000; suffix++)
            {
                string candidate = suffix == 0 ? baseName : $"{baseName}_{suffix}";

                if (!IsRoomNameUnique(data, candidate, exclude: null))
                    continue;

                string assetPath = GetPrefabAssetPath(candidate);
                if (File.Exists(assetPath))
                    continue;

                return candidate;
            }

            return baseName + "_X";
        }

        internal static GameObject CreateRoomPrefabAsset(string roomName, out string error)
        {
            error = null;

            roomName = SanitizeFileName(roomName);
            if (string.IsNullOrWhiteSpace(roomName))
            {
                error = "Room name is empty.";
                return null;
            }

            EnsureFolderExists();

            if (AssetDatabase.LoadAssetAtPath<GameObject>(TemplatePrefabPath) == null)
            {
                error = $"Template prefab not found at: {TemplatePrefabPath}";
                return null;
            }

            string destPath = GetPrefabAssetPath(roomName);
            if (File.Exists(destPath))
            {
                error = $"Prefab already exists: {destPath}";
                return null;
            }

            bool copied = AssetDatabase.CopyAsset(TemplatePrefabPath, destPath);
            if (!copied)
            {
                error = $"Failed to copy template prefab to: {destPath}";
                return null;
            }

            AssetDatabase.ImportAsset(destPath, ImportAssetOptions.ForceSynchronousImport);

            var root = PrefabUtility.LoadPrefabContents(destPath);
            try
            {
                root.name = roomName;
                PrefabUtility.SaveAsPrefabAsset(root, destPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            return AssetDatabase.LoadAssetAtPath<GameObject>(destPath);
        }

        internal static bool TryRenameRoomPrefab(GameObject prefabAsset, string newRoomName, out string error)
        {
            error = null;
            if (prefabAsset == null)
                return true;

            newRoomName = SanitizeFileName(newRoomName);
            if (string.IsNullOrWhiteSpace(newRoomName))
            {
                error = "Room name is empty.";
                return false;
            }

            string assetPath = AssetDatabase.GetAssetPath(prefabAsset);
            if (string.IsNullOrEmpty(assetPath))
            {
                error = "Prefab asset path is empty.";
                return false;
            }

            if (!assetPath.StartsWith(RoomPrefabFolder + "/", StringComparison.Ordinal))
            {
                error = $"Room prefab must be under '{RoomPrefabFolder}'. Current: {assetPath}";
                return false;
            }

            string currentFileName = Path.GetFileNameWithoutExtension(assetPath);
            bool needsFileRename = !string.Equals(currentFileName, newRoomName, StringComparison.Ordinal);

            if (needsFileRename)
            {
                string renameErr = AssetDatabase.RenameAsset(assetPath, newRoomName);
                if (!string.IsNullOrEmpty(renameErr))
                {
                    error = renameErr;
                    return false;
                }
            }

            string newPath = GetPrefabAssetPath(newRoomName);

            if (prefabAsset.name != newRoomName)
            {
                AssetDatabase.ImportAsset(newPath, ImportAssetOptions.ForceSynchronousImport);
                var root = PrefabUtility.LoadPrefabContents(newPath);
                try
                {
                    root.name = newRoomName;
                    PrefabUtility.SaveAsPrefabAsset(root, newPath);
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
            }

            return true;
        }

        private static void EnsureFolderExists()
        {
            if (AssetDatabase.IsValidFolder(RoomPrefabFolder))
                return;

            // Create Assets/RoomPrefab
            if (!AssetDatabase.IsValidFolder("Assets"))
                return;

            AssetDatabase.CreateFolder("Assets", "RoomPrefab");
        }

        private static string GetPrefabAssetPath(string roomName)
        {
            roomName = SanitizeFileName(roomName);
            return $"{RoomPrefabFolder}/{roomName}.prefab";
        }

        private static string SanitizeFileName(string name)
        {
            if (string.IsNullOrEmpty(name))
                return name;

            foreach (char c in Path.GetInvalidFileNameChars())
                name = name.Replace(c, '_');

            return name.Trim();
        }
    }
}
