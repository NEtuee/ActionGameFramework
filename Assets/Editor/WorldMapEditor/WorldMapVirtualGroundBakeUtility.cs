using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using GameFramework;

namespace GameFramework.EditorTools
{
    internal static class WorldMapVirtualGroundBakeUtility
    {
        internal static void ApplyForEditScene(Scene editScene, WorldMapData data)
        {
#if UNITY_EDITOR
            if (!editScene.IsValid() || data == null)
                return;

            if (data._editorVirtualGroundLines == null || data._editorVirtualGroundLines.Count == 0)
                return;

            // For each authored ground line, resolve its instance object and bake rules into its direct children.
            for (int i = 0; i < data._editorVirtualGroundLines.Count; i++)
            {
                var line = data._editorVirtualGroundLines[i];
                if (line == null)
                    continue;

                var room = data.FindRoomDataById(line._roomId);
                if (room == null)
                    continue;

                var groundInstance = ResolveGroundInstanceObject(editScene, room._roomId, line);
                if (groundInstance == null)
                    continue;

                BakeOneGround(line, groundInstance.transform);
            }
#endif
        }

#if UNITY_EDITOR
        private static void BakeOneGround(WorldMapData.EditorVirtualGroundLine settings, Transform ground)
        {
            if (settings == null || ground == null)
                return;

            int childCount = ground.childCount;
            for (int i = 0; i < childCount; i++)
            {
                var child = ground.GetChild(i);
                if (child == null)
                    continue;

                // 1) localZ = localY on the child root.
                if (settings._syncChildLocalZToLocalY)
                {
                    Vector3 lp = child.localPosition;
                    if (!Mathf.Approximately(lp.z, lp.y))
                    {
                        lp.z = lp.y;
                        child.localPosition = lp;
                    }
                }

                // 2) Sorting order based on child's localY (relative to ground).
                if (settings._syncSortingOrderToY)
                {
                    float y = child.localPosition.y;
                    int order = settings._sortingOrderOffset + Mathf.RoundToInt((-y) * settings._sortingOrderScale);
                    order = Mathf.Clamp(order, settings._sortingOrderMin, settings._sortingOrderMax);

                    var renderers = child.GetComponentsInChildren<SpriteRenderer>(includeInactive: true);
                    for (int r = 0; r < renderers.Length; r++)
                    {
                        var sr = renderers[r];
                        if (sr == null)
                            continue;

                        if (sr.sortingOrder != order)
                            sr.sortingOrder = order;
                    }
                }
            }
        }

        private static GameObject ResolveGroundInstanceObject(Scene stageScene, int roomId, WorldMapData.EditorVirtualGroundLine line)
        {
            var roomRoot = FindRoomInstanceRoot(stageScene, roomId);
            if (roomRoot == null)
                return null;

            var deco = FindChildRecursive(roomRoot.transform, "Deco") ?? roomRoot.transform;
            var groundsRoot = FindChildRecursive(deco, "VirtualGrounds");
            if (groundsRoot == null)
                return null;

            GameObject targetSource = GetPrefabSourceObject(line);

            for (int i = 0; i < groundsRoot.childCount; i++)
            {
                var child = groundsRoot.GetChild(i);
                if (child == null) continue;

                var childGo = child.gameObject;
                var childSource = PrefabUtility.GetCorrespondingObjectFromSource(childGo);

                if (targetSource != null && childSource == targetSource)
                    return childGo;

                if (!string.IsNullOrEmpty(line._managedObjectGlobalId) && childSource != null)
                {
                    string gid = GlobalObjectId.GetGlobalObjectIdSlow(childSource).ToString();
                    if (string.Equals(gid, line._managedObjectGlobalId, StringComparison.Ordinal))
                        return childGo;
                }

                // Fallback: name token match
                if (!string.IsNullOrEmpty(line._id) && !string.IsNullOrEmpty(childGo.name))
                {
                    string token = line._id.Length <= 8 ? line._id : line._id.Substring(0, 8);
                    if (childGo.name.Contains(token, StringComparison.Ordinal))
                        return childGo;
                }
            }

            return null;
        }

        private static GameObject GetPrefabSourceObject(WorldMapData.EditorVirtualGroundLine line)
        {
            if (line == null || line._managedObject == null)
                return null;

            var go = line._managedObject;
            if (go.scene.IsValid())
                return PrefabUtility.GetCorrespondingObjectFromSource(go);

            if (AssetDatabase.Contains(go))
                return go;

            return null;
        }

        private static GameObject FindRoomInstanceRoot(Scene editScene, int roomId)
        {
            if (!editScene.IsValid())
                return null;

            var roots = editScene.GetRootGameObjects();
            if (roots == null)
                return null;

            string token = $"({roomId})";
            for (int i = 0; i < roots.Length; i++)
            {
                var go = roots[i];
                if (go == null) continue;
                if (go.name != null && go.name.Contains(token, StringComparison.Ordinal))
                    return go;
            }
            return null;
        }

        private static Transform FindChildRecursive(Transform root, string name)
        {
            if (root == null)
                return null;

            if (string.Equals(root.name, name, StringComparison.Ordinal))
                return root;

            for (int i = 0; i < root.childCount; i++)
            {
                var found = FindChildRecursive(root.GetChild(i), name);
                if (found != null)
                    return found;
            }

            return null;
        }
#endif
    }
}
