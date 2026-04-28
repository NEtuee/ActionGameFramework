using System;
using UnityEditor;
using UnityEngine;

namespace GameFramework.SequencerEditor
{
    public sealed partial class SequenceEditorWindow
    {
        private void HandleEditorShortcuts()
        {
            if (hasFocus == false)
                return;

            Event currentEvent = Event.current;
            ShortcutPanelScope currentPanelScope = GetShortcutPanelScope(_focusedPanel);
            for (int i = 0; i < kEditorShortcuts.Length; i++)
            {
                EditorShortcut shortcut = kEditorShortcuts[i];
                if (shortcut.IsMatch(currentEvent, currentPanelScope) == false)
                    continue;

                shortcut.Execute(this);
                currentEvent.Use();
                return;
            }
        }

        private void UpdateFocusedPanel(Rect toolbarRect, Rect trackListRect, Rect timelineRect, Rect detailsRect)
        {
            Event currentEvent = Event.current;
            if (currentEvent.type != EventType.MouseDown)
                return;

            EditorPanelFocus nextFocusedPanel = EditorPanelFocus.None;
            if (toolbarRect.Contains(currentEvent.mousePosition))
                nextFocusedPanel = EditorPanelFocus.Toolbar;
            else if (trackListRect.Contains(currentEvent.mousePosition))
                nextFocusedPanel = EditorPanelFocus.TrackList;
            else if (timelineRect.Contains(currentEvent.mousePosition))
                nextFocusedPanel = EditorPanelFocus.Timeline;
            else if (detailsRect.Contains(currentEvent.mousePosition))
                nextFocusedPanel = EditorPanelFocus.Details;

            if (_focusedPanel == nextFocusedPanel)
                return;

            if (_focusedPanel != nextFocusedPanel)
                ReleaseDetailPanelFocus();

            _focusedPanel = nextFocusedPanel;
            Repaint();
        }

        private bool TryReleaseFocusOnUnusedPanelClick(Rect panelRect)
        {
            Event currentEvent = Event.current;
            if (currentEvent.type != EventType.MouseDown || currentEvent.button != 0)
                return false;
            if (panelRect.Contains(currentEvent.mousePosition) == false)
                return false;

            ReleaseDetailPanelFocus();
            Repaint();
            currentEvent.Use();
            return true;
        }

        private static ShortcutPanelScope GetShortcutPanelScope(EditorPanelFocus focusedPanel)
        {
            switch (focusedPanel)
            {
                case EditorPanelFocus.Toolbar:
                    return ShortcutPanelScope.Toolbar;
                case EditorPanelFocus.TrackList:
                    return ShortcutPanelScope.TrackList;
                case EditorPanelFocus.Timeline:
                    return ShortcutPanelScope.Timeline;
                case EditorPanelFocus.Details:
                    return ShortcutPanelScope.Details;
                default:
                    return ShortcutPanelScope.None;
            }
        }

        private Color GetPanelHeaderColor(EditorPanelFocus panelFocus)
        {
            Color baseColor = new Color(0.24f, 0.24f, 0.24f);
            if (_focusedPanel != panelFocus)
                return baseColor;

            return Color.Lerp(baseColor, GetPanelFocusColor(panelFocus), 0.30f);
        }

        private static Color GetPanelBodyColor()
        {
            return new Color(0.18f, 0.18f, 0.18f);
        }

        private static Color GetPanelFocusColor(EditorPanelFocus panelFocus)
        {
            return new Color(0.42f, 0.76f, 1.00f, 0.95f);
        }

        private void DrawPanelSeparators(Rect contentRect, Rect trackListRect, Rect detailsRect)
        {
            Color separatorColor = new Color(0.06f, 0.06f, 0.06f, 0.95f);
            Rect leftSeparatorRect = new Rect(trackListRect.xMax - 1f, contentRect.y, 1f, contentRect.height);
            Rect rightSeparatorRect = new Rect(detailsRect.x - 1f, contentRect.y, 1f, contentRect.height);

            EditorGUI.DrawRect(leftSeparatorRect, separatorColor);
            EditorGUI.DrawRect(rightSeparatorRect, separatorColor);
        }

        private void RefreshVisibleTrackRows()
        {
            _visibleTrackRowBuffer.Clear();

            SerializedProperty tracksProperty = _state.GetTracksProperty();
            if (tracksProperty == null)
                return;

            float contentY = 0f;
            AppendVisibleTrackRows(tracksProperty, 0, ref contentY);
        }

        private void AppendVisibleTrackRows(SerializedProperty tracksProperty, int depth, ref float contentY)
        {
            if (tracksProperty == null)
                return;

            for (int i = 0; i < tracksProperty.arraySize; i++)
            {
                SerializedProperty trackProperty = tracksProperty.GetArrayElementAtIndex(i);
                if (trackProperty == null)
                    continue;

                SerializedProperty childTracksProperty = GetChildTracksProperty(trackProperty);
                bool hasChildren = childTracksProperty != null && childTracksProperty.arraySize > 0;
                bool isExpanded = hasChildren && _state.IsTrackExpanded(trackProperty.propertyPath);
                float rowHeight = GetTrackRowHeight(trackProperty);
                _visibleTrackRowBuffer.Add(new VisibleTrackRowInfo(trackProperty.propertyPath, trackProperty.Copy(), _visibleTrackRowBuffer.Count, contentY, rowHeight, depth, hasChildren, isExpanded));
                contentY += rowHeight;

                if (hasChildren == false || isExpanded == false)
                    continue;

                AppendVisibleTrackRows(childTracksProperty, depth + 1, ref contentY);
            }
        }

        private float GetTrackRowHeight(SerializedProperty trackProperty)
        {
            ISequenceTrackEditor trackEditor = SequenceTrackEditorRegistry.FindEditor(trackProperty);
            if (trackEditor == null)
                return kTrackHeight;

            return Mathf.Max(20f, trackEditor.TrackHeight);
        }

        private static SerializedProperty GetChildTracksProperty(SerializedProperty trackProperty)
        {
            if (trackProperty == null)
                return null;

            SerializedProperty childTracksProperty = trackProperty.FindPropertyRelative("_childTracks");
            if (childTracksProperty == null || childTracksProperty.isArray == false)
                return null;

            return childTracksProperty;
        }

        private bool TryGetVisibleTrackRowAtPosition(float contentY, out VisibleTrackRowInfo rowInfo)
        {
            rowInfo = default;
            if (contentY < 0f)
                return false;

            RefreshVisibleTrackRows();
            for (int i = 0; i < _visibleTrackRowBuffer.Count; i++)
            {
                VisibleTrackRowInfo nextRowInfo = _visibleTrackRowBuffer[i];
                if (contentY < nextRowInfo._contentY || contentY >= nextRowInfo._contentY + nextRowInfo._rowHeight)
                    continue;

                rowInfo = nextRowInfo;
                return true;
            }

            return false;
        }

        private bool TryGetVisibleTrackRow(string trackPath, out VisibleTrackRowInfo rowInfo)
        {
            rowInfo = default;
            if (string.IsNullOrWhiteSpace(trackPath))
                return false;

            RefreshVisibleTrackRows();
            for (int i = 0; i < _visibleTrackRowBuffer.Count; i++)
            {
                if (string.Equals(_visibleTrackRowBuffer[i]._trackPath, trackPath, StringComparison.Ordinal) == false)
                    continue;

                rowInfo = _visibleTrackRowBuffer[i];
                return true;
            }

            return false;
        }

        private bool TryGetVisibleTrackPathByRowIndex(int rowIndex, out string trackPath)
        {
            trackPath = string.Empty;
            RefreshVisibleTrackRows();
            if (rowIndex < 0 || rowIndex >= _visibleTrackRowBuffer.Count)
                return false;

            trackPath = _visibleTrackRowBuffer[rowIndex]._trackPath;
            return true;
        }

        private bool TryGetTrackCollectionProperty(string trackPath, out SerializedProperty collectionProperty, out int trackIndex)
        {
            collectionProperty = null;
            trackIndex = -1;
            if (_state._serializedObject == null || string.IsNullOrWhiteSpace(trackPath))
                return false;

            int markerIndex = trackPath.LastIndexOf(".Array.data[", StringComparison.Ordinal);
            if (markerIndex < 0)
                return false;

            int startIndex = markerIndex + ".Array.data[".Length;
            int endIndex = trackPath.IndexOf(']', startIndex);
            if (endIndex <= startIndex)
                return false;
            if (int.TryParse(trackPath.Substring(startIndex, endIndex - startIndex), out trackIndex) == false)
                return false;

            string collectionPath = trackPath.Substring(0, markerIndex);
            collectionProperty = _state._serializedObject.FindProperty(collectionPath);
            return collectionProperty != null && collectionProperty.isArray;
        }

        private bool TryGetClipAtPosition(Vector2 contentMousePosition, float contentWidth, out string foundTrackPath, out int foundClipIndex, out Rect foundRect)
        {
            foundTrackPath = string.Empty;
            foundClipIndex = -1;
            foundRect = Rect.zero;

            RefreshVisibleTrackRows();

            for (int rowIndex = 0; rowIndex < _visibleTrackRowBuffer.Count; rowIndex++)
            {
                VisibleTrackRowInfo rowInfo = _visibleTrackRowBuffer[rowIndex];
                SerializedProperty trackProperty = rowInfo._trackProperty;
                ISequenceTrackEditor trackEditor = SequenceTrackEditorRegistry.FindEditor(trackProperty);
                if (trackEditor == null)
                    continue;

                SerializedProperty clipsProperty = trackEditor.GetClipsProperty(trackProperty);
                if (clipsProperty == null)
                    continue;

                for (int clipIndex = 0; clipIndex < clipsProperty.arraySize; clipIndex++)
                {
                    SerializedProperty clipProperty = clipsProperty.GetArrayElementAtIndex(clipIndex);
                    Rect clipRect = BuildClipRect(clipProperty, rowInfo, contentWidth);
                    if (!clipRect.Contains(contentMousePosition))
                        continue;

                    foundTrackPath = rowInfo._trackPath;
                    foundClipIndex = clipIndex;
                    foundRect = clipRect;
                    return true;
                }
            }

            return false;
        }

        private TimelineViewContext CreateTimelineViewContext(Rect headerRect, Rect bodyRect, float contentWidth, float contentHeight)
        {
            float verticalScrollbarWidth = GetVerticalScrollbarWidth();
            bool hasVerticalScrollbar = contentHeight > bodyRect.height;

            float viewportWidth = bodyRect.width - (hasVerticalScrollbar ? verticalScrollbarWidth : 0f);
            float viewportHeight = bodyRect.height;

            hasVerticalScrollbar = contentHeight > viewportHeight;

            viewportWidth = Mathf.Max(0f, bodyRect.width - (hasVerticalScrollbar ? verticalScrollbarWidth : 0f));
            viewportHeight = Mathf.Max(0f, bodyRect.height);

            Rect headerViewportRect = new Rect(headerRect.x, headerRect.y, viewportWidth, headerRect.height);
            Rect bodyViewportRect = new Rect(bodyRect.x, bodyRect.y, viewportWidth, viewportHeight);
            return new TimelineViewContext(headerRect, headerViewportRect, bodyRect, bodyViewportRect, _state._timelineScroll, contentWidth, contentHeight, Event.current.mousePosition);
        }

        private static float GetVerticalScrollbarWidth()
        {
            float width = GUI.skin.verticalScrollbar.fixedWidth;
            return width > 0f ? width : 15f;
        }

        private static Vector2 ConvertPanelMouseToContentPosition(Rect panelRect, Vector2 mousePosition, Vector2 scrollPosition)
        {
            return mousePosition - new Vector2(panelRect.x, panelRect.y) + scrollPosition;
        }

        private SerializedProperty GetClipProperty(string trackPath, int clipIndex, out ISequenceTrackEditor trackEditor)
        {
            trackEditor = null;
            SerializedProperty trackProperty = _state.GetTrackProperty(trackPath);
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

        private Rect GetNormalizedRect(Vector2 startPosition, Vector2 endPosition)
        {
            float xMin = Mathf.Min(startPosition.x, endPosition.x);
            float yMin = Mathf.Min(startPosition.y, endPosition.y);
            float xMax = Mathf.Max(startPosition.x, endPosition.x);
            float yMax = Mathf.Max(startPosition.y, endPosition.y);
            return Rect.MinMaxRect(xMin, yMin, xMax, yMax);
        }

        private bool HasActiveBoxSelection()
        {
            if (_dragMode != DragMode.BoxSelect)
                return false;

            return (Event.current.mousePosition - _dragMouseDownPosition).sqrMagnitude >= 16f;
        }

        private void UpdateBoxSelection(Vector2 contentMousePosition, float contentWidth)
        {
            _boxSelectionCurrentContentPosition = contentMousePosition;
            if (HasActiveBoxSelection() == false)
                return;

            Rect selectionRect = GetNormalizedRect(_boxSelectionStartContentPosition, _boxSelectionCurrentContentPosition);
            _boxSelectionKeyframeKeyBuffer.Clear();

            SerializedProperty tracksProperty = _state.GetTracksProperty();
            if (tracksProperty == null)
                return;

            RefreshVisibleTrackRows();
            for (int rowIndex = 0; rowIndex < _visibleTrackRowBuffer.Count; rowIndex++)
            {
                VisibleTrackRowInfo rowInfo = _visibleTrackRowBuffer[rowIndex];
                SerializedProperty trackProperty = rowInfo._trackProperty;
                ISequenceTrackEditor trackEditor = SequenceTrackEditorRegistry.FindEditor(trackProperty);
                if (trackEditor == null)
                    continue;

                SerializedProperty clipsProperty = trackEditor.GetClipsProperty(trackProperty);
                if (clipsProperty == null)
                    continue;

                for (int clipIndex = 0; clipIndex < clipsProperty.arraySize; clipIndex++)
                {
                    SerializedProperty clipProperty = clipsProperty.GetArrayElementAtIndex(clipIndex);
                    Rect clipRect = BuildClipRect(clipProperty, rowInfo, contentWidth);
                    if (selectionRect.Overlaps(clipRect) == false)
                        continue;

                    if (trackEditor is ISequenceClipKeyEditor keyEditor == false)
                        continue;

                    _selectedClipKeyHandleBuffer.Clear();
                    keyEditor.CollectKeyframesInRect(clipRect, clipProperty, selectionRect, _selectedClipKeyHandleBuffer);
                    for (int keyIndex = 0; keyIndex < _selectedClipKeyHandleBuffer.Count; keyIndex++)
                    {
                        _boxSelectionKeyframeKeyBuffer.Add(new SequenceEditorKeyframeSelectionKey(rowInfo._trackPath, clipIndex, _selectedClipKeyHandleBuffer[keyIndex]));
                    }
                }
            }

            _state.SelectKeyframes(_boxSelectionKeyframeKeyBuffer);
            Repaint();
        }

        private void BeginBoxSelection(int trackIndex, Vector2 mousePosition, Vector2 contentMousePosition)
        {
            _dragMode = DragMode.BoxSelect;
            _dragTrackIndex = trackIndex;
            _dragClipIndex = -1;
            _dragMouseDownPosition = mousePosition;
            _boxSelectionStartContentPosition = contentMousePosition;
            _boxSelectionCurrentContentPosition = contentMousePosition;
            _boxSelectionClipKeyBuffer.Clear();
            _boxSelectionKeyframeKeyBuffer.Clear();
        }

        private void CompleteBoxSelection()
        {
            if (_dragMode != DragMode.BoxSelect)
                return;

            if (HasActiveBoxSelection())
                return;

            ClearSelection();
        }

        private static SequenceClipBase GetClipObject(SerializedProperty clipProperty)
        {
            if (clipProperty == null)
                return null;

            return clipProperty.boxedValue as SequenceClipBase;
        }

        private Rect BuildClipRect(SerializedProperty clipProperty, VisibleTrackRowInfo rowInfo, float contentWidth)
        {
            return BuildClipRect(clipProperty, rowInfo._contentY, rowInfo._rowHeight, contentWidth);
        }

        private Rect BuildClipRect(SerializedProperty clipProperty, float rowY, float rowHeight, float contentWidth)
        {
            double startTime = GetClipStartTime(clipProperty);
            double duration = GetClipDuration(clipProperty);
            return SequenceTimelineLayoutUtility.BuildClipRect(startTime, duration, rowY, rowHeight, _state._pixelsPerSecond, contentWidth);
        }

        private Rect GetSequenceEndHandleRect(TimelineViewContext viewContext)
        {
            float endX = SequenceTimelineLayoutUtility.TimeToPixel(_state.Duration, _state._pixelsPerSecond) - _state._timelineScroll.x;
            float handleWidth = kSequenceEndHandleWidth + 6f;
            float handleHeight = kSequenceEndHandleHeight + 6f;
            return new Rect(endX - handleWidth, 0f, handleWidth, handleHeight);
        }

        private SerializedProperty GetSequenceLengthProperty()
        {
            return _state._serializedObject != null ? _state._serializedObject.FindProperty("_length") : null;
        }

        private double GetTimelineTimeAtHeaderPosition(Rect headerRect, float mouseX)
        {
            float contentX = (mouseX - headerRect.x) + _state._timelineScroll.x;
            return SequenceTimelineLayoutUtility.PixelToTime(contentX, _state._pixelsPerSecond);
        }

        private static double GetClipStartTime(SerializedProperty clipProperty)
        {
            SerializedProperty startTimeProperty = clipProperty != null ? clipProperty.FindPropertyRelative("_startTime") : null;
            return startTimeProperty != null ? Math.Max(0d, startTimeProperty.floatValue) : 0d;
        }

        private static double GetClipDuration(SerializedProperty clipProperty)
        {
            SerializedProperty durationProperty = clipProperty != null ? clipProperty.FindPropertyRelative("_duration") : null;
            return durationProperty != null ? Math.Max(0d, durationProperty.floatValue) : 0d;
        }

        private double GetClipLocalTimeAtContentPosition(SerializedProperty clipProperty, float contentX)
        {
            double clipStartTime = GetClipStartTime(clipProperty);
            double clipDuration = GetClipDuration(clipProperty);
            double sequenceTime = SequenceTimelineLayoutUtility.PixelToTime(contentX, _state._pixelsPerSecond);
            return Math.Max(0d, Math.Min(clipDuration, sequenceTime - clipStartTime));
        }

        private bool UseTimeStepSnap()
        {
            return _enableSnap && _snapMode == SnapMode.TimeStep;
        }

        private bool UseClipSnap()
        {
            return _enableSnap && _snapMode == SnapMode.Clip;
        }

        private void ClearSnapGuide()
        {
            _snapGuideTime = -1d;
        }

        private void SetSnapGuide(double snapGuideTime)
        {
            _snapGuideTime = snapGuideTime;
        }

        private double SnapTimeValue(double time)
        {
            if (UseTimeStepSnap() == false)
                return time;

            return SequenceTimelineLayoutUtility.SnapTime(time, _state._pixelsPerSecond, true);
        }

        private double SnapSequenceLengthValue(double length)
        {
            return SnapTimeValue(length);
        }

        private double SnapKeyframeSequenceTime(double targetSequenceTime)
        {
            targetSequenceTime = Math.Max(0d, targetSequenceTime);
            ClearSnapGuide();
            if (_enableSnap == false)
                return targetSequenceTime;

            if (UseTimeStepSnap())
                return Math.Max(0d, SequenceTimelineLayoutUtility.SnapTime(targetSequenceTime, _state._pixelsPerSecond, true));

            if (TryGetClosestKeyframeOrClipTime(targetSequenceTime, out double snappedTime, out _))
            {
                SetSnapGuide(snappedTime);
                return Math.Max(0d, snappedTime);
            }

            return targetSequenceTime;
        }

        private double SnapPreviewSequenceTime(double targetSequenceTime)
        {
            targetSequenceTime = Math.Max(0d, targetSequenceTime);
            ClearSnapGuide();
            if (_enableSnap == false)
                return targetSequenceTime;

            if (UseTimeStepSnap())
                return Math.Max(0d, SequenceTimelineLayoutUtility.SnapTime(targetSequenceTime, _state._pixelsPerSecond, true));

            if (TryGetClosestKeyframeOrClipTime(targetSequenceTime, out double snappedTime, out _))
            {
                SetSnapGuide(snappedTime);
                return Math.Max(0d, snappedTime);
            }

            return targetSequenceTime;
        }

        private double SnapMovedClipStartTime(double targetStartTime)
        {
            targetStartTime = Math.Max(0d, targetStartTime);
            ClearSnapGuide();
            if (_enableSnap == false)
                return targetStartTime;

            if (UseTimeStepSnap())
                return Math.Max(0d, SequenceTimelineLayoutUtility.SnapTime(targetStartTime, _state._pixelsPerSecond, true));

            double targetEndTime = targetStartTime + _dragStartDuration;
            bool hasStartSnap = TryGetClosestClipEdgeTime(targetStartTime, out double snappedStartTime, out double startSnapDistance);
            bool hasEndSnap = TryGetClosestClipEdgeTime(targetEndTime, out double snappedEndTime, out double endSnapDistance);
            if (hasStartSnap == false && hasEndSnap == false)
                return targetStartTime;

            if (hasStartSnap && (hasEndSnap == false || startSnapDistance <= endSnapDistance))
            {
                SetSnapGuide(snappedStartTime);
                return Math.Max(0d, targetStartTime + (snappedStartTime - targetStartTime));
            }

            SetSnapGuide(snappedEndTime);
            return Math.Max(0d, targetStartTime + (snappedEndTime - targetEndTime));
        }

        private double SnapClipLeftEdgeTime(double targetStartTime)
        {
            targetStartTime = Math.Max(0d, targetStartTime);
            ClearSnapGuide();
            if (_enableSnap == false)
                return targetStartTime;

            if (UseTimeStepSnap())
                return Math.Max(0d, SequenceTimelineLayoutUtility.SnapTime(targetStartTime, _state._pixelsPerSecond, true));

            if (TryGetClosestClipEdgeTime(targetStartTime, out double snappedStartTime, out _))
            {
                SetSnapGuide(snappedStartTime);
                return Math.Max(0d, snappedStartTime);
            }

            return targetStartTime;
        }

        private double SnapClipRightEdgeTime(double targetEndTime)
        {
            ClearSnapGuide();
            if (_enableSnap == false)
                return targetEndTime;

            if (UseTimeStepSnap())
                return SequenceTimelineLayoutUtility.SnapTime(targetEndTime, _state._pixelsPerSecond, true);

            if (TryGetClosestClipEdgeTime(targetEndTime, out double snappedEndTime, out _))
            {
                SetSnapGuide(snappedEndTime);
                return snappedEndTime;
            }

            return targetEndTime;
        }

        private bool TryGetClosestClipEdgeTime(double targetTime, out double snappedTime, out double snapDistance)
        {
            snappedTime = targetTime;
            snapDistance = double.MaxValue;

            double snapThresholdTime = kClipSnapThresholdPixels / Math.Max(0.0001f, _state._pixelsPerSecond);
            bool hasSnapCandidate = false;
            RefreshVisibleTrackRows();
            for (int rowIndex = 0; rowIndex < _visibleTrackRowBuffer.Count; rowIndex++)
            {
                VisibleTrackRowInfo rowInfo = _visibleTrackRowBuffer[rowIndex];
                SerializedProperty trackProperty = rowInfo._trackProperty;
                ISequenceTrackEditor trackEditor = SequenceTrackEditorRegistry.FindEditor(trackProperty);
                if (trackEditor == null)
                    continue;

                SerializedProperty clipsProperty = trackEditor.GetClipsProperty(trackProperty);
                if (clipsProperty == null)
                    continue;

                for (int clipIndex = 0; clipIndex < clipsProperty.arraySize; clipIndex++)
                {
                    if (_state._selection.IsClipSelected(rowInfo._trackPath, clipIndex))
                        continue;

                    SerializedProperty clipProperty = clipsProperty.GetArrayElementAtIndex(clipIndex);
                    double clipStartTime = GetClipStartTime(clipProperty);
                    double clipEndTime = clipStartTime + GetClipDuration(clipProperty);

                    TryUpdateClosestClipEdgeTime(targetTime, clipStartTime, snapThresholdTime, ref hasSnapCandidate, ref snappedTime, ref snapDistance);
                    TryUpdateClosestClipEdgeTime(targetTime, clipEndTime, snapThresholdTime, ref hasSnapCandidate, ref snappedTime, ref snapDistance);
                }
            }

            return hasSnapCandidate;
        }

        private bool TryGetClosestKeyframeOrClipTime(double targetTime, out double snappedTime, out double snapDistance)
        {
            snappedTime = targetTime;
            snapDistance = double.MaxValue;

            double snapThresholdTime = kClipSnapThresholdPixels / Math.Max(0.0001f, _state._pixelsPerSecond);
            bool hasSnapCandidate = false;
            float contentWidth = GetSnapSearchContentWidth();
            Rect selectionRect = new Rect(0f, 0f, contentWidth, GetTimelineBodyContentHeight());

            RefreshVisibleTrackRows();
            for (int rowIndex = 0; rowIndex < _visibleTrackRowBuffer.Count; rowIndex++)
            {
                VisibleTrackRowInfo rowInfo = _visibleTrackRowBuffer[rowIndex];
                SerializedProperty trackProperty = rowInfo._trackProperty;
                ISequenceTrackEditor trackEditor = SequenceTrackEditorRegistry.FindEditor(trackProperty);
                if (trackEditor == null)
                    continue;

                SerializedProperty clipsProperty = trackEditor.GetClipsProperty(trackProperty);
                if (clipsProperty == null)
                    continue;

                for (int clipIndex = 0; clipIndex < clipsProperty.arraySize; clipIndex++)
                {
                    SerializedProperty clipProperty = clipsProperty.GetArrayElementAtIndex(clipIndex);
                    double clipStartTime = GetClipStartTime(clipProperty);
                    double clipEndTime = clipStartTime + GetClipDuration(clipProperty);

                    TryUpdateClosestClipEdgeTime(targetTime, clipStartTime, snapThresholdTime, ref hasSnapCandidate, ref snappedTime, ref snapDistance);
                    TryUpdateClosestClipEdgeTime(targetTime, clipEndTime, snapThresholdTime, ref hasSnapCandidate, ref snappedTime, ref snapDistance);

                    if (trackEditor is ISequenceClipKeyEditor keyEditor == false)
                        continue;

                    Rect clipRect = BuildClipRect(clipProperty, rowInfo, contentWidth);
                    _selectedClipKeyHandleBuffer.Clear();
                    keyEditor.CollectKeyframesInRect(clipRect, clipProperty, selectionRect, _selectedClipKeyHandleBuffer);
                    for (int keyIndex = 0; keyIndex < _selectedClipKeyHandleBuffer.Count; keyIndex++)
                    {
                        SequenceClipKeyHandle keyHandle = _selectedClipKeyHandleBuffer[keyIndex];
                        if (_state._selection.IsKeyframeSelected(rowInfo._trackPath, clipIndex, keyHandle))
                            continue;
                        if (keyEditor.TryGetKeyframeTime(clipProperty, keyHandle, out double localTime) == false)
                            continue;

                        TryUpdateClosestClipEdgeTime(targetTime, clipStartTime + localTime, snapThresholdTime, ref hasSnapCandidate, ref snappedTime, ref snapDistance);
                    }
                }
            }

            _selectedClipKeyHandleBuffer.Clear();
            return hasSnapCandidate;
        }

        private float GetSnapSearchContentWidth()
        {
            float bodyWidth = Mathf.Max(0f, position.width - kTrackListWidth - kDetailsWidth);
            float durationWidth = SequenceTimelineLayoutUtility.TimeToPixel(_state.Duration + 1d, _state._pixelsPerSecond);
            float panReachWidth = _state._timelineScroll.x + (bodyWidth * 2f);
            return Mathf.Max(bodyWidth - 16f, Mathf.Max(durationWidth, panReachWidth));
        }

        private static void TryUpdateClosestClipEdgeTime(double targetTime, double candidateTime, double snapThresholdTime, ref bool hasSnapCandidate, ref double snappedTime, ref double snapDistance)
        {
            double candidateDistance = Math.Abs(candidateTime - targetTime);
            if (candidateDistance > snapThresholdTime)
                return;
            if (hasSnapCandidate && candidateDistance >= snapDistance)
                return;

            hasSnapCandidate = true;
            snappedTime = candidateTime;
            snapDistance = candidateDistance;
        }

        private void BeginUndoGroup(string undoName)
        {
            if (_state._sequenceAsset == null)
                return;

            Undo.IncrementCurrentGroup();
            _activeUndoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName(undoName);
            Undo.RegisterCompleteObjectUndo(_state._sequenceAsset, undoName);
        }

        private void EndUndoGroup()
        {
            if (_activeUndoGroup < 0)
                return;

            Undo.CollapseUndoOperations(_activeUndoGroup);
            _activeUndoGroup = -1;
        }

        private void ResetDragState()
        {
            _dragMode = DragMode.None;
            _dragTrackIndex = -1;
            _dragClipIndex = -1;
            _dragTrackPath = string.Empty;
            _trackReorderCollectionPath = string.Empty;
            _trackReorderInsertIndex = -1;
            _trackReorderGuideContentY = -1f;
            _dragKeyframeHandle = default;
            _dragKeyTrackPath = string.Empty;
            _selectedClipDragInfoBuffer.Clear();
            _boxSelectionClipKeyBuffer.Clear();
            _boxSelectionKeyframeKeyBuffer.Clear();
            _selectedClipKeyHandleBuffer.Clear();
            _selectedKeyframeDragInfoBuffer.Clear();
            _dragMouseDownPosition = Vector2.zero;
            _dragStartScrollPosition = Vector2.zero;
            _boxSelectionStartContentPosition = Vector2.zero;
            _boxSelectionCurrentContentPosition = Vector2.zero;
            _dragStartSequenceLength = 0d;
            _snapGuideTime = -1d;
            _activeUndoGroup = -1;
        }

        private float GetTimelineContentHeight()
        {
            return kTimelineRulerHeight + GetTimelineBodyContentHeight();
        }

        private float GetTimelineBodyContentHeight()
        {
            RefreshVisibleTrackRows();
            if (_visibleTrackRowBuffer.Count == 0)
                return kTrackHeight;

            VisibleTrackRowInfo lastRowInfo = _visibleTrackRowBuffer[_visibleTrackRowBuffer.Count - 1];
            return Mathf.Max(kTrackHeight, lastRowInfo._contentY + lastRowInfo._rowHeight);
        }
    }
}