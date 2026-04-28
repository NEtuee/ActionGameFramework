using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace GameFramework.SequencerEditor
{
    internal sealed class CharacterActorBindingTrackEditor : SequenceTrackEditorBase
    {
        private static readonly Color kTrackColor = new Color(0.80f, 0.46f, 0.22f, 1f);
        private static readonly List<CharacterSpawnBindingEditorOption> s_optionBuffer = new List<CharacterSpawnBindingEditorOption>();

        public override Type TrackType => typeof(CharacterActorBindingTrack);
        public override string MenuName => "Binding/Character Actor Binding Track";
        public override string ClipMenuName => string.Empty;
        public override Color TrackColor => kTrackColor;

        protected override string DefaultTrackLabel => "Character Actor Binding Track";
        protected override string DefaultClipLabel => "Clip";
        protected override string ClipsPropertyName => string.Empty;

        public override SerializedProperty GetClipsProperty(SerializedProperty trackProperty)
        {
            return null;
        }

        public override string GetTrackLabel(SerializedProperty trackProperty)
        {
            string bindingKey = GetStringPropertyValue(trackProperty, "_bindingKey");
            if (string.IsNullOrWhiteSpace(bindingKey))
                return DefaultTrackLabel;

            return $"{DefaultTrackLabel} - {bindingKey}";
        }

        public override void DrawTrackInspector(SerializedProperty trackProperty)
        {
            if (trackProperty == null)
                return;

            SequenceAsset sequenceAsset = trackProperty.serializedObject.targetObject as SequenceAsset;
            CharacterActorBindingTrack bindingTrack = trackProperty.managedReferenceValue as CharacterActorBindingTrack;

            DrawCharacterBindingPopup(trackProperty);

            using (new EditorGUI.DisabledScope(true))
            {
                DrawPropertyFields(
                    FindRelativeProperty(trackProperty, "_bindingId"),
                    FindRelativeProperty(trackProperty, "_bindingKey"));
                EditorGUILayout.EnumPopup("Binding Target Type", SequenceBindingTargetType.Actor);
            }

            DrawPropertyFields(FindRelativeProperty(trackProperty, "_optional"));
            GameObjectBindingTrackEditor.DrawDefaultStateInspector(sequenceAsset, bindingTrack);
            EditorGUILayout.HelpBox("Binds authored character spawn data in the editor and resolves the spawned Actor at runtime.", MessageType.Info);
        }

        public override void DrawClipContents(Rect rect, SerializedProperty clipProperty, bool isSelected)
        {
        }

        public override void DrawClipInspector(SerializedProperty clipProperty)
        {
        }

        public override void InitializeNewClip(SerializedProperty clipProperty, double time)
        {
        }

        private static void DrawCharacterBindingPopup(SerializedProperty trackProperty)
        {
            SequenceAsset sequenceAsset = trackProperty.serializedObject.targetObject as SequenceAsset;
            CharacterSpawnBindingEditorUtility.CollectBindingOptions(sequenceAsset, s_optionBuffer);

            SerializedProperty bindingIdProperty = FindRelativeProperty(trackProperty, "_bindingId");
            SerializedProperty bindingKeyProperty = FindRelativeProperty(trackProperty, "_bindingKey");
            if (bindingIdProperty == null || bindingKeyProperty == null)
                return;

            if (s_optionBuffer.Count == 0)
            {
                EditorGUILayout.HelpBox("No character spawn entries are available. Add characters to the room or sequence first.", MessageType.Warning);
                return;
            }

            string[] displayOptions = new string[s_optionBuffer.Count + 1];
            displayOptions[0] = "None";

            int selectedIndex = 0;
            for (int i = 0; i < s_optionBuffer.Count; i++)
            {
                CharacterSpawnBindingEditorOption option = s_optionBuffer[i];
                displayOptions[i + 1] = option._displayName;

                if (string.Equals(bindingIdProperty.stringValue, option._bindingId, StringComparison.Ordinal)
                    || (string.IsNullOrWhiteSpace(bindingIdProperty.stringValue) && string.Equals(bindingKeyProperty.stringValue, option._bindingKey, StringComparison.Ordinal)))
                {
                    selectedIndex = i + 1;
                }
            }

            int nextIndex = EditorGUILayout.Popup("Character Binding", selectedIndex, displayOptions);
            if (nextIndex == selectedIndex)
                return;

            if (nextIndex <= 0)
            {
                bindingIdProperty.stringValue = string.Empty;
                bindingKeyProperty.stringValue = string.Empty;
                return;
            }

            CharacterSpawnBindingEditorOption selectedOption = s_optionBuffer[nextIndex - 1];
            bindingIdProperty.stringValue = selectedOption._bindingId;
            bindingKeyProperty.stringValue = selectedOption._bindingKey;
        }
    }
}