using System;
using UnityEditor;
using UnityEngine;

namespace GameFramework.SequencerEditor
{
    internal sealed class DebugLogTrackEditor : SequenceTrackEditorBase
    {
        private static readonly Color kTrackColor = new Color(0.33f, 0.72f, 0.98f, 1f);

        public override Type TrackType => typeof(DebugLogTrack);
        public override string MenuName => "Debug/Debug Log Track";
        public override string ClipMenuName => "Debug Log Clip";
        public override Color TrackColor => kTrackColor;

        protected override string DefaultTrackLabel => "Debug Log Track";
        protected override string DefaultClipLabel => "Debug Clip";

        protected override string GetClipLabelText(SerializedProperty clipProperty, int clipIndex)
        {
            return GetStringPropertyValue(clipProperty, "_message");
        }

        public override void DrawClipInspector(SerializedProperty clipProperty)
        {
            if (clipProperty == null)
                return;

            DrawDefaultClipTimingInspector(clipProperty);
            DrawPropertyFields(
                FindRelativeProperty(clipProperty, "_message"),
                FindRelativeProperty(clipProperty, "_logOnEnter"),
                FindRelativeProperty(clipProperty, "_logOnUpdate"),
                FindRelativeProperty(clipProperty, "_logOnExit"));
        }

        protected override void InitializeAdditionalClipProperties(SerializedProperty clipProperty, double time)
        {
            SetStringPropertyValue(clipProperty, "_message", "New Debug Clip");
            SetBoolPropertyValue(clipProperty, "_logOnEnter", true);
            SetBoolPropertyValue(clipProperty, "_logOnUpdate", false);
            SetBoolPropertyValue(clipProperty, "_logOnExit", true);
        }
    }
}