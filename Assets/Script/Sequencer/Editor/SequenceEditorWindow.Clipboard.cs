using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace GameFramework.SequencerEditor
{
    public sealed partial class SequenceEditorWindow
    {
        private enum ClipboardContentKind
        {
            None,
            Clips,
            Keyframes,
        }

        private readonly struct SequenceClipClipboardEntry
        {
            public readonly string _trackPath;
            public readonly Type _trackType;
            public readonly SequenceClipBase _clip;
            public readonly double _sequenceOffset;

            public SequenceClipClipboardEntry(string trackPath, Type trackType, SequenceClipBase clip, double sequenceOffset)
            {
                _trackPath = trackPath;
                _trackType = trackType;
                _clip = clip;
                _sequenceOffset = sequenceOffset;
            }
        }

        private sealed class SequenceClipClipboard
        {
            public readonly List<SequenceClipClipboardEntry> _entries;

            public SequenceClipClipboard(List<SequenceClipClipboardEntry> entries)
            {
                _entries = entries ?? new List<SequenceClipClipboardEntry>(0);
            }
        }

        private readonly struct SequenceKeyframeClipboardEntry
        {
            public readonly string _trackPath;
            public readonly int _clipIndex;
            public readonly Type _trackType;
            public readonly SequenceClipboardKeyframePayload _payload;
            public readonly double _sequenceOffset;

            public SequenceKeyframeClipboardEntry(string trackPath, int clipIndex, Type trackType, SequenceClipboardKeyframePayload payload, double sequenceOffset)
            {
                _trackPath = trackPath;
                _clipIndex = clipIndex;
                _trackType = trackType;
                _payload = payload;
                _sequenceOffset = sequenceOffset;
            }
        }

        private sealed class SequenceKeyframeClipboard
        {
            public readonly List<SequenceKeyframeClipboardEntry> _entries;

            public SequenceKeyframeClipboard(List<SequenceKeyframeClipboardEntry> entries)
            {
                _entries = entries ?? new List<SequenceKeyframeClipboardEntry>(0);
            }
        }

        private bool CopySelectionToClipboard()
        {
            if (_state._selection.HasKeyframeSelection)
                return CopySelectedKeyframesToClipboard();

            if (_state._selection.HasClipSelection)
                return CopySelectedClipsToClipboard();

            return false;
        }

        private bool PasteClipboard()
        {
            switch (_clipboardContentKind)
            {
                case ClipboardContentKind.Clips:
                    return PasteClipsFromClipboard();
                case ClipboardContentKind.Keyframes:
                    return PasteKeyframesFromClipboard();
                default:
                    return false;
            }
        }

        private bool HasClipClipboard()
        {
            return _clipboardContentKind == ClipboardContentKind.Clips && _clipClipboard != null && _clipClipboard._entries.Count > 0;
        }

        private bool HasKeyframeClipboard()
        {
            return _clipboardContentKind == ClipboardContentKind.Keyframes && _keyframeClipboard != null && _keyframeClipboard._entries.Count > 0;
        }

        private bool CopySelectedClipsToClipboard()
        {
            if (_state._selection.SelectedClipCount <= 0)
                return false;

            List<(string trackPath, Type trackType, SequenceClipBase clip, double startTime)> sourceEntries = new List<(string, Type, SequenceClipBase, double)>();
            double anchorTime = double.MaxValue;

            for (int i = 0; i < _state._selection.SelectedClipKeys.Count; i++)
            {
                SequenceEditorClipSelectionKey clipKey = _state._selection.SelectedClipKeys[i];
                SerializedProperty clipProperty = GetClipProperty(clipKey._trackPath, clipKey._clipIndex, out ISequenceTrackEditor trackEditor);
                if (clipProperty == null || trackEditor == null)
                    continue;

                SequenceClipBase sourceClip = CloneSequenceClip(GetClipObject(clipProperty));
                if (sourceClip == null)
                    continue;

                double startTime = GetClipStartTime(clipProperty);
                anchorTime = Math.Min(anchorTime, startTime);
                sourceEntries.Add((clipKey._trackPath, trackEditor.TrackType, sourceClip, startTime));
            }

            if (sourceEntries.Count == 0)
                return false;

            sourceEntries.Sort((left, right) =>
            {
                int timeCompare = left.startTime.CompareTo(right.startTime);
                if (timeCompare != 0)
                    return timeCompare;

                return string.Compare(left.trackPath, right.trackPath, StringComparison.Ordinal);
            });

            List<SequenceClipClipboardEntry> clipboardEntries = new List<SequenceClipClipboardEntry>(sourceEntries.Count);
            for (int i = 0; i < sourceEntries.Count; i++)
            {
                var sourceEntry = sourceEntries[i];
                clipboardEntries.Add(new SequenceClipClipboardEntry(sourceEntry.trackPath, sourceEntry.trackType, sourceEntry.clip, sourceEntry.startTime - anchorTime));
            }

            _clipClipboard = new SequenceClipClipboard(clipboardEntries);
            _keyframeClipboard = null;
            _clipboardContentKind = ClipboardContentKind.Clips;
            return true;
        }

        private bool PasteClipsFromClipboard()
        {
            if (HasClipClipboard() == false)
                return false;

            double pasteAnchorTime = _state.ClampTime(_state._previewTime);
            List<SequenceEditorClipSelectionKey> pastedClipKeys = new List<SequenceEditorClipSelectionKey>(_clipClipboard._entries.Count);
            bool isModified = ExecuteSequenceEdit("Paste Sequence Clip", () =>
            {
                for (int i = 0; i < _clipClipboard._entries.Count; i++)
                {
                    SequenceClipClipboardEntry clipboardEntry = _clipClipboard._entries[i];
                    SerializedProperty trackProperty = _state.GetTrackProperty(clipboardEntry._trackPath);
                    ISequenceTrackEditor trackEditor = SequenceTrackEditorRegistry.FindEditor(trackProperty);
                    if (trackEditor == null || trackEditor.TrackType != clipboardEntry._trackType)
                        continue;

                    SerializedProperty clipsProperty = trackEditor.GetClipsProperty(trackProperty);
                    if (clipsProperty == null)
                        continue;

                    SequenceClipBase pastedClip = CloneSequenceClip(clipboardEntry._clip);
                    if (pastedClip == null)
                        continue;

                    double targetStartTime = Math.Max(0d, pasteAnchorTime + clipboardEntry._sequenceOffset);
                    double duration = pastedClip.Duration;
                    if (HasClipOverlap(clipsProperty, targetStartTime, duration))
                        continue;

                    pastedClip._startTime = (float)targetStartTime;
                    int insertIndex = clipsProperty.arraySize;
                    clipsProperty.InsertArrayElementAtIndex(insertIndex);
                    SerializedProperty newClipProperty = clipsProperty.GetArrayElementAtIndex(insertIndex);
                    newClipProperty.boxedValue = pastedClip;
                    pastedClipKeys.Add(new SequenceEditorClipSelectionKey(clipboardEntry._trackPath, insertIndex));
                }
            });

            if (isModified == false)
                return false;

            ChangeSelectionToClips(pastedClipKeys);
            Repaint();
            return true;
        }

        private bool CopySelectedKeyframesToClipboard()
        {
            if (_state._selection.SelectedKeyframeCount <= 0)
                return false;

            List<(string trackPath, int clipIndex, Type trackType, SequenceClipboardKeyframePayload payload, double sequenceTime)> sourceEntries = new List<(string, int, Type, SequenceClipboardKeyframePayload, double)>();
            double anchorTime = double.MaxValue;

            for (int i = 0; i < _state._selection.SelectedKeyframeKeys.Count; i++)
            {
                SequenceEditorKeyframeSelectionKey keyframeKey = _state._selection.SelectedKeyframeKeys[i];
                SerializedProperty clipProperty = GetClipProperty(keyframeKey._trackPath, keyframeKey._clipIndex, out ISequenceTrackEditor trackEditor);
                if (clipProperty == null || trackEditor is ISequenceClipKeyEditor keyEditor == false)
                    continue;

                if (keyEditor.TryCopyKeyframe(clipProperty, keyframeKey._keyframeHandle, out SequenceClipboardKeyframePayload payload, out double localTime) == false)
                    continue;

                double sequenceTime = GetClipStartTime(clipProperty) + localTime;
                anchorTime = Math.Min(anchorTime, sequenceTime);
                sourceEntries.Add((keyframeKey._trackPath, keyframeKey._clipIndex, trackEditor.TrackType, payload, sequenceTime));
            }

            if (sourceEntries.Count == 0)
                return false;

            sourceEntries.Sort((left, right) =>
            {
                int timeCompare = left.sequenceTime.CompareTo(right.sequenceTime);
                if (timeCompare != 0)
                    return timeCompare;

                int trackCompare = string.Compare(left.trackPath, right.trackPath, StringComparison.Ordinal);
                if (trackCompare != 0)
                    return trackCompare;

                return left.clipIndex.CompareTo(right.clipIndex);
            });

            List<SequenceKeyframeClipboardEntry> clipboardEntries = new List<SequenceKeyframeClipboardEntry>(sourceEntries.Count);
            for (int i = 0; i < sourceEntries.Count; i++)
            {
                var sourceEntry = sourceEntries[i];
                clipboardEntries.Add(new SequenceKeyframeClipboardEntry(sourceEntry.trackPath, sourceEntry.clipIndex, sourceEntry.trackType, sourceEntry.payload, sourceEntry.sequenceTime - anchorTime));
            }

            _keyframeClipboard = new SequenceKeyframeClipboard(clipboardEntries);
            _clipClipboard = null;
            _clipboardContentKind = ClipboardContentKind.Keyframes;
            return true;
        }

        private bool PasteKeyframesFromClipboard()
        {
            if (HasKeyframeClipboard() == false)
                return false;

            double pasteAnchorTime = _state.ClampTime(_state._previewTime);
            List<SequenceEditorKeyframeSelectionKey> pastedKeyframeKeys = new List<SequenceEditorKeyframeSelectionKey>(_keyframeClipboard._entries.Count);
            bool isModified = ExecuteSequenceEdit("Paste Sequence Keyframe", () =>
            {
                for (int i = 0; i < _keyframeClipboard._entries.Count; i++)
                {
                    SequenceKeyframeClipboardEntry clipboardEntry = _keyframeClipboard._entries[i];
                    SerializedProperty clipProperty = GetClipProperty(clipboardEntry._trackPath, clipboardEntry._clipIndex, out ISequenceTrackEditor trackEditor);
                    if (clipProperty == null || trackEditor is ISequenceClipKeyEditor keyEditor == false)
                        continue;
                    if (trackEditor.TrackType != clipboardEntry._trackType)
                        continue;

                    double clipStartTime = GetClipStartTime(clipProperty);
                    double clipDuration = GetClipDuration(clipProperty);
                    double targetSequenceTime = pasteAnchorTime + clipboardEntry._sequenceOffset;
                    double targetLocalTime = targetSequenceTime - clipStartTime;
                    if (targetLocalTime < 0d || targetLocalTime > clipDuration)
                        continue;

                    if (keyEditor.TryPasteKeyframe(clipProperty, clipboardEntry._payload, targetLocalTime, out SequenceClipKeyHandle pastedKeyHandle) == false)
                        continue;

                    pastedKeyframeKeys.Add(new SequenceEditorKeyframeSelectionKey(clipboardEntry._trackPath, clipboardEntry._clipIndex, pastedKeyHandle));
                }
            });

            if (isModified == false)
                return false;

            ChangeSelectionToKeyframes(pastedKeyframeKeys);
            Repaint();
            return true;
        }

        private bool HasClipOverlap(SerializedProperty clipsProperty, double startTime, double duration)
        {
            if (clipsProperty == null)
                return false;

            double endTime = startTime + Math.Max(0d, duration);
            for (int i = 0; i < clipsProperty.arraySize; i++)
            {
                SerializedProperty clipProperty = clipsProperty.GetArrayElementAtIndex(i);
                if (clipProperty == null)
                    continue;

                double existingStartTime = GetClipStartTime(clipProperty);
                double existingEndTime = existingStartTime + GetClipDuration(clipProperty);
                if (endTime <= existingStartTime || startTime >= existingEndTime)
                    continue;

                return true;
            }

            return false;
        }

        private static SequenceClipBase CloneSequenceClip(SequenceClipBase sourceClip)
        {
            if (sourceClip == null)
                return null;

            string json = JsonUtility.ToJson(sourceClip);
            return JsonUtility.FromJson(json, sourceClip.GetType()) as SequenceClipBase;
        }
    }
}