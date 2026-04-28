using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace GameFramework
{
    internal static class CharacterSpawnPreviewUtility
    {
        private const string kPreviewRootName = "[CharacterSpawnPreviewRoot]";
        private const string kPreviewItemPrefix = "[CharacterSpawnPreview]";
        private const string kPreviewVisualRootName = "[CharacterSpawnPreviewVisual]";

        private static Sprite _previewSprite;

        public static void SyncPreviewObjects(CharacterSpawnEntry[] spawnEntries, Transform ownerRoot)
        {
            if (ownerRoot == null)
                return;

            DestroyMisplacedPreviewRoots(ownerRoot);

            if (spawnEntries == null || spawnEntries.Length == 0)
            {
                DestroyPreviewRoot(ownerRoot);
                return;
            }

            Transform previewRoot = GetOrCreatePreviewRoot(ownerRoot);
            if (previewRoot == null)
                return;

            EnsurePreviewRootTransform(previewRoot);

            EnsureSpawnIds(spawnEntries);
            Dictionary<string, Transform> previewBySpawnId = BuildPreviewLookup(previewRoot);

            for (int i = 0; i < spawnEntries.Length; i++)
            {
                CharacterSpawnEntry spawnEntry = spawnEntries[i];
                Transform previewTransform = EnsurePreviewItem(previewRoot, previewBySpawnId, i, spawnEntry);
                if (previewTransform == null)
                    continue;

                previewTransform.localPosition = spawnEntry != null ? spawnEntry._localPosition : Vector3.zero;
            }

            DestroyUnusedPreviewItems(previewRoot, spawnEntries);
        }

        public static bool SyncEntryPositionsFromPreview(CharacterSpawnEntry[] spawnEntries, Transform ownerRoot)
        {
            if (spawnEntries == null || spawnEntries.Length == 0 || ownerRoot == null)
                return false;

            Transform previewRoot = FindPreviewRoot(ownerRoot);
            if (previewRoot == null)
                return false;

            EnsureSpawnIds(spawnEntries);
            Dictionary<string, Transform> previewBySpawnId = BuildPreviewLookup(previewRoot);

            bool isChanged = false;
            for (int i = 0; i < spawnEntries.Length; i++)
            {
                CharacterSpawnEntry spawnEntry = spawnEntries[i];
                if (spawnEntry == null)
                    continue;
                if (previewBySpawnId.TryGetValue(spawnEntry._spawnId, out Transform previewTransform) == false || previewTransform == null)
                    continue;

                Vector3 previewLocalPosition = ownerRoot.InverseTransformPoint(previewTransform.position);
                if (Vector3.SqrMagnitude(previewLocalPosition - spawnEntry._localPosition) <= 0.000001f)
                    continue;

                spawnEntry._localPosition = previewLocalPosition;
                isChanged = true;
            }

            return isChanged;
        }

        public static Transform FindPreviewObject(Transform ownerRoot, string spawnId)
        {
            if (ownerRoot == null || string.IsNullOrWhiteSpace(spawnId))
                return null;

            Transform previewRoot = FindPreviewRoot(ownerRoot);
            if (previewRoot == null)
                return null;

            Dictionary<string, Transform> previewBySpawnId = BuildPreviewLookup(previewRoot);
            previewBySpawnId.TryGetValue(spawnId, out Transform previewTransform);
            return previewTransform;
        }

        public static bool TryGetRemovedSpawnIds(CharacterSpawnEntry[] spawnEntries, Transform ownerRoot, List<string> removedSpawnIds)
        {
            if (removedSpawnIds == null)
                return false;

            removedSpawnIds.Clear();
            if (spawnEntries == null || spawnEntries.Length == 0)
                return false;

            EnsureSpawnIds(spawnEntries);

            HashSet<string> existingPreviewIds = new HashSet<string>(StringComparer.Ordinal);
            CollectPreviewIdsRecursive(ownerRoot, existingPreviewIds);
            if (existingPreviewIds.Count == 0)
            {
                for (int i = 0; i < spawnEntries.Length; i++)
                {
                    CharacterSpawnEntry spawnEntry = spawnEntries[i];
                    if (spawnEntry == null || string.IsNullOrWhiteSpace(spawnEntry._spawnId))
                        continue;

                    removedSpawnIds.Add(spawnEntry._spawnId);
                }

                return removedSpawnIds.Count > 0;
            }

            for (int i = 0; i < spawnEntries.Length; i++)
            {
                CharacterSpawnEntry spawnEntry = spawnEntries[i];
                if (spawnEntry == null || string.IsNullOrWhiteSpace(spawnEntry._spawnId))
                    continue;
                if (existingPreviewIds.Contains(spawnEntry._spawnId))
                    continue;

                removedSpawnIds.Add(spawnEntry._spawnId);
            }

            return removedSpawnIds.Count > 0;
        }

        public static void DestroyPreviewRoot(Transform ownerRoot)
        {
            List<Transform> previewRoots = GetPreviewRootsRecursive(ownerRoot);
            for (int i = previewRoots.Count - 1; i >= 0; i--)
            {
                Transform previewRoot = previewRoots[i];
                if (previewRoot != null)
                    UnityEngine.Object.DestroyImmediate(previewRoot.gameObject);
            }
        }

        public static bool IsPreviewObject(GameObject targetObject)
        {
            if (targetObject == null)
                return false;

            Transform current = targetObject.transform;
            while (current != null)
            {
                if (string.Equals(current.name, kPreviewRootName, StringComparison.Ordinal))
                    return true;
                if (current.name.StartsWith(kPreviewItemPrefix, StringComparison.Ordinal))
                    return true;

                current = current.parent;
            }

            return false;
        }

        private static Transform GetOrCreatePreviewRoot(Transform ownerRoot)
        {
            Transform previewRoot = FindPreviewRoot(ownerRoot);
            if (previewRoot != null)
            {
                ApplyPreviewRootFlags(previewRoot.gameObject);
                return previewRoot;
            }

            GameObject previewRootObject = new GameObject(kPreviewRootName);
            ApplyPreviewRootFlags(previewRootObject);
            previewRootObject.transform.SetParent(ownerRoot, false);
            previewRootObject.transform.localPosition = Vector3.zero;
            previewRootObject.transform.localRotation = Quaternion.identity;
            previewRootObject.transform.localScale = Vector3.one;
            return previewRootObject.transform;
        }

        private static Transform FindPreviewRoot(Transform ownerRoot)
        {
            if (ownerRoot == null)
                return null;

            return FindPreviewRootRecursive(ownerRoot);
        }

        private static Transform FindPreviewRootRecursive(Transform current)
        {
            if (current == null)
                return null;

            for (int i = 0; i < current.childCount; i++)
            {
                Transform child = current.GetChild(i);
                if (child == null)
                    continue;
                if (string.Equals(child.name, kPreviewRootName, StringComparison.Ordinal))
                    return child;

                Transform nested = FindPreviewRootRecursive(child);
                if (nested != null)
                    return nested;
            }

            return null;
        }

        private static void DestroyMisplacedPreviewRoots(Transform ownerRoot)
        {
            List<Transform> previewRoots = GetPreviewRootsRecursive(ownerRoot);
            for (int i = previewRoots.Count - 1; i >= 0; i--)
            {
                Transform previewRoot = previewRoots[i];
                if (previewRoot == null)
                    continue;
                if (previewRoot.parent == ownerRoot)
                    continue;

                UnityEngine.Object.DestroyImmediate(previewRoot.gameObject);
            }
        }

        private static List<Transform> GetPreviewRootsRecursive(Transform ownerRoot)
        {
            List<Transform> previewRoots = new List<Transform>();
            if (ownerRoot == null)
                return previewRoots;

            CollectPreviewRootsRecursive(ownerRoot, previewRoots);
            return previewRoots;
        }

        private static void CollectPreviewRootsRecursive(Transform current, List<Transform> results)
        {
            if (current == null)
                return;

            for (int i = 0; i < current.childCount; i++)
            {
                Transform child = current.GetChild(i);
                if (child == null)
                    continue;

                if (string.Equals(child.name, kPreviewRootName, StringComparison.Ordinal))
                {
                    results.Add(child);
                    continue;
                }

                CollectPreviewRootsRecursive(child, results);
            }
        }

        private static void CollectPreviewIdsRecursive(Transform current, HashSet<string> results)
        {
            if (current == null || results == null)
                return;

            for (int i = 0; i < current.childCount; i++)
            {
                Transform child = current.GetChild(i);
                if (child == null)
                    continue;

                if (child.name.StartsWith(kPreviewItemPrefix, StringComparison.Ordinal))
                {
                    string previewSpawnId = ExtractSpawnId(child.name);
                    if (string.IsNullOrWhiteSpace(previewSpawnId) == false)
                        results.Add(previewSpawnId);
                }

                CollectPreviewIdsRecursive(child, results);
            }
        }

        private static Transform EnsurePreviewItem(Transform previewRoot, Dictionary<string, Transform> previewBySpawnId, int index, CharacterSpawnEntry spawnEntry)
        {
            if (previewRoot == null)
                return null;

            string spawnId = spawnEntry != null ? spawnEntry._spawnId : string.Empty;
            Transform previewTransform = null;
            if (string.IsNullOrWhiteSpace(spawnId) == false)
                previewBySpawnId.TryGetValue(spawnId, out previewTransform);

            if (previewTransform == null)
            {
                GameObject previewObject = new GameObject();
                ApplyPreviewHideFlags(previewObject);
                previewObject.transform.SetParent(previewRoot, false);
                previewObject.AddComponent<SpriteRenderer>();
                previewTransform = previewObject.transform;
            }

            previewTransform.SetSiblingIndex(index);
            previewTransform.name = BuildPreviewName(index, spawnEntry);
            previewTransform.localRotation = Quaternion.identity;
            previewTransform.localScale = Vector3.one;

            SyncPreviewVisual(previewTransform, spawnEntry);
            return previewTransform;
        }

        private static void SyncPreviewVisual(Transform previewTransform, CharacterSpawnEntry spawnEntry)
        {
            if (previewTransform == null)
                return;

            Transform visualRoot = GetOrCreatePreviewVisualRoot(previewTransform);
            ApplyFacingDirection(visualRoot, spawnEntry);

            GameObject renderPrefab = spawnEntry != null ? CharacterSpawnEditorUtility.GetPreviewRenderPrefab(spawnEntry._characterKey) : null;
            if (renderPrefab != null && SyncRenderPrefabPreview(visualRoot, renderPrefab))
            {
                RemoveRootSpriteRenderer(previewTransform);
                SyncAnimationPreviewDriver(previewTransform, spawnEntry);
                return;
            }

            DestroyVisualChildren(visualRoot);
            SyncSpritePreview(previewTransform, spawnEntry);
            SyncAnimationPreviewDriver(previewTransform, spawnEntry);
        }

        private static Transform GetOrCreatePreviewVisualRoot(Transform previewTransform)
        {
            for (int i = 0; i < previewTransform.childCount; i++)
            {
                Transform child = previewTransform.GetChild(i);
                if (child != null && string.Equals(child.name, kPreviewVisualRootName, StringComparison.Ordinal))
                    return child;
            }

            GameObject visualRootObject = new GameObject(kPreviewVisualRootName);
            ApplyPreviewVisualFlagsRecursive(visualRootObject);
            visualRootObject.transform.SetParent(previewTransform, false);
            visualRootObject.transform.localPosition = Vector3.zero;
            visualRootObject.transform.localRotation = Quaternion.identity;
            visualRootObject.transform.localScale = Vector3.one;
            return visualRootObject.transform;
        }

        private static void ApplyFacingDirection(Transform visualRoot, CharacterSpawnEntry spawnEntry)
        {
            if (visualRoot == null)
                return;

            float scaleX = spawnEntry != null && spawnEntry._faceLeft ? -1f : 1f;
            visualRoot.localScale = new Vector3(scaleX, 1f, 1f);
        }

        private static bool SyncRenderPrefabPreview(Transform visualRoot, GameObject renderPrefab)
        {
            if (visualRoot == null || renderPrefab == null)
                return false;

            GameObject currentVisual = visualRoot.childCount > 0 ? visualRoot.GetChild(0).gameObject : null;
            if (currentVisual == null || string.Equals(currentVisual.name, renderPrefab.name, StringComparison.Ordinal) == false)
            {
                DestroyVisualChildren(visualRoot);
                currentVisual = UnityEngine.Object.Instantiate(renderPrefab);
                currentVisual.name = renderPrefab.name;
                ApplyPreviewVisualFlagsRecursive(currentVisual);
                currentVisual.transform.SetParent(visualRoot, false);
                DisableRuntimePreviewDrivers(currentVisual);
            }

            ActivatePreviewHierarchy(currentVisual);
            InitializePreviewSkeletons(currentVisual);
            if (HasVisiblePreviewRenderer(currentVisual) == false)
            {
                DestroyVisualChildren(visualRoot);
                return false;
            }

            ApplyPreviewRendererSettings(currentVisual);
            currentVisual.transform.localPosition = Vector3.zero;
            currentVisual.transform.localRotation = Quaternion.identity;
            currentVisual.transform.localScale = Vector3.one;
            return true;
        }

        private static void SyncSpritePreview(Transform previewTransform, CharacterSpawnEntry spawnEntry)
        {
            if (previewTransform == null)
                return;

            SpriteRenderer spriteRenderer = previewTransform.GetComponent<SpriteRenderer>();
            if (spriteRenderer == null)
                spriteRenderer = previewTransform.gameObject.AddComponent<SpriteRenderer>();

            Sprite previewSprite = spawnEntry != null ? CharacterSpawnEditorUtility.GetPreviewSprite(spawnEntry._characterKey) : null;
            spriteRenderer.sprite = previewSprite != null ? previewSprite : GetPreviewSprite();
            spriteRenderer.color = previewSprite != null
                ? Color.white
                : spawnEntry != null && spawnEntry._faceLeft
                    ? new Color(0.82f, 0.45f, 0.45f, 0.95f)
                    : new Color(0.36f, 0.76f, 0.92f, 0.95f);
            spriteRenderer.sortingOrder = short.MaxValue;
            spriteRenderer.enabled = true;
            spriteRenderer.flipX = false;
        }

        private static void RemoveRootSpriteRenderer(Transform previewTransform)
        {
            if (previewTransform == null)
                return;

            SpriteRenderer spriteRenderer = previewTransform.GetComponent<SpriteRenderer>();
            if (spriteRenderer != null)
                UnityEngine.Object.DestroyImmediate(spriteRenderer);
        }

        private static void SyncAnimationPreviewDriver(Transform previewTransform, CharacterSpawnEntry spawnEntry)
        {
            if (previewTransform == null)
                return;

            SequenceCharacterAnimationPreviewDriver previewDriver = previewTransform.GetComponent<SequenceCharacterAnimationPreviewDriver>();
            if (previewDriver == null)
                previewDriver = previewTransform.gameObject.AddComponent<SequenceCharacterAnimationPreviewDriver>();

            ApplyPreviewHideFlags(previewDriver.gameObject);

            SpriteSheetPack spriteSheetPack = null;
            if (spawnEntry != null && CharacterSpawnPlacementContext.TryFindCharacterInfo(spawnEntry._characterKey, out CharacterInfo characterInfo) && characterInfo != null)
                spriteSheetPack = characterInfo._actionData != null ? characterInfo._actionData._spriteSheetPack : null;

            previewDriver.Configure(spriteSheetPack);
            previewDriver.ClearPreview();
        }

        private static void DestroyVisualChildren(Transform visualRoot)
        {
            if (visualRoot == null)
                return;

            for (int i = visualRoot.childCount - 1; i >= 0; i--)
            {
                Transform child = visualRoot.GetChild(i);
                if (child != null)
                    UnityEngine.Object.DestroyImmediate(child.gameObject);
            }
        }

        private static void DisableRuntimePreviewDrivers(GameObject root)
        {
            if (root == null)
                return;

            Animator[] animators = root.GetComponentsInChildren<Animator>(true);
            for (int i = 0; i < animators.Length; i++)
                animators[i].enabled = false;

            UnityEngine.Animation[] animations = root.GetComponentsInChildren<UnityEngine.Animation>(true);
            for (int i = 0; i < animations.Length; i++)
                animations[i].enabled = false;

            Collider[] colliders = root.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < colliders.Length; i++)
                colliders[i].enabled = false;

            Collider2D[] colliders2D = root.GetComponentsInChildren<Collider2D>(true);
            for (int i = 0; i < colliders2D.Length; i++)
                colliders2D[i].enabled = false;
        }

        private static void ActivatePreviewHierarchy(GameObject root)
        {
            if (root == null)
                return;

            root.SetActive(true);
            Transform rootTransform = root.transform;
            for (int i = 0; i < rootTransform.childCount; i++)
            {
                Transform child = rootTransform.GetChild(i);
                if (child != null)
                    ActivatePreviewHierarchy(child.gameObject);
            }
        }

        private static void InitializePreviewSkeletons(GameObject root)
        {
            if (root == null)
                return;

            Spine.Unity.SkeletonAnimation[] skeletonAnimations = root.GetComponentsInChildren<Spine.Unity.SkeletonAnimation>(true);
            for (int i = 0; i < skeletonAnimations.Length; i++)
            {
                Spine.Unity.SkeletonAnimation skeletonAnimation = skeletonAnimations[i];
                if (skeletonAnimation == null)
                    continue;

                skeletonAnimation.Initialize(false);
            }
        }

        private static bool HasVisiblePreviewRenderer(GameObject root)
        {
            if (root == null)
                return false;

            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer renderer = renderers[i];
                if (renderer == null)
                    continue;
                if (renderer is SpriteRenderer spriteRenderer && spriteRenderer.sprite == null)
                    continue;

                return true;
            }

            return false;
        }

        private static void ApplyPreviewRendererSettings(GameObject root)
        {
            if (root == null)
                return;

            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer renderer = renderers[i];
                if (renderer == null)
                    continue;

                renderer.enabled = true;
                renderer.sortingOrder = short.MaxValue;
            }
        }

        private static string BuildPreviewName(int index, CharacterSpawnEntry spawnEntry)
        {
            string spawnId = spawnEntry != null ? spawnEntry._spawnId : string.Empty;
            string characterKey = spawnEntry != null && string.IsNullOrWhiteSpace(spawnEntry._characterKey) == false
                ? spawnEntry._characterKey
                : "Character";
            string bindingKey = spawnEntry != null && string.IsNullOrWhiteSpace(spawnEntry._bindingKey) == false
                ? $" [{spawnEntry._bindingKey}]"
                : string.Empty;
            return $"{kPreviewItemPrefix} {index + 1} {characterKey}{bindingKey} <{spawnId}>";
        }

        private static void EnsureSpawnIds(CharacterSpawnEntry[] spawnEntries)
        {
            if (spawnEntries == null)
                return;

            for (int i = 0; i < spawnEntries.Length; i++)
                spawnEntries[i]?.EnsureSpawnId();
        }

        private static Dictionary<string, Transform> BuildPreviewLookup(Transform previewRoot)
        {
            Dictionary<string, Transform> previewBySpawnId = new Dictionary<string, Transform>(StringComparer.Ordinal);
            if (previewRoot == null)
                return previewBySpawnId;

            for (int i = 0; i < previewRoot.childCount; i++)
            {
                Transform child = previewRoot.GetChild(i);
                if (child == null)
                    continue;

                string spawnId = ExtractSpawnId(child.name);
                if (string.IsNullOrWhiteSpace(spawnId))
                    continue;

                previewBySpawnId[spawnId] = child;
            }

            return previewBySpawnId;
        }

        private static void DestroyUnusedPreviewItems(Transform previewRoot, CharacterSpawnEntry[] spawnEntries)
        {
            if (previewRoot == null)
                return;

            HashSet<string> aliveSpawnIds = new HashSet<string>(StringComparer.Ordinal);
            if (spawnEntries != null)
            {
                for (int i = 0; i < spawnEntries.Length; i++)
                {
                    CharacterSpawnEntry spawnEntry = spawnEntries[i];
                    if (spawnEntry == null || string.IsNullOrWhiteSpace(spawnEntry._spawnId))
                        continue;

                    aliveSpawnIds.Add(spawnEntry._spawnId);
                }
            }

            for (int i = previewRoot.childCount - 1; i >= 0; i--)
            {
                Transform child = previewRoot.GetChild(i);
                if (child == null)
                    continue;

                string spawnId = ExtractSpawnId(child.name);
                if (string.IsNullOrWhiteSpace(spawnId) == false && aliveSpawnIds.Contains(spawnId))
                    continue;

                UnityEngine.Object.DestroyImmediate(child.gameObject);
            }

            if (previewRoot.childCount == 0)
                UnityEngine.Object.DestroyImmediate(previewRoot.gameObject);
        }

        private static string ExtractSpawnId(string previewName)
        {
            if (string.IsNullOrWhiteSpace(previewName))
                return string.Empty;

            int startIndex = previewName.LastIndexOf('<');
            int endIndex = previewName.LastIndexOf('>');
            if (startIndex < 0 || endIndex <= startIndex)
                return string.Empty;

            return previewName.Substring(startIndex + 1, endIndex - startIndex - 1).Trim();
        }

        private static void ApplyPreviewHideFlags(GameObject targetObject)
        {
            if (targetObject == null)
                return;

            targetObject.hideFlags = HideFlags.DontSaveInEditor | HideFlags.DontSaveInBuild;
        }

        private static void ApplyPreviewVisualFlagsRecursive(GameObject targetObject)
        {
            if (targetObject == null)
                return;

            targetObject.hideFlags = HideFlags.DontSaveInEditor | HideFlags.DontSaveInBuild | HideFlags.NotEditable;

            Transform rootTransform = targetObject.transform;
            for (int i = 0; i < rootTransform.childCount; i++)
            {
                Transform child = rootTransform.GetChild(i);
                if (child != null)
                    ApplyPreviewVisualFlagsRecursive(child.gameObject);
            }
        }

        private static void ApplyPreviewRootFlags(GameObject targetObject)
        {
            if (targetObject == null)
                return;

            targetObject.hideFlags = HideFlags.DontSaveInEditor | HideFlags.DontSaveInBuild;
        }

        private static void EnsurePreviewRootTransform(Transform previewRoot)
        {
            if (previewRoot == null)
                return;

            previewRoot.localPosition = Vector3.zero;
            previewRoot.localRotation = Quaternion.identity;
            previewRoot.localScale = Vector3.one;
        }

        private static Sprite GetPreviewSprite()
        {
            if (_previewSprite != null)
                return _previewSprite;

            Texture2D texture = Texture2D.whiteTexture;
            _previewSprite = Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height), new Vector2(0.5f, 0f), 64f);
            _previewSprite.hideFlags = HideFlags.HideAndDontSave;
            return _previewSprite;
        }
    }
}