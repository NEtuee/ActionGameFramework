using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.EditorTools;
using UnityEngine;
using GameFramework.EditorTools;

namespace GameFramework.SequencerEditor
{
    public sealed partial class SequenceEditorWindow : EditorWindow
    {
        private const float kToolbarHeight = 26f;
        private const float kTrackListWidth = 260f;
        private const float kDetailsWidth = 320f;
        private const float kTimelineRulerHeight = 24f;
        private const float kTrackHeight = 32f;
        private const float kMinClipDuration = 0.05f;
        private const float kMinSequenceLength = 0.1f;
        private const float kClipSnapThresholdPixels = 9f;
        private const float kMinPixelsPerSecond = 1f;
        private const float kMaxPixelsPerSecond = 320f;
        private const float kResizeHandleWidth = 6f;
        private const float kSequenceEndHandleWidth = 6f;
        private const float kSequenceEndHandleHeight = 7f;
        private const float kTrackRecordButtonWidth = 18f;
        private static readonly string[] kSnapModeLabels = { "Time", "Clip" };

        private static readonly EditorShortcut[] kEditorShortcuts =
        {
            new EditorShortcut(KeyCode.S, EventModifiers.Control, ShortcutPanelScope.Any, true, SaveCurrentSequence),
            new EditorShortcut(KeyCode.C, EventModifiers.Control, ShortcutPanelScope.TrackList | ShortcutPanelScope.Timeline, false, CopyCurrentSelection),
            new EditorShortcut(KeyCode.V, EventModifiers.Control, ShortcutPanelScope.TrackList | ShortcutPanelScope.Timeline, false, PasteCurrentClipboard),
            new EditorShortcut(KeyCode.Z, EventModifiers.Control, ShortcutPanelScope.Any, false, PerformUndo),
            new EditorShortcut(KeyCode.Z, EventModifiers.Control | EventModifiers.Shift, ShortcutPanelScope.Any, false, PerformRedo),
            new EditorShortcut(KeyCode.Space, EventModifiers.None, ShortcutPanelScope.Any, false, TogglePreviewPlayPause),
            new EditorShortcut(KeyCode.UpArrow, EventModifiers.None, ShortcutPanelScope.Any, false, MovePlayheadToStart),
            new EditorShortcut(KeyCode.Delete, EventModifiers.None, ShortcutPanelScope.TrackList | ShortcutPanelScope.Timeline, false, DeleteCurrentSelection),
            new EditorShortcut(KeyCode.Backspace, EventModifiers.None, ShortcutPanelScope.TrackList | ShortcutPanelScope.Timeline, false, DeleteCurrentSelection),
        };

        private readonly SequenceEditorState _state = new SequenceEditorState();
        private readonly List<VisibleTrackRowInfo> _visibleTrackRowBuffer = new List<VisibleTrackRowInfo>(64);
        private readonly List<ClipDrawInfo> _clipDrawInfoBuffer = new List<ClipDrawInfo>(32);
        private readonly List<Rect> _clipOverlapRectBuffer = new List<Rect>(32);
        private readonly List<Vector2> _overlapIntervalBuffer = new List<Vector2>(8);
        private readonly List<ClipDragInfo> _selectedClipDragInfoBuffer = new List<ClipDragInfo>(8);
        private readonly List<SequenceEditorClipSelectionKey> _boxSelectionClipKeyBuffer = new List<SequenceEditorClipSelectionKey>(16);
        private readonly List<SequenceEditorKeyframeSelectionKey> _boxSelectionKeyframeKeyBuffer = new List<SequenceEditorKeyframeSelectionKey>(32);
        private readonly List<SequenceClipKeyHandle> _selectedClipKeyHandleBuffer = new List<SequenceClipKeyHandle>(16);
        private readonly List<KeyframeDragInfo> _selectedKeyframeDragInfoBuffer = new List<KeyframeDragInfo>(16);
        private EditorPanelFocus _focusedPanel = EditorPanelFocus.None;

        private DragMode _dragMode = DragMode.None;
        private int _dragTrackIndex = -1;
        private int _dragClipIndex = -1;
        private Vector2 _dragMouseDownPosition = Vector2.zero;
        private Vector2 _dragStartScrollPosition = Vector2.zero;
        private Vector2 _boxSelectionStartContentPosition = Vector2.zero;
        private Vector2 _boxSelectionCurrentContentPosition = Vector2.zero;
        private string _dragTrackPath = string.Empty;
        private string _trackReorderCollectionPath = string.Empty;
        private int _trackReorderInsertIndex = -1;
        private float _trackReorderGuideContentY = -1f;
        private SequenceClipKeyHandle _dragKeyframeHandle = default;
        private string _dragKeyTrackPath = string.Empty;
        private double _dragStartTime = 0d;
        private double _dragStartDuration = 0d;
        private double _dragStartSequenceLength = 0d;
        private double _dragMouseDownTime = 0d;
        private double _snapGuideTime = -1d;
        private bool _enableSnap = true;
        private SnapMode _snapMode = SnapMode.TimeStep;
        private ClipboardContentKind _clipboardContentKind = ClipboardContentKind.None;
        private SequenceClipClipboard _clipClipboard = null;
        private SequenceKeyframeClipboard _keyframeClipboard = null;
        private readonly HashSet<string> _armedRecordTrackPaths = new HashSet<string>(StringComparer.Ordinal);
        private int _activeUndoGroup = -1;
        private bool _isApplyingRecordedTrackChanges = false;
        private bool _pendingWorldMapSync = false;
        private bool _hasQueuedSequenceChange = false;
        private SequenceAsset _queuedSequenceAsset = null;

        private enum DragMode
        {
            None,
            PanTimeline,
            ScrubTime,
            ResizeSequenceEnd,
            MoveTrack,
            MoveClip,
            MoveKeyframe,
            ResizeClipLeft,
            ResizeClipRight,
            BoxSelect,
        }

        private enum SnapMode
        {
            TimeStep,
            Clip,
        }

        private enum EditorPanelFocus
        {
            None,
            Toolbar,
            TrackList,
            Timeline,
            Details,
        }

        private enum BindingTrackValidationState
        {
            Unknown,
            Valid,
            Missing,
        }

        private readonly struct TimelineViewContext
        {
            public readonly Rect _headerRect;
            public readonly Rect _headerViewportRect;
            public readonly Rect _bodyRect;
            public readonly Rect _bodyViewportRect;
            public readonly Vector2 _scrollPosition;
            public readonly float _contentWidth;
            public readonly float _contentHeight;
            public readonly Vector2 _mousePosition;

            public TimelineViewContext(Rect headerRect, Rect headerViewportRect, Rect bodyRect, Rect bodyViewportRect, Vector2 scrollPosition, float contentWidth, float contentHeight, Vector2 mousePosition)
            {
                _headerRect = headerRect;
                _headerViewportRect = headerViewportRect;
                _bodyRect = bodyRect;
                _bodyViewportRect = bodyViewportRect;
                _scrollPosition = scrollPosition;
                _contentWidth = contentWidth;
                _contentHeight = contentHeight;
                _mousePosition = mousePosition;
            }

            public bool IsMouseInHeaderViewport => _headerViewportRect.Contains(_mousePosition);
            public bool IsMouseInBodyViewport => _bodyViewportRect.Contains(_mousePosition);

            public Vector2 GetBodyContentMousePosition()
            {
                return _mousePosition - new Vector2(_bodyRect.x, _bodyRect.y) + _scrollPosition;
            }
        }

        internal static void RepaintEditingSequenceWindows(SequenceAsset sequenceAsset)
        {
            if (sequenceAsset == null)
                return;

            SequenceEditorWindow[] windows = Resources.FindObjectsOfTypeAll<SequenceEditorWindow>();
            for (int i = 0; i < windows.Length; i++)
            {
                SequenceEditorWindow window = windows[i];
                if (window == null)
                    continue;
                if (window._state == null || window._state._sequenceAsset != sequenceAsset)
                    continue;

                window.Repaint();
            }
        }

        internal static void RefreshPausedPreviewWindows(SequenceAsset sequenceAsset)
        {
            if (sequenceAsset == null)
                return;
            if (SequencePreviewTransformGuard.IsActive(sequenceAsset) == false)
                return;

            SequenceEditorWindow[] windows = Resources.FindObjectsOfTypeAll<SequenceEditorWindow>();
            for (int i = 0; i < windows.Length; i++)
            {
                SequenceEditorWindow window = windows[i];
                if (window == null)
                    continue;
                if (window._state == null || window._state._sequenceAsset != sequenceAsset)
                    continue;
                if (window._state._isPreviewPlaying)
                    continue;

                window._state.SetPreviewTime(window._state._previewTime);
                window.Repaint();
            }
        }

        private readonly struct ClipDrawInfo
        {
            public readonly SerializedProperty _trackProperty;
            public readonly SerializedProperty _clipProperty;
            public readonly Rect _clipRect;
            public readonly string _trackPath;
            public readonly int _rowIndex;
            public readonly int _clipIndex;
            public readonly bool _isClipSelected;
            public readonly SequenceClipKeyHandle _selectedKeyframeHandle;
            public readonly int _overlapStartIndex;
            public readonly int _overlapCount;

            public ClipDrawInfo(SerializedProperty trackProperty, SerializedProperty clipProperty, Rect clipRect, string trackPath, int rowIndex, int clipIndex, bool isClipSelected, SequenceClipKeyHandle selectedKeyframeHandle, int overlapStartIndex, int overlapCount)
            {
                _trackProperty = trackProperty;
                _clipProperty = clipProperty;
                _clipRect = clipRect;
                _trackPath = trackPath;
                _rowIndex = rowIndex;
                _clipIndex = clipIndex;
                _isClipSelected = isClipSelected;
                _selectedKeyframeHandle = selectedKeyframeHandle;
                _overlapStartIndex = overlapStartIndex;
                _overlapCount = overlapCount;
            }

            public bool HasOverlap => _overlapCount > 0;
        }

        private readonly struct ClipDragInfo
        {
            public readonly string _trackPath;
            public readonly int _clipIndex;
            public readonly double _startTime;
            public readonly double _duration;

            public ClipDragInfo(string trackPath, int clipIndex, double startTime, double duration)
            {
                _trackPath = trackPath;
                _clipIndex = clipIndex;
                _startTime = startTime;
                _duration = duration;
            }
        }

        private readonly struct KeyframeDragInfo
        {
            public readonly string _trackPath;
            public readonly int _clipIndex;
            public readonly SequenceClipKeyHandle _keyHandle;
            public readonly double _localTime;
            public readonly double _clipDuration;

            public KeyframeDragInfo(string trackPath, int clipIndex, SequenceClipKeyHandle keyHandle, double localTime, double clipDuration)
            {
                _trackPath = trackPath;
                _clipIndex = clipIndex;
                _keyHandle = keyHandle;
                _localTime = localTime;
                _clipDuration = clipDuration;
            }
        }

        private readonly struct VisibleTrackRowInfo
        {
            public readonly string _trackPath;
            public readonly SerializedProperty _trackProperty;
            public readonly int _rowIndex;
            public readonly float _contentY;
            public readonly float _rowHeight;
            public readonly int _depth;
            public readonly bool _hasChildren;
            public readonly bool _isExpanded;

            public VisibleTrackRowInfo(string trackPath, SerializedProperty trackProperty, int rowIndex, float contentY, float rowHeight, int depth, bool hasChildren, bool isExpanded)
            {
                _trackPath = trackPath;
                _trackProperty = trackProperty;
                _rowIndex = rowIndex;
                _contentY = contentY;
                _rowHeight = rowHeight;
                _depth = depth;
                _hasChildren = hasChildren;
                _isExpanded = isExpanded;
            }
        }

        [Flags]
        private enum ShortcutPanelScope
        {
            None = 0,
            Toolbar = 1 << 0,
            TrackList = 1 << 1,
            Timeline = 1 << 2,
            Details = 1 << 3,
            Any = Toolbar | TrackList | Timeline | Details,
        }

        private readonly struct EditorShortcut
        {
            public readonly KeyCode _keyCode;
            public readonly EventModifiers _modifiers;
            public readonly ShortcutPanelScope _panelScope;
            public readonly bool _allowWhenEditingTextField;
            public readonly Action<SequenceEditorWindow> _execute;

            public EditorShortcut(KeyCode keyCode, EventModifiers modifiers, ShortcutPanelScope panelScope, bool allowWhenEditingTextField, Action<SequenceEditorWindow> execute)
            {
                _keyCode = keyCode;
                _modifiers = modifiers;
                _panelScope = panelScope;
                _allowWhenEditingTextField = allowWhenEditingTextField;
                _execute = execute;
            }

            public bool IsMatch(Event currentEvent, ShortcutPanelScope currentPanelScope)
            {
                if (currentEvent.type != EventType.KeyDown)
                    return false;
                if (currentEvent.keyCode != _keyCode)
                    return false;
                if ((_panelScope & currentPanelScope) == 0)
                    return false;
                if (_allowWhenEditingTextField == false && EditorGUIUtility.editingTextField)
                    return false;

                EventModifiers relevantModifiers = currentEvent.modifiers & (EventModifiers.Control | EventModifiers.Shift | EventModifiers.Alt | EventModifiers.Command);
                return relevantModifiers == _modifiers;
            }

            public void Execute(SequenceEditorWindow window)
            {
                _execute?.Invoke(window);
            }
        }

        [MenuItem("Window/GameFramework/Sequence Editor")]
        public static void OpenWindow()
        {
            OpenWindow(null);
        }

        public static void OpenWindow(SequenceAsset sequenceAsset)
        {
            SequenceEditorWindow window = GetWindow<SequenceEditorWindow>();
            window.titleContent = new GUIContent("Sequence Editor");
            window.minSize = new Vector2(1080f, 220f);
            window.Show();
            if (sequenceAsset != null)
            {
                window.SetCurrentSequence(sequenceAsset);
                if (AssetDatabase.Contains(sequenceAsset))
                    Selection.activeObject = sequenceAsset;
            }
        }

        internal static bool IsEditingSequence(SequenceAsset sequenceAsset)
        {
            if (sequenceAsset == null)
                return false;

            SequenceEditorWindow[] windows = Resources.FindObjectsOfTypeAll<SequenceEditorWindow>();
            for (int i = 0; i < windows.Length; i++)
            {
                SequenceEditorWindow window = windows[i];
                if (window == null)
                    continue;
                if (window._state._sequenceAsset == sequenceAsset)
                    return true;
            }

            return false;
        }

        private void OnEnable()
        {
            EditorApplication.update += OnEditorUpdate;
            Undo.postprocessModifications += OnPostprocessRecordableObjectModifications;
            Undo.undoRedoPerformed += OnUndoRedoPerformed;
            SequenceStageContext.OwnedObjectCreated += OnSequenceOwnedObjectCreated;

            if (Selection.activeObject is SequenceAsset sequenceAsset)
                SetCurrentSequence(sequenceAsset);
        }

        private void OnDisable()
        {
            EditorApplication.update -= OnEditorUpdate;
            Undo.postprocessModifications -= OnPostprocessRecordableObjectModifications;
            Undo.undoRedoPerformed -= OnUndoRedoPerformed;
            SequenceStageContext.OwnedObjectCreated -= OnSequenceOwnedObjectCreated;
            _state.StopPreview();
            SequenceStageContext.Close();
            WorldMapToolContext.UnlockSelection();
        }

        private void OnSelectionChange()
        {
            if (Selection.activeObject is SequenceAsset sequenceAsset)
            {
                SetCurrentSequence(sequenceAsset);
                Repaint();
            }
        }

        private void OnEditorUpdate()
        {
            if (_state.UpdatePreview())
                Repaint();
        }

        private void OnUndoRedoPerformed()
        {
            ReleaseDetailPanelFocus();
            ResetDragState();
            _state.HandleUndoRedoPerformed();
            ValidateArmedRecordTracks();
            UpdateWorldMapSelectionLock();
            SyncWorldMapEditorWithCurrentSequence();
            Repaint();
        }

        private void OnSequenceOwnedObjectCreated(GameObject targetObject)
        {
            if (targetObject == null)
                return;
            if (_state._sequenceAsset == null)
                return;

            SequenceSceneEditor currentStage = SequenceStageContext.CurrentStage;
            if (currentStage == null || currentStage.SequenceAsset != _state._sequenceAsset)
                return;

            CreateBindingTrackFromDroppedObject(targetObject, true);
        }

        private void OnGUI()
        {
            Rect toolbarRect = new Rect(0f, 0f, position.width, kToolbarHeight);
            DrawToolbar();
            if (ApplyQueuedSequenceChange())
                return;

            Rect contentRect = new Rect(0f, kToolbarHeight, position.width, position.height - kToolbarHeight);
            if (_state._sequenceAsset == null)
            {
                UpdateFocusedPanel(toolbarRect, Rect.zero, Rect.zero, Rect.zero);
                HandleEditorShortcuts();
                DrawEmptyState(contentRect);
                return;
            }

            _state.RefreshSerializedObject();

            Rect trackListRect = new Rect(contentRect.x, contentRect.y, kTrackListWidth, contentRect.height);
            Rect detailsRect = new Rect(contentRect.xMax - kDetailsWidth, contentRect.y, kDetailsWidth, contentRect.height);
            Rect timelineRect = new Rect(trackListRect.xMax, contentRect.y, contentRect.width - kTrackListWidth - kDetailsWidth, contentRect.height);

            UpdateFocusedPanel(toolbarRect, trackListRect, timelineRect, detailsRect);
            HandleEditorShortcuts();

            DrawTrackListPanel(trackListRect);
            DrawTimelinePanel(timelineRect);
            DrawDetailsPanel(detailsRect);
            DrawPanelSeparators(contentRect, trackListRect, detailsRect);

            if (_state.ApplyModifiedProperties())
            {
                UpdateWorldMapSelectionLock();

                if (_pendingWorldMapSync)
                    SyncWorldMapEditorWithCurrentSequence();

                Repaint();
            }
        }

        private void SetCurrentSequence(SequenceAsset sequenceAsset)
        {
            ClearEditorUiFocus();

            SequenceAsset previousSequenceAsset = _state._sequenceAsset;
            SequenceCompanionPrefabUtility.EnsureCompanionPrefab(sequenceAsset);
            SequenceStageContext.Open(sequenceAsset);
            _state.SetSequence(sequenceAsset);
            if (ReferenceEquals(previousSequenceAsset, sequenceAsset) == false)
                _armedRecordTrackPaths.Clear();

            UpdateWorldMapSelectionLock();
            SyncWorldMapEditorWithCurrentSequence();
        }

        private void QueueSequenceChange(SequenceAsset sequenceAsset)
        {
            _queuedSequenceAsset = sequenceAsset;
            _hasQueuedSequenceChange = true;
        }

        private bool ApplyQueuedSequenceChange()
        {
            if (_hasQueuedSequenceChange == false)
                return false;

            SequenceAsset sequenceAsset = _queuedSequenceAsset;
            _queuedSequenceAsset = null;
            _hasQueuedSequenceChange = false;

            SetCurrentSequence(sequenceAsset);
            Repaint();
            GUIUtility.ExitGUI();
            return true;
        }

        private void ClearEditorUiFocus()
        {
            ReleaseDetailPanelFocus();
            _focusedPanel = EditorPanelFocus.None;
        }

        private void RequestWorldMapSync()
        {
            _pendingWorldMapSync = true;
        }

        private void SyncWorldMapEditorWithCurrentSequence()
        {
            _pendingWorldMapSync = false;

            SequenceAsset sequenceAsset = _state._sequenceAsset;
            if (sequenceAsset == null)
                return;
            if (sequenceAsset._sequenceType != SequenceType.Room)
                return;
            if (sequenceAsset._worldMapData == null)
                return;

            WorldMapStageContext.Open(sequenceAsset._worldMapData);
            SequenceStageContext.RestoreEditSceneAsActive();

            int roomIndex = FindRoomIndex(sequenceAsset._worldMapData, sequenceAsset._roomId);
            if (roomIndex >= 0)
                WorldMapToolContext.SelectedRoomIndex = roomIndex;
        }

        private void UpdateWorldMapSelectionLock()
        {
            SequenceAsset sequenceAsset = _state._sequenceAsset;
            if (sequenceAsset != null &&
                sequenceAsset._sequenceType == SequenceType.Room &&
                sequenceAsset._worldMapData != null)
            {
                int roomIndex = FindRoomIndex(sequenceAsset._worldMapData, sequenceAsset._roomId);
                if (roomIndex >= 0)
                {
                    WorldMapToolContext.LockSelection(sequenceAsset._worldMapData, sequenceAsset._roomId);
                    return;
                }
            }

            WorldMapToolContext.UnlockSelection();
        }

        private void SyncHierarchySelectionForSelectedTrack()
        {
            if (_state._selection.HasTrackSelection == false)
                return;

            SerializedProperty trackProperty = _state.GetTrackProperty(_state._selection._trackPath);
            if (trackProperty == null)
                return;

            SequenceBindingTrackBase bindingTrack = trackProperty.managedReferenceValue as SequenceBindingTrackBase;
            if (bindingTrack == null)
                return;

            if (ToolManager.activeToolType == typeof(WorldMapBoundsTool))
                return;

            GameObject boundObject = ResolveBoundGameObject(bindingTrack);
            if (boundObject == null)
                return;
            if (boundObject.scene != WorldMapStageContext.EditScene && boundObject.scene != SequenceStageContext.EditScene)
                return;

            Selection.activeGameObject = boundObject;
            EditorGUIUtility.PingObject(boundObject);
        }

        private GameObject ResolveBoundGameObject(SequenceBindingTrackBase bindingTrack)
        {
            if (bindingTrack == null)
                return null;

            string bindingKey = string.IsNullOrWhiteSpace(bindingTrack._bindingKey) == false
                ? bindingTrack._bindingKey
                : bindingTrack._bindingId;
            if (string.IsNullOrWhiteSpace(bindingKey))
                return null;

            GameObject boundObject = FindBoundGameObject(bindingKey);
            if (boundObject != null)
                return boundObject;

            return CharacterSpawnBindingEditorUtility.TryResolvePreviewGameObject(_state._sequenceAsset, bindingTrack._bindingId, bindingKey, out GameObject previewObject)
                ? previewObject
                : null;
        }

        private BindingTrackValidationState GetBindingTrackValidationState(SerializedProperty trackProperty)
        {
            SequenceBindingTrackBase bindingTrack = trackProperty != null ? trackProperty.managedReferenceValue as SequenceBindingTrackBase : null;
            if (bindingTrack == null)
                return BindingTrackValidationState.Unknown;

            SequenceAsset sequenceAsset = _state._sequenceAsset;
            if (sequenceAsset == null)
                return BindingTrackValidationState.Unknown;

            string bindingKey = string.IsNullOrWhiteSpace(bindingTrack._bindingKey) == false
                ? bindingTrack._bindingKey
                : bindingTrack._bindingId;
            if (string.IsNullOrWhiteSpace(bindingKey))
                return BindingTrackValidationState.Missing;

            BindingTrackValidationState validationState = ValidateBindingKey(bindingKey);
            if (validationState == BindingTrackValidationState.Valid)
                return validationState;

            return CharacterSpawnBindingEditorUtility.TryResolvePreviewGameObject(sequenceAsset, bindingTrack._bindingId, bindingKey, out GameObject previewObject) && previewObject != null
                ? BindingTrackValidationState.Valid
                : validationState;
        }

        private BindingTrackValidationState ValidateBindingKey(string bindingKey)
        {
            if (string.IsNullOrWhiteSpace(bindingKey))
                return BindingTrackValidationState.Missing;

            if (TryFindBoundGameObject(GetCurrentEditedRoomBindingSourceFromWindow(), bindingKey, out GameObject roomBoundObject))
            {
                GameObject roomRoot = GetCurrentEditedRoomRootFromWindow();
                if (roomRoot == null)
                    return BindingTrackValidationState.Missing;
                if (roomBoundObject == null)
                    return BindingTrackValidationState.Missing;
                if (roomBoundObject.scene != WorldMapStageContext.EditScene)
                    return BindingTrackValidationState.Missing;
                if (roomBoundObject != roomRoot && roomBoundObject.transform.IsChildOf(roomRoot.transform) == false)
                    return BindingTrackValidationState.Missing;

                return BindingTrackValidationState.Valid;
            }

            if (TryFindBoundGameObject(GetCurrentEditedSequenceBindingSourceFromWindow(), bindingKey, out GameObject sequenceBoundObject))
            {
                GameObject sequenceRoot = GetCurrentEditedSequenceRootFromWindow();
                if (sequenceRoot == null)
                    return BindingTrackValidationState.Missing;
                if (sequenceBoundObject == null)
                    return BindingTrackValidationState.Missing;
                if (sequenceBoundObject.scene != SequenceStageContext.EditScene)
                    return BindingTrackValidationState.Missing;
                if (sequenceBoundObject != sequenceRoot && sequenceBoundObject.transform.IsChildOf(sequenceRoot.transform) == false)
                    return BindingTrackValidationState.Missing;

                return BindingTrackValidationState.Valid;
            }

            return BindingTrackValidationState.Missing;
        }

        private GameObject FindBoundGameObject(string bindingKey)
        {
            if (string.IsNullOrWhiteSpace(bindingKey))
                return null;

            if (TryFindBoundGameObject(GetCurrentEditedRoomBindingSourceFromWindow(), bindingKey, out GameObject roomBoundObject))
                return roomBoundObject;
            if (TryFindBoundGameObject(GetCurrentEditedSequenceBindingSourceFromWindow(), bindingKey, out GameObject sequenceBoundObject))
                return sequenceBoundObject;

            return null;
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

        private SequenceBindingSource GetCurrentEditedRoomBindingSourceFromWindow()
        {
            GameObject roomRoot = GetCurrentEditedRoomRootFromWindow();
            return roomRoot != null ? roomRoot.GetComponentInChildren<SequenceBindingSource>(true) : null;
        }

        private GameObject GetCurrentEditedSequenceRootFromWindow()
        {
            SequenceSceneEditor currentStage = SequenceStageContext.CurrentStage;
            if (currentStage == null)
                return null;
            if (currentStage.SequenceAsset != _state._sequenceAsset)
                return null;

            return currentStage.OwnedPrefabInstance;
        }

        private SequenceBindingSource GetCurrentEditedSequenceBindingSourceFromWindow()
        {
            GameObject sequenceRoot = GetCurrentEditedSequenceRootFromWindow();
            return sequenceRoot != null ? sequenceRoot.GetComponentInChildren<SequenceBindingSource>(true) : null;
        }

        private GameObject GetCurrentEditedRoomRootFromWindow()
        {
            SequenceAsset sequenceAsset = _state._sequenceAsset;
            if (sequenceAsset == null || sequenceAsset._worldMapData == null)
                return null;
            if (WorldMapStageContext.IsActive == false)
                return null;

            WorldMapSceneEditor currentStage = WorldMapStageContext.CurrentStage;
            if (currentStage == null)
                return null;

            return currentStage.GetLoadedRoomInstance(sequenceAsset._roomId);
        }

        private static int FindRoomIndex(WorldMapData worldMapData, int roomId)
        {
            if (worldMapData == null || worldMapData._rooms == null)
                return -1;

            for (int i = 0; i < worldMapData._rooms.Length; i++)
            {
                RoomData room = worldMapData._rooms[i];
                if (room != null && room._roomId == roomId)
                    return i;
            }

            return -1;
        }

        private void DrawEmptyState(Rect rect)
        {
            GUI.Box(rect, GUIContent.none);
            GUIStyle style = new GUIStyle(EditorStyles.centeredGreyMiniLabel)
            {
                fontSize = 14,
                alignment = TextAnchor.MiddleCenter,
            };
            GUI.Label(rect, "SequenceAsset을 선택하거나 툴바에서 지정하세요.", style);
        }

    }
}
