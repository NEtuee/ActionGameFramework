using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace GameFramework.SequencerEditor
{
    public sealed partial class SequenceEditorWindow
    {
        private void DrawDetailsPanel(Rect rect)
        {
            bool previousGuiEnabled = GUI.enabled;
            GUI.enabled = true;

            GUI.Box(rect, GUIContent.none);
            EditorGUI.DrawRect(rect, GetPanelBodyColor());

            Rect headerRect = new Rect(rect.x, rect.y, rect.width, kTimelineRulerHeight);
            EditorGUI.DrawRect(headerRect, GetPanelHeaderColor(EditorPanelFocus.Details));
            GUI.Label(new Rect(headerRect.x + 8f, headerRect.y + 3f, headerRect.width - 16f, headerRect.height - 6f), GetDetailsHeaderLabel(), EditorStyles.boldLabel);

            Rect bodyRect = new Rect(rect.x + 6f, rect.y + kTimelineRulerHeight + 6f, rect.width - 12f, rect.height - kTimelineRulerHeight - 12f);
            GUILayout.BeginArea(bodyRect);

            if (_state._selection.HasMultipleKeyframeSelection)
            {
            }
            else if (_state._selection.HasMultipleClipSelection)
            {
            }
            else if (_state._selection.HasKeyframeSelection)
            {
                SerializedProperty clipProperty = GetClipProperty(_state._selection._trackPath, _state._selection._clipIndex, out ISequenceTrackEditor trackEditor);
                if (trackEditor is ISequenceClipKeyEditor keyEditor && clipProperty != null)
                    keyEditor.DrawKeyframeInspector(clipProperty, _state._selection._keyframeHandle);
            }
            else if (_state._selection.HasClipSelection)
            {
                SerializedProperty clipProperty = GetClipProperty(_state._selection._trackPath, _state._selection._clipIndex, out ISequenceTrackEditor trackEditor);
                if (trackEditor != null && clipProperty != null)
                    trackEditor.DrawClipInspector(clipProperty);
            }
            else if (_state._selection.HasTrackSelection)
            {
                SerializedProperty trackProperty = _state.GetTrackProperty(_state._selection._trackPath);
                if (trackProperty != null)
                {
                    EditorGUI.BeginChangeCheck();

                    EditorGUILayout.PropertyField(trackProperty.FindPropertyRelative("_name"));
                    EditorGUILayout.PropertyField(trackProperty.FindPropertyRelative("_mute"));

                    ISequenceTrackEditor trackEditor = SequenceTrackEditorRegistry.FindEditor(trackProperty);
                    trackEditor?.DrawTrackInspector(trackProperty);

                    if (GetBindingTrackValidationState(trackProperty) == BindingTrackValidationState.Missing)
                    {
                        EditorGUILayout.HelpBox(
                            "This binding track cannot resolve its target object in the currently opened room edit context.",
                            MessageType.Warning);
                    }

                    if (EditorGUI.EndChangeCheck())
                        _state.ApplyModifiedProperties();
                }
            }
            else if (_state._serializedObject != null)
            {
                DrawSequenceInspector();
            }

            GUILayout.EndArea();

            GUI.enabled = previousGuiEnabled;

            TryReleaseFocusOnUnusedPanelClick(rect);
        }

        private string GetDetailsHeaderLabel()
        {
            if (_state._selection.HasMultipleKeyframeSelection)
                return $"Keyframe Detail - {_state._selection.SelectedKeyframeCount} Keyframes";

            if (_state._selection.HasMultipleClipSelection)
                return $"Clip Detail - {_state._selection.SelectedClipCount} Clips";

            if (_state._selection.HasKeyframeSelection)
                return GetKeyframeDetailsHeaderLabel();

            if (_state._selection.HasClipSelection)
                return GetClipDetailsHeaderLabel();

            if (_state._selection.HasTrackSelection)
                return GetTrackDetailsHeaderLabel();

            return GetSequenceDetailsHeaderLabel();
        }

        private string GetSequenceDetailsHeaderLabel()
        {
            if (_state._sequenceAsset == null)
                return "Sequence Detail";

            string sequenceName = string.IsNullOrWhiteSpace(_state._sequenceAsset._name)
                ? _state._sequenceAsset.name
                : _state._sequenceAsset._name;
            return $"Sequence Detail - {sequenceName}";
        }

        private string GetTrackDetailsHeaderLabel()
        {
            SerializedProperty trackProperty = _state.GetTrackProperty(_state._selection._trackPath);
            if (trackProperty == null)
                return "Track Detail";

            ISequenceTrackEditor trackEditor = SequenceTrackEditorRegistry.FindEditor(trackProperty);
            string trackLabel = trackEditor != null ? trackEditor.GetTrackLabel(trackProperty) : "Track";
            return $"Track Detail - {trackLabel}";
        }

        private string GetClipDetailsHeaderLabel()
        {
            SerializedProperty clipProperty = GetClipProperty(_state._selection._trackPath, _state._selection._clipIndex, out ISequenceTrackEditor trackEditor);
            if (clipProperty == null || trackEditor == null)
                return "Clip Detail";

            string clipLabel = trackEditor.GetClipLabel(clipProperty, _state._selection._clipIndex);
            return $"Clip Detail - {clipLabel}";
        }

        private string GetKeyframeDetailsHeaderLabel()
        {
            SerializedProperty clipProperty = GetClipProperty(_state._selection._trackPath, _state._selection._clipIndex, out ISequenceTrackEditor trackEditor);
            if (clipProperty == null || trackEditor is ISequenceClipKeyEditor keyEditor == false)
                return "Keyframe Detail";

            string clipLabel = trackEditor.GetClipLabel(clipProperty, _state._selection._clipIndex);
            return $"Keyframe Detail - {clipLabel} / {keyEditor.KeyframeMenuName}";
        }

        private void DrawSequenceInspector()
        {
            SerializedProperty nameProperty = _state._serializedObject.FindProperty("_name");
            SerializedProperty sequenceTypeProperty = _state._serializedObject.FindProperty("_sequenceType");
            SerializedProperty worldMapDataProperty = _state._serializedObject.FindProperty("_worldMapData");
            SerializedProperty roomIdProperty = _state._serializedObject.FindProperty("_roomId");
            SerializedProperty lengthProperty = _state._serializedObject.FindProperty("_length");
            SerializedProperty loopProperty = _state._serializedObject.FindProperty("_loop");
            SerializedProperty ownedPrefabProperty = _state._serializedObject.FindProperty("_ownedPrefab");
            SerializedProperty ownedPrefabLoadModeProperty = _state._serializedObject.FindProperty("_ownedPrefabLoadMode");

            EditorGUI.BeginChangeCheck();

            EditorGUILayout.PropertyField(nameProperty);
            SequenceType sequenceType = (SequenceType)sequenceTypeProperty.enumValueIndex;
            using (new EditorGUI.DisabledScope(sequenceType == SequenceType.Narrative))
            {
                EditorGUILayout.PropertyField(sequenceTypeProperty);
            }

            if (sequenceType == SequenceType.Narrative)
                EditorGUILayout.HelpBox("Narrative-embedded sequences always use the Narrative sequence type.", MessageType.None);

            if (sequenceType == SequenceType.Room)
            {
                EditorGUILayout.PropertyField(worldMapDataProperty);
                DrawRoomSelectionField(worldMapDataProperty, roomIdProperty);
            }

            EditorGUILayout.PropertyField(lengthProperty);
            EditorGUILayout.PropertyField(loopProperty);
            using (new EditorGUI.DisabledScope(true))
            {
                EditorGUILayout.PropertyField(ownedPrefabProperty);
            }
            if (ownedPrefabProperty != null && ownedPrefabProperty.objectReferenceValue != null && ownedPrefabLoadModeProperty != null)
                EditorGUILayout.PropertyField(ownedPrefabLoadModeProperty);

            if (EditorGUI.EndChangeCheck())
                RequestWorldMapSync();
        }

        private static void DrawRoomSelectionField(SerializedProperty worldMapDataProperty, SerializedProperty roomIdProperty)
        {
            if (roomIdProperty == null)
                return;

            WorldMapData worldMapData = worldMapDataProperty != null ? worldMapDataProperty.objectReferenceValue as WorldMapData : null;
            if (worldMapData == null || worldMapData._rooms == null || worldMapData._rooms.Length == 0)
            {
                using (new EditorGUI.DisabledScope(true))
                {
                    EditorGUILayout.IntField("Room Id", roomIdProperty.intValue);
                }

                return;
            }

            List<string> roomLabels = new List<string>();
            List<int> roomIds = new List<int>();

            roomLabels.Add("None");
            roomIds.Add(-1);

            for (int i = 0; i < worldMapData._rooms.Length; i++)
            {
                RoomData room = worldMapData._rooms[i];
                if (room == null)
                    continue;

                roomLabels.Add($"{room._roomName} ({room._roomId})");
                roomIds.Add(room._roomId);
            }

            int selectedIndex = 0;
            for (int i = 0; i < roomIds.Count; i++)
            {
                if (roomIds[i] == roomIdProperty.intValue)
                {
                    selectedIndex = i;
                    break;
                }
            }

            int nextIndex = EditorGUILayout.Popup("Room", selectedIndex, roomLabels.ToArray());
            roomIdProperty.intValue = roomIds[Mathf.Clamp(nextIndex, 0, roomIds.Count - 1)];
        }
    }
}
