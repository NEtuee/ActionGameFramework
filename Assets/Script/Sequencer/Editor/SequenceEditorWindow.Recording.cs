using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace GameFramework.SequencerEditor
{
    public sealed partial class SequenceEditorWindow
    {
        private readonly struct RecordableTrackContext
        {
            public readonly string _trackPath;
            public readonly SerializedProperty _trackProperty;
            public readonly ISequenceRecordableClipTrackEditor _trackEditor;
            public readonly GameObject _boundObject;

            public RecordableTrackContext(string trackPath, SerializedProperty trackProperty, ISequenceRecordableClipTrackEditor trackEditor, GameObject boundObject)
            {
                _trackPath = trackPath;
                _trackProperty = trackProperty;
                _trackEditor = trackEditor;
                _boundObject = boundObject;
            }
        }

        private readonly struct RecordedObjectChange
        {
            public readonly GameObject _gameObject;
            public readonly SequenceRecordableTransformChangeKind _changeKind;

            public RecordedObjectChange(GameObject gameObject, SequenceRecordableTransformChangeKind changeKind)
            {
                _gameObject = gameObject;
                _changeKind = changeKind;
            }
        }

        private UndoPropertyModification[] OnPostprocessRecordableObjectModifications(UndoPropertyModification[] modifications)
        {
            if (_isApplyingRecordedTrackChanges)
                return modifications;
            if (_state._sequenceAsset == null)
                return modifications;
            if (_armedRecordTrackPaths.Count == 0)
                return modifications;
            if (_state._isPreviewPlaying)
                return modifications;
            if (modifications == null || modifications.Length == 0)
                return modifications;

            Dictionary<GameObject, SequenceRecordableTransformChangeKind> modifiedObjects = new Dictionary<GameObject, SequenceRecordableTransformChangeKind>();
            for (int i = 0; i < modifications.Length; i++)
            {
                if (TryGetRecordedTransformTarget(modifications[i], out RecordedObjectChange recordedObjectChange) == false)
                    continue;

                if (modifiedObjects.TryGetValue(recordedObjectChange._gameObject, out SequenceRecordableTransformChangeKind existingChangeKind))
                    modifiedObjects[recordedObjectChange._gameObject] = existingChangeKind | recordedObjectChange._changeKind;
                else
                    modifiedObjects.Add(recordedObjectChange._gameObject, recordedObjectChange._changeKind);
            }

            if (modifiedObjects.Count == 0)
                return modifications;

            TryRecordModifiedObjects(modifiedObjects);
            return modifications;
        }

        private void TryRecordModifiedObjects(Dictionary<GameObject, SequenceRecordableTransformChangeKind> modifiedObjects)
        {
            if (modifiedObjects == null || modifiedObjects.Count == 0)
                return;

            _state.RefreshSerializedObject();
            List<RecordableTrackContext> recordableTracks = CollectRecordableTrackContexts();
            if (recordableTracks.Count == 0)
                return;

            bool hasRecordedChange = false;
            bool hasRegisteredUndo = false;
            for (int i = 0; i < recordableTracks.Count; i++)
            {
                RecordableTrackContext trackContext = recordableTracks[i];
                GameObject boundObject = trackContext._boundObject;
                if (boundObject == null)
                    continue;
                if (modifiedObjects.TryGetValue(boundObject, out SequenceRecordableTransformChangeKind changeKind) == false)
                    continue;
                if ((changeKind & trackContext._trackEditor.RecordableChangeKind) == 0)
                    continue;

                if (TryGetRecordingClip(trackContext._trackPath, trackContext._trackProperty, _state._previewTime, out SerializedProperty clipProperty, out double localTime) == false)
                    continue;
                if (trackContext._trackEditor.HasRecordableChange(clipProperty, boundObject, localTime) == false)
                    continue;

                if (hasRegisteredUndo == false)
                {
                    Undo.RegisterCompleteObjectUndo(_state._sequenceAsset, "Record Sequence Keyframe");
                    _state.RefreshSerializedObject();
                    if (TryGetRecordableTrackContext(trackContext._trackPath, out RecordableTrackContext refreshedTrackContext) == false)
                        continue;

                    trackContext = refreshedTrackContext;
                    boundObject = trackContext._boundObject;
                    if (TryGetRecordingClip(trackContext._trackPath, trackContext._trackProperty, _state._previewTime, out clipProperty, out localTime) == false)
                        continue;
                    if (trackContext._trackEditor.HasRecordableChange(clipProperty, boundObject, localTime) == false)
                        continue;

                    hasRegisteredUndo = true;
                }

                if (trackContext._trackEditor.TryRecordAtTime(clipProperty, boundObject, localTime))
                    hasRecordedChange = true;
            }

            if (hasRecordedChange == false)
                return;

            _isApplyingRecordedTrackChanges = true;
            try
            {
                _state.ApplyModifiedProperties();
            }
            finally
            {
                _isApplyingRecordedTrackChanges = false;
            }

            Repaint();
        }

        private List<RecordableTrackContext> CollectRecordableTrackContexts()
        {
            List<RecordableTrackContext> recordableTracks = new List<RecordableTrackContext>(_armedRecordTrackPaths.Count);
            List<string> invalidTrackPaths = null;
            foreach (string trackPath in _armedRecordTrackPaths)
            {
                if (TryGetRecordableTrackContext(trackPath, out RecordableTrackContext trackContext))
                {
                    recordableTracks.Add(trackContext);
                    continue;
                }

                if (invalidTrackPaths == null)
                    invalidTrackPaths = new List<string>();

                invalidTrackPaths.Add(trackPath);
            }

            RemoveArmedRecordTracks(invalidTrackPaths);
            return recordableTracks;
        }

        private bool TryGetRecordableTrackContext(string trackPath, out RecordableTrackContext trackContext)
        {
            trackContext = default;
            SerializedProperty trackProperty = _state.GetTrackProperty(trackPath);
            if (trackProperty == null)
                return false;

            if ((SequenceTrackEditorRegistry.FindEditor(trackProperty) is ISequenceRecordableClipTrackEditor trackEditor) == false)
                return false;

            GameObject boundObject = ResolveRecordableTrackBoundObject(trackProperty);
            trackContext = new RecordableTrackContext(trackPath, trackProperty, trackEditor, boundObject);
            return true;
        }

        private GameObject ResolveRecordableTrackBoundObject(SerializedProperty trackProperty)
        {
            SerializedProperty bindingTrackProperty = GetRecordableTrackBindingProperty(trackProperty);
            SequenceBindingTrackBase bindingTrack = bindingTrackProperty != null ? bindingTrackProperty.managedReferenceValue as SequenceBindingTrackBase : null;
            return ResolveBoundGameObject(bindingTrack);
        }

        private SerializedProperty GetRecordableTrackBindingProperty(SerializedProperty trackProperty)
        {
            if (trackProperty == null || _state._serializedObject == null)
                return null;

            const string kChildTrackMarker = "._childTracks.Array.data[";
            string trackPath = trackProperty.propertyPath;
            int childTrackMarkerIndex = trackPath.LastIndexOf(kChildTrackMarker, StringComparison.Ordinal);
            if (childTrackMarkerIndex < 0)
                return null;

            string bindingTrackPath = trackPath.Substring(0, childTrackMarkerIndex);
            return _state._serializedObject.FindProperty(bindingTrackPath);
        }

        private bool TryGetRecordingClip(string trackPath, SerializedProperty trackProperty, double sequenceTime, out SerializedProperty clipProperty, out double localTime)
        {
            clipProperty = null;
            localTime = 0d;

            ISequenceTrackEditor trackEditor = SequenceTrackEditorRegistry.FindEditor(trackProperty);
            SerializedProperty clipsProperty = trackEditor != null ? trackEditor.GetClipsProperty(trackProperty) : null;
            if (clipsProperty == null || clipsProperty.isArray == false)
                return false;

            if (_state._selection.HasClipSelection && string.Equals(_state._selection._trackPath, trackPath, StringComparison.Ordinal))
            {
                int selectedClipIndex = _state._selection._clipIndex;
                if (TryGetRecordingClipAtIndex(clipsProperty, selectedClipIndex, sequenceTime, out clipProperty, out localTime))
                    return true;
            }

            for (int i = 0; i < clipsProperty.arraySize; i++)
            {
                if (TryGetRecordingClipAtIndex(clipsProperty, i, sequenceTime, out clipProperty, out localTime))
                    return true;
            }

            return false;
        }

        private static bool TryGetRecordingClipAtIndex(SerializedProperty clipsProperty, int clipIndex, double sequenceTime, out SerializedProperty clipProperty, out double localTime)
        {
            clipProperty = null;
            localTime = 0d;

            if (clipsProperty == null || clipsProperty.isArray == false)
                return false;
            if (clipIndex < 0 || clipIndex >= clipsProperty.arraySize)
                return false;

            SerializedProperty candidateClipProperty = clipsProperty.GetArrayElementAtIndex(clipIndex);
            if (candidateClipProperty == null)
                return false;

            float clipStartTime = GetFloatRelativePropertyValue(candidateClipProperty, "_startTime");
            float clipDuration = Mathf.Max(0f, GetFloatRelativePropertyValue(candidateClipProperty, "_duration"));
            float clipEndTime = clipStartTime + clipDuration;
            const double kTimeEpsilon = 0.0001d;
            if (sequenceTime + kTimeEpsilon < clipStartTime || sequenceTime - kTimeEpsilon > clipEndTime)
                return false;

            clipProperty = candidateClipProperty;
            localTime = Math.Max(0d, Math.Min(sequenceTime - clipStartTime, clipDuration));
            return true;
        }

        private static bool TryGetRecordedTransformTarget(UndoPropertyModification modification, out RecordedObjectChange recordedObjectChange)
        {
            recordedObjectChange = default;

            PropertyModification propertyModification = modification.currentValue;
            Transform targetTransform = propertyModification.target as Transform;
            if (targetTransform == null)
                return false;
            if (TryGetRecordedTransformChangeKind(propertyModification.propertyPath, out SequenceRecordableTransformChangeKind changeKind) == false)
                return false;

            GameObject modifiedObject = targetTransform.gameObject;
            if (modifiedObject == null)
                return false;

            recordedObjectChange = new RecordedObjectChange(modifiedObject, changeKind);
            return true;
        }

        private static bool TryGetRecordedTransformChangeKind(string propertyPath, out SequenceRecordableTransformChangeKind changeKind)
        {
            changeKind = SequenceRecordableTransformChangeKind.None;
            if (string.IsNullOrWhiteSpace(propertyPath))
                return false;

            if (propertyPath.StartsWith("m_LocalPosition", StringComparison.Ordinal))
            {
                changeKind = SequenceRecordableTransformChangeKind.Position;
                return true;
            }

            if (propertyPath.StartsWith("m_LocalRotation", StringComparison.Ordinal) ||
                propertyPath.StartsWith("m_LocalEulerAnglesHint", StringComparison.Ordinal))
            {
                changeKind = SequenceRecordableTransformChangeKind.Rotation;
                return true;
            }

            return false;
        }

        private static float GetFloatRelativePropertyValue(SerializedProperty property, string propertyName)
        {
            SerializedProperty relativeProperty = property != null ? property.FindPropertyRelative(propertyName) : null;
            return relativeProperty != null ? relativeProperty.floatValue : 0f;
        }

        private void ToggleTrackRecording(string trackPath)
        {
            if (string.IsNullOrWhiteSpace(trackPath))
                return;

            if (_armedRecordTrackPaths.Contains(trackPath))
                _armedRecordTrackPaths.Remove(trackPath);
            else
                _armedRecordTrackPaths.Add(trackPath);
        }

        private void ValidateArmedRecordTracks()
        {
            if (_armedRecordTrackPaths.Count == 0)
                return;

            List<string> invalidTrackPaths = null;
            foreach (string trackPath in _armedRecordTrackPaths)
            {
                if (TryGetRecordableTrackContext(trackPath, out _))
                    continue;

                if (invalidTrackPaths == null)
                    invalidTrackPaths = new List<string>();

                invalidTrackPaths.Add(trackPath);
            }

            RemoveArmedRecordTracks(invalidTrackPaths);
        }

        private void RemoveArmedRecordTracks(List<string> invalidTrackPaths)
        {
            if (invalidTrackPaths == null)
                return;

            for (int i = 0; i < invalidTrackPaths.Count; i++)
                _armedRecordTrackPaths.Remove(invalidTrackPaths[i]);
        }
    }
}