using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using GameFramework.EditorTools;

namespace GameFramework.SequencerEditor
{
    public sealed partial class SequenceEditorWindow
    {
        private void DrawTrackListPanel(Rect rect)
        {
            bool previousGuiEnabled = GUI.enabled;
            GUI.enabled = true;

            GUI.Box(rect, GUIContent.none);
            EditorGUI.DrawRect(rect, GetPanelBodyColor());

            Rect headerRect = new Rect(rect.x, rect.y, rect.width, kTimelineRulerHeight);
            EditorGUI.DrawRect(headerRect, GetPanelHeaderColor(EditorPanelFocus.TrackList));
            GUI.Label(new Rect(headerRect.x + 8f, headerRect.y + 3f, headerRect.width - 16f, headerRect.height - 6f), "Tracks", EditorStyles.boldLabel);

            Rect bodyRect = new Rect(rect.x, rect.y + kTimelineRulerHeight, rect.width, rect.height - kTimelineRulerHeight);

            HandleTrackListContextMenu(rect, bodyRect);
            HandleTrackListLeftClick(bodyRect);
            HandleTrackListMouseDrag(bodyRect);
            HandleTrackListMouseUp();
            HandleTrackListDragAndDrop(rect);

            HandleTrackListScrollWheel(bodyRect);
            _state._trackListScroll = new Vector2(0f, _state._timelineScroll.y);
            RefreshVisibleTrackRows();

            GUI.BeginGroup(bodyRect);

            for (int i = 0; i < _visibleTrackRowBuffer.Count; i++)
            {
                VisibleTrackRowInfo rowInfo = _visibleTrackRowBuffer[i];
                Rect rowRect = new Rect(0f, rowInfo._contentY - _state._timelineScroll.y, bodyRect.width, rowInfo._rowHeight);
                bool isSelected = _state._selection.IsTrackSelected(rowInfo._trackPath);

                if (rowRect.yMax < 0f || rowRect.yMin > bodyRect.height)
                    continue;

                EditorGUI.DrawRect(rowRect, isSelected ? new Color(0.23f, 0.32f, 0.42f) : (i % 2 == 0 ? new Color(0.15f, 0.15f, 0.15f) : new Color(0.13f, 0.13f, 0.13f)));

                SerializedProperty trackProperty = rowInfo._trackProperty;
                ISequenceTrackEditor trackEditor = SequenceTrackEditorRegistry.FindEditor(trackProperty);
                string label = trackEditor != null ? trackEditor.GetTrackLabel(trackProperty) : $"Track {i + 1}";
                BindingTrackValidationState validationState = GetBindingTrackValidationState(trackProperty);
                if (validationState == BindingTrackValidationState.Missing)
                    label = $"{label} [Missing]";

                float indent = rowInfo._depth * 16f;
                if (rowInfo._hasChildren)
                {
                    Rect foldoutRect = GetTrackFoldoutRect(rowRect, rowInfo._depth);
                    bool isExpanded = EditorGUI.Foldout(foldoutRect, rowInfo._isExpanded, GUIContent.none, false);
                    if (isExpanded != rowInfo._isExpanded)
                    {
                        _state.SetTrackExpanded(rowInfo._trackPath, isExpanded);
                        if (isExpanded == false && _state._selection._trackPath.StartsWith(rowInfo._trackPath + ".", StringComparison.Ordinal))
                            ChangeSelectionToTrack(rowInfo._trackPath);
                        Repaint();
                    }
                }

                GUIStyle labelStyle = validationState == BindingTrackValidationState.Missing
                    ? GetMissingTrackLabelStyle(isSelected)
                    : EditorStyles.label;
                bool isRecordable = trackEditor is ISequenceRecordableClipTrackEditor;
                if (isRecordable)
                    DrawTrackRecordButton(rowRect, rowInfo._trackPath);

                float labelWidth = rowRect.width - 32f - indent - (isRecordable ? (kTrackRecordButtonWidth + 10f) : 0f);
                GUI.Label(new Rect(rowRect.x + 24f + indent, rowRect.y + ((rowRect.height - 20f) * 0.5f), labelWidth, 20f), label, labelStyle);
            }

            DrawTrackReorderGuide(bodyRect);

            GUI.EndGroup();
            GUI.enabled = previousGuiEnabled;
        }

        private void DrawTrackReorderGuide(Rect bodyRect)
        {
            if (_dragMode != DragMode.MoveTrack)
                return;
            if (_trackReorderInsertIndex < 0 || _trackReorderGuideContentY < 0f)
                return;

            float guideY = _trackReorderGuideContentY - _state._timelineScroll.y;
            if (guideY < -2f || guideY > bodyRect.height + 2f)
                return;

            EditorGUI.DrawRect(new Rect(6f, guideY - 1f, Mathf.Max(0f, bodyRect.width - 12f), 2f), new Color(0.42f, 0.76f, 1.00f, 0.95f));
        }

        private void DrawTrackRecordButton(Rect rowRect, string trackPath)
        {
            Rect buttonRect = GetTrackRecordButtonRect(rowRect);
            bool isArmed = string.IsNullOrWhiteSpace(trackPath) == false && _armedRecordTrackPaths.Contains(trackPath);
            Color previousColor = GUI.color;
            GUI.color = isArmed ? new Color(0.86f, 0.24f, 0.24f, 1f) : new Color(0.55f, 0.55f, 0.55f, 1f);
            GUI.Box(buttonRect, "R", EditorStyles.miniButton);
            GUI.color = previousColor;
        }

        private static Rect GetTrackRecordButtonRect(Rect rowRect)
        {
            return new Rect(
                rowRect.xMax - kTrackRecordButtonWidth - 6f,
                rowRect.y + ((rowRect.height - kTrackRecordButtonWidth) * 0.5f),
                kTrackRecordButtonWidth,
                kTrackRecordButtonWidth);
        }

        private void HandleTrackListLeftClick(Rect bodyRect)
        {
            Event currentEvent = Event.current;
            if (currentEvent.type != EventType.MouseDown || currentEvent.button != 0)
                return;
            if (bodyRect.Contains(currentEvent.mousePosition) == false)
                return;

            Vector2 contentMousePosition = ConvertPanelMouseToContentPosition(bodyRect, currentEvent.mousePosition, new Vector2(0f, _state._timelineScroll.y));
            if (TryGetVisibleTrackRowAtPosition(contentMousePosition.y, out VisibleTrackRowInfo rowInfo) == false)
            {
                ReleaseDetailPanelFocus();
                ClearSelection();
                currentEvent.Use();
                return;
            }

            if (TryToggleTrackExpansion(rowInfo, contentMousePosition))
            {
                currentEvent.Use();
                Repaint();
                return;
            }

            if (TryToggleTrackRecording(rowInfo, contentMousePosition))
            {
                currentEvent.Use();
                Repaint();
                return;
            }

            ChangeSelectionToTrack(rowInfo._trackPath);
            BeginTrackReorder(rowInfo, currentEvent.mousePosition);
            currentEvent.Use();
        }

        private void BeginTrackReorder(VisibleTrackRowInfo rowInfo, Vector2 mousePosition)
        {
            _dragMode = DragMode.MoveTrack;
            _dragTrackIndex = rowInfo._rowIndex;
            _dragTrackPath = rowInfo._trackPath;
            _dragMouseDownPosition = mousePosition;
            _trackReorderCollectionPath = string.Empty;
            _trackReorderInsertIndex = -1;
            _trackReorderGuideContentY = -1f;
        }

        private void HandleTrackListMouseDrag(Rect bodyRect)
        {
            Event currentEvent = Event.current;
            if (currentEvent.type != EventType.MouseDrag || currentEvent.button != 0)
                return;
            if (_dragMode != DragMode.MoveTrack)
                return;
            if (string.IsNullOrWhiteSpace(_dragTrackPath))
                return;

            UpdateTrackReorderTarget(bodyRect, currentEvent.mousePosition);
            currentEvent.Use();
            Repaint();
        }

        private void HandleTrackListMouseUp()
        {
            Event currentEvent = Event.current;
            if (currentEvent.type != EventType.MouseUp || currentEvent.button != 0)
                return;
            if (_dragMode != DragMode.MoveTrack)
                return;

            bool isReordered = CommitTrackReorder();
            ResetDragState();
            currentEvent.Use();

            if (isReordered == false)
                Repaint();
        }

        private void UpdateTrackReorderTarget(Rect bodyRect, Vector2 mousePosition)
        {
            if (TryGetTrackCollectionProperty(_dragTrackPath, out SerializedProperty draggedCollectionProperty, out int draggedTrackIndex) == false)
            {
                ClearTrackReorderTarget();
                return;
            }

            Vector2 contentMousePosition = ConvertPanelMouseToContentPosition(bodyRect, mousePosition, new Vector2(0f, _state._timelineScroll.y));
            if (TryResolveTrackReorderTarget(contentMousePosition.y, draggedCollectionProperty.propertyPath, out int insertIndex, out float guideContentY) == false)
            {
                ClearTrackReorderTarget();
                return;
            }

            if (insertIndex == draggedTrackIndex || insertIndex == draggedTrackIndex + 1)
            {
                ClearTrackReorderTarget();
                return;
            }

            _trackReorderCollectionPath = draggedCollectionProperty.propertyPath;
            _trackReorderInsertIndex = insertIndex;
            _trackReorderGuideContentY = guideContentY;
        }

        private bool TryResolveTrackReorderTarget(float contentY, string collectionPath, out int insertIndex, out float guideContentY)
        {
            insertIndex = -1;
            guideContentY = -1f;
            if (string.IsNullOrWhiteSpace(collectionPath))
                return false;

            RefreshVisibleTrackRows();
            if (_visibleTrackRowBuffer.Count == 0)
                return false;

            if (TryGetVisibleTrackRowAtPosition(contentY, out VisibleTrackRowInfo rowInfo))
            {
                if (TryGetTrackCollectionProperty(rowInfo._trackPath, out SerializedProperty targetCollectionProperty, out int targetTrackIndex) == false)
                    return false;
                if (string.Equals(targetCollectionProperty.propertyPath, collectionPath, StringComparison.Ordinal) == false)
                    return false;

                bool insertAfter = contentY >= rowInfo._contentY + (rowInfo._rowHeight * 0.5f);
                insertIndex = insertAfter ? targetTrackIndex + 1 : targetTrackIndex;
                guideContentY = insertAfter ? rowInfo._contentY + rowInfo._rowHeight : rowInfo._contentY;
                return true;
            }

            for (int i = _visibleTrackRowBuffer.Count - 1; i >= 0; i--)
            {
                VisibleTrackRowInfo candidateRowInfo = _visibleTrackRowBuffer[i];
                if (TryGetTrackCollectionProperty(candidateRowInfo._trackPath, out SerializedProperty targetCollectionProperty, out int targetTrackIndex) == false)
                    continue;
                if (string.Equals(targetCollectionProperty.propertyPath, collectionPath, StringComparison.Ordinal) == false)
                    continue;

                if (contentY < candidateRowInfo._contentY)
                {
                    insertIndex = targetTrackIndex;
                    guideContentY = candidateRowInfo._contentY;
                }
                else
                {
                    insertIndex = targetTrackIndex + 1;
                    guideContentY = candidateRowInfo._contentY + candidateRowInfo._rowHeight;
                }

                return true;
            }

            return false;
        }

        private void ClearTrackReorderTarget()
        {
            _trackReorderCollectionPath = string.Empty;
            _trackReorderInsertIndex = -1;
            _trackReorderGuideContentY = -1f;
        }

        private bool CommitTrackReorder()
        {
            if (string.IsNullOrWhiteSpace(_dragTrackPath))
                return false;
            if (string.IsNullOrWhiteSpace(_trackReorderCollectionPath))
                return false;
            if (_trackReorderInsertIndex < 0)
                return false;

            string movedTrackPath = string.Empty;
            bool isModified = ExecuteSequenceEdit("Reorder Sequence Track", () =>
            {
                if (TryGetTrackCollectionProperty(_dragTrackPath, out SerializedProperty collectionProperty, out int trackIndex) == false)
                    return;
                if (string.Equals(collectionProperty.propertyPath, _trackReorderCollectionPath, StringComparison.Ordinal) == false)
                    return;
                if (trackIndex < 0 || trackIndex >= collectionProperty.arraySize)
                    return;

                int insertIndex = Mathf.Clamp(_trackReorderInsertIndex, 0, collectionProperty.arraySize);
                if (insertIndex == trackIndex || insertIndex == trackIndex + 1)
                    return;

                int destinationIndex = insertIndex > trackIndex ? insertIndex - 1 : insertIndex;
                collectionProperty.MoveArrayElement(trackIndex, destinationIndex);
                if (destinationIndex >= 0 && destinationIndex < collectionProperty.arraySize)
                    movedTrackPath = collectionProperty.GetArrayElementAtIndex(destinationIndex).propertyPath;
            });

            if (isModified == false)
                return false;

            if (string.IsNullOrWhiteSpace(movedTrackPath) == false)
                ChangeSelectionToTrack(movedTrackPath);

            Repaint();
            return true;
        }

        private bool TryToggleTrackExpansion(VisibleTrackRowInfo rowInfo, Vector2 contentMousePosition)
        {
            if (rowInfo._hasChildren == false)
                return false;

            Rect rowRect = new Rect(0f, rowInfo._contentY, kTrackListWidth, rowInfo._rowHeight);
            Rect foldoutRect = GetTrackFoldoutRect(rowRect, rowInfo._depth);
            if (foldoutRect.Contains(contentMousePosition) == false)
                return false;

            bool nextExpanded = rowInfo._isExpanded == false;
            _state.SetTrackExpanded(rowInfo._trackPath, nextExpanded);
            if (nextExpanded == false && _state._selection._trackPath.StartsWith(rowInfo._trackPath + ".", StringComparison.Ordinal))
                ChangeSelectionToTrack(rowInfo._trackPath);

            return true;
        }

        private static Rect GetTrackFoldoutRect(Rect rowRect, int depth)
        {
            float indent = depth * 16f;
            return new Rect(rowRect.x + 6f + indent, rowRect.y + ((rowRect.height - 14f) * 0.5f), 14f, 14f);
        }

        private bool TryToggleTrackRecording(VisibleTrackRowInfo rowInfo, Vector2 contentMousePosition)
        {
            if ((SequenceTrackEditorRegistry.FindEditor(rowInfo._trackProperty) is ISequenceRecordableClipTrackEditor) == false)
                return false;

            Rect rowRect = new Rect(0f, rowInfo._contentY, kTrackListWidth, rowInfo._rowHeight);
            Rect recordButtonRect = GetTrackRecordButtonRect(rowRect);
            if (recordButtonRect.Contains(contentMousePosition) == false)
                return false;

            ToggleTrackRecording(rowInfo._trackPath);
            return true;
        }

        private void HandleTrackListContextMenu(Rect panelRect, Rect bodyRect)
        {
            Event currentEvent = Event.current;
            if (currentEvent.type != EventType.ContextClick)
                return;
            if (panelRect.Contains(currentEvent.mousePosition) == false)
                return;

            string contextTrackPath = string.Empty;
            if (bodyRect.Contains(currentEvent.mousePosition))
            {
                Vector2 contentMousePosition = ConvertPanelMouseToContentPosition(bodyRect, currentEvent.mousePosition, new Vector2(0f, _state._timelineScroll.y));
                if (TryGetVisibleTrackRowAtPosition(contentMousePosition.y, out VisibleTrackRowInfo rowInfo))
                {
                    contextTrackPath = rowInfo._trackPath;
                    ChangeSelectionToTrack(contextTrackPath);
                }
            }

            ShowTrackListContextMenu(contextTrackPath);
            currentEvent.Use();
        }

        private void HandleTrackListScrollWheel(Rect bodyRect)
        {
            Event currentEvent = Event.current;
            if (currentEvent.type != EventType.ScrollWheel)
                return;
            if (bodyRect.Contains(currentEvent.mousePosition) == false)
                return;

            float maxVerticalScroll = Mathf.Max(0f, GetTimelineBodyContentHeight() - bodyRect.height);
            if (maxVerticalScroll <= 0f)
                return;

            float nextScrollY = Mathf.Clamp(_state._timelineScroll.y + (currentEvent.delta.y * 18f), 0f, maxVerticalScroll);
            if (Mathf.Approximately(nextScrollY, _state._timelineScroll.y))
                return;

            _state._timelineScroll.y = nextScrollY;
            currentEvent.Use();
            Repaint();
        }

        private void HandleTrackListDragAndDrop(Rect panelRect)
        {
            Event currentEvent = Event.current;
            if (currentEvent.type != EventType.DragUpdated && currentEvent.type != EventType.DragPerform)
                return;
            if (panelRect.Contains(currentEvent.mousePosition) == false)
                return;

            GameObject droppedObject = GetValidBindingDropTarget();
            if (droppedObject == null)
                return;

            DragAndDrop.visualMode = DragAndDropVisualMode.Copy;
            if (currentEvent.type == EventType.DragPerform)
            {
                DragAndDrop.AcceptDrag();
                CreateBindingTrackFromDroppedObject(droppedObject);
            }

            currentEvent.Use();
        }

        private GameObject GetValidBindingDropTarget()
        {
            if (_state._sequenceAsset == null)
                return null;

            GameObject draggedGameObject = GetDraggedGameObject();
            if (draggedGameObject == null)
                return null;

            GameObject roomRoot = GetCurrentEditedRoomRoot();
            if (roomRoot != null && draggedGameObject.scene == WorldMapStageContext.EditScene)
            {
                if (draggedGameObject == roomRoot || draggedGameObject.transform.IsChildOf(roomRoot.transform))
                    return draggedGameObject;
            }

            GameObject sequenceRoot = GetCurrentEditedSequenceRoot();
            if (sequenceRoot != null && draggedGameObject.scene == SequenceStageContext.EditScene)
            {
                if (draggedGameObject != sequenceRoot && draggedGameObject.transform.IsChildOf(sequenceRoot.transform))
                    return draggedGameObject;
            }

            return null;
        }

        private static GameObject GetDraggedGameObject()
        {
            UnityEngine.Object[] draggedObjects = DragAndDrop.objectReferences;
            if (draggedObjects == null || draggedObjects.Length != 1)
                return null;

            UnityEngine.Object draggedObject = draggedObjects[0];
            if (draggedObject is GameObject gameObject)
                return gameObject;
            if (draggedObject is Component component)
                return component.gameObject;

            return null;
        }

        private GameObject GetCurrentEditedRoomRoot()
        {
            if (_state._sequenceAsset == null || _state._sequenceAsset._worldMapData == null)
                return null;
            if (WorldMapToolContext.IsSelectionLocked == false)
                return null;

            WorldMapSceneEditor currentStage = WorldMapStageContext.CurrentStage;
            if (currentStage == null)
                return null;

            return currentStage.GetLoadedRoomInstance(_state._sequenceAsset._roomId);
        }

        private GameObject GetCurrentEditedSequenceRoot()
        {
            SequenceSceneEditor currentStage = SequenceStageContext.CurrentStage;
            if (currentStage == null)
                return null;
            if (currentStage.SequenceAsset != _state._sequenceAsset)
                return null;

            return currentStage.OwnedPrefabInstance;
        }

        private SequenceBindingSource GetCurrentEditedRoomBindingSource()
        {
            GameObject roomRoot = GetCurrentEditedRoomRoot();
            return roomRoot != null ? roomRoot.GetComponentInChildren<SequenceBindingSource>(true) : null;
        }

        private SequenceBindingSource GetCurrentEditedSequenceBindingSource()
        {
            GameObject sequenceRoot = GetCurrentEditedSequenceRoot();
            return sequenceRoot != null ? sequenceRoot.GetComponentInChildren<SequenceBindingSource>(true) : null;
        }

        private void CreateBindingTrackFromDroppedObject(GameObject targetObject)
        {
            CreateBindingTrackFromDroppedObject(targetObject, false);
        }

        private void CreateBindingTrackFromDroppedObject(GameObject targetObject, bool useCurrentUndoGroup)
        {
            if (targetObject == null)
                return;

            if (TryResolveBindingSourceForTarget(targetObject, out SequenceBindingSource bindingSource, out SequenceBindingSource otherBindingSource, out Scene dirtyScene) == false)
                return;

            int undoGroup = -1;
            if (useCurrentUndoGroup)
            {
                undoGroup = Undo.GetCurrentGroup();
            }
            else
            {
                Undo.IncrementCurrentGroup();
                undoGroup = Undo.GetCurrentGroup();
                Undo.SetCurrentGroupName("Create Sequence Binding Track");
            }

            try
            {
                string bindingKey = EnsureBindingReference(bindingSource, targetObject, otherBindingSource, dirtyScene);
                if (string.IsNullOrWhiteSpace(bindingKey))
                    return;

                if (TrySelectExistingBindingTrack(bindingKey))
                {
                    Repaint();
                    return;
                }

                int insertIndex = -1;
                bool isModified = ExecuteSequenceEdit("Create Sequence Binding Track", () =>
                {
                    SerializedProperty tracksProperty = _state.GetTracksProperty();
                    if (tracksProperty == null)
                        return;

                    insertIndex = tracksProperty.arraySize;
                    tracksProperty.InsertArrayElementAtIndex(insertIndex);
                    SerializedProperty newTrackProperty = tracksProperty.GetArrayElementAtIndex(insertIndex);
                    bool isCameraBinding = targetObject.GetComponent<Unity.Cinemachine.CinemachineCamera>() != null;
                    SequenceBindingTrackBase bindingTrack = isCameraBinding
                        ? new CameraBindingTrack()
                        : new GameObjectBindingTrack();
                    bindingTrack._name = targetObject.name;
                    bindingTrack._bindingId = bindingKey;
                    bindingTrack._bindingKey = bindingKey;
                    bindingTrack._bindingTargetType = SequenceBindingTargetType.GameObject;
                    newTrackProperty.managedReferenceValue = bindingTrack;
                });

                if (isModified == false || insertIndex < 0)
                    return;

                SerializedProperty newTrackProperty = _state.GetTrackProperty(insertIndex);
                ChangeSelectionToTrack(newTrackProperty != null ? newTrackProperty.propertyPath : string.Empty);
                Repaint();
            }
            finally
            {
                if (useCurrentUndoGroup == false)
                    Undo.CollapseUndoOperations(undoGroup);
            }
        }

        private bool TryResolveBindingSourceForTarget(GameObject targetObject, out SequenceBindingSource bindingSource, out SequenceBindingSource otherBindingSource, out Scene dirtyScene)
        {
            bindingSource = null;
            otherBindingSource = null;
            dirtyScene = default;
            if (targetObject == null)
                return false;

            GameObject sequenceRoot = GetCurrentEditedSequenceRoot();
            if (sequenceRoot != null && targetObject.scene == SequenceStageContext.EditScene)
            {
                if (targetObject == sequenceRoot || targetObject.transform.IsChildOf(sequenceRoot.transform))
                {
                    bindingSource = EnsureBindingSourceOnRoot(sequenceRoot, SequenceStageContext.EditScene);
                    otherBindingSource = GetCurrentEditedRoomBindingSource();
                    dirtyScene = SequenceStageContext.EditScene;
                    return bindingSource != null;
                }
            }

            GameObject roomRoot = GetCurrentEditedRoomRoot();
            if (roomRoot != null && targetObject.scene == WorldMapStageContext.EditScene)
            {
                if (targetObject == roomRoot || targetObject.transform.IsChildOf(roomRoot.transform))
                {
                    bindingSource = EnsureBindingSourceOnRoot(roomRoot, WorldMapStageContext.EditScene);
                    otherBindingSource = GetCurrentEditedSequenceBindingSource();
                    dirtyScene = WorldMapStageContext.EditScene;
                    return bindingSource != null;
                }
            }

            return false;
        }

        private static SequenceBindingSource EnsureBindingSourceOnRoot(GameObject rootObject, Scene dirtyScene)
        {
            if (rootObject == null)
                return null;

            SequenceBindingSource bindingSource = rootObject.GetComponentInChildren<SequenceBindingSource>(true);
            if (bindingSource != null)
                return bindingSource;

            bindingSource = Undo.AddComponent<SequenceBindingSource>(rootObject);
            EditorUtility.SetDirty(rootObject);
            if (dirtyScene.IsValid())
                EditorSceneManager.MarkSceneDirty(dirtyScene);
            return bindingSource;
        }

        private static string EnsureBindingReference(SequenceBindingSource bindingSource, GameObject targetObject, SequenceBindingSource otherBindingSource, Scene dirtyScene)
        {
            if (bindingSource == null || targetObject == null)
                return string.Empty;

            SerializedObject serializedObject = new SerializedObject(bindingSource);
            SerializedProperty bindingsProperty = serializedObject.FindProperty("_bindings");
            if (bindingsProperty == null)
                return string.Empty;

            serializedObject.Update();

            for (int i = 0; i < bindingsProperty.arraySize; i++)
            {
                SerializedProperty bindingProperty = bindingsProperty.GetArrayElementAtIndex(i);
                SerializedProperty targetProperty = bindingProperty.FindPropertyRelative("_targetObject");
                SerializedProperty keyProperty = bindingProperty.FindPropertyRelative("_bindingKey");
                if (targetProperty == null || keyProperty == null)
                    continue;
                if (targetProperty.objectReferenceValue != targetObject)
                    continue;

                if (string.IsNullOrWhiteSpace(keyProperty.stringValue))
                {
                    string generatedKey = GenerateUniqueBindingKey(bindingSource, otherBindingSource, targetObject.name);
                    Undo.RecordObject(bindingSource, "Repair Sequence Binding Reference");
                    keyProperty.stringValue = generatedKey;
                    serializedObject.ApplyModifiedProperties();
                    EditorUtility.SetDirty(bindingSource);
                    if (dirtyScene.IsValid())
                        EditorSceneManager.MarkSceneDirty(dirtyScene);
                    return generatedKey;
                }

                serializedObject.ApplyModifiedProperties();
                return keyProperty.stringValue;
            }

            string bindingKey = GenerateUniqueBindingKey(bindingSource, otherBindingSource, targetObject.name);

            Undo.RecordObject(bindingSource, "Add Sequence Binding Reference");
            int insertIndex = bindingsProperty.arraySize;
            bindingsProperty.InsertArrayElementAtIndex(insertIndex);

            SerializedProperty newBindingProperty = bindingsProperty.GetArrayElementAtIndex(insertIndex);
            SerializedProperty newKeyProperty = newBindingProperty.FindPropertyRelative("_bindingKey");
            SerializedProperty newTargetProperty = newBindingProperty.FindPropertyRelative("_targetObject");

            if (newKeyProperty != null)
                newKeyProperty.stringValue = bindingKey;
            if (newTargetProperty != null)
                newTargetProperty.objectReferenceValue = targetObject;

            serializedObject.ApplyModifiedProperties();
            EditorUtility.SetDirty(bindingSource);
            if (dirtyScene.IsValid())
                EditorSceneManager.MarkSceneDirty(dirtyScene);
            return bindingKey;
        }

        private static string GenerateUniqueBindingKey(SequenceBindingSource primaryBindingSource, SequenceBindingSource secondaryBindingSource, string objectName)
        {
            string baseKey = SanitizeBindingKey(objectName);
            if (string.IsNullOrWhiteSpace(baseKey))
                baseKey = "Binding";

            SerializedProperty primaryBindingsProperty = GetBindingsProperty(primaryBindingSource);
            if (primaryBindingsProperty == null)
                return baseKey;

            SerializedProperty secondaryBindingsProperty = GetBindingsProperty(secondaryBindingSource);

            int suffix = 1;
            string candidate = baseKey;
            while (HasBindingKey(primaryBindingsProperty, candidate) || HasBindingKey(secondaryBindingsProperty, candidate))
            {
                suffix++;
                candidate = $"{baseKey}_{suffix}";
            }

            return candidate;
        }

        private static SerializedProperty GetBindingsProperty(SequenceBindingSource bindingSource)
        {
            if (bindingSource == null)
                return null;

            SerializedObject serializedObject = new SerializedObject(bindingSource);
            return serializedObject.FindProperty("_bindings");
        }

        private static bool HasBindingKey(SerializedProperty bindingsProperty, string bindingKey)
        {
            if (bindingsProperty == null)
                return false;

            for (int i = 0; i < bindingsProperty.arraySize; i++)
            {
                SerializedProperty bindingProperty = bindingsProperty.GetArrayElementAtIndex(i);
                SerializedProperty keyProperty = bindingProperty.FindPropertyRelative("_bindingKey");
                if (keyProperty != null && string.Equals(keyProperty.stringValue, bindingKey, StringComparison.Ordinal))
                    return true;
            }

            return false;
        }

        private static string SanitizeBindingKey(string rawName)
        {
            if (string.IsNullOrWhiteSpace(rawName))
                return "Binding";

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
            return string.IsNullOrWhiteSpace(sanitized) ? "Binding" : sanitized;
        }

        private bool TrySelectExistingBindingTrack(string bindingKey)
        {
            if (string.IsNullOrWhiteSpace(bindingKey))
                return false;

            SerializedProperty tracksProperty = _state.GetTracksProperty();
            if (tracksProperty == null)
                return false;

            for (int i = 0; i < tracksProperty.arraySize; i++)
            {
                SerializedProperty trackProperty = tracksProperty.GetArrayElementAtIndex(i);
                GameObjectBindingTrack existingTrack = trackProperty.managedReferenceValue as GameObjectBindingTrack;
                if (existingTrack == null)
                    continue;
                if (string.Equals(existingTrack._bindingKey, bindingKey, StringComparison.Ordinal) == false)
                    continue;

                ChangeSelectionToTrack(trackProperty.propertyPath);
                return true;
            }

            return false;
        }

        private static GUIStyle GetMissingTrackLabelStyle(bool isSelected)
        {
            GUIStyle style = new GUIStyle(EditorStyles.label);
            style.normal.textColor = isSelected ? new Color(1f, 0.88f, 0.88f) : new Color(1f, 0.45f, 0.45f);
            return style;
        }
    }
}
