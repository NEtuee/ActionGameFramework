using System;
using UnityEditor;
using UnityEngine;

namespace GameFramework.SequencerEditor
{
    internal sealed class GameObjectRotationTrackEditor : SequenceFloatKeyframeTrackEditorBase, ISequenceRecordableClipTrackEditor
    {
        private static readonly Color kTrackColor = new Color(0.84f, 0.48f, 0.26f, 1f);

        public override Type TrackType => typeof(GameObjectRotationTrack);
        public SequenceRecordableTransformChangeKind RecordableChangeKind => SequenceRecordableTransformChangeKind.Rotation;
        public override string MenuName => "Binding/GameObject Rotation Track";
        public override string ClipMenuName => "GameObject Rotation Clip";
        public override Color TrackColor => kTrackColor;

        protected override string DefaultTrackLabel => "Rotation";
        protected override string DefaultClipLabel => "Rotation Clip";

        protected override string GetClipLabelText(SerializedProperty clipProperty, int clipIndex)
        {
            return string.Empty;
        }

        public bool HasRecordableChange(SerializedProperty clipProperty, GameObject boundObject, double localTime)
        {
            if (clipProperty == null || boundObject == null)
                return false;

            return ProcessRecordedFloatKeyframe(clipProperty, Mathf.Max(0f, (float)localTime), boundObject.transform.eulerAngles.z, false);
        }

        public bool TryRecordAtTime(SerializedProperty clipProperty, GameObject boundObject, double localTime)
        {
            if (clipProperty == null || boundObject == null)
                return false;

            return ProcessRecordedFloatKeyframe(clipProperty, Mathf.Max(0f, (float)localTime), boundObject.transform.eulerAngles.z, true);
        }

        protected override void InitializeAdditionalClipProperties(SerializedProperty clipProperty, double time)
        {
            float initialRotation = ResolveInitialRotation(clipProperty);
            SetFloatPropertyValue(clipProperty, "_defaultValue", initialRotation);

            SerializedProperty keysProperty = FindRelativeProperty(clipProperty, "_keys");
            if (keysProperty == null)
                return;

            keysProperty.arraySize = 1;
            SerializedProperty keyProperty = keysProperty.GetArrayElementAtIndex(0);
            if (keyProperty == null)
                return;

            SetIntPropertyValue(keyProperty, "_id", 1);
            SetFloatPropertyValue(keyProperty, "_time", 0f);
            SetFloatPropertyValue(keyProperty, "_value", initialRotation);
            SetEnumPropertyValue(keyProperty, "_interpolation", (int)SequenceFloatInterpolationMode.Linear);
        }

        private static float ResolveInitialRotation(SerializedProperty clipProperty)
        {
            SequenceBindingTrackBase bindingTrack = GetBindingTrack(clipProperty);
            if (bindingTrack is GameObjectBindingTrack gameObjectBindingTrack && gameObjectBindingTrack.HasDefaultState)
                return gameObjectBindingTrack._defaultState.GetRotationZ();

            GameObject boundObject = ResolveBoundGameObject(clipProperty);
            return boundObject != null ? boundObject.transform.eulerAngles.z : 0f;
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