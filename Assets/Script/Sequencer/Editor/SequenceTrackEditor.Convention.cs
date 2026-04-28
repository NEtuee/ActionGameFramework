using System;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace GameFramework.SequencerEditor
{
    internal sealed class ConventionSequenceTrackEditor : SequenceTrackEditorBase
    {
        private readonly Type _trackType;
        private readonly string _menuName;
        private readonly string _clipMenuName;
        private readonly string _defaultTrackLabel;
        private readonly string _defaultClipLabel;
        private readonly string _clipsPropertyName;
        private readonly Color _trackColor;

        public ConventionSequenceTrackEditor(Type trackType)
        {
            _trackType = trackType;

            Type clipType = GetClipType(trackType);
            _defaultTrackLabel = GetDisplayNameFromType(trackType, "Track");
            _defaultClipLabel = clipType != null ? GetDisplayNameFromType(clipType, "Clip") : "Clip";
            _menuName = $"Auto/{_defaultTrackLabel}";
            _clipMenuName = _defaultClipLabel;
            _clipsPropertyName = GetClipsPropertyName(trackType);
            _trackColor = BuildTrackColor(trackType);
        }

        public override Type TrackType => _trackType;
        public override string MenuName => _menuName;
        public override string ClipMenuName => _clipMenuName;
        public override Color TrackColor => _trackColor;

        protected override string DefaultTrackLabel => _defaultTrackLabel;
        protected override string DefaultClipLabel => _defaultClipLabel;
        protected override string ClipsPropertyName => _clipsPropertyName;

        protected override string GetClipLabelText(SerializedProperty clipProperty, int clipIndex)
        {
            return GetBestEffortClipLabel(clipProperty, string.Empty);
        }

        public override void DrawClipInspector(SerializedProperty clipProperty)
        {
            DrawAllChildProperties(clipProperty);
        }

        private static Type GetClipType(Type trackType)
        {
            FieldInfo clipsField = SequenceTrackEditorRegistry.FindClipArrayField(trackType);
            if (clipsField == null || clipsField.FieldType.IsArray == false)
                return null;

            return clipsField.FieldType.GetElementType();
        }

        private static string GetClipsPropertyName(Type trackType)
        {
            FieldInfo clipsField = SequenceTrackEditorRegistry.FindClipArrayField(trackType);
            return clipsField != null ? clipsField.Name : "_clips";
        }

        private static Color BuildTrackColor(Type trackType)
        {
            string fullName = trackType != null ? trackType.FullName : string.Empty;
            int hash = fullName != null ? fullName.GetHashCode() : 0;
            float hue = (hash & 0xFFFF) / 65535f;
            return Color.HSVToRGB(hue, 0.52f, 0.92f);
        }
    }
}