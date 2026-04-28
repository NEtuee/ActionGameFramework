using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace GameFramework.SequencerEditor
{
    public sealed partial class SequenceEditorWindow
    {
        private void ShowAddTrackMenu()
        {
            ShowTrackListContextMenu(string.Empty);
        }

        private void ShowTrackListContextMenu(string trackPath)
        {
            GenericMenu menu = new GenericMenu();
            IReadOnlyList<ISequenceTrackEditor> editors = SequenceTrackEditorRegistry.TrackEditors;
            for (int i = 0; i < editors.Count; i++)
            {
                ISequenceTrackEditor editor = editors[i];
                menu.AddItem(new GUIContent($"Create New Track/{editor.MenuName}"), false, () => AddTrack(editor.TrackType));
            }

            SerializedProperty trackProperty = _state.GetTrackProperty(trackPath);
            SequenceBindingTrackBase bindingTrack = trackProperty != null ? trackProperty.managedReferenceValue as SequenceBindingTrackBase : null;
            if (bindingTrack != null)
            {
                menu.AddSeparator(string.Empty);
                IReadOnlyList<ISequenceTrackEditor> childTrackEditors = SequenceTrackEditorRegistry.GetChildTrackEditors(bindingTrack.GetType());
                for (int i = 0; i < childTrackEditors.Count; i++)
                {
                    ISequenceTrackEditor editor = childTrackEditors[i];
                    menu.AddItem(new GUIContent($"Create Child Track/{editor.MenuName}"), false, () => AddChildTrack(trackPath, editor.TrackType));
                }

                if (childTrackEditors.Count == 0)
                    menu.AddDisabledItem(new GUIContent("Create Child Track/No Registered Child Tracks"));

                SerializedProperty childTracksProperty = GetChildTracksProperty(trackProperty);
                if (childTracksProperty != null && childTracksProperty.arraySize > 0)
                {
                    menu.AddSeparator(string.Empty);
                    bool isExpanded = _state.IsTrackExpanded(trackPath);
                    menu.AddItem(new GUIContent(isExpanded ? "Collapse" : "Expand"), false, () =>
                    {
                        _state.SetTrackExpanded(trackPath, !isExpanded);
                        Repaint();
                    });
                }
            }

            menu.AddSeparator(string.Empty);
            if (string.IsNullOrWhiteSpace(trackPath) == false)
                menu.AddItem(new GUIContent("Delete Track"), false, () => DeleteTrackAtPath(trackPath));
            else
                menu.AddDisabledItem(new GUIContent("Delete Track"));

            menu.ShowAsContext();
        }

        private void ShowTimelineContextMenu(string trackPath, int clipIndex, double time)
        {
            GenericMenu menu = new GenericMenu();
            SerializedProperty trackProperty = _state.GetTrackProperty(trackPath);
            ISequenceTrackEditor trackEditor = SequenceTrackEditorRegistry.FindEditor(trackProperty);
            SerializedProperty clipsProperty = trackEditor != null ? trackEditor.GetClipsProperty(trackProperty) : null;
            if (trackEditor != null && clipsProperty != null)
            {
                double clampedTime = _state.ClampTime(time);
                menu.AddItem(new GUIContent("Create New Clip"), false, () => AddClipToTrack(trackPath, clampedTime));
            }
            else
            {
                menu.AddDisabledItem(new GUIContent("Create New Clip"));
            }

            if (HasClipClipboard())
                menu.AddItem(new GUIContent("Paste Clips"), false, () => PasteClipboard());
            else
                menu.AddDisabledItem(new GUIContent("Paste Clips"));

            menu.AddSeparator(string.Empty);
            if (clipIndex >= 0)
                menu.AddItem(new GUIContent(_state._selection.SelectedClipCount > 1 && _state._selection.IsClipSelected(trackPath, clipIndex) ? "Delete Selected Clips" : "Delete Clip"), false, () => TryDeleteSelection());
            else
                menu.AddDisabledItem(new GUIContent("Delete Clip"));

            menu.ShowAsContext();
        }

        private void ShowClipTimelineContextMenu(string trackPath, int clipIndex, Vector2 contentMousePosition, float contentWidth)
        {
            SerializedProperty clipProperty = GetClipProperty(trackPath, clipIndex, out ISequenceTrackEditor trackEditor);
            if (clipProperty == null || trackEditor == null)
            {
                ShowTimelineContextMenu(trackPath, clipIndex, 0d);
                return;
            }

            Rect clipRect = TryGetVisibleTrackRow(trackPath, out VisibleTrackRowInfo rowInfo)
                ? BuildClipRect(clipProperty, rowInfo, contentWidth)
                : BuildClipRect(clipProperty, 0f, kTrackHeight, contentWidth);
            GenericMenu menu = new GenericMenu();
            ISequenceClipKeyEditor keyEditor = trackEditor as ISequenceClipKeyEditor;
            if (keyEditor != null)
            {
                double localTime = GetClipLocalTimeAtContentPosition(clipProperty, contentMousePosition.x);
                if (keyEditor.TryGetKeyframeAtPosition(clipRect, clipProperty, contentMousePosition, out SequenceClipKeyHandle keyHandle))
                {
                    ChangeSelectionToKeyframe(trackPath, clipIndex, keyHandle);
                    menu.AddItem(new GUIContent(_state._selection.SelectedKeyframeCount > 1 && _state._selection.IsKeyframeSelected(trackPath, clipIndex, keyHandle) ? "Copy Selected Keyframes" : $"Copy {keyEditor.KeyframeMenuName}"), false, () => CopySelectionToClipboard());
                    if (HasKeyframeClipboard())
                        menu.AddItem(new GUIContent("Paste Keyframes"), false, () => PasteClipboard());
                    else
                        menu.AddDisabledItem(new GUIContent("Paste Keyframes"));
                    menu.AddSeparator(string.Empty);
                    menu.AddItem(new GUIContent($"Delete {keyEditor.KeyframeMenuName}"), false, () =>
                    {
                        ExecuteSequenceEdit("Delete Sequence Keyframe", () =>
                        {
                            keyEditor.DeleteKeyframe(_state._serializedObject, keyHandle);
                        });
                        ChangeSelectionToClip(trackPath, clipIndex);
                        Repaint();
                    });
                    menu.AddSeparator(string.Empty);
                }
                else
                {
                    menu.AddItem(new GUIContent(_state._selection.SelectedClipCount > 1 && _state._selection.IsClipSelected(trackPath, clipIndex) ? "Copy Selected Clips" : "Copy Clip"), false, () =>
                    {
                        ChangeSelectionToClip(trackPath, clipIndex);
                        CopySelectionToClipboard();
                    });
                    if (HasClipClipboard())
                        menu.AddItem(new GUIContent("Paste Clips"), false, () => PasteClipboard());
                    else
                        menu.AddDisabledItem(new GUIContent("Paste Clips"));
                    menu.AddSeparator(string.Empty);
                }

                menu.AddItem(new GUIContent($"Add {keyEditor.KeyframeMenuName}"), false, () =>
                {
                    AddKeyframeToClipAtPosition(trackPath, clipIndex, clipRect, contentMousePosition);
                });
                menu.AddSeparator(string.Empty);
            }

            if (keyEditor == null)
            {
                menu.AddItem(new GUIContent(_state._selection.SelectedClipCount > 1 && _state._selection.IsClipSelected(trackPath, clipIndex) ? "Copy Selected Clips" : "Copy Clip"), false, () =>
                {
                    ChangeSelectionToClip(trackPath, clipIndex);
                    CopySelectionToClipboard();
                });
                if (HasClipClipboard())
                    menu.AddItem(new GUIContent("Paste Clips"), false, () => PasteClipboard());
                else
                    menu.AddDisabledItem(new GUIContent("Paste Clips"));
                menu.AddSeparator(string.Empty);
            }

            menu.AddItem(new GUIContent("Delete Clip"), false, () => DeleteClipAtIndex(trackPath, clipIndex));
            menu.ShowAsContext();
        }

        private bool AddKeyframeToClipAtPosition(string trackPath, int clipIndex, Rect clipRect, Vector2 contentMousePosition)
        {
            SerializedProperty clipProperty = GetClipProperty(trackPath, clipIndex, out ISequenceTrackEditor trackEditor);
            if (clipProperty == null || trackEditor is ISequenceClipKeyEditor keyEditor == false)
                return false;

            double localTime = GetClipLocalTimeAtContentPosition(clipProperty, contentMousePosition.x);
            SequenceClipKeyHandle createdKeyHandle = default;
            bool isModified = ExecuteSequenceEdit("Add Sequence Keyframe", () =>
            {
                if (keyEditor is ISequenceLaneAwareClipKeyEditor laneAwareKeyEditor)
                    laneAwareKeyEditor.AddKeyframeAtPosition(clipRect, clipProperty, contentMousePosition, localTime, out createdKeyHandle);
                else
                    keyEditor.AddKeyframe(clipProperty, localTime, out createdKeyHandle);
            });

            if (isModified == false || createdKeyHandle.IsValid == false)
                return false;

            ChangeSelectionToKeyframe(trackPath, clipIndex, createdKeyHandle);
            Repaint();
            return true;
        }

        private void AddTrack(Type trackType)
        {
            if (trackType == null)
                return;

            int insertIndex = -1;
            bool isModified = ExecuteSequenceEdit("Add Sequence Track", () =>
            {
                SerializedProperty tracksProperty = _state.GetTracksProperty();
                if (tracksProperty == null)
                    return;

                insertIndex = tracksProperty.arraySize;
                tracksProperty.InsertArrayElementAtIndex(insertIndex);
                SerializedProperty newTrackProperty = tracksProperty.GetArrayElementAtIndex(insertIndex);
                newTrackProperty.managedReferenceValue = Activator.CreateInstance(trackType);
            });

            if (isModified == false || insertIndex < 0)
                return;

            SerializedProperty newTrackProperty = _state.GetTrackProperty(insertIndex);
            ChangeSelectionToTrack(newTrackProperty != null ? newTrackProperty.propertyPath : string.Empty);
            Repaint();
        }

        private void AddChildTrack(string parentTrackPath, Type trackType)
        {
            if (string.IsNullOrWhiteSpace(parentTrackPath) || trackType == null)
                return;

            string newTrackPath = string.Empty;
            bool isModified = ExecuteSequenceEdit("Add Sequence Child Track", () =>
            {
                SerializedProperty parentTrackProperty = _state.GetTrackProperty(parentTrackPath);
                SerializedProperty childTracksProperty = GetChildTracksProperty(parentTrackProperty);
                if (childTracksProperty == null)
                    return;

                int insertIndex = childTracksProperty.arraySize;
                childTracksProperty.InsertArrayElementAtIndex(insertIndex);
                SerializedProperty newTrackProperty = childTracksProperty.GetArrayElementAtIndex(insertIndex);
                newTrackProperty.managedReferenceValue = Activator.CreateInstance(trackType);
                newTrackPath = newTrackProperty.propertyPath;
                _state.SetTrackExpanded(parentTrackPath, true);
            });

            if (isModified == false || string.IsNullOrWhiteSpace(newTrackPath))
                return;

            ChangeSelectionToTrack(newTrackPath);
            Repaint();
        }

        private void AddClipToTrack(string trackPath, double time)
        {
            int insertIndex = -1;
            double clampedTime = _state.ClampTime(time);
            bool isModified = ExecuteSequenceEdit("Add Sequence Clip", () =>
            {
                SerializedProperty trackProperty = _state.GetTrackProperty(trackPath);
                ISequenceTrackEditor trackEditor = SequenceTrackEditorRegistry.FindEditor(trackProperty);
                if (trackEditor == null)
                    return;

                SerializedProperty clipsProperty = trackEditor.GetClipsProperty(trackProperty);
                if (clipsProperty == null)
                    return;

                insertIndex = clipsProperty.arraySize;
                clipsProperty.InsertArrayElementAtIndex(insertIndex);
                SerializedProperty clipProperty = clipsProperty.GetArrayElementAtIndex(insertIndex);
                trackEditor.InitializeNewClip(clipProperty, clampedTime);
            });

            if (isModified == false || insertIndex < 0)
                return;

            ChangeSelectionToClip(trackPath, insertIndex);
            Repaint();
        }

        private bool TryDeleteSelection()
        {
            if (_state._sequenceAsset == null || _state._serializedObject == null)
                return false;

            if (_state._selection.HasKeyframeSelection)
                return DeleteSelectedKeyframe();

            if (_state._selection.HasClipSelection)
                return DeleteSelectedClip();

            if (_state._selection.HasTrackSelection)
                return DeleteSelectedTrack();

            return false;
        }

        private bool DeleteSelectedTrack()
        {
            return DeleteTrackAtPath(_state._selection._trackPath);
        }

        private bool DeleteSelectedClip()
        {
            if (_state._selection.SelectedClipCount > 1)
                return DeleteSelectedClips();

            return DeleteClipAtIndex(_state._selection._trackPath, _state._selection._clipIndex);
        }

        private bool DeleteSelectedKeyframe()
        {
            if (_state._selection.SelectedKeyframeCount <= 0)
                return false;

            List<SequenceEditorKeyframeSelectionKey> selectedKeyframeKeys = new List<SequenceEditorKeyframeSelectionKey>(_state._selection.SelectedKeyframeKeys);
            bool isModified = ExecuteSequenceEdit("Delete Sequence Keyframe", () =>
            {
                for (int i = 0; i < selectedKeyframeKeys.Count; i++)
                {
                    SequenceEditorKeyframeSelectionKey keyframeKey = selectedKeyframeKeys[i];
                    SerializedProperty clipProperty = GetClipProperty(keyframeKey._trackPath, keyframeKey._clipIndex, out ISequenceTrackEditor trackEditor);
                    if (clipProperty == null || trackEditor is ISequenceClipKeyEditor keyEditor == false)
                        continue;

                    keyEditor.DeleteKeyframe(_state._serializedObject, keyframeKey._keyframeHandle);
                }
            });

            if (isModified == false)
                return false;

            ChangeSelectionToClip(_state._selection._trackPath, _state._selection._clipIndex);
            Repaint();
            return true;
        }

        private bool DeleteSelectedClips()
        {
            List<SequenceEditorClipSelectionKey> selectedClipKeys = new List<SequenceEditorClipSelectionKey>(_state._selection.SelectedClipKeys);
            if (selectedClipKeys.Count == 0)
                return false;

            selectedClipKeys.Sort((left, right) =>
            {
                int trackCompare = string.Compare(right._trackPath, left._trackPath, StringComparison.Ordinal);
                return trackCompare != 0 ? trackCompare : right._clipIndex.CompareTo(left._clipIndex);
            });

            bool isModified = ExecuteSequenceEdit("Delete Sequence Clips", () =>
            {
                for (int i = 0; i < selectedClipKeys.Count; i++)
                {
                    SequenceEditorClipSelectionKey clipKey = selectedClipKeys[i];
                    SerializedProperty trackProperty = _state.GetTrackProperty(clipKey._trackPath);
                    ISequenceTrackEditor trackEditor = SequenceTrackEditorRegistry.FindEditor(trackProperty);
                    if (trackProperty == null || trackEditor == null)
                        continue;

                    SerializedProperty clipsProperty = trackEditor.GetClipsProperty(trackProperty);
                    if (clipsProperty == null || clipKey._clipIndex < 0 || clipKey._clipIndex >= clipsProperty.arraySize)
                        continue;

                    clipsProperty.DeleteArrayElementAtIndex(clipKey._clipIndex);
                }
            });

            if (isModified == false)
                return false;

            ClearSelection();
            Repaint();
            return true;
        }

        private bool DeleteTrackAtPath(string trackPath)
        {
            string nextTrackPath = string.Empty;
            CharacterActorBindingTrack deletedCharacterBindingTrack = null;
            SerializedProperty deletedTrackProperty = _state.GetTrackProperty(trackPath);
            if (deletedTrackProperty != null)
                deletedCharacterBindingTrack = deletedTrackProperty.managedReferenceValue as CharacterActorBindingTrack;

            bool isModified = ExecuteSequenceEdit("Delete Sequence Track", () =>
            {
                if (TryGetTrackCollectionProperty(trackPath, out SerializedProperty collectionProperty, out int trackIndex) == false)
                    return;
                if (trackIndex < 0 || trackIndex >= collectionProperty.arraySize)
                    return;

                collectionProperty.DeleteArrayElementAtIndex(trackIndex);
                int nextTrackIndex = Mathf.Min(trackIndex, collectionProperty.arraySize - 1);
                if (nextTrackIndex >= 0)
                    nextTrackPath = collectionProperty.GetArrayElementAtIndex(nextTrackIndex).propertyPath;
            });

            if (isModified == false)
                return false;

            if (deletedCharacterBindingTrack != null && CharacterSpawnBindingEditorUtility.TryRemoveSequenceEntryByBindingTrack(_state._sequenceAsset, deletedCharacterBindingTrack._bindingId, deletedCharacterBindingTrack._bindingKey))
                CharacterSpawnBindingEditorUtility.RepaintSequenceEditors(_state._sequenceAsset);

            if (string.IsNullOrWhiteSpace(nextTrackPath) == false)
                ChangeSelectionToTrack(nextTrackPath);
            else
                ClearSelection();

            Repaint();
            return true;
        }

        private bool DeleteClipAtIndex(string trackPath, int clipIndex)
        {
            int nextClipIndex = -1;
            bool isModified = ExecuteSequenceEdit("Delete Sequence Clip", () =>
            {
                SerializedProperty trackProperty = _state.GetTrackProperty(trackPath);
                ISequenceTrackEditor trackEditor = SequenceTrackEditorRegistry.FindEditor(trackProperty);
                if (trackProperty == null || trackEditor == null)
                    return;

                SerializedProperty clipsProperty = trackEditor.GetClipsProperty(trackProperty);
                if (clipsProperty == null || clipIndex < 0 || clipIndex >= clipsProperty.arraySize)
                    return;

                clipsProperty.DeleteArrayElementAtIndex(clipIndex);
                nextClipIndex = Mathf.Min(clipIndex, clipsProperty.arraySize - 1);
            });

            if (isModified == false)
                return false;

            if (nextClipIndex >= 0)
                ChangeSelectionToClip(trackPath, nextClipIndex);
            else
                ChangeSelectionToTrack(trackPath);

            Repaint();
            return true;
        }

        private void ChangeSelectionToTrack(string trackPath)
        {
            CommitDetailPanelEditing();
            bool isSelectionChanged = _state.SelectTrack(trackPath);

            if (isSelectionChanged)
                ReleaseDetailPanelFocus();

            SyncHierarchySelectionForSelectedTrack();
            if (isSelectionChanged)
                Repaint();
        }

        private void ChangeSelectionToClip(string trackPath, int clipIndex)
        {
            CommitDetailPanelEditing();
            bool isSelectionChanged = _state.SelectClip(trackPath, clipIndex);

            if (isSelectionChanged)
                ReleaseDetailPanelFocus();

            if (isSelectionChanged)
                Repaint();
        }

        private void ChangeSelectionToKeyframe(string trackPath, int clipIndex, SequenceClipKeyHandle keyHandle)
        {
            CommitDetailPanelEditing();
            bool isSelectionChanged = _state.SelectKeyframe(trackPath, clipIndex, keyHandle);

            if (isSelectionChanged)
                ReleaseDetailPanelFocus();

            if (isSelectionChanged)
                Repaint();
        }

        private void ChangeSelectionToKeyframes(IReadOnlyList<SequenceEditorKeyframeSelectionKey> keyframeKeys)
        {
            CommitDetailPanelEditing();
            bool isSelectionChanged = _state.SelectKeyframes(keyframeKeys);

            if (isSelectionChanged)
                ReleaseDetailPanelFocus();

            if (isSelectionChanged)
                Repaint();
        }

        private void ChangeSelectionToClips(IReadOnlyList<SequenceEditorClipSelectionKey> clipKeys)
        {
            CommitDetailPanelEditing();
            bool isSelectionChanged = _state.SelectClips(clipKeys);

            if (isSelectionChanged)
                ReleaseDetailPanelFocus();

            if (isSelectionChanged)
                Repaint();
        }

        private void ToggleKeyframeSelection(string trackPath, int clipIndex, SequenceClipKeyHandle keyHandle)
        {
            CommitDetailPanelEditing();
            bool isSelectionChanged = _state._selection.ToggleKeyframeSelection(trackPath, clipIndex, keyHandle);

            if (isSelectionChanged)
                ReleaseDetailPanelFocus();

            if (isSelectionChanged)
                Repaint();
        }

        private void ToggleClipSelection(string trackPath, int clipIndex)
        {
            CommitDetailPanelEditing();
            bool isSelectionChanged = _state._selection.ToggleClipSelection(trackPath, clipIndex);

            if (isSelectionChanged)
                ReleaseDetailPanelFocus();

            if (isSelectionChanged)
                Repaint();
        }

        private void ClearSelection()
        {
            CommitDetailPanelEditing();
            bool isSelectionChanged = _state.ClearSelection();

            if (isSelectionChanged)
                ReleaseDetailPanelFocus();

            if (isSelectionChanged)
                Repaint();
        }

        private void CommitDetailPanelEditing()
        {
            _state.ApplyModifiedProperties();
        }

        private bool ExecuteSequenceEdit(string undoName, Action editAction)
        {
            if (_state._sequenceAsset == null || _state._serializedObject == null)
                return false;
            if (editAction == null)
                return false;

            Undo.RegisterCompleteObjectUndo(_state._sequenceAsset, undoName);
            _state._serializedObject.Update();
            editAction();
            return _state.ApplyModifiedProperties();
        }

        private static void ReleaseDetailPanelFocus()
        {
            GUI.FocusControl(string.Empty);
            GUIUtility.hotControl = 0;
            GUIUtility.keyboardControl = 0;
            EditorGUIUtility.editingTextField = false;
        }

        private static void SaveCurrentSequence(SequenceEditorWindow window)
        {
            if (window == null)
                return;

            window.CommitDetailPanelEditing();
            ReleaseDetailPanelFocus();
            window.SaveCurrentSequence();
        }

        private static void DeleteCurrentSelection(SequenceEditorWindow window)
        {
            if (window == null)
                return;

            window.TryDeleteSelection();
        }

        private static void CopyCurrentSelection(SequenceEditorWindow window)
        {
            if (window == null)
                return;

            window.CopySelectionToClipboard();
        }

        private static void PasteCurrentClipboard(SequenceEditorWindow window)
        {
            if (window == null)
                return;

            window.PasteClipboard();
        }

        private static void PerformUndo(SequenceEditorWindow window)
        {
            if (window == null)
                return;

            Undo.PerformUndo();
        }

        private static void PerformRedo(SequenceEditorWindow window)
        {
            if (window == null)
                return;

            Undo.PerformRedo();
        }

        private static void TogglePreviewPlayPause(SequenceEditorWindow window)
        {
            if (window == null)
                return;

            window.TogglePreviewPlayPause();
        }

        private static void MovePlayheadToStart(SequenceEditorWindow window)
        {
            if (window == null)
                return;

            window.MovePlayheadToStart();
        }

        private void SaveCurrentSequence()
        {
            if (_state._sequenceAsset == null)
                return;

            if (SequenceStageContext.IsActive)
            {
                SequenceStageContext.Save();
            }
            else
            {
                EditorUtility.SetDirty(_state._sequenceAsset);
                AssetDatabase.SaveAssetIfDirty(_state._sequenceAsset);
            }

            Repaint();
        }

        private void TogglePreviewPlayPause()
        {
            if (_state._sequenceAsset == null)
                return;

            if (_state._isPreviewPlaying)
                _state.PausePreview();
            else
                _state.StartPreview();

            Repaint();
        }

        private void MovePlayheadToStart()
        {
            if (_state._sequenceAsset == null)
                return;

            _state.SetPreviewTime(0d);
            Repaint();
        }
    }
}
