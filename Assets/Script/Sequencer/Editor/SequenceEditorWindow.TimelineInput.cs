using System;
using UnityEditor;
using UnityEngine;

namespace GameFramework.SequencerEditor
{
    public sealed partial class SequenceEditorWindow
    {
        private void HandleTimelineRulerInput(TimelineViewContext viewContext)
        {
            Event currentEvent = Event.current;
            if (currentEvent.type == EventType.ScrollWheel && currentEvent.control && viewContext.IsMouseInHeaderViewport)
            {
                ApplyTimelineZoomFromWheel(currentEvent.mousePosition.x, viewContext._headerRect.x);
                currentEvent.Use();
                return;
            }

            if (currentEvent.type == EventType.MouseDown && currentEvent.button == 2 && viewContext.IsMouseInHeaderViewport)
            {
                BeginTimelinePan(currentEvent.mousePosition);
                currentEvent.Use();
                return;
            }

            if (currentEvent.type == EventType.MouseDown && currentEvent.button == 0 && viewContext.IsMouseInHeaderViewport)
            {
                ReleaseDetailPanelFocus();
                Vector2 headerMousePosition = currentEvent.mousePosition - new Vector2(viewContext._headerRect.x, viewContext._headerRect.y);
                if (GetSequenceEndHandleRect(viewContext).Contains(headerMousePosition))
                {
                    BeginSequenceLengthDrag(currentEvent.mousePosition.x, viewContext._headerRect);
                    currentEvent.Use();
                    return;
                }

                _dragMode = DragMode.ScrubTime;
                _state.SetPreviewTime(SnapPreviewSequenceTime(GetTimelineTimeAtHeaderPosition(viewContext._headerRect, currentEvent.mousePosition.x)));
                currentEvent.Use();
                return;
            }

            if (currentEvent.type == EventType.MouseDrag && currentEvent.button == 2 && _dragMode == DragMode.PanTimeline)
            {
                UpdateTimelinePan(currentEvent.mousePosition);
                currentEvent.Use();
                return;
            }

            if (currentEvent.type == EventType.MouseDrag && currentEvent.button == 0)
            {
                switch (_dragMode)
                {
                    case DragMode.ScrubTime:
                        _state.SetPreviewTime(SnapPreviewSequenceTime(GetTimelineTimeAtHeaderPosition(viewContext._headerRect, currentEvent.mousePosition.x)));
                        currentEvent.Use();
                        break;
                    case DragMode.ResizeSequenceEnd:
                        UpdateSequenceLengthDrag(currentEvent.mousePosition.x, viewContext._headerRect);
                        currentEvent.Use();
                        break;
                }
            }
        }

        private void HandleTimelineBodyInput(TimelineViewContext viewContext)
        {
            Event currentEvent = Event.current;
            if (currentEvent.type == EventType.ScrollWheel && currentEvent.control && viewContext.IsMouseInBodyViewport)
            {
                ApplyTimelineZoomFromWheel(currentEvent.mousePosition.x, viewContext._bodyRect.x);
                currentEvent.Use();
                return;
            }

            SerializedProperty tracksProperty = _state.GetTracksProperty();
            if (tracksProperty == null)
                return;
            if (viewContext.IsMouseInBodyViewport == false && currentEvent.type != EventType.MouseDrag)
                return;

            if (currentEvent.type == EventType.MouseDown && currentEvent.button == 2 && viewContext.IsMouseInBodyViewport)
            {
                BeginTimelinePan(currentEvent.mousePosition);
                currentEvent.Use();
                return;
            }

            if (currentEvent.type == EventType.MouseDrag && currentEvent.button == 2 && _dragMode == DragMode.PanTimeline)
            {
                UpdateTimelinePan(currentEvent.mousePosition);
                currentEvent.Use();
                return;
            }

            Vector2 contentMousePosition = viewContext.GetBodyContentMousePosition();

            if (currentEvent.type == EventType.ContextClick)
            {
                HandleTimelineContextMenu(contentMousePosition, viewContext._contentWidth);
                currentEvent.Use();
                return;
            }

            if (currentEvent.type == EventType.MouseDown && currentEvent.button == 0)
            {
                if (TryGetClipAtPosition(contentMousePosition, viewContext._contentWidth, out string trackPath, out int clipIndex, out Rect clipRect))
                {
                    if (TryBeginClipKeyframeDrag(trackPath, clipIndex, clipRect, contentMousePosition))
                    {
                        currentEvent.Use();
                        return;
                    }

                    if (currentEvent.clickCount == 2 && AddKeyframeToClipAtPosition(trackPath, clipIndex, clipRect, contentMousePosition))
                    {
                        currentEvent.Use();
                        return;
                    }

                    if (currentEvent.shift)
                    {
                        ToggleClipSelection(trackPath, clipIndex);
                        currentEvent.Use();
                        return;
                    }

                        ChangeSelectionToClip(trackPath, clipIndex);

                    BeginClipDrag(trackPath, clipIndex, clipRect, contentMousePosition);
                    currentEvent.Use();
                    return;
                }

                if (TryGetVisibleTrackRowAtPosition(contentMousePosition.y, out VisibleTrackRowInfo rowInfo))
                {
                    if (currentEvent.clickCount == 2)
                    {
                        ChangeSelectionToTrack(rowInfo._trackPath);
                        double clipTime = SequenceTimelineLayoutUtility.PixelToTime(contentMousePosition.x, _state._pixelsPerSecond);
                        AddClipToTrack(rowInfo._trackPath, clipTime);
                        currentEvent.Use();
                        return;
                    }

                    ReleaseDetailPanelFocus();
                    BeginBoxSelection(-1, currentEvent.mousePosition, contentMousePosition);
                    currentEvent.Use();
                    return;
                }
                else
                {
                    ReleaseDetailPanelFocus();
                    BeginBoxSelection(-1, currentEvent.mousePosition, contentMousePosition);
                    currentEvent.Use();
                    return;
                }
            }

            if (currentEvent.type == EventType.MouseDrag && currentEvent.button == 0)
            {
                switch (_dragMode)
                {
                    case DragMode.ScrubTime:
                        _state.SetPreviewTime(SequenceTimelineLayoutUtility.PixelToTime(contentMousePosition.x, _state._pixelsPerSecond));
                        currentEvent.Use();
                        break;
                    case DragMode.MoveClip:
                    case DragMode.MoveKeyframe:
                    case DragMode.ResizeClipLeft:
                    case DragMode.ResizeClipRight:
                        UpdateClipDrag(contentMousePosition);
                        currentEvent.Use();
                        break;
                    case DragMode.BoxSelect:
                        UpdateBoxSelection(contentMousePosition, viewContext._contentWidth);
                        currentEvent.Use();
                        break;
                }
            }
        }

        private void HandleTimelineMouseUp()
        {
            if (Event.current.type != EventType.MouseUp)
                return;
            if (_dragMode == DragMode.MoveTrack)
                return;

            bool needsRepaint = _dragMode != DragMode.None;
            CompleteBoxSelection();
            EndUndoGroup();
            ResetDragState();

            if (needsRepaint)
                Repaint();
        }

        private void HandleTimelineContextMenu(Vector2 contentMousePosition, float contentWidth)
        {
            if (TryGetClipAtPosition(contentMousePosition, contentWidth, out string trackPath, out int clipIndex, out _))
            {
                if (_state._selection.IsClipSelected(trackPath, clipIndex) == false)
                    ChangeSelectionToClip(trackPath, clipIndex);

                ShowClipTimelineContextMenu(trackPath, clipIndex, contentMousePosition, contentWidth);
                return;
            }

            if (TryGetVisibleTrackRowAtPosition(contentMousePosition.y, out VisibleTrackRowInfo rowInfo) == false)
            {
                ClearSelection();
                return;
            }

            ChangeSelectionToTrack(rowInfo._trackPath);
            double clipTime = SequenceTimelineLayoutUtility.PixelToTime(contentMousePosition.x, _state._pixelsPerSecond);
            ShowTimelineContextMenu(rowInfo._trackPath, -1, clipTime);
        }

        private void BeginClipDrag(string trackPath, int clipIndex, Rect clipRect, Vector2 contentMousePosition)
        {
            _dragTrackIndex = TryGetVisibleTrackRow(trackPath, out VisibleTrackRowInfo rowInfo) ? rowInfo._rowIndex : -1;
            _dragClipIndex = clipIndex;
            _selectedClipDragInfoBuffer.Clear();

            SerializedProperty clipProperty = GetClipProperty(trackPath, clipIndex, out _);
            SequenceClipBase clip = GetClipObject(clipProperty);
            if (clip == null)
                return;

            _dragStartTime = clip.StartTime;
            _dragStartDuration = clip.Duration;
            _dragMouseDownTime = SequenceTimelineLayoutUtility.PixelToTime(contentMousePosition.x, _state._pixelsPerSecond);

            for (int i = 0; i < _state._selection.SelectedClipKeys.Count; i++)
            {
                SequenceEditorClipSelectionKey clipKey = _state._selection.SelectedClipKeys[i];
                SerializedProperty selectedClipProperty = GetClipProperty(clipKey._trackPath, clipKey._clipIndex, out _);
                SequenceClipBase selectedClip = GetClipObject(selectedClipProperty);
                if (selectedClip == null)
                    continue;

                _selectedClipDragInfoBuffer.Add(new ClipDragInfo(clipKey._trackPath, clipKey._clipIndex, selectedClip.StartTime, selectedClip.Duration));
            }

            if (_selectedClipDragInfoBuffer.Count == 0)
                _selectedClipDragInfoBuffer.Add(new ClipDragInfo(trackPath, clipIndex, clip.StartTime, clip.Duration));

            BeginUndoGroup("Edit Sequence Clip");

            if (Mathf.Abs(contentMousePosition.x - clipRect.xMin) <= kResizeHandleWidth)
                _dragMode = DragMode.ResizeClipLeft;
            else if (Mathf.Abs(contentMousePosition.x - clipRect.xMax) <= kResizeHandleWidth)
                _dragMode = DragMode.ResizeClipRight;
            else
                _dragMode = DragMode.MoveClip;
        }

        private bool TryBeginClipKeyframeDrag(string trackPath, int clipIndex, Rect clipRect, Vector2 contentMousePosition)
        {
            SerializedProperty clipProperty = GetClipProperty(trackPath, clipIndex, out ISequenceTrackEditor trackEditor);
            if (clipProperty == null || trackEditor is ISequenceClipKeyEditor keyEditor == false)
                return false;
            if (keyEditor.TryGetKeyframeAtPosition(clipRect, clipProperty, contentMousePosition, out SequenceClipKeyHandle keyHandle) == false)
                return false;

            if (Event.current.shift)
            {
                ToggleKeyframeSelection(trackPath, clipIndex, keyHandle);
                return true;
            }

            if (_state._selection.IsKeyframeSelected(trackPath, clipIndex, keyHandle) == false)
                ChangeSelectionToKeyframe(trackPath, clipIndex, keyHandle);

            _dragTrackIndex = TryGetVisibleTrackRow(trackPath, out VisibleTrackRowInfo rowInfo) ? rowInfo._rowIndex : -1;
            _dragClipIndex = clipIndex;
            _dragKeyTrackPath = trackPath;
            _dragKeyframeHandle = keyHandle;
            _selectedKeyframeDragInfoBuffer.Clear();
            BuildSelectedKeyframeDragInfos(trackPath, clipIndex, keyHandle, clipProperty, keyEditor);
            _dragMode = DragMode.MoveKeyframe;
            BeginUndoGroup("Move Sequence Keyframe");
            return true;
        }

        private void UpdateClipDrag(Vector2 contentMousePosition)
        {
            if (_dragMode == DragMode.MoveKeyframe)
            {
                UpdateClipKeyframeDrag(contentMousePosition);
                return;
            }

            double mouseTime = SequenceTimelineLayoutUtility.PixelToTime(contentMousePosition.x, _state._pixelsPerSecond);
            double deltaTime = mouseTime - _dragMouseDownTime;
            double snappedPrimaryStartTime = _dragStartTime;
            double snappedPrimaryEndTime = _dragStartTime + _dragStartDuration;

            switch (_dragMode)
            {
                case DragMode.MoveClip:
                    snappedPrimaryStartTime = SnapMovedClipStartTime(_dragStartTime + deltaTime);
                    break;
                case DragMode.ResizeClipLeft:
                    snappedPrimaryStartTime = SnapClipLeftEdgeTime(_dragStartTime + deltaTime);
                    snappedPrimaryStartTime = Math.Min(snappedPrimaryStartTime, (_dragStartTime + _dragStartDuration) - kMinClipDuration);
                    break;
                case DragMode.ResizeClipRight:
                    snappedPrimaryEndTime = SnapClipRightEdgeTime((_dragStartTime + _dragStartDuration) + deltaTime);
                    snappedPrimaryEndTime = Math.Max(_dragStartTime + kMinClipDuration, snappedPrimaryEndTime);
                    break;
            }

            double appliedStartDelta = snappedPrimaryStartTime - _dragStartTime;
            double appliedEndDelta = snappedPrimaryEndTime - (_dragStartTime + _dragStartDuration);

            for (int i = 0; i < _selectedClipDragInfoBuffer.Count; i++)
            {
                ClipDragInfo clipDragInfo = _selectedClipDragInfoBuffer[i];
                SerializedProperty clipProperty = GetClipProperty(clipDragInfo._trackPath, clipDragInfo._clipIndex, out _);
                if (clipProperty == null)
                    continue;

                SerializedProperty startTimeProperty = clipProperty.FindPropertyRelative("_startTime");
                SerializedProperty durationProperty = clipProperty.FindPropertyRelative("_duration");
                if (startTimeProperty == null || durationProperty == null)
                    continue;

                switch (_dragMode)
                {
                    case DragMode.MoveClip:
                        startTimeProperty.floatValue = (float)Math.Max(0d, clipDragInfo._startTime + appliedStartDelta);
                        break;
                    case DragMode.ResizeClipLeft:
                        {
                            double newStart = clipDragInfo._startTime + appliedStartDelta;
                            double maxStart = clipDragInfo._startTime + clipDragInfo._duration - kMinClipDuration;
                            newStart = Math.Max(0d, Math.Min(newStart, maxStart));
                            startTimeProperty.floatValue = (float)newStart;
                            durationProperty.floatValue = (float)Math.Max(kMinClipDuration, (clipDragInfo._startTime + clipDragInfo._duration) - newStart);
                        }
                        break;
                    case DragMode.ResizeClipRight:
                        {
                            double newDuration = clipDragInfo._duration + appliedEndDelta;
                            durationProperty.floatValue = (float)Math.Max(kMinClipDuration, newDuration);
                        }
                        break;
                }
            }

            _state.ApplyModifiedProperties();
            Repaint();
        }

        private void UpdateClipKeyframeDrag(Vector2 contentMousePosition)
        {
            SerializedProperty clipProperty = GetClipProperty(_dragKeyTrackPath, _dragClipIndex, out ISequenceTrackEditor trackEditor);
            if (clipProperty == null || trackEditor is ISequenceClipKeyEditor keyEditor == false)
                return;

            double clipStartTime = GetClipStartTime(clipProperty);
            double clipDuration = GetClipDuration(clipProperty);
            double sequenceTime = SequenceTimelineLayoutUtility.PixelToTime(contentMousePosition.x, _state._pixelsPerSecond);
            double snappedSequenceTime = SnapKeyframeSequenceTime(sequenceTime);
            double localTime = Math.Max(0d, Math.Min(clipDuration, snappedSequenceTime - clipStartTime));

            if (_selectedKeyframeDragInfoBuffer.Count <= 1)
            {
                keyEditor.MoveKeyframe(_state._serializedObject, _dragKeyframeHandle, localTime, clipDuration);
            }
            else
            {
                double dragStartLocalTime = 0d;
                bool hasDragStartLocalTime = false;
                for (int i = 0; i < _selectedKeyframeDragInfoBuffer.Count; i++)
                {
                    KeyframeDragInfo keyframeDragInfo = _selectedKeyframeDragInfoBuffer[i];
                    if (string.Equals(keyframeDragInfo._trackPath, _dragKeyTrackPath, StringComparison.Ordinal) == false)
                        continue;
                    if (keyframeDragInfo._clipIndex != _dragClipIndex)
                        continue;
                    if (string.Equals(keyframeDragInfo._keyHandle._keysPropertyPath, _dragKeyframeHandle._keysPropertyPath, StringComparison.Ordinal) == false)
                        continue;
                    if (keyframeDragInfo._keyHandle._keyId != _dragKeyframeHandle._keyId)
                        continue;

                    dragStartLocalTime = keyframeDragInfo._localTime;
                    hasDragStartLocalTime = true;
                    break;
                }

                if (hasDragStartLocalTime == false)
                    dragStartLocalTime = localTime;

                double localDeltaTime = localTime - dragStartLocalTime;
                for (int i = 0; i < _selectedKeyframeDragInfoBuffer.Count; i++)
                {
                    KeyframeDragInfo keyframeDragInfo = _selectedKeyframeDragInfoBuffer[i];
                    SerializedProperty selectedClipProperty = GetClipProperty(keyframeDragInfo._trackPath, keyframeDragInfo._clipIndex, out ISequenceTrackEditor selectedTrackEditor);
                    if (selectedClipProperty == null || selectedTrackEditor is ISequenceClipKeyEditor selectedKeyEditor == false)
                        continue;

                    double nextLocalTime = keyframeDragInfo._localTime + localDeltaTime;
                    nextLocalTime = Math.Max(0d, Math.Min(keyframeDragInfo._clipDuration, nextLocalTime));
                    selectedKeyEditor.MoveKeyframe(_state._serializedObject, keyframeDragInfo._keyHandle, nextLocalTime, keyframeDragInfo._clipDuration);
                }
            }

            _state.ApplyModifiedProperties();
            Repaint();
        }

        private void BuildSelectedKeyframeDragInfos(string trackPath, int clipIndex, SequenceClipKeyHandle keyHandle, SerializedProperty clipProperty, ISequenceClipKeyEditor keyEditor)
        {
            if (_state._selection.IsKeyframeSelected(trackPath, clipIndex, keyHandle) && _state._selection.SelectedKeyframeCount > 1)
            {
                for (int i = 0; i < _state._selection.SelectedKeyframeKeys.Count; i++)
                {
                    SequenceEditorKeyframeSelectionKey selectedKey = _state._selection.SelectedKeyframeKeys[i];
                    SerializedProperty selectedClipProperty = GetClipProperty(selectedKey._trackPath, selectedKey._clipIndex, out ISequenceTrackEditor selectedTrackEditor);
                    if (selectedClipProperty == null || selectedTrackEditor is ISequenceClipKeyEditor selectedKeyEditor == false)
                        continue;
                    if (selectedKeyEditor.TryGetKeyframeTime(selectedClipProperty, selectedKey._keyframeHandle, out double selectedLocalTime) == false)
                        continue;

                    _selectedKeyframeDragInfoBuffer.Add(new KeyframeDragInfo(selectedKey._trackPath, selectedKey._clipIndex, selectedKey._keyframeHandle, selectedLocalTime, GetClipDuration(selectedClipProperty)));
                }
            }

            if (_selectedKeyframeDragInfoBuffer.Count > 0)
                return;

            if (keyEditor.TryGetKeyframeTime(clipProperty, keyHandle, out double localTime) == false)
                localTime = 0d;

            _selectedKeyframeDragInfoBuffer.Add(new KeyframeDragInfo(trackPath, clipIndex, keyHandle, localTime, GetClipDuration(clipProperty)));
        }

        private void BeginSequenceLengthDrag(float mouseX, Rect headerRect)
        {
            SerializedProperty lengthProperty = GetSequenceLengthProperty();
            if (lengthProperty == null)
                return;

            _dragMode = DragMode.ResizeSequenceEnd;
            _dragStartSequenceLength = lengthProperty.floatValue;
            _dragMouseDownTime = GetTimelineTimeAtHeaderPosition(headerRect, mouseX);
            BeginUndoGroup("Resize Sequence Length");
        }

        private void UpdateSequenceLengthDrag(float mouseX, Rect headerRect)
        {
            SerializedProperty lengthProperty = GetSequenceLengthProperty();
            if (lengthProperty == null)
                return;

            double mouseTime = GetTimelineTimeAtHeaderPosition(headerRect, mouseX);
            double deltaTime = mouseTime - _dragMouseDownTime;
            double targetLength = _dragStartSequenceLength + deltaTime;
            double snappedLength = SnapSequenceLengthValue(targetLength);
            lengthProperty.floatValue = (float)Math.Max(kMinSequenceLength, snappedLength);

            _state.ApplyModifiedProperties();
            Repaint();
        }

        private void BeginTimelinePan(Vector2 mousePosition)
        {
            _dragMode = DragMode.PanTimeline;
            _dragMouseDownPosition = mousePosition;
            _dragStartScrollPosition = _state._timelineScroll;
        }

        private void UpdateTimelinePan(Vector2 mousePosition)
        {
            float deltaX = mousePosition.x - _dragMouseDownPosition.x;
            _state._timelineScroll.x = Mathf.Max(0f, _dragStartScrollPosition.x - deltaX);
            Repaint();
        }

        private void ApplyTimelineZoomFromWheel(float mouseX, float panelOriginX)
        {
            float oldPixelsPerSecond = _state._pixelsPerSecond;
            float zoomFactor = Event.current.delta.y < 0f ? 1.15f : (1f / 1.15f);
            float newPixelsPerSecond = Mathf.Clamp(oldPixelsPerSecond * zoomFactor, kMinPixelsPerSecond, kMaxPixelsPerSecond);
            if (Mathf.Approximately(newPixelsPerSecond, oldPixelsPerSecond))
                return;

            float localMouseX = mouseX - panelOriginX;
            float contentMouseX = localMouseX + _state._timelineScroll.x;
            double anchorTime = SequenceTimelineLayoutUtility.PixelToTime(contentMouseX, oldPixelsPerSecond);

            _state._pixelsPerSecond = newPixelsPerSecond;

            float anchorPixel = SequenceTimelineLayoutUtility.TimeToPixel(anchorTime, newPixelsPerSecond);
            _state._timelineScroll.x = Mathf.Max(0f, anchorPixel - localMouseX);
            Repaint();
        }
    }
}