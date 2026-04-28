using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.EditorTools;
using UnityEngine;
using GameFramework.EditorTools;
using GameFramework.SequencerEditor;

namespace GameFramework
{
    internal readonly struct CharacterSpawnCatalogItem
    {
        internal CharacterSpawnCatalogItem(string characterKey, CharacterInfo characterInfo)
        {
            _characterKey = characterKey;
            _characterInfo = characterInfo;
        }

        internal readonly string _characterKey;
        internal readonly CharacterInfo _characterInfo;
    }

    [InitializeOnLoad]
    internal static class CharacterSpawnPlacementContext
    {
        internal static event Action Changed;

        private static readonly List<CharacterSpawnCatalogItem> _catalog = new List<CharacterSpawnCatalogItem>();
        private static readonly Dictionary<string, CharacterInfo> _characterInfoByKey = new Dictionary<string, CharacterInfo>(StringComparer.Ordinal);

        private static string _selectedCharacterKey = string.Empty;

        internal static IReadOnlyList<CharacterSpawnCatalogItem> Catalog => _catalog;
        internal static string SelectedCharacterKey => _selectedCharacterKey;
        internal static bool HasSelection => string.IsNullOrWhiteSpace(_selectedCharacterKey) == false;

        static CharacterSpawnPlacementContext()
        {
            RefreshCatalog();
            EditorApplication.projectChanged += RefreshCatalog;
            EditorApplication.update += OnEditorUpdate;
        }

        internal static void SelectCharacter(string characterKey)
        {
            characterKey = characterKey != null ? characterKey.Trim() : string.Empty;
            if (string.IsNullOrWhiteSpace(characterKey))
                return;
            if (string.Equals(_selectedCharacterKey, characterKey, StringComparison.Ordinal))
                return;

            _selectedCharacterKey = characterKey;
            Changed?.Invoke();
        }

        internal static void ClearSelection()
        {
            if (string.IsNullOrWhiteSpace(_selectedCharacterKey))
                return;

            _selectedCharacterKey = string.Empty;
            Changed?.Invoke();
        }

        internal static bool TryFindCharacterInfo(string characterKey, out CharacterInfo characterInfo)
        {
            characterInfo = null;
            if (string.IsNullOrWhiteSpace(characterKey))
                return false;

            if (_characterInfoByKey.TryGetValue(characterKey, out characterInfo))
                return characterInfo != null;

            RefreshCatalog();
            return _characterInfoByKey.TryGetValue(characterKey, out characterInfo) && characterInfo != null;
        }

        private static void RefreshCatalog()
        {
            _catalog.Clear();
            _characterInfoByKey.Clear();

            string[] assetGuids = AssetDatabase.FindAssets("t:CharacterInfoData");
            for (int assetIndex = 0; assetIndex < assetGuids.Length; assetIndex++)
            {
                string assetPath = AssetDatabase.GUIDToAssetPath(assetGuids[assetIndex]);
                CharacterInfoData data = AssetDatabase.LoadAssetAtPath<CharacterInfoData>(assetPath);
                if (data == null || data._characterInfos == null)
                    continue;

                for (int i = 0; i < data._characterInfos.Length; i++)
                {
                    CharacterInfo characterInfo = data._characterInfos[i];
                    if (characterInfo == null || string.IsNullOrWhiteSpace(characterInfo._name))
                        continue;
                    if (_characterInfoByKey.ContainsKey(characterInfo._name))
                        continue;

                    _characterInfoByKey.Add(characterInfo._name, characterInfo);
                    _catalog.Add(new CharacterSpawnCatalogItem(characterInfo._name, characterInfo));
                }
            }

            _catalog.Sort((left, right) => string.Compare(left._characterKey, right._characterKey, StringComparison.OrdinalIgnoreCase));
            Changed?.Invoke();
        }

        private static void OnEditorUpdate()
        {
            if (HasSelection == false)
                return;
            if (CharacterSpawnEditorUtility.IsPlacementStageActive() == false)
                return;
            if (ToolManager.activeToolType == typeof(CharacterSpawnPlacementTool))
                return;

            ClearSelection();
        }
    }

    internal static class CharacterSpawnEditorUtility
    {
        private const float kGroundSnapSearchDistance = 24f;
        private const float kGroundSnapStartOffset = 2f;
        private const float kGroundNormalThreshold = 0.2f;
        private const float kGroundSnapEpsilon = 0.000001f;
        private const float kSkinWidth = 0.015f;

        private static readonly RaycastHit2D[] _groundHits = new RaycastHit2D[16];

        internal static CharacterSpawnEntry CreateEntry(string characterKey, Vector3 localPosition)
        {
            CharacterSpawnEntry spawnEntry = new CharacterSpawnEntry
            {
                _characterKey = characterKey != null ? characterKey.Trim() : string.Empty,
                _localPosition = localPosition,
            };
            spawnEntry.EnsureSpawnId();
            return spawnEntry;
        }

        internal static CharacterSpawnEntry CreateEntryFromWorldPosition(string characterKey, Vector3 worldPosition, Transform ownerRoot)
        {
            Vector3 snappedWorldPosition = SnapWorldPosition(characterKey, worldPosition);
            Vector3 localPosition = ownerRoot != null ? ownerRoot.InverseTransformPoint(snappedWorldPosition) : snappedWorldPosition;
            return CreateEntry(characterKey, localPosition);
        }

        internal static bool IsPlacementStageActive()
        {
            return SequenceStageContext.IsActive || WorldMapStageContext.IsActive;
        }

        internal static Vector3 SnapWorldPosition(string characterKey, Vector3 worldPosition)
        {
            if (TrySnapGroundPosition(characterKey, worldPosition, out Vector3 snappedWorldPosition) == false)
                return worldPosition;

            return snappedWorldPosition;
        }

        internal static GameObject GetPreviewRenderPrefab(string characterKey)
        {
            if (CharacterSpawnPlacementContext.TryFindCharacterInfo(characterKey, out CharacterInfo characterInfo) == false || characterInfo == null)
                return null;

            return characterInfo._renderPrefab;
        }

        internal static Sprite GetPreviewSprite(string characterKey)
        {
            if (CharacterSpawnPlacementContext.TryFindCharacterInfo(characterKey, out CharacterInfo characterInfo) == false || characterInfo == null)
                return null;
            if (characterInfo._actionData == null)
                return null;

            SpriteSheetPack pack = characterInfo._actionData._spriteSheetPack;
            if (pack == null || pack._spriteSheetAnimations == null || pack._spriteSheetAnimations.Length == 0)
                return null;

            SpriteSheetAnimationData animationData = pack._spriteSheetAnimations[0];
            if (animationData == null || animationData._sprites == null || animationData._sprites.Length == 0)
                return null;

            return animationData._sprites[0];
        }

        internal static CharacterSpawnEntry[] AppendEntry(CharacterSpawnEntry[] spawnEntries, CharacterSpawnEntry spawnEntry)
        {
            int entryCount = spawnEntries != null ? spawnEntries.Length : 0;
            CharacterSpawnEntry[] nextEntries = new CharacterSpawnEntry[entryCount + 1];
            if (entryCount > 0)
                Array.Copy(spawnEntries, nextEntries, entryCount);

            nextEntries[entryCount] = spawnEntry;
            return nextEntries;
        }

        internal static bool TryRemoveDeletedEntries(
            ref CharacterSpawnEntry[] spawnEntries,
            Transform ownerRoot,
            List<string> removedSpawnIds,
            Action<CharacterSpawnEntry[], Transform> syncPreviewObjects)
        {
            if (CharacterSpawnPreviewUtility.TryGetRemovedSpawnIds(spawnEntries, ownerRoot, removedSpawnIds) == false)
                return false;

            spawnEntries = RemoveEntriesBySpawnIds(spawnEntries, removedSpawnIds);
            syncPreviewObjects?.Invoke(spawnEntries, ownerRoot);
            return true;
        }

        internal static bool SyncEntriesFromPreview(
            CharacterSpawnEntry[] spawnEntries,
            Transform ownerRoot,
            Action<CharacterSpawnEntry[], Transform> syncPreviewObjects)
        {
            bool isChanged = CharacterSpawnPreviewUtility.SyncEntryPositionsFromPreview(spawnEntries, ownerRoot);
            if (SnapEntriesToGround(spawnEntries, ownerRoot) == false)
                return isChanged;

            syncPreviewObjects?.Invoke(spawnEntries, ownerRoot);
            return true;
        }

        internal static bool SnapEntriesToGround(CharacterSpawnEntry[] spawnEntries, Transform ownerRoot)
        {
            if (spawnEntries == null || spawnEntries.Length == 0 || ownerRoot == null)
                return false;

            bool isChanged = false;
            for (int i = 0; i < spawnEntries.Length; i++)
            {
                CharacterSpawnEntry spawnEntry = spawnEntries[i];
                if (spawnEntry == null || spawnEntry.HasCharacterKey == false)
                    continue;

                Vector3 worldPosition = ownerRoot.TransformPoint(spawnEntry._localPosition);
                if (TrySnapGroundPosition(spawnEntry._characterKey, worldPosition, out Vector3 snappedWorldPosition) == false)
                    continue;
                if (Vector3.SqrMagnitude(snappedWorldPosition - worldPosition) <= kGroundSnapEpsilon)
                    continue;

                spawnEntry._localPosition = ownerRoot.InverseTransformPoint(snappedWorldPosition);
                isChanged = true;
            }

            return isChanged;
        }

        internal static CharacterSpawnEntry[] RemoveEntriesBySpawnIds(CharacterSpawnEntry[] spawnEntries, List<string> removedSpawnIds)
        {
            if (spawnEntries == null || spawnEntries.Length == 0 || removedSpawnIds == null || removedSpawnIds.Count == 0)
                return spawnEntries ?? Array.Empty<CharacterSpawnEntry>();

            HashSet<string> removedIdSet = new HashSet<string>(removedSpawnIds, StringComparer.Ordinal);
            List<CharacterSpawnEntry> remainingEntries = new List<CharacterSpawnEntry>(spawnEntries.Length);
            for (int i = 0; i < spawnEntries.Length; i++)
            {
                CharacterSpawnEntry spawnEntry = spawnEntries[i];
                if (spawnEntry == null)
                    continue;
                if (removedIdSet.Contains(spawnEntry._spawnId))
                    continue;

                remainingEntries.Add(spawnEntry);
            }

            return remainingEntries.ToArray();
        }

        internal static bool TrySnapGroundPosition(string characterKey, Vector3 worldPosition, out Vector3 snappedWorldPosition)
        {
            snappedWorldPosition = worldPosition;

            if (CharacterSpawnPlacementContext.TryFindCharacterInfo(characterKey, out CharacterInfo characterInfo) == false)
                return false;
            if (characterInfo._navigationType != ActorNavigationType.Ground)
                return false;

            float capsuleRadius = Mathf.Max(0.01f, characterInfo._capsuleSize.x);
            float capsuleHeight = Mathf.Max(characterInfo._capsuleSize.y, capsuleRadius * 2f);

            Vector2 capsuleSize = new Vector2(capsuleRadius * 2f, capsuleHeight);
            Vector2 capsuleOrigin = new Vector2(
                worldPosition.x,
                worldPosition.y + (capsuleHeight * 0.5f - kSkinWidth) + kGroundSnapStartOffset);

            ContactFilter2D contactFilter = new ContactFilter2D();
            contactFilter.useTriggers = false;
            contactFilter.SetLayerMask(GetGroundLayerMask());

            int hitCount = Physics2D.CapsuleCast(
                capsuleOrigin,
                capsuleSize,
                CapsuleDirection2D.Vertical,
                0f,
                Vector2.down,
                contactFilter,
                _groundHits,
                kGroundSnapSearchDistance);

            RaycastHit2D selectedHit = default;
            float selectedDistance = float.MaxValue;
            for (int i = 0; i < hitCount; i++)
            {
                RaycastHit2D hit = _groundHits[i];
                if (hit.collider == null)
                    continue;
                if (hit.normal.y < kGroundNormalThreshold)
                    continue;
                if (hit.distance < selectedDistance)
                {
                    selectedHit = hit;
                    selectedDistance = hit.distance;
                }
            }

            if (selectedHit.collider == null)
                return false;

            snappedWorldPosition.y = selectedHit.point.y;
            return true;
        }

        private static int GetGroundLayerMask()
        {
            int layerMask = 0;

            int terrainLayer = LayerMask.NameToLayer("Terrain");
            if (terrainLayer >= 0)
                layerMask |= 1 << terrainLayer;

            int platformLayer = LayerMask.NameToLayer("Platform");
            if (platformLayer >= 0)
                layerMask |= 1 << platformLayer;

            return layerMask;
        }
    }
}