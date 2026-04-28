using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using GameFramework.EditorTools;
using GameFramework.SequencerEditor;

namespace GameFramework
{
    internal readonly struct CharacterSpawnBindingEditorOption
    {
        internal readonly string _bindingId;
        internal readonly string _bindingKey;
        internal readonly string _displayName;

        internal CharacterSpawnBindingEditorOption(string bindingId, string bindingKey, string displayName)
        {
            _bindingId = bindingId;
            _bindingKey = bindingKey;
            _displayName = displayName;
        }
    }

    internal static class CharacterSpawnBindingEditorUtility
    {
        private static readonly List<CharacterSpawnBindingDescriptor> s_descriptorBuffer = new List<CharacterSpawnBindingDescriptor>();
        private static readonly HashSet<string> s_bindingIdBuffer = new HashSet<string>(StringComparer.Ordinal);
        private static readonly HashSet<string> s_bindingKeyBuffer = new HashSet<string>(StringComparer.Ordinal);
        private static readonly List<string> s_removedSpawnIdBuffer = new List<string>(1);
        private static readonly HashSet<string> s_removedSpawnIdLookup = new HashSet<string>(StringComparer.Ordinal);

        internal static void EnsureSequenceCharacterBinding(SequenceAsset sequenceAsset, CharacterSpawnEntry spawnEntry)
        {
            if (sequenceAsset == null || spawnEntry == null)
                return;

            spawnEntry.EnsureSpawnId();
            if (spawnEntry.HasBindingKey == false)
                spawnEntry._bindingKey = GenerateUniqueBindingKey(sequenceAsset, spawnEntry);

            EnsureCharacterBindingTrack(sequenceAsset, spawnEntry);
            RepaintSequenceEditors(sequenceAsset);
        }

        internal static bool TryRemoveSequenceEntryByBindingTrack(SequenceAsset sequenceAsset, string bindingId, string bindingKey)
        {
            if (sequenceAsset == null || sequenceAsset._characterSpawns == null || sequenceAsset._characterSpawns.Length == 0)
                return false;

            if (TryFindRemovedSpawnId(sequenceAsset._characterSpawns, bindingId, bindingKey, out string removedSpawnId) == false)
                return false;

            s_removedSpawnIdBuffer.Clear();
            s_removedSpawnIdBuffer.Add(removedSpawnId);
            sequenceAsset._characterSpawns = CharacterSpawnEditorUtility.RemoveEntriesBySpawnIds(sequenceAsset._characterSpawns, s_removedSpawnIdBuffer);
            EditorUtility.SetDirty(sequenceAsset);
            return true;
        }

        internal static bool TryCollectRemovedSpawnBindingIds(CharacterSpawnEntry[] previousEntries, List<string> removedSpawnIds, HashSet<string> bindingIds, HashSet<string> bindingKeys)
        {
            if (previousEntries == null || previousEntries.Length == 0 || removedSpawnIds == null || removedSpawnIds.Count == 0 || bindingIds == null || bindingKeys == null)
                return false;

            bindingIds.Clear();
            bindingKeys.Clear();
            s_removedSpawnIdLookup.Clear();
            for (int i = 0; i < removedSpawnIds.Count; i++)
            {
                string removedSpawnId = removedSpawnIds[i];
                if (string.IsNullOrWhiteSpace(removedSpawnId))
                    continue;

                s_removedSpawnIdLookup.Add(removedSpawnId);
            }

            if (s_removedSpawnIdLookup.Count == 0)
                return false;

            for (int i = 0; i < previousEntries.Length; i++)
            {
                CharacterSpawnEntry spawnEntry = previousEntries[i];
                if (spawnEntry == null || s_removedSpawnIdLookup.Contains(spawnEntry._spawnId) == false)
                    continue;

                AddBindingIdentity(bindingIds, bindingKeys, spawnEntry._spawnId, spawnEntry._bindingKey);
            }

            return bindingIds.Count > 0 || bindingKeys.Count > 0;
        }

        internal static bool TryRemoveSequenceBindingTracks(HashSet<string> bindingIds, HashSet<string> bindingKeys, SequenceAsset sequenceAsset)
        {
            if (sequenceAsset == null || ((bindingIds == null || bindingIds.Count == 0) && (bindingKeys == null || bindingKeys.Count == 0)))
                return false;

            SerializedObject serializedObject = new SerializedObject(sequenceAsset);
            SerializedProperty tracksProperty = serializedObject.FindProperty("_tracks");
            if (tracksProperty == null)
                return false;

            serializedObject.Update();
            bool isRemoved = RemoveMatchingCharacterBindingTracks(tracksProperty, bindingIds, bindingKeys);
            if (isRemoved == false)
                return false;

            serializedObject.ApplyModifiedProperties();
            EditorUtility.SetDirty(sequenceAsset);
            return true;
        }

        internal static bool TryRemoveSequenceBindingTracksForRemovedSpawns(SequenceAsset sequenceAsset, CharacterSpawnEntry[] previousEntries, List<string> removedSpawnIds)
        {
            if (sequenceAsset == null || previousEntries == null || previousEntries.Length == 0 || removedSpawnIds == null || removedSpawnIds.Count == 0)
                return false;

            if (TryCollectRemovedSpawnBindingIds(previousEntries, removedSpawnIds, s_bindingIdBuffer, s_bindingKeyBuffer) == false)
                return false;

            return TryRemoveSequenceBindingTracks(s_bindingIdBuffer, s_bindingKeyBuffer, sequenceAsset);
        }

        internal static bool TryRemoveSequenceEntriesWithoutBindingTrack(SequenceAsset sequenceAsset, ref CharacterSpawnEntry[] spawnEntries)
        {
            if (sequenceAsset == null || spawnEntries == null || spawnEntries.Length == 0)
                return false;

            CollectCharacterBindingTrackIds(sequenceAsset, s_bindingIdBuffer, s_bindingKeyBuffer);
            List<CharacterSpawnEntry> remainingEntries = null;
            for (int i = 0; i < spawnEntries.Length; i++)
            {
                CharacterSpawnEntry spawnEntry = spawnEntries[i];
                if (spawnEntry == null)
                    continue;

                bool hasBindingId = string.IsNullOrWhiteSpace(spawnEntry._spawnId) == false;
                bool hasBindingKey = string.IsNullOrWhiteSpace(spawnEntry._bindingKey) == false;
                bool hasMatchingTrack = (hasBindingId && s_bindingIdBuffer.Contains(spawnEntry._spawnId))
                    || (hasBindingKey && s_bindingKeyBuffer.Contains(spawnEntry._bindingKey));

                if (hasMatchingTrack)
                {
                    if (remainingEntries != null)
                        remainingEntries.Add(spawnEntry);
                    continue;
                }

                if (hasBindingId == false && hasBindingKey == false)
                {
                    if (remainingEntries != null)
                        remainingEntries.Add(spawnEntry);
                    continue;
                }

                if (remainingEntries == null)
                {
                    remainingEntries = new List<CharacterSpawnEntry>(spawnEntries.Length - 1);
                    for (int entryIndex = 0; entryIndex < i; entryIndex++)
                        remainingEntries.Add(spawnEntries[entryIndex]);
                }
            }

            if (remainingEntries == null)
                return false;

            spawnEntries = remainingEntries.ToArray();
            return true;
        }

        internal static void CollectBindingOptions(SequenceAsset sequenceAsset, List<CharacterSpawnBindingEditorOption> options)
        {
            if (options == null)
                return;

            options.Clear();
            options.Add(new CharacterSpawnBindingEditorOption(SequenceBindingKeys.kPlayer, SequenceBindingKeys.kPlayer, "Built-in / Player"));
            CharacterSpawnBindingUtility.CollectDescriptors(sequenceAsset, s_descriptorBuffer);
            for (int i = 0; i < s_descriptorBuffer.Count; i++)
            {
                CharacterSpawnBindingDescriptor descriptor = s_descriptorBuffer[i];
                options.Add(new CharacterSpawnBindingEditorOption(descriptor._bindingId, descriptor._bindingKey, BuildBindingOptionLabel(descriptor)));
            }
        }

        internal static bool TryResolvePreviewGameObject(SequenceAsset sequenceAsset, string bindingId, string bindingKey, out GameObject boundObject)
        {
            boundObject = null;
            if (CharacterSpawnBindingUtility.TryFindDescriptor(sequenceAsset, bindingId, bindingKey, out CharacterSpawnBindingDescriptor descriptor) == false)
                return false;

            Transform ownerRoot = ResolveOwnerRoot(sequenceAsset, descriptor);
            if (ownerRoot == null)
                return false;

            Transform previewTransform = CharacterSpawnPreviewUtility.FindPreviewObject(ownerRoot, descriptor._bindingId);
            if (previewTransform == null)
                return false;

            boundObject = previewTransform.gameObject;
            return boundObject != null;
        }

        internal static void AppendPreviewBindings(SequenceAsset sequenceAsset, SequenceBindingSet bindingSet)
        {
            if (sequenceAsset == null || bindingSet == null)
                return;

            CharacterSpawnBindingUtility.CollectDescriptors(sequenceAsset, s_descriptorBuffer);
            for (int i = 0; i < s_descriptorBuffer.Count; i++)
            {
                CharacterSpawnBindingDescriptor descriptor = s_descriptorBuffer[i];
                if (string.IsNullOrWhiteSpace(descriptor._bindingKey))
                    continue;

                Transform ownerRoot = ResolveOwnerRoot(sequenceAsset, descriptor);
                if (ownerRoot == null)
                    continue;

                Transform previewTransform = CharacterSpawnPreviewUtility.FindPreviewObject(ownerRoot, descriptor._bindingId);
                if (previewTransform == null)
                    continue;

                bindingSet.SetBinding(descriptor._bindingKey, previewTransform.gameObject);
            }
        }

        private static Transform ResolveOwnerRoot(SequenceAsset sequenceAsset, CharacterSpawnBindingDescriptor descriptor)
        {
            if (descriptor._isSequenceOwned)
            {
                SequenceSceneEditor sequenceEditor = SequenceStageContext.CurrentStage;
                if (sequenceEditor == null)
                    return null;
                if (sequenceEditor.SequenceAsset != sequenceAsset)
                    return null;

                GameObject ownedPrefabInstance = sequenceEditor.OwnedPrefabInstance;
                return ownedPrefabInstance != null ? ownedPrefabInstance.transform : null;
            }

            WorldMapSceneEditor worldMapEditor = WorldMapStageContext.CurrentStage;
            if (worldMapEditor == null)
                return null;

            GameObject roomInstance = worldMapEditor.GetLoadedRoomInstance(descriptor._roomId);
            return roomInstance != null ? roomInstance.transform : null;
        }

        private static void EnsureCharacterBindingTrack(SequenceAsset sequenceAsset, CharacterSpawnEntry spawnEntry)
        {
            SerializedObject serializedObject = new SerializedObject(sequenceAsset);
            SerializedProperty tracksProperty = serializedObject.FindProperty("_tracks");
            if (tracksProperty == null)
                return;

            serializedObject.Update();

            for (int i = 0; i < tracksProperty.arraySize; i++)
            {
                SerializedProperty trackProperty = tracksProperty.GetArrayElementAtIndex(i);
                CharacterActorBindingTrack bindingTrack = trackProperty != null ? trackProperty.managedReferenceValue as CharacterActorBindingTrack : null;
                if (bindingTrack == null)
                    continue;
                if (IsSameBinding(bindingTrack, spawnEntry) == false)
                    continue;

                trackProperty.managedReferenceValue = BuildBindingTrack(bindingTrack, spawnEntry);
                serializedObject.ApplyModifiedProperties();
                EditorUtility.SetDirty(sequenceAsset);
                return;
            }

            int insertIndex = tracksProperty.arraySize;
            tracksProperty.InsertArrayElementAtIndex(insertIndex);
            SerializedProperty newTrackProperty = tracksProperty.GetArrayElementAtIndex(insertIndex);
            newTrackProperty.managedReferenceValue = BuildBindingTrack(new CharacterActorBindingTrack(), spawnEntry);

            serializedObject.ApplyModifiedProperties();
            EditorUtility.SetDirty(sequenceAsset);
        }

        internal static void RepaintSequenceEditors(SequenceAsset sequenceAsset)
        {
            if (sequenceAsset == null)
                return;

            SequenceSceneEditor currentStage = SequenceStageContext.CurrentStage;
            if (currentStage != null && currentStage.SequenceAsset == sequenceAsset)
                currentStage.RefreshCharacterSpawnPreviews();

            SequenceEditorWindow.RepaintEditingSequenceWindows(sequenceAsset);
        }

        private static void CollectCharacterBindingTrackIds(SequenceAsset sequenceAsset, HashSet<string> bindingIds, HashSet<string> bindingKeys)
        {
            bindingIds.Clear();
            bindingKeys.Clear();

            SequenceTrackBase[] tracks = sequenceAsset != null ? sequenceAsset.Tracks : null;
            if (tracks == null)
                return;

            for (int i = 0; i < tracks.Length; i++)
                CollectCharacterBindingTrackIds(tracks[i], bindingIds, bindingKeys);
        }

        private static bool RemoveMatchingCharacterBindingTracks(SerializedProperty trackCollectionProperty, HashSet<string> bindingIds, HashSet<string> bindingKeys)
        {
            if (trackCollectionProperty == null || bindingIds == null || bindingKeys == null)
                return false;

            bool isRemoved = false;
            for (int i = trackCollectionProperty.arraySize - 1; i >= 0; i--)
            {
                SerializedProperty trackProperty = trackCollectionProperty.GetArrayElementAtIndex(i);
                if (trackProperty == null)
                    continue;

                if (trackProperty.managedReferenceValue is CharacterActorBindingTrack bindingTrack)
                {
                    bool isMatched = (string.IsNullOrWhiteSpace(bindingTrack._bindingId) == false && bindingIds.Contains(bindingTrack._bindingId))
                        || (string.IsNullOrWhiteSpace(bindingTrack._bindingKey) == false && bindingKeys.Contains(bindingTrack._bindingKey));
                    if (isMatched)
                    {
                        trackCollectionProperty.DeleteArrayElementAtIndex(i);
                        isRemoved = true;
                        continue;
                    }
                }

                SerializedProperty childTracksProperty = trackProperty.FindPropertyRelative("_childTracks");
                if (childTracksProperty != null && RemoveMatchingCharacterBindingTracks(childTracksProperty, bindingIds, bindingKeys))
                    isRemoved = true;
            }

            return isRemoved;
        }

        private static void CollectCharacterBindingTrackIds(SequenceTrackBase track, HashSet<string> bindingIds, HashSet<string> bindingKeys)
        {
            if (track == null)
                return;

            if (track is CharacterActorBindingTrack characterBindingTrack)
                AddBindingIdentity(bindingIds, bindingKeys, characterBindingTrack._bindingId, characterBindingTrack._bindingKey);

            if (track is SequenceBindingTrackBase bindingTrack == false)
                return;

            SequenceTrackBase[] childTracks = bindingTrack.ChildTracks;
            if (childTracks == null)
                return;

            for (int i = 0; i < childTracks.Length; i++)
                CollectCharacterBindingTrackIds(childTracks[i], bindingIds, bindingKeys);
        }

        private static bool IsSameBinding(CharacterActorBindingTrack bindingTrack, CharacterSpawnEntry spawnEntry)
        {
            if (bindingTrack == null || spawnEntry == null)
                return false;

            if (string.IsNullOrWhiteSpace(bindingTrack._bindingId) == false
                && string.Equals(bindingTrack._bindingId, spawnEntry._spawnId, StringComparison.Ordinal))
            {
                return true;
            }

            return string.IsNullOrWhiteSpace(bindingTrack._bindingKey) == false
                && string.Equals(bindingTrack._bindingKey, spawnEntry._bindingKey, StringComparison.Ordinal);
        }

        private static bool TryFindRemovedSpawnId(CharacterSpawnEntry[] spawnEntries, string bindingId, string bindingKey, out string removedSpawnId)
        {
            removedSpawnId = string.Empty;
            if (spawnEntries == null || spawnEntries.Length == 0)
                return false;

            for (int i = 0; i < spawnEntries.Length; i++)
            {
                CharacterSpawnEntry spawnEntry = spawnEntries[i];
                if (spawnEntry == null || MatchesBinding(spawnEntry, bindingId, bindingKey) == false)
                    continue;

                removedSpawnId = spawnEntry._spawnId;
                return string.IsNullOrWhiteSpace(removedSpawnId) == false;
            }

            return false;
        }

        private static bool MatchesBinding(CharacterSpawnEntry spawnEntry, string bindingId, string bindingKey)
        {
            if (spawnEntry == null)
                return false;

            if (string.IsNullOrWhiteSpace(bindingId) == false && string.Equals(spawnEntry._spawnId, bindingId, StringComparison.Ordinal))
                return true;
            if (string.IsNullOrWhiteSpace(bindingKey) == false && string.Equals(spawnEntry._bindingKey, bindingKey, StringComparison.Ordinal))
                return true;

            return false;
        }

        private static CharacterActorBindingTrack BuildBindingTrack(CharacterActorBindingTrack bindingTrack, CharacterSpawnEntry spawnEntry)
        {
            bindingTrack._name = BuildTrackName(spawnEntry);
            bindingTrack._bindingId = spawnEntry != null ? spawnEntry._spawnId : string.Empty;
            bindingTrack._bindingKey = spawnEntry != null ? spawnEntry._bindingKey : string.Empty;
            bindingTrack._bindingTargetType = SequenceBindingTargetType.Actor;
            return bindingTrack;
        }

        private static string BuildBindingOptionLabel(CharacterSpawnBindingDescriptor descriptor)
        {
            string scopeLabel = descriptor._isSequenceOwned ? "Sequence" : "Room";
            string characterLabel = string.IsNullOrWhiteSpace(descriptor._characterKey) ? "Character" : descriptor._characterKey;
            string bindingLabel = string.IsNullOrWhiteSpace(descriptor._bindingKey) ? "<Unbound>" : descriptor._bindingKey;
            return $"{scopeLabel} / {characterLabel} [{bindingLabel}]";
        }

        private static void AddBindingIdentity(HashSet<string> bindingIds, HashSet<string> bindingKeys, string bindingId, string bindingKey)
        {
            if (bindingIds != null && string.IsNullOrWhiteSpace(bindingId) == false)
                bindingIds.Add(bindingId);
            if (bindingKeys != null && string.IsNullOrWhiteSpace(bindingKey) == false)
                bindingKeys.Add(bindingKey);
        }

        private static string GenerateUniqueBindingKey(SequenceAsset sequenceAsset, CharacterSpawnEntry spawnEntry)
        {
            string characterKey = spawnEntry != null ? spawnEntry._characterKey : string.Empty;
            string baseKey = SanitizeBindingKey(characterKey);
            if (string.IsNullOrWhiteSpace(baseKey))
                baseKey = "Character";

            baseKey = $"Character_{baseKey}";

            HashSet<string> usedKeys = new HashSet<string>(StringComparer.Ordinal);
            CollectUsedBindingKeys(sequenceAsset, spawnEntry, usedKeys);

            int suffix = 1;
            string candidate = baseKey;
            while (usedKeys.Contains(candidate))
            {
                suffix++;
                candidate = $"{baseKey}_{suffix}";
            }

            return candidate;
        }

        private static void CollectUsedBindingKeys(SequenceAsset sequenceAsset, CharacterSpawnEntry currentSpawnEntry, HashSet<string> usedKeys)
        {
            if (sequenceAsset == null || usedKeys == null)
                return;

            CharacterSpawnBindingUtility.CollectDescriptors(sequenceAsset, s_descriptorBuffer);
            for (int i = 0; i < s_descriptorBuffer.Count; i++)
            {
                CharacterSpawnBindingDescriptor descriptor = s_descriptorBuffer[i];
                CharacterSpawnEntry spawnEntry = descriptor._spawnEntry;
                if (spawnEntry == null)
                    continue;
                if (currentSpawnEntry != null && string.Equals(spawnEntry._spawnId, currentSpawnEntry._spawnId, StringComparison.Ordinal))
                    continue;
                if (string.IsNullOrWhiteSpace(descriptor._bindingKey))
                    continue;

                usedKeys.Add(descriptor._bindingKey);
            }

            SequenceTrackBase[] tracks = sequenceAsset.Tracks;
            if (tracks != null)
            {
                for (int i = 0; i < tracks.Length; i++)
                    CollectTrackBindingKeys(tracks[i], usedKeys);
            }

            CollectBindingSourceKeys(GetBindingSource(ResolveSequenceRoot(sequenceAsset)), usedKeys);
            CollectBindingSourceKeys(GetBindingSource(ResolveRoomRoot(sequenceAsset)), usedKeys);
        }

        private static void CollectTrackBindingKeys(SequenceTrackBase track, HashSet<string> usedKeys)
        {
            if (track == null || usedKeys == null)
                return;

            if (track is SequenceBindingTrackBase bindingTrack && string.IsNullOrWhiteSpace(bindingTrack._bindingKey) == false)
                usedKeys.Add(bindingTrack._bindingKey);

            if (track is SequenceBindingTrackBase parentBindingTrack == false)
                return;

            SequenceTrackBase[] childTracks = parentBindingTrack.ChildTracks;
            if (childTracks == null)
                return;

            for (int i = 0; i < childTracks.Length; i++)
                CollectTrackBindingKeys(childTracks[i], usedKeys);
        }

        private static void CollectBindingSourceKeys(SequenceBindingSource bindingSource, HashSet<string> usedKeys)
        {
            if (bindingSource == null || usedKeys == null)
                return;

            SequenceBindingReference[] bindings = bindingSource.Bindings;
            if (bindings == null)
                return;

            for (int i = 0; i < bindings.Length; i++)
            {
                SequenceBindingReference bindingReference = bindings[i];
                if (bindingReference == null || string.IsNullOrWhiteSpace(bindingReference._bindingKey))
                    continue;

                usedKeys.Add(bindingReference._bindingKey);
            }
        }

        private static SequenceBindingSource GetBindingSource(GameObject rootObject)
        {
            return rootObject != null ? rootObject.GetComponentInChildren<SequenceBindingSource>(true) : null;
        }

        private static GameObject ResolveSequenceRoot(SequenceAsset sequenceAsset)
        {
            SequenceSceneEditor sequenceEditor = SequenceStageContext.CurrentStage;
            if (sequenceEditor == null)
                return null;
            if (sequenceEditor.SequenceAsset != sequenceAsset)
                return null;

            return sequenceEditor.OwnedPrefabInstance;
        }

        private static GameObject ResolveRoomRoot(SequenceAsset sequenceAsset)
        {
            if (sequenceAsset == null)
                return null;

            WorldMapSceneEditor worldMapEditor = WorldMapStageContext.CurrentStage;
            if (worldMapEditor == null)
                return null;

            return worldMapEditor.GetLoadedRoomInstance(sequenceAsset._roomId);
        }

        private static string BuildTrackName(CharacterSpawnEntry spawnEntry)
        {
            return spawnEntry != null && string.IsNullOrWhiteSpace(spawnEntry._characterKey) == false
                ? spawnEntry._characterKey
                : "Character Actor Binding";
        }

        private static string SanitizeBindingKey(string rawName)
        {
            if (string.IsNullOrWhiteSpace(rawName))
                return "Character";

            System.Text.StringBuilder builder = new System.Text.StringBuilder(rawName.Length);
            bool previousWasSeparator = false;
            for (int i = 0; i < rawName.Length; i++)
            {
                char character = rawName[i];
                if (char.IsLetterOrDigit(character))
                {
                    builder.Append(character);
                    previousWasSeparator = false;
                    continue;
                }

                if (previousWasSeparator)
                    continue;

                builder.Append('_');
                previousWasSeparator = true;
            }

            string sanitized = builder.ToString().Trim('_');
            return string.IsNullOrWhiteSpace(sanitized) ? "Character" : sanitized;
        }
    }
}