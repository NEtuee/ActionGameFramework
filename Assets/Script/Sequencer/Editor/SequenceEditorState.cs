using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using GameFramework.EditorTools;

namespace GameFramework.SequencerEditor
{
    public readonly struct SequenceEditorClipSelectionKey
    {
        public readonly string _trackPath;
        public readonly int _clipIndex;

        public SequenceEditorClipSelectionKey(string trackPath, int clipIndex)
        {
            _trackPath = trackPath;
            _clipIndex = clipIndex;
        }
    }

    public readonly struct SequenceEditorKeyframeSelectionKey
    {
        public readonly string _trackPath;
        public readonly int _clipIndex;
        public readonly SequenceClipKeyHandle _keyframeHandle;

        public SequenceEditorKeyframeSelectionKey(string trackPath, int clipIndex, SequenceClipKeyHandle keyframeHandle)
        {
            _trackPath = trackPath;
            _clipIndex = clipIndex;
            _keyframeHandle = keyframeHandle;
        }
    }

    public sealed class SequenceEditorSelection
    {
        public string _trackPath = string.Empty;
        public int _clipIndex = -1;
        public SequenceClipKeyHandle _keyframeHandle = default;
        private readonly List<SequenceEditorClipSelectionKey> _selectedClipKeys = new List<SequenceEditorClipSelectionKey>(8);
        private readonly List<SequenceEditorKeyframeSelectionKey> _selectedKeyframeKeys = new List<SequenceEditorKeyframeSelectionKey>(8);

        public bool HasTrackSelection => string.IsNullOrWhiteSpace(_trackPath) == false && _clipIndex < 0;
        public bool HasClipSelection => _selectedClipKeys.Count > 0;
        public bool HasMultipleClipSelection => _selectedClipKeys.Count > 1;
        public bool HasKeyframeSelection => _selectedKeyframeKeys.Count > 0;
        public bool HasMultipleKeyframeSelection => _selectedKeyframeKeys.Count > 1;
        public int SelectedClipCount => _selectedClipKeys.Count;
        public int SelectedKeyframeCount => _selectedKeyframeKeys.Count;
        public IReadOnlyList<SequenceEditorClipSelectionKey> SelectedClipKeys => _selectedClipKeys;
        public IReadOnlyList<SequenceEditorKeyframeSelectionKey> SelectedKeyframeKeys => _selectedKeyframeKeys;

        public void Clear()
        {
            _trackPath = string.Empty;
            _clipIndex = -1;
            _keyframeHandle = default;
            _selectedClipKeys.Clear();
            _selectedKeyframeKeys.Clear();
        }

        public void SelectTrack(string trackPath)
        {
            _trackPath = trackPath ?? string.Empty;
            _clipIndex = -1;
            _keyframeHandle = default;
            _selectedClipKeys.Clear();
            _selectedKeyframeKeys.Clear();
        }

        public void SelectClip(string trackPath, int clipIndex)
        {
            _trackPath = trackPath ?? string.Empty;
            _clipIndex = clipIndex;
            _keyframeHandle = default;
            _selectedClipKeys.Clear();
            _selectedKeyframeKeys.Clear();
            _selectedClipKeys.Add(new SequenceEditorClipSelectionKey(_trackPath, clipIndex));
        }

        public void SelectKeyframe(string trackPath, int clipIndex, SequenceClipKeyHandle keyframeHandle)
        {
            _trackPath = trackPath ?? string.Empty;
            _clipIndex = clipIndex;
            _keyframeHandle = keyframeHandle;
            _selectedClipKeys.Clear();
            _selectedKeyframeKeys.Clear();
            _selectedKeyframeKeys.Add(new SequenceEditorKeyframeSelectionKey(_trackPath, clipIndex, keyframeHandle));
        }

        public void SelectKeyframes(IReadOnlyList<SequenceEditorKeyframeSelectionKey> keyframeKeys)
        {
            _selectedClipKeys.Clear();
            _selectedKeyframeKeys.Clear();
            if (keyframeKeys == null || keyframeKeys.Count == 0)
            {
                _trackPath = string.Empty;
                _clipIndex = -1;
                _keyframeHandle = default;
                return;
            }

            for (int i = 0; i < keyframeKeys.Count; i++)
                _selectedKeyframeKeys.Add(keyframeKeys[i]);

            SequenceEditorKeyframeSelectionKey primaryKeyframeKey = keyframeKeys[keyframeKeys.Count - 1];
            _trackPath = primaryKeyframeKey._trackPath;
            _clipIndex = primaryKeyframeKey._clipIndex;
            _keyframeHandle = primaryKeyframeKey._keyframeHandle;
        }

        public void SelectClips(IReadOnlyList<SequenceEditorClipSelectionKey> clipKeys)
        {
            _keyframeHandle = default;
            _selectedClipKeys.Clear();
            _selectedKeyframeKeys.Clear();
            if (clipKeys == null || clipKeys.Count == 0)
            {
                _trackPath = string.Empty;
                _clipIndex = -1;
                return;
            }

            for (int i = 0; i < clipKeys.Count; i++)
                _selectedClipKeys.Add(clipKeys[i]);

            SequenceEditorClipSelectionKey primaryClipKey = clipKeys[clipKeys.Count - 1];
            _trackPath = primaryClipKey._trackPath;
            _clipIndex = primaryClipKey._clipIndex;
        }

        public bool ToggleClipSelection(string trackPath, int clipIndex)
        {
            _keyframeHandle = default;
            _selectedKeyframeKeys.Clear();
            SequenceEditorClipSelectionKey clipKey = new SequenceEditorClipSelectionKey(trackPath, clipIndex);
            int selectedIndex = _selectedClipKeys.IndexOf(clipKey);
            if (selectedIndex >= 0)
            {
                _selectedClipKeys.RemoveAt(selectedIndex);
                if (_selectedClipKeys.Count == 0)
                {
                    Clear();
                    return true;
                }

                if (string.Equals(_trackPath, trackPath, System.StringComparison.Ordinal) && _clipIndex == clipIndex)
                {
                    SequenceEditorClipSelectionKey nextSelectedClip = _selectedClipKeys[_selectedClipKeys.Count - 1];
                    _trackPath = nextSelectedClip._trackPath;
                    _clipIndex = nextSelectedClip._clipIndex;
                }

                return true;
            }

            _selectedClipKeys.Add(clipKey);
            _trackPath = trackPath ?? string.Empty;
            _clipIndex = clipIndex;
            return true;
        }

        public bool ToggleKeyframeSelection(string trackPath, int clipIndex, SequenceClipKeyHandle keyframeHandle)
        {
            _selectedClipKeys.Clear();
            SequenceEditorKeyframeSelectionKey keyframeKey = new SequenceEditorKeyframeSelectionKey(trackPath, clipIndex, keyframeHandle);
            int selectedIndex = _selectedKeyframeKeys.IndexOf(keyframeKey);
            if (selectedIndex >= 0)
            {
                _selectedKeyframeKeys.RemoveAt(selectedIndex);
                if (_selectedKeyframeKeys.Count == 0)
                {
                    Clear();
                    return true;
                }

                if (string.Equals(_trackPath, trackPath, System.StringComparison.Ordinal)
                    && _clipIndex == clipIndex
                    && IsSameKeyHandle(_keyframeHandle, keyframeHandle))
                {
                    SequenceEditorKeyframeSelectionKey nextSelectedKeyframe = _selectedKeyframeKeys[_selectedKeyframeKeys.Count - 1];
                    _trackPath = nextSelectedKeyframe._trackPath;
                    _clipIndex = nextSelectedKeyframe._clipIndex;
                    _keyframeHandle = nextSelectedKeyframe._keyframeHandle;
                }

                return true;
            }

            _selectedKeyframeKeys.Add(keyframeKey);
            _trackPath = trackPath ?? string.Empty;
            _clipIndex = clipIndex;
            _keyframeHandle = keyframeHandle;
            return true;
        }

        public void RemoveClipSelectionAt(int index)
        {
            if (index < 0 || index >= _selectedClipKeys.Count)
                return;

            _selectedClipKeys.RemoveAt(index);
            if (_selectedClipKeys.Count == 0)
                _keyframeHandle = default;
        }

        public void RemoveKeyframeSelectionAt(int index)
        {
            if (index < 0 || index >= _selectedKeyframeKeys.Count)
                return;

            _selectedKeyframeKeys.RemoveAt(index);
            if (_selectedKeyframeKeys.Count > 0)
            {
                SequenceEditorKeyframeSelectionKey primaryKeyframeKey = _selectedKeyframeKeys[_selectedKeyframeKeys.Count - 1];
                _trackPath = primaryKeyframeKey._trackPath;
                _clipIndex = primaryKeyframeKey._clipIndex;
                _keyframeHandle = primaryKeyframeKey._keyframeHandle;
                return;
            }

            _keyframeHandle = default;
        }

        public bool IsTrackSelected(string trackPath)
        {
            return string.Equals(_trackPath, trackPath, System.StringComparison.Ordinal) && _clipIndex < 0;
        }

        public bool IsClipSelected(string trackPath, int clipIndex)
        {
            if (HasSelectedKeyframeInClip(trackPath, clipIndex))
                return false;

            return _selectedClipKeys.Contains(new SequenceEditorClipSelectionKey(trackPath, clipIndex));
        }

        public bool IsKeyframeSelected(string trackPath, int clipIndex, SequenceClipKeyHandle keyframeHandle)
        {
            if (HasKeyframeSelection == false)
                return false;

            return _selectedKeyframeKeys.Contains(new SequenceEditorKeyframeSelectionKey(trackPath, clipIndex, keyframeHandle));
        }

        public bool HasSelectedKeyframeInClip(string trackPath, int clipIndex)
        {
            if (HasKeyframeSelection == false)
                return false;

            for (int i = 0; i < _selectedKeyframeKeys.Count; i++)
            {
                SequenceEditorKeyframeSelectionKey keyframeKey = _selectedKeyframeKeys[i];
                if (string.Equals(keyframeKey._trackPath, trackPath, System.StringComparison.Ordinal) && keyframeKey._clipIndex == clipIndex)
                    return true;
            }

            return false;
        }

        private static bool IsSameKeyHandle(SequenceClipKeyHandle left, SequenceClipKeyHandle right)
        {
            return string.Equals(left._keysPropertyPath, right._keysPropertyPath, System.StringComparison.Ordinal)
                && left._keyId == right._keyId
                && left._keyIndexHint == right._keyIndexHint;
        }
    }

    public sealed class SequenceEditorState
    {
        public const float kDefaultPixelsPerSecond = 100f;
        private const double kPreviewStartEpsilon = 0.000001d;

        public SequenceAsset _sequenceAsset = null;
        public SerializedObject _serializedObject = null;
        public readonly SequenceEditorSelection _selection = new SequenceEditorSelection();

        public Vector2 _trackListScroll = Vector2.zero;
        public Vector2 _timelineScroll = Vector2.zero;
        public float _pixelsPerSecond = kDefaultPixelsPerSecond;
        public double _previewTime = 0d;
        public bool _isPreviewPlaying = false;

        private readonly HashSet<string> _collapsedTrackPaths = new HashSet<string>();
        private SequencerPlayer _previewPlayer = null;
        private double _lastPreviewEditorTime = 0d;

        public double Duration => _sequenceAsset != null ? _sequenceAsset.GetDuration() : 0d;
        public bool CanStartPreview => _sequenceAsset != null && (_sequenceAsset._loop || _previewTime < (Duration - kPreviewStartEpsilon));

        public void SetSequence(SequenceAsset sequenceAsset)
        {
            if (_sequenceAsset == sequenceAsset)
                return;

            StopPreview();
            _sequenceAsset = sequenceAsset;
            _serializedObject = sequenceAsset != null ? new SerializedObject(sequenceAsset) : null;
            _selection.Clear();
            _previewTime = 0d;
            _timelineScroll = Vector2.zero;
            _trackListScroll = Vector2.zero;
            _collapsedTrackPaths.Clear();
        }

        public bool SelectTrack(string trackPath)
        {
            if (_selection.IsTrackSelected(trackPath))
                return false;

            _selection.SelectTrack(trackPath);
            return true;
        }

        public bool SelectClip(string trackPath, int clipIndex)
        {
            if (_selection.IsClipSelected(trackPath, clipIndex))
                return false;

            _selection.SelectClip(trackPath, clipIndex);
            return true;
        }

        public bool SelectKeyframe(string trackPath, int clipIndex, SequenceClipKeyHandle keyframeHandle)
        {
            if (_selection.IsKeyframeSelected(trackPath, clipIndex, keyframeHandle))
                return false;

            _selection.SelectKeyframe(trackPath, clipIndex, keyframeHandle);
            return true;
        }

        public bool SelectKeyframes(IReadOnlyList<SequenceEditorKeyframeSelectionKey> keyframeKeys)
        {
            if (keyframeKeys == null || keyframeKeys.Count == 0)
                return ClearSelection();

            if (HasSameKeyframeSelection(keyframeKeys))
                return false;

            _selection.SelectKeyframes(keyframeKeys);
            return true;
        }

        public bool ClearSelection()
        {
            if (_selection.HasTrackSelection == false && _selection.HasClipSelection == false && _selection.HasKeyframeSelection == false)
                return false;

            _selection.Clear();
            return true;
        }

        public bool SelectClips(IReadOnlyList<SequenceEditorClipSelectionKey> clipKeys)
        {
            if (clipKeys == null || clipKeys.Count == 0)
                return ClearSelection();

            if (HasSameClipSelection(clipKeys))
                return false;

            _selection.SelectClips(clipKeys);
            return true;
        }

        public void RefreshSerializedObject()
        {
            if (_serializedObject == null)
                return;

            _serializedObject.UpdateIfRequiredOrScript();
        }

        public bool ApplyModifiedProperties()
        {
            if (_serializedObject == null)
                return false;

            bool isModified = _serializedObject.ApplyModifiedProperties();
            if (isModified == false)
                return false;

            EditorUtility.SetDirty(_sequenceAsset);
            RefreshAfterSequenceDataChanged();
            return true;
        }

        public void HandleUndoRedoPerformed()
        {
            if (_sequenceAsset == null)
                return;

            _serializedObject = new SerializedObject(_sequenceAsset);
            RefreshAfterSequenceDataChanged();
        }

        public void SetPreviewTime(double time)
        {
            _previewTime = ClampTime(time);

            if (_sequenceAsset == null)
                return;

            SequencePreviewTransformGuard.BeginPreview(_sequenceAsset);

            EnsurePreviewPlayer();
            if (_previewPlayer == null)
                return;

            _previewPlayer.SetTime(_previewTime, false);
            SceneView.RepaintAll();
        }

        public void StartPreview()
        {
            if (!CanStartPreview)
                return;

            SequencePreviewTransformGuard.BeginPreview(_sequenceAsset);
            EnsurePreviewPlayer(true);
            _previewPlayer.RebuildAtTime(_previewTime);
            _previewPlayer.Play();
            _isPreviewPlaying = true;
            _lastPreviewEditorTime = EditorApplication.timeSinceStartup;
            SceneView.RepaintAll();
        }

        public void PausePreview()
        {
            _isPreviewPlaying = false;
            _previewPlayer?.Pause();
        }

        public void StopPreview()
        {
            _isPreviewPlaying = false;

            if (_previewPlayer != null)
                _previewPlayer.Stop();

            _previewTime = 0d;
            SequencePreviewTransformGuard.EndPreview(_sequenceAsset);
        }

        public bool UpdatePreview()
        {
            if (!_isPreviewPlaying || _sequenceAsset == null)
                return false;

            EnsurePreviewPlayer();

            double currentEditorTime = EditorApplication.timeSinceStartup;
            double deltaTime = currentEditorTime - _lastPreviewEditorTime;
            _lastPreviewEditorTime = currentEditorTime;

            if (deltaTime <= 0d)
                return false;

            _previewPlayer.OnUpdateFrame(deltaTime);
            _previewTime = _previewPlayer.CurrentTime;
            SceneView.RepaintAll();

            if (_previewPlayer.IsCompleted)
                _isPreviewPlaying = false;

            return true;
        }

        public SerializedProperty GetTracksProperty()
        {
            return _serializedObject != null ? _serializedObject.FindProperty("_tracks") : null;
        }

        public SerializedProperty GetTrackProperty(int trackIndex)
        {
            SerializedProperty tracksProperty = GetTracksProperty();
            if (tracksProperty == null)
                return null;
            if (trackIndex < 0 || trackIndex >= tracksProperty.arraySize)
                return null;

            return tracksProperty.GetArrayElementAtIndex(trackIndex);
        }

        public SerializedProperty GetTrackProperty(string trackPath)
        {
            if (_serializedObject == null || string.IsNullOrWhiteSpace(trackPath))
                return null;

            return _serializedObject.FindProperty(trackPath);
        }

        public bool IsTrackExpanded(string trackPath)
        {
            if (string.IsNullOrWhiteSpace(trackPath))
                return true;

            return _collapsedTrackPaths.Contains(trackPath) == false;
        }

        public void SetTrackExpanded(string trackPath, bool isExpanded)
        {
            if (string.IsNullOrWhiteSpace(trackPath))
                return;

            if (isExpanded)
                _collapsedTrackPaths.Remove(trackPath);
            else
                _collapsedTrackPaths.Add(trackPath);
        }

        public double ClampTime(double time)
        {
            double duration = Duration;
            if (duration <= 0d)
                return 0d;

            if (time < 0d)
                return 0d;
            if (time > duration)
                return duration;

            return time;
        }

        public void RefreshAfterSequenceDataChanged()
        {
            _previewTime = ClampTime(_previewTime);
            ValidateSelection();
            RebuildPreviewPlayer();
        }

        private void EnsurePreviewPlayer()
        {
            EnsurePreviewPlayer(false);
        }

        private void EnsurePreviewPlayer(bool forceRebuild)
        {
            if (_sequenceAsset == null)
            {
                _previewPlayer = null;
                return;
            }

            if (forceRebuild == false && _previewPlayer != null && _previewPlayer.SequenceAsset == _sequenceAsset)
                return;

            _previewPlayer = new SequencerPlayer(_sequenceAsset, BuildPreviewPlaybackRequest());
        }

        private void RebuildPreviewPlayer()
        {
            if (_sequenceAsset == null)
            {
                _previewPlayer = null;
                _isPreviewPlaying = false;
                return;
            }

            bool wasPreviewPlaying = _isPreviewPlaying;
            _previewPlayer = new SequencerPlayer(_sequenceAsset, BuildPreviewPlaybackRequest());
            _previewPlayer.RebuildAtTime(_previewTime, wasPreviewPlaying);

            if (wasPreviewPlaying)
            {
                _previewPlayer.Play();
                _lastPreviewEditorTime = EditorApplication.timeSinceStartup;
            }
        }

        private void ValidateSelection()
        {
            SerializedProperty tracksProperty = GetTracksProperty();
            if (tracksProperty == null || tracksProperty.arraySize == 0)
            {
                _selection.Clear();
                return;
            }

            if (string.IsNullOrWhiteSpace(_selection._trackPath) || GetTrackProperty(_selection._trackPath) == null)
            {
                _selection.Clear();
                return;
            }

            if (_selection.HasKeyframeSelection)
            {
                ValidateKeyframeSelection();
                return;
            }

            if (_selection.HasClipSelection == false)
                return;

            for (int i = _selection.SelectedClipKeys.Count - 1; i >= 0; i--)
            {
                SequenceEditorClipSelectionKey clipKey = _selection.SelectedClipKeys[i];
                if (IsValidClipSelection(clipKey._trackPath, clipKey._clipIndex))
                    continue;

                _selection.RemoveClipSelectionAt(i);
            }

            if (_selection.HasClipSelection == false)
            {
                _selection.SelectTrack(_selection._trackPath);
                return;
            }

            if (_selection.IsClipSelected(_selection._trackPath, _selection._clipIndex))
                return;

            SequenceEditorClipSelectionKey primaryClipKey = _selection.SelectedClipKeys[_selection.SelectedClipKeys.Count - 1];
            _selection._trackPath = primaryClipKey._trackPath;
            _selection._clipIndex = primaryClipKey._clipIndex;
        }

        private void ValidateKeyframeSelection()
        {
            for (int i = _selection.SelectedKeyframeKeys.Count - 1; i >= 0; i--)
            {
                SequenceEditorKeyframeSelectionKey keyframeKey = _selection.SelectedKeyframeKeys[i];
                if (IsValidKeyframeSelection(keyframeKey) )
                    continue;

                _selection.RemoveKeyframeSelectionAt(i);
            }

            if (_selection.HasKeyframeSelection == false)
            {
                _selection.SelectTrack(_selection._trackPath);
                return;
            }

            SequenceEditorKeyframeSelectionKey primaryKeyframeKey = _selection.SelectedKeyframeKeys[_selection.SelectedKeyframeKeys.Count - 1];
            _selection._trackPath = primaryKeyframeKey._trackPath;
            _selection._clipIndex = primaryKeyframeKey._clipIndex;
            _selection._keyframeHandle = primaryKeyframeKey._keyframeHandle;
        }

        private bool IsValidClipSelection(string trackPath, int clipIndex)
        {
            if (string.IsNullOrWhiteSpace(trackPath))
                return false;

            SerializedProperty trackProperty = GetTrackProperty(trackPath);
            ISequenceTrackEditor trackEditor = SequenceTrackEditorRegistry.FindEditor(trackProperty);
            SerializedProperty clipsProperty = trackEditor != null ? trackEditor.GetClipsProperty(trackProperty) : null;
            if (clipsProperty == null)
                return false;

            return clipIndex >= 0 && clipIndex < clipsProperty.arraySize;
        }

        private bool IsValidKeyframeSelection(SequenceEditorKeyframeSelectionKey keyframeKey)
        {
            SerializedProperty clipProperty = GetClipProperty(keyframeKey._trackPath, keyframeKey._clipIndex, out ISequenceTrackEditor trackEditor);
            if (clipProperty == null || trackEditor is ISequenceClipKeyEditor keyEditor == false)
                return false;

            return keyEditor.ContainsKeyframe(clipProperty, keyframeKey._keyframeHandle);
        }

        private bool HasSameClipSelection(IReadOnlyList<SequenceEditorClipSelectionKey> clipKeys)
        {
            if (_selection.SelectedClipCount != clipKeys.Count)
                return false;

            for (int i = 0; i < clipKeys.Count; i++)
            {
                if (_selection.SelectedClipKeys[i].Equals(clipKeys[i]) == false)
                    return false;
            }

            return true;
        }

        private bool HasSameKeyframeSelection(IReadOnlyList<SequenceEditorKeyframeSelectionKey> keyframeKeys)
        {
            if (_selection.SelectedKeyframeCount != keyframeKeys.Count)
                return false;

            for (int i = 0; i < keyframeKeys.Count; i++)
            {
                if (_selection.SelectedKeyframeKeys[i].Equals(keyframeKeys[i]) == false)
                    return false;
            }

            return true;
        }

        private SerializedProperty GetClipProperty(string trackPath, int clipIndex, out ISequenceTrackEditor trackEditor)
        {
            trackEditor = null;
            SerializedProperty trackProperty = GetTrackProperty(trackPath);
            if (trackProperty == null)
                return null;

            trackEditor = SequenceTrackEditorRegistry.FindEditor(trackProperty);
            if (trackEditor == null)
                return null;

            SerializedProperty clipsProperty = trackEditor.GetClipsProperty(trackProperty);
            if (clipsProperty == null || clipIndex < 0 || clipIndex >= clipsProperty.arraySize)
                return null;

            return clipsProperty.GetArrayElementAtIndex(clipIndex);
        }

        private SequencePlaybackRequest BuildPreviewPlaybackRequest()
        {
            if (_sequenceAsset == null)
                return SequencePlaybackRequest.CreateGlobal(ignoreStateTrackHold: true);

            SequenceBindingSet sequenceBindings = BuildPreviewSequenceBindings();

            if (_sequenceAsset._sequenceType != SequenceType.Room)
                return SequencePlaybackRequest.CreateGlobal(globalBindings: sequenceBindings, loop: _sequenceAsset._loop, ignoreStateTrackHold: true);

            GameObject roomRoot = GetPreviewRoomRoot();
            if (roomRoot == null)
                return SequencePlaybackRequest.CreateGlobal(globalBindings: sequenceBindings, loop: _sequenceAsset._loop, ignoreStateTrackHold: true);

            SequenceBindingSet roomBindings = new SequenceBindingSet();
            roomBindings.SetBinding(SequenceBindingKeys.kRoomRoot, roomRoot);

            RoomData roomData = FindPreviewRoomData();
            if (roomData != null)
                roomBindings.SetBinding(SequenceBindingKeys.kRoomData, roomData);

            SequenceBindingSource bindingSource = roomRoot.GetComponentInChildren<SequenceBindingSource>(true);
            bindingSource?.BuildBindingSet(roomBindings);
            if (sequenceBindings != null)
                sequenceBindings.CopyTo(roomBindings);

            object roomContext = (object)roomData ?? roomRoot;
            return SequencePlaybackRequest.CreateRoom(_sequenceAsset._roomId, roomContext, roomBindings: roomBindings, loop: _sequenceAsset._loop, ignoreStateTrackHold: true);
        }

        private SequenceBindingSet BuildPreviewSequenceBindings()
        {
            if (_sequenceAsset == null)
                return null;
            if (SequenceStageContext.IsActive == false)
                return null;

            SequenceSceneEditor currentStage = SequenceStageContext.CurrentStage;
            if (currentStage == null || currentStage.SequenceAsset != _sequenceAsset)
                return null;

            GameObject sequenceRoot = currentStage.OwnedPrefabInstance;
            if (sequenceRoot == null)
                return null;

            SequenceBindingSource bindingSource = sequenceRoot.GetComponentInChildren<SequenceBindingSource>(true);
            SequenceBindingSet bindings = bindingSource != null ? bindingSource.BuildBindingSet() : new SequenceBindingSet();
            CharacterSpawnBindingEditorUtility.AppendPreviewBindings(_sequenceAsset, bindings);
            return bindings;
        }

        private GameObject GetPreviewRoomRoot()
        {
            if (_sequenceAsset == null)
                return null;
            if (WorldMapStageContext.IsActive == false)
                return null;

            WorldMapSceneEditor currentStage = WorldMapStageContext.CurrentStage;
            if (currentStage == null)
                return null;

            return currentStage.GetLoadedRoomInstance(_sequenceAsset._roomId);
        }

        private RoomData FindPreviewRoomData()
        {
            if (_sequenceAsset == null || _sequenceAsset._worldMapData == null)
                return null;

            RoomData[] rooms = _sequenceAsset._worldMapData._rooms;
            if (rooms == null || rooms.Length == 0)
                return null;

            for (int i = 0; i < rooms.Length; i++)
            {
                RoomData room = rooms[i];
                if (room == null)
                    continue;
                if (room._roomId != _sequenceAsset._roomId)
                    continue;

                return room;
            }

            return null;
        }
    }
}