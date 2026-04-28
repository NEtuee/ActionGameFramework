using System;
using UnityEditor;
using UnityEngine;

namespace GameFramework.SequencerEditor
{
    internal sealed class GameObjectActiveTrackEditor : SequenceBoolKeyframeTrackEditorBase
    {
        private static readonly Color kTrackColor = new Color(0.30f, 0.56f, 0.44f, 1f);

        public override Type TrackType => typeof(GameObjectActiveTrack);
        public override string MenuName => "Binding/GameObject Active Track";
        public override string ClipMenuName => "GameObject Active Clip";
        public override Color TrackColor => kTrackColor;

        protected override string DefaultTrackLabel => "Active";
        protected override string DefaultClipLabel => "Active Clip";

        protected override string GetClipLabelText(SerializedProperty clipProperty, int clipIndex)
        {
            return string.Empty;
        }

        protected override void InitializeAdditionalClipProperties(SerializedProperty clipProperty, double time)
        {
            bool defaultActive = ResolveInitialActive(clipProperty);
            SetBoolPropertyValue(clipProperty, "_defaultValue", defaultActive);

            SerializedProperty keysProperty = FindRelativeProperty(clipProperty, "_keys");
            if (keysProperty == null)
                return;

            keysProperty.arraySize = 1;
            SerializedProperty keyProperty = keysProperty.GetArrayElementAtIndex(0);
            if (keyProperty == null)
                return;

            SetIntPropertyValue(keyProperty, "_id", 1);
            SetFloatPropertyValue(keyProperty, "_time", 0f);
            SetBoolPropertyValue(keyProperty, "_value", !defaultActive);
        }

        private static bool ResolveInitialActive(SerializedProperty clipProperty)
        {
            SequenceBindingTrackBase bindingTrack = GetBindingTrack(clipProperty);
            if (bindingTrack is GameObjectBindingTrack gameObjectBindingTrack && gameObjectBindingTrack.HasDefaultState)
                return gameObjectBindingTrack._defaultState._active;

            GameObject boundObject = ResolveBoundGameObject(clipProperty);
            return boundObject == null || boundObject.activeSelf;
        }

        private static SequenceBindingTrackBase GetBindingTrack(SerializedProperty clipProperty)
        {
            if (clipProperty == null || clipProperty.serializedObject == null)
                return null;

            const string kClipCollectionMarker = "._clips.Array.data[";
            const string kChildTrackCollectionMarker = "._childTracks.Array.data[";

            string clipPath = clipProperty.propertyPath;
            int clipMarkerIndex = clipPath.LastIndexOf(kClipCollectionMarker, StringComparison.Ordinal);
            if (clipMarkerIndex < 0)
                return null;

            string trackPath = clipPath.Substring(0, clipMarkerIndex);
            int childTrackMarkerIndex = trackPath.LastIndexOf(kChildTrackCollectionMarker, StringComparison.Ordinal);
            if (childTrackMarkerIndex < 0)
                return null;

            string bindingTrackPath = trackPath.Substring(0, childTrackMarkerIndex);
            SerializedProperty bindingTrackProperty = clipProperty.serializedObject.FindProperty(bindingTrackPath);
            return bindingTrackProperty != null ? bindingTrackProperty.managedReferenceValue as SequenceBindingTrackBase : null;
        }

        private static GameObject ResolveBoundGameObject(SerializedProperty clipProperty)
        {
            SequenceBindingTrackBase bindingTrack = GetBindingTrack(clipProperty);
            SequenceAsset sequenceAsset = clipProperty != null ? clipProperty.serializedObject.targetObject as SequenceAsset : null;
            if (bindingTrack == null || sequenceAsset == null)
                return null;

            return SequenceBindingDefaultStateEditorUtility.TryResolveEditingTargetGameObject(sequenceAsset, bindingTrack, out GameObject boundGameObject)
                ? boundGameObject
                : null;
        }
    }
}