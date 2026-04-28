using System;
using UnityEditor;
using UnityEngine;

namespace GameFramework.SequencerEditor
{
    public sealed partial class SequenceEditorWindow
    {
        private void DrawTimelinePanel(Rect rect)
        {
            bool previousGuiEnabled = GUI.enabled;
            GUI.enabled = true;

            GUI.Box(rect, GUIContent.none);
            EditorGUI.DrawRect(rect, GetPanelBodyColor());

            Rect headerRect = new Rect(rect.x, rect.y, rect.width, kTimelineRulerHeight);
            Rect bodyRect = new Rect(rect.x, rect.y + kTimelineRulerHeight, rect.width, rect.height - kTimelineRulerHeight);
            float durationWidth = SequenceTimelineLayoutUtility.TimeToPixel(_state.Duration + 1d, _state._pixelsPerSecond);
            float panReachWidth = _state._timelineScroll.x + (bodyRect.width * 2f);
            float contentWidth = Mathf.Max(bodyRect.width - 16f, Mathf.Max(durationWidth, panReachWidth));
            float contentHeight = GetTimelineBodyContentHeight();
            Rect viewRect = new Rect(0f, 0f, contentWidth, contentHeight);
            TimelineViewContext viewContext = CreateTimelineViewContext(headerRect, bodyRect, contentWidth, contentHeight);

            if (_dragMode == DragMode.ResizeClipLeft || _dragMode == DragMode.ResizeClipRight)
                EditorGUIUtility.AddCursorRect(viewContext._bodyViewportRect, MouseCursor.ResizeHorizontal);

            DrawTimelineHeader(viewContext);
            HandleTimelineRulerInput(viewContext);
            HandleTimelineBodyInput(viewContext);

            _state._timelineScroll = GUI.BeginScrollView(bodyRect, _state._timelineScroll, viewRect, false, true, GUIStyle.none, GUI.skin.verticalScrollbar);
            RefreshVisibleTrackRows();

            float visibleContentStartX = _state._timelineScroll.x;
            float visibleContentEndX = visibleContentStartX + viewContext._bodyViewportRect.width;
            int visibleTrackStartIndex = GetVisibleTrackStartIndex(_state._timelineScroll.y);
            int visibleTrackEndIndex = GetVisibleTrackEndIndex(_state._timelineScroll.y + viewContext._bodyViewportRect.height);

            DrawTimelineBodyBackground(viewRect);
            DrawTrackRows(viewRect.width, visibleTrackStartIndex, visibleTrackEndIndex);
            DrawClips(viewRect.width, visibleContentStartX, visibleContentEndX, visibleTrackStartIndex, visibleTrackEndIndex);
                DrawBodySnapGuide(viewRect.height);
            DrawBoxSelectionRect();
            DrawPlayhead(viewRect.height);
            DrawBodySequenceInactiveOverlay(viewRect);
            DrawBodySequenceEndMarker(viewRect.height);

            GUI.EndScrollView();

            HandleTimelineMouseUp();
            GUI.enabled = previousGuiEnabled;
        }

        private void DrawTimelineHeader(TimelineViewContext viewContext)
        {
            EditorGUI.DrawRect(viewContext._headerRect, GetPanelHeaderColor(EditorPanelFocus.Timeline));

            GUI.BeginGroup(viewContext._headerRect);
            DrawTimeRuler(viewContext._headerViewportRect.width, viewContext._scrollPosition.x);
                DrawHeaderSnapGuide(viewContext);
            DrawHeaderSequenceInactiveOverlay(viewContext);
            DrawHeaderPlayhead(viewContext._headerViewportRect.width);
            DrawHeaderSequenceEndMarker(viewContext);
            GUI.EndGroup();
        }

        private void DrawTimelineBodyBackground(Rect viewRect)
        {
            EditorGUI.DrawRect(new Rect(0f, 0f, viewRect.width, viewRect.height), new Color(0.12f, 0.12f, 0.12f));
        }

        private void DrawTimeRuler(float visibleWidth, float scrollX)
        {
            DrawSnapTickMarks(visibleWidth, scrollX);

            int majorStepSeconds = GetRulerMajorStepSeconds();
            double visibleStartTime = SequenceTimelineLayoutUtility.PixelToTime(scrollX, _state._pixelsPerSecond);
            double visibleEndTime = SequenceTimelineLayoutUtility.PixelToTime(scrollX + visibleWidth, _state._pixelsPerSecond);
            int startSecond = Mathf.FloorToInt((float)visibleStartTime / majorStepSeconds) * majorStepSeconds;
            int endSecond = Mathf.CeilToInt((float)visibleEndTime / majorStepSeconds) * majorStepSeconds + majorStepSeconds;
            float labelWidth = majorStepSeconds >= 100 ? 64f : 48f;

            for (int second = Mathf.Max(0, startSecond); second <= endSecond; second += majorStepSeconds)
            {
                float x = SequenceTimelineLayoutUtility.TimeToPixel(second, _state._pixelsPerSecond) - scrollX;
                if (x < -labelWidth || x > visibleWidth)
                    continue;

                Handles.color = new Color(0.3f, 0.3f, 0.3f);
                Handles.DrawLine(new Vector2(x, 0f), new Vector2(x, kTimelineRulerHeight));
                GUI.Label(new Rect(x + 2f, 2f, labelWidth, 18f), second.ToString(), EditorStyles.miniLabel);
            }

            Handles.color = Color.gray;
            Handles.DrawLine(new Vector2(0f, kTimelineRulerHeight - 1f), new Vector2(visibleWidth, kTimelineRulerHeight - 1f));
        }

        private void DrawSnapTickMarks(float visibleWidth, float scrollX)
        {
            if (UseTimeStepSnap() == false)
                return;

            int majorStepSeconds = GetRulerMajorStepSeconds();
            double minorStep = GetRulerMinorStep(majorStepSeconds);
            if (minorStep <= 0d)
                return;

            double visibleStartTime = SequenceTimelineLayoutUtility.PixelToTime(scrollX, _state._pixelsPerSecond);
            double visibleEndTime = SequenceTimelineLayoutUtility.PixelToTime(scrollX + visibleWidth, _state._pixelsPerSecond);
            int startIndex = Mathf.FloorToInt((float)(visibleStartTime / minorStep));
            int endIndex = Mathf.CeilToInt((float)(visibleEndTime / minorStep));

            Handles.color = new Color(0.24f, 0.24f, 0.24f, 0.95f);
            for (int tickIndex = startIndex; tickIndex <= endIndex; tickIndex++)
            {
                double tickTime = tickIndex * minorStep;
                if (tickTime < 0d)
                    continue;
                if (IsMajorRulerTick(tickTime, majorStepSeconds))
                    continue;

                float x = SequenceTimelineLayoutUtility.TimeToPixel(tickTime, _state._pixelsPerSecond) - scrollX;
                if (x < 0f || x > visibleWidth)
                    continue;

                Handles.DrawLine(new Vector2(x, 10f), new Vector2(x, kTimelineRulerHeight));
            }
        }

        private void DrawHeaderSnapGuide(TimelineViewContext viewContext)
        {
            if (ShouldDrawSnapGuide() == false)
                return;

            float x = SequenceTimelineLayoutUtility.TimeToPixel(_snapGuideTime, _state._pixelsPerSecond) - viewContext._scrollPosition.x;
            if (x < 0f || x > viewContext._headerViewportRect.width)
                return;

            Handles.color = new Color(0.35f, 0.82f, 1f, 0.95f);
            Handles.DrawLine(new Vector2(x, 0f), new Vector2(x, kTimelineRulerHeight));
        }

        private void DrawBodySnapGuide(float contentHeight)
        {
            if (ShouldDrawSnapGuide() == false)
                return;

            float x = SequenceTimelineLayoutUtility.TimeToPixel(_snapGuideTime, _state._pixelsPerSecond);
            Handles.color = new Color(0.35f, 0.82f, 1f, 0.85f);
            Handles.DrawLine(new Vector2(x, 0f), new Vector2(x, contentHeight));
        }

        private bool ShouldDrawSnapGuide()
        {
            if (UseClipSnap() == false)
                return false;
            if (_snapGuideTime < 0d)
                return false;

            return _dragMode == DragMode.MoveClip
                || _dragMode == DragMode.MoveKeyframe
                || _dragMode == DragMode.ResizeClipLeft
                || _dragMode == DragMode.ResizeClipRight;
        }

        private int GetRulerMajorStepSeconds()
        {
            if (_state._pixelsPerSecond <= 2f)
                return 100;
            if (_state._pixelsPerSecond <= 20f)
                return 10;

            return 1;
        }

        private double GetRulerMinorStep(int majorStepSeconds)
        {
            if (majorStepSeconds <= 1)
                return SequenceTimelineLayoutUtility.GetSnapStep(_state._pixelsPerSecond);

            return majorStepSeconds / 10d;
        }

        private static bool IsMajorRulerTick(double time, int majorStepSeconds)
        {
            if (majorStepSeconds <= 0)
                return false;

            double nearestMajorTick = Math.Round(time / majorStepSeconds) * majorStepSeconds;
            return Math.Abs(time - nearestMajorTick) <= 0.0001d;
        }

        private void DrawTrackRows(float contentWidth, int visibleTrackStartIndex, int visibleTrackEndIndex)
        {
            int trackCount = _visibleTrackRowBuffer.Count;
            int startIndex = Mathf.Clamp(visibleTrackStartIndex, 0, trackCount);
            int endIndex = Mathf.Clamp(visibleTrackEndIndex + 1, 0, trackCount);

            for (int i = startIndex; i < endIndex; i++)
            {
                VisibleTrackRowInfo rowInfo = _visibleTrackRowBuffer[i];
                Rect rowRect = new Rect(0f, rowInfo._contentY, contentWidth, rowInfo._rowHeight);
                bool isSelected = _state._selection.IsTrackSelected(rowInfo._trackPath);
                EditorGUI.DrawRect(rowRect, isSelected ? new Color(0.16f, 0.20f, 0.24f) : (i % 2 == 0 ? new Color(0.14f, 0.14f, 0.14f) : new Color(0.11f, 0.11f, 0.11f)));
                Handles.color = new Color(0.22f, 0.22f, 0.22f);
                Handles.DrawLine(new Vector2(0f, rowRect.yMax), new Vector2(contentWidth, rowRect.yMax));
            }
        }

        private void DrawClips(float contentWidth, float visibleContentStartX, float visibleContentEndX, int visibleTrackStartIndex, int visibleTrackEndIndex)
        {
            int trackCount = _visibleTrackRowBuffer.Count;
            int startIndex = Mathf.Clamp(visibleTrackStartIndex, 0, trackCount);
            int endIndex = Mathf.Clamp(visibleTrackEndIndex + 1, 0, trackCount);

            for (int rowIndex = startIndex; rowIndex < endIndex; rowIndex++)
            {
                VisibleTrackRowInfo rowInfo = _visibleTrackRowBuffer[rowIndex];
                SerializedProperty trackProperty = rowInfo._trackProperty;
                ISequenceTrackEditor trackEditor = SequenceTrackEditorRegistry.FindEditor(trackProperty);
                if (trackEditor == null)
                    continue;

                SerializedProperty clipsProperty = trackEditor.GetClipsProperty(trackProperty);
                if (clipsProperty == null)
                    continue;

                BuildClipDrawInfos(trackProperty, clipsProperty, rowInfo, contentWidth, visibleContentStartX, visibleContentEndX);
                DrawClipDrawInfos(trackEditor);
            }
        }

        private void BuildClipDrawInfos(SerializedProperty trackProperty, SerializedProperty clipsProperty, VisibleTrackRowInfo rowInfo, float contentWidth, float visibleContentStartX, float visibleContentEndX)
        {
            const float kClipCullPadding = 24f;
            _clipDrawInfoBuffer.Clear();
            _clipOverlapRectBuffer.Clear();
            for (int clipIndex = 0; clipIndex < clipsProperty.arraySize; clipIndex++)
            {
                SerializedProperty clipProperty = clipsProperty.GetArrayElementAtIndex(clipIndex);
                Rect clipRect = BuildClipRect(clipProperty, rowInfo, contentWidth);
                if (clipRect.xMax < visibleContentStartX - kClipCullPadding || clipRect.xMin > visibleContentEndX + kClipCullPadding)
                    continue;

                bool isClipSelected = _state._selection.IsClipSelected(rowInfo._trackPath, clipIndex);
                int overlapStartIndex = _clipOverlapRectBuffer.Count;
                int overlapCount = AppendClipOverlapRects(clipsProperty, rowInfo, clipIndex, contentWidth);
                _clipDrawInfoBuffer.Add(new ClipDrawInfo(trackProperty, clipProperty, clipRect, rowInfo._trackPath, rowInfo._rowIndex, clipIndex, isClipSelected, default, overlapStartIndex, overlapCount));
            }
        }

        private void DrawClipDrawInfos(ISequenceTrackEditor trackEditor)
        {
            for (int i = 0; i < _clipDrawInfoBuffer.Count; i++)
            {
                if (_clipDrawInfoBuffer[i]._isClipSelected)
                    continue;

                DrawClip(trackEditor, _clipDrawInfoBuffer[i]);
            }

            for (int i = 0; i < _clipDrawInfoBuffer.Count; i++)
            {
                if (_clipDrawInfoBuffer[i]._isClipSelected == false)
                    continue;

                DrawClip(trackEditor, _clipDrawInfoBuffer[i]);
            }
        }

        private void DrawClip(ISequenceTrackEditor trackEditor, ClipDrawInfo clipDrawInfo)
        {
            AddClipResizeCursorRects(clipDrawInfo._clipRect);

            SequenceClipAlert clipAlert = default;
            bool hasClipAlert = trackEditor is ISequenceClipAlertProvider clipAlertProvider
                && clipAlertProvider.TryGetClipAlert(clipDrawInfo._trackProperty, clipDrawInfo._clipProperty, out clipAlert);

            Color clipColor = trackEditor.TrackColor;
            if (clipDrawInfo._isClipSelected)
                clipColor = Color.Lerp(clipColor, Color.white, 0.2f);
            else if (clipDrawInfo.HasOverlap)
                clipColor = Color.Lerp(clipColor, new Color(0.95f, 0.24f, 0.18f, 1f), 0.16f);

            Color borderColor = clipDrawInfo._isClipSelected
                ? new Color(0.96f, 0.98f, 1f, 0.95f)
                : clipDrawInfo.HasOverlap
                    ? new Color(0.92f, 0.22f, 0.18f, 0.95f)
                    : new Color(0f, 0f, 0f, 0.45f);

            if (hasClipAlert)
                borderColor = clipAlert._borderColor;

            EditorGUI.DrawRect(clipDrawInfo._clipRect, clipColor);
            if (clipDrawInfo.HasOverlap)
            {
                int overlapEndIndex = clipDrawInfo._overlapStartIndex + clipDrawInfo._overlapCount;
                for (int overlapIndex = clipDrawInfo._overlapStartIndex; overlapIndex < overlapEndIndex; overlapIndex++)
                    DrawClipOverlapOverlay(_clipOverlapRectBuffer[overlapIndex], clipDrawInfo._isClipSelected);
            }

            DrawClipBorder(clipDrawInfo._clipRect, borderColor);

            trackEditor.DrawClipContents(clipDrawInfo._clipRect, clipDrawInfo._clipProperty, clipDrawInfo._isClipSelected);
            if (trackEditor is ISequenceClipKeyEditor keyEditor)
            {
                _selectedClipKeyHandleBuffer.Clear();
                for (int i = 0; i < _state._selection.SelectedKeyframeKeys.Count; i++)
                {
                    SequenceEditorKeyframeSelectionKey keyframeKey = _state._selection.SelectedKeyframeKeys[i];
                    if (string.Equals(keyframeKey._trackPath, clipDrawInfo._trackPath, StringComparison.Ordinal) == false || keyframeKey._clipIndex != clipDrawInfo._clipIndex)
                        continue;

                    _selectedClipKeyHandleBuffer.Add(keyframeKey._keyframeHandle);
                }

                keyEditor.DrawClipKeyframes(clipDrawInfo._clipRect, clipDrawInfo._clipProperty, _selectedClipKeyHandleBuffer);
            }
        }

        private void AddClipResizeCursorRects(Rect clipRect)
        {
            float handleWidth = Mathf.Min(kResizeHandleWidth, clipRect.width * 0.5f);
            if (handleWidth <= 0f)
                return;

            Rect leftHandleRect = new Rect(clipRect.xMin, clipRect.yMin, handleWidth, clipRect.height);
            Rect rightHandleRect = new Rect(clipRect.xMax - handleWidth, clipRect.yMin, handleWidth, clipRect.height);
            EditorGUIUtility.AddCursorRect(leftHandleRect, MouseCursor.ResizeHorizontal);
            EditorGUIUtility.AddCursorRect(rightHandleRect, MouseCursor.ResizeHorizontal);
        }

        private void DrawBoxSelectionRect()
        {
            if (HasActiveBoxSelection() == false)
                return;

            Rect selectionRect = GetNormalizedRect(_boxSelectionStartContentPosition, _boxSelectionCurrentContentPosition);
            if (selectionRect.width <= 0f || selectionRect.height <= 0f)
                return;

            Color fillColor = new Color(0.42f, 0.76f, 1f, 0.18f);
            Color outlineColor = new Color(0.58f, 0.84f, 1f, 0.9f);
            EditorGUI.DrawRect(selectionRect, fillColor);
            DrawClipBorder(selectionRect, outlineColor);
        }

        private int AppendClipOverlapRects(SerializedProperty clipsProperty, VisibleTrackRowInfo rowInfo, int clipIndex, float contentWidth)
        {
            SerializedProperty clipProperty = clipsProperty.GetArrayElementAtIndex(clipIndex);
            double clipStartTime = GetClipStartTime(clipProperty);
            double clipEndTime = clipStartTime + GetClipDuration(clipProperty);
            if (clipEndTime <= clipStartTime)
                return 0;

            _overlapIntervalBuffer.Clear();
            for (int otherClipIndex = 0; otherClipIndex < clipsProperty.arraySize; otherClipIndex++)
            {
                if (otherClipIndex == clipIndex)
                    continue;

                SerializedProperty otherClipProperty = clipsProperty.GetArrayElementAtIndex(otherClipIndex);
                double otherClipStartTime = GetClipStartTime(otherClipProperty);
                double otherClipEndTime = otherClipStartTime + GetClipDuration(otherClipProperty);
                if (otherClipEndTime <= otherClipStartTime)
                    continue;

                double intersectionStartTime = Math.Max(clipStartTime, otherClipStartTime);
                double intersectionEndTime = Math.Min(clipEndTime, otherClipEndTime);
                if (intersectionEndTime <= intersectionStartTime)
                    continue;

                _overlapIntervalBuffer.Add(new Vector2((float)intersectionStartTime, (float)intersectionEndTime));
            }

            if (_overlapIntervalBuffer.Count == 0)
                return 0;

            _overlapIntervalBuffer.Sort((left, right) => left.x.CompareTo(right.x));
            int overlapRectStartIndex = _clipOverlapRectBuffer.Count;
            double mergedStartTime = _overlapIntervalBuffer[0].x;
            double mergedEndTime = _overlapIntervalBuffer[0].y;
            for (int intervalIndex = 1; intervalIndex < _overlapIntervalBuffer.Count; intervalIndex++)
            {
                Vector2 interval = _overlapIntervalBuffer[intervalIndex];
                if (interval.x <= mergedEndTime)
                {
                    mergedEndTime = Math.Max(mergedEndTime, interval.y);
                    continue;
                }

                _clipOverlapRectBuffer.Add(BuildOverlapRect(mergedStartTime, mergedEndTime, rowInfo, contentWidth));
                mergedStartTime = interval.x;
                mergedEndTime = interval.y;
            }

            _clipOverlapRectBuffer.Add(BuildOverlapRect(mergedStartTime, mergedEndTime, rowInfo, contentWidth));
            return _clipOverlapRectBuffer.Count - overlapRectStartIndex;
        }

        private Rect BuildOverlapRect(double startTime, double endTime, VisibleTrackRowInfo rowInfo, float contentWidth)
        {
            return SequenceTimelineLayoutUtility.BuildClipRect(startTime, endTime - startTime, rowInfo._contentY, rowInfo._rowHeight, _state._pixelsPerSecond, contentWidth);
        }

        private int GetVisibleTrackStartIndex(float visibleStartY)
        {
            if (_visibleTrackRowBuffer.Count == 0)
                return 0;

            for (int i = 0; i < _visibleTrackRowBuffer.Count; i++)
            {
                VisibleTrackRowInfo rowInfo = _visibleTrackRowBuffer[i];
                if (rowInfo._contentY + rowInfo._rowHeight >= visibleStartY)
                    return i;
            }

            return _visibleTrackRowBuffer.Count - 1;
        }

        private int GetVisibleTrackEndIndex(float visibleEndY)
        {
            if (_visibleTrackRowBuffer.Count == 0)
                return 0;

            for (int i = 0; i < _visibleTrackRowBuffer.Count; i++)
            {
                VisibleTrackRowInfo rowInfo = _visibleTrackRowBuffer[i];
                if (rowInfo._contentY > visibleEndY)
                    return Mathf.Max(0, i - 1);
            }

            return _visibleTrackRowBuffer.Count - 1;
        }

        private static void DrawClipBorder(Rect clipRect, Color borderColor)
        {
            EditorGUI.DrawRect(new Rect(clipRect.x, clipRect.y, clipRect.width, 1f), borderColor);
            EditorGUI.DrawRect(new Rect(clipRect.x, clipRect.yMax - 1f, clipRect.width, 1f), borderColor);
            EditorGUI.DrawRect(new Rect(clipRect.x, clipRect.y, 1f, clipRect.height), borderColor);
            EditorGUI.DrawRect(new Rect(clipRect.xMax - 1f, clipRect.y, 1f, clipRect.height), borderColor);
        }

        private static void DrawClipOverlapOverlay(Rect overlapRect, bool isSelected)
        {
            Color fillColor = isSelected ? new Color(0.98f, 0.22f, 0.22f, 0.28f) : new Color(0.86f, 0.14f, 0.14f, 0.22f);
            Color stripeColor = isSelected ? new Color(1f, 0.88f, 0.88f, 0.42f) : new Color(1f, 0.72f, 0.72f, 0.30f);
            EditorGUI.DrawRect(overlapRect, fillColor);

            const float kStripeSpacing = 8f;
            GUI.BeginGroup(overlapRect);
            Handles.color = stripeColor;
            for (float stripeStart = -overlapRect.height; stripeStart < overlapRect.width; stripeStart += kStripeSpacing)
            {
                Vector3 startPoint = new Vector3(stripeStart, overlapRect.height, 0f);
                Vector3 endPoint = new Vector3(stripeStart + overlapRect.height, 0f, 0f);
                Handles.DrawLine(startPoint, endPoint, 1.2f);
            }
            GUI.EndGroup();
        }

        private void DrawPlayhead(float contentHeight)
        {
            float playheadX = SequenceTimelineLayoutUtility.TimeToPixel(_state._previewTime, _state._pixelsPerSecond);
            Rect playheadRect = new Rect(playheadX, 0f, 1f, contentHeight);
            EditorGUI.DrawRect(playheadRect, new Color(0.68f, 0.68f, 0.68f, 0.95f));
        }

        private void DrawHeaderPlayhead(float visibleWidth)
        {
            float playheadX = SequenceTimelineLayoutUtility.TimeToPixel(_state._previewTime, _state._pixelsPerSecond) - _state._timelineScroll.x;
            if (playheadX < 0f || playheadX > visibleWidth)
                return;

            Rect playheadRect = new Rect(playheadX, 0f, 1f, kTimelineRulerHeight);
            EditorGUI.DrawRect(playheadRect, new Color(0.68f, 0.68f, 0.68f, 0.95f));
        }

        private void DrawHeaderSequenceEndMarker(TimelineViewContext viewContext)
        {
            float endX = SequenceTimelineLayoutUtility.TimeToPixel(_state.Duration, _state._pixelsPerSecond) - _state._timelineScroll.x;
            if (endX < -10f || endX > viewContext._headerViewportRect.width + 10f)
                return;

            DrawSequenceEndMarkerVertical(endX, 0f, kTimelineRulerHeight);
            DrawSequenceEndHandle(endX);
        }

        private void DrawBodySequenceEndMarker(float contentHeight)
        {
            float endX = SequenceTimelineLayoutUtility.TimeToPixel(_state.Duration, _state._pixelsPerSecond);
            DrawSequenceEndMarkerVertical(endX, 0f, contentHeight);
            DrawSequenceEndMarkerBottom(endX, contentHeight);
        }

        private void DrawHeaderSequenceInactiveOverlay(TimelineViewContext viewContext)
        {
            float endX = SequenceTimelineLayoutUtility.TimeToPixel(_state.Duration, _state._pixelsPerSecond) - _state._timelineScroll.x;
            float overlayX = Mathf.Clamp(Mathf.Ceil(endX + 1f), 0f, viewContext._headerViewportRect.width);
            if (overlayX >= viewContext._headerViewportRect.width)
                return;

            Rect overlayRect = new Rect(overlayX, 0f, viewContext._headerViewportRect.width - overlayX, kTimelineRulerHeight);
            EditorGUI.DrawRect(overlayRect, new Color(0f, 0f, 0f, 0.28f));
        }

        private void DrawBodySequenceInactiveOverlay(Rect viewRect)
        {
            float endX = SequenceTimelineLayoutUtility.TimeToPixel(_state.Duration, _state._pixelsPerSecond);
            float overlayX = Mathf.Clamp(Mathf.Ceil(endX + 1f), 0f, viewRect.width);
            if (overlayX >= viewRect.width)
                return;

            Rect overlayRect = new Rect(overlayX, 0f, viewRect.width - overlayX, viewRect.height);
            EditorGUI.DrawRect(overlayRect, new Color(0f, 0f, 0f, 0.28f));
        }

        private static void DrawSequenceEndMarkerVertical(float x, float y, float height)
        {
            const float kLineThickness = 1f;
            Color markerColor = new Color(0.94f, 0.22f, 0.18f, 0.98f);
            float markerX = Mathf.Round(x);

            EditorGUI.DrawRect(new Rect(markerX, y, kLineThickness, height), markerColor);
        }

        private static void DrawSequenceEndHandle(float x)
        {
            Color markerColor = new Color(0.94f, 0.22f, 0.18f, 0.98f);
            float markerX = Mathf.Round(x);
            Vector3 topLeftPoint = new Vector3(markerX - kSequenceEndHandleWidth, 0f, 0f);
            Vector3 topRightPoint = new Vector3(markerX, 0f, 0f);
            Vector3 bottomRightPoint = new Vector3(markerX, kSequenceEndHandleHeight, 0f);

            Handles.color = markerColor;
            Handles.DrawAAConvexPolygon(topLeftPoint, topRightPoint, bottomRightPoint);
        }

        private static void DrawSequenceEndMarkerBottom(float x, float height)
        {
            const float kLineThickness = 1f;
            Color markerColor = new Color(0.94f, 0.22f, 0.18f, 0.98f);
            float markerX = Mathf.Round(x);
            float bottomY = Mathf.Max(0f, height - kLineThickness);

            EditorGUI.DrawRect(new Rect(markerX - kSequenceEndHandleWidth + kLineThickness, bottomY, kSequenceEndHandleWidth, kLineThickness), markerColor);
        }
    }
}