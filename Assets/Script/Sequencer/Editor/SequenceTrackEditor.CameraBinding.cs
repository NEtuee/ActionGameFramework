using System;
using UnityEditor;
using UnityEngine;

namespace GameFramework.SequencerEditor
{
    internal sealed class CameraBindingTrackEditor : SequenceTrackEditorBase
    {
        private static readonly Color kTrackColor = new Color(0.26f, 0.54f, 0.86f, 1f);

        public override Type TrackType => typeof(CameraBindingTrack);
        public override string MenuName => "Binding/Camera Binding Track";
        public override string ClipMenuName => string.Empty;
        public override Color TrackColor => kTrackColor;

        protected override string DefaultTrackLabel => "Camera Binding Track";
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

            DrawPropertyFields(
                FindRelativeProperty(trackProperty, "_bindingId"),
                FindRelativeProperty(trackProperty, "_bindingKey"));

            using (new EditorGUI.DisabledScope(true))
                EditorGUILayout.EnumPopup("Binding Target Type", SequenceBindingTargetType.GameObject);

            DrawPropertyFields(FindRelativeProperty(trackProperty, "_optional"));
            EditorGUILayout.HelpBox("Binds a GameObject that must have a CinemachineCamera component. Existing translation and rotation child tracks can be attached below this binding.", MessageType.Info);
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
    }
}