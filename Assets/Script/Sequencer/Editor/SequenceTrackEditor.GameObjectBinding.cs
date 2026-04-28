using System;
using UnityEditor;
using UnityEngine;

namespace GameFramework.SequencerEditor
{
    internal sealed class GameObjectBindingTrackEditor : SequenceTrackEditorBase
    {
        private static readonly Color kTrackColor = new Color(0.85f, 0.70f, 0.25f, 1f);

        public override Type TrackType => typeof(GameObjectBindingTrack);
        public override string MenuName => "Binding/GameObject Binding Track";
        public override string ClipMenuName => string.Empty;
        public override Color TrackColor => kTrackColor;

        protected override string DefaultTrackLabel => "GameObject Binding Track";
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
            GameObjectBindingTrack bindingTrack = trackProperty.managedReferenceValue as GameObjectBindingTrack;

            DrawPropertyFields(
                FindRelativeProperty(trackProperty, "_bindingId"),
                FindRelativeProperty(trackProperty, "_bindingKey"));

            using (new EditorGUI.DisabledScope(true))
            {
                EditorGUILayout.EnumPopup("Binding Target Type", SequenceBindingTargetType.GameObject);
            }

            DrawPropertyFields(FindRelativeProperty(trackProperty, "_optional"));
            DrawDefaultStateInspector(sequenceAsset, bindingTrack);
            EditorGUILayout.HelpBox("Test binding track. This track only declares a GameObject binding key and does not create timeline clips.", MessageType.Info);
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

        internal static void DrawDefaultStateInspector(SequenceAsset sequenceAsset, GameObjectBindingTrack bindingTrack)
        {
            if (sequenceAsset == null || bindingTrack == null)
                return;

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Binding Default State", EditorStyles.boldLabel);

            using (new EditorGUI.DisabledScope(true))
            {
                EditorGUILayout.Toggle("Captured", bindingTrack.HasDefaultState);
                if (bindingTrack.HasDefaultState)
                {
                    EditorGUILayout.Vector3Field("Position", bindingTrack._defaultState._position);
                    EditorGUILayout.FloatField("Rotation Z", bindingTrack._defaultState.GetRotationZ());
                    EditorGUILayout.Vector3Field("Scale", bindingTrack._defaultState._localScale);
                    EditorGUILayout.Toggle("Active", bindingTrack._defaultState._active);
                }
            }

            if (GUILayout.Button("Capture Current Binding State"))
                SequenceBindingDefaultStateEditorUtility.CaptureCurrentDefault(sequenceAsset, bindingTrack);
        }
    }
}