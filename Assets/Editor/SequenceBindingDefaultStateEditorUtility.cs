using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using GameFramework.EditorTools;

namespace GameFramework.SequencerEditor
{
    internal static class SequenceBindingDefaultStateEditorUtility
    {
        private static readonly List<GameObjectBindingTrack> s_bindingTrackBuffer = new List<GameObjectBindingTrack>(16);

        internal static bool CaptureCurrentDefaults(SequenceAsset sequenceAsset)
        {
            if (sequenceAsset == null)
                return false;

            CollectGameObjectBindingTracks(sequenceAsset, s_bindingTrackBuffer);
            bool isChanged = false;
            for (int i = 0; i < s_bindingTrackBuffer.Count; i++)
            {
                GameObjectBindingTrack bindingTrack = s_bindingTrackBuffer[i];
                if (TryResolveEditingTargetGameObject(sequenceAsset, bindingTrack, out GameObject targetObject) == false)
                    continue;

                if (bindingTrack.CaptureDefaultState(targetObject))
                    isChanged = true;
            }

            if (isChanged)
                EditorUtility.SetDirty(sequenceAsset);

            return isChanged;
        }

        internal static bool CaptureCurrentDefault(SequenceAsset sequenceAsset, GameObjectBindingTrack bindingTrack)
        {
            if (sequenceAsset == null || bindingTrack == null)
                return false;
            if (TryResolveEditingTargetGameObject(sequenceAsset, bindingTrack, out GameObject targetObject) == false)
                return false;

            bool isChanged = bindingTrack.CaptureDefaultState(targetObject);
            if (isChanged)
                EditorUtility.SetDirty(sequenceAsset);

            return isChanged;
        }

        internal static void RestoreCurrentDefaults(SequenceAsset sequenceAsset)
        {
            if (sequenceAsset == null)
                return;

            CollectGameObjectBindingTracks(sequenceAsset, s_bindingTrackBuffer);
            for (int i = 0; i < s_bindingTrackBuffer.Count; i++)
            {
                GameObjectBindingTrack bindingTrack = s_bindingTrackBuffer[i];
                if (bindingTrack == null || bindingTrack.HasDefaultState == false)
                    continue;
                if (TryResolveEditingTargetGameObject(sequenceAsset, bindingTrack, out GameObject targetObject) == false)
                    continue;

                bindingTrack.RestoreDefaultState(targetObject);
            }
        }

        internal static bool TryResolveEditingTargetGameObject(SequenceAsset sequenceAsset, SequenceBindingTrackBase bindingTrack, out GameObject targetObject)
        {
            targetObject = null;
            if (sequenceAsset == null || bindingTrack == null)
                return false;

            string bindingKey = string.IsNullOrWhiteSpace(bindingTrack._bindingKey) == false
                ? bindingTrack._bindingKey
                : bindingTrack._bindingId;
            if (string.IsNullOrWhiteSpace(bindingKey))
                return false;

            if (TryFindBoundGameObject(GetCurrentEditedRoomBindingSource(sequenceAsset), bindingKey, out GameObject roomBoundObject))
            {
                targetObject = roomBoundObject;
                return true;
            }

            if (TryFindBoundGameObject(GetCurrentEditedSequenceBindingSource(sequenceAsset), bindingKey, out GameObject sequenceBoundObject))
            {
                targetObject = sequenceBoundObject;
                return true;
            }

            if (CharacterSpawnBindingEditorUtility.TryResolvePreviewGameObject(sequenceAsset, bindingTrack._bindingId, bindingKey, out GameObject previewObject) && previewObject != null)
            {
                targetObject = previewObject;
                return true;
            }

            return false;
        }

        private static void CollectGameObjectBindingTracks(SequenceAsset sequenceAsset, List<GameObjectBindingTrack> bindingTracks)
        {
            bindingTracks.Clear();
            if (sequenceAsset == null)
                return;

            CollectGameObjectBindingTracks(sequenceAsset.Tracks, bindingTracks);
        }

        private static void CollectGameObjectBindingTracks(SequenceTrackBase[] tracks, List<GameObjectBindingTrack> bindingTracks)
        {
            if (tracks == null || bindingTracks == null)
                return;

            for (int i = 0; i < tracks.Length; i++)
            {
                SequenceTrackBase track = tracks[i];
                if (track == null)
                    continue;

                if (track is GameObjectBindingTrack gameObjectBindingTrack)
                    bindingTracks.Add(gameObjectBindingTrack);

                if (track is SequenceBindingTrackBase bindingTrack == false)
                    continue;

                CollectGameObjectBindingTracks(bindingTrack.ChildTracks, bindingTracks);
            }
        }

        private static SequenceBindingSource GetCurrentEditedRoomBindingSource(SequenceAsset sequenceAsset)
        {
            GameObject roomRoot = GetCurrentEditedRoomRoot(sequenceAsset);
            return roomRoot != null ? roomRoot.GetComponentInChildren<SequenceBindingSource>(true) : null;
        }

        private static GameObject GetCurrentEditedRoomRoot(SequenceAsset sequenceAsset)
        {
            if (sequenceAsset == null || sequenceAsset._worldMapData == null)
                return null;

            WorldMapSceneEditor currentStage = WorldMapStageContext.CurrentStage;
            if (currentStage == null)
                return null;

            return currentStage.GetLoadedRoomInstance(sequenceAsset._roomId);
        }

        private static SequenceBindingSource GetCurrentEditedSequenceBindingSource(SequenceAsset sequenceAsset)
        {
            GameObject sequenceRoot = GetCurrentEditedSequenceRoot(sequenceAsset);
            return sequenceRoot != null ? sequenceRoot.GetComponentInChildren<SequenceBindingSource>(true) : null;
        }

        private static GameObject GetCurrentEditedSequenceRoot(SequenceAsset sequenceAsset)
        {
            SequenceSceneEditor currentStage = SequenceStageContext.CurrentStage;
            if (currentStage == null)
                return null;
            if (currentStage.SequenceAsset != sequenceAsset)
                return null;

            return currentStage.OwnedPrefabInstance;
        }

        private static bool TryFindBoundGameObject(SequenceBindingSource bindingSource, string bindingKey, out GameObject boundObject)
        {
            boundObject = null;
            if (bindingSource == null || string.IsNullOrWhiteSpace(bindingKey))
                return false;

            SequenceBindingReference[] bindings = bindingSource.Bindings;
            if (bindings == null || bindings.Length == 0)
                return false;

            for (int i = 0; i < bindings.Length; i++)
            {
                SequenceBindingReference bindingReference = bindings[i];
                if (bindingReference == null)
                    continue;
                if (string.Equals(bindingReference._bindingKey, bindingKey, StringComparison.Ordinal) == false)
                    continue;

                if (bindingReference._targetObject is GameObject targetGameObject)
                    boundObject = targetGameObject;
                else if (bindingReference._targetObject is Component targetComponent)
                    boundObject = targetComponent.gameObject;

                return boundObject != null;
            }

            return false;
        }
    }
}