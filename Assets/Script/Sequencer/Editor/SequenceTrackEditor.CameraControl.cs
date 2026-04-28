using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace GameFramework.SequencerEditor
{
    internal sealed class CameraControlTrackEditor : SequenceTrackEditorBase
    {
        private const string kExternalCameraLabel = "External Camera";

        private static readonly Color kTrackColor = new Color(0.20f, 0.60f, 0.82f, 1f);
        private static readonly List<string> kSequenceCameraIdBuffer = new List<string>(16);

        public override Type TrackType => typeof(CameraControlTrack);
        public override string MenuName => "Camera/Camera Control Track";
        public override string ClipMenuName => "Camera Control Clip";
        public override Color TrackColor => kTrackColor;

        protected override string DefaultTrackLabel => "Camera Control";
        protected override string DefaultClipLabel => "Camera Clip";

        protected override string GetClipLabelText(SerializedProperty clipProperty, int clipIndex)
        {
            if (clipProperty == null)
                return string.Empty;

            SerializedProperty sourceTypeProperty = FindRelativeProperty(clipProperty, "_cameraSourceType");
            SerializedProperty bindingIdProperty = FindRelativeProperty(clipProperty, "_cameraBindingId");
            SequenceCameraSourceType sourceType = sourceTypeProperty != null
                ? (SequenceCameraSourceType)sourceTypeProperty.enumValueIndex
                : SequenceCameraSourceType.SequenceBinding;

            if (sourceType == SequenceCameraSourceType.ActiveExternal || sourceType == SequenceCameraSourceType.ExternalBinding)
                return kExternalCameraLabel;

            return bindingIdProperty != null ? bindingIdProperty.stringValue : string.Empty;
        }

        public override void DrawClipInspector(SerializedProperty clipProperty)
        {
            if (clipProperty == null)
                return;

            DrawDefaultClipTimingInspector(clipProperty);

            SerializedProperty sourceTypeProperty = FindRelativeProperty(clipProperty, "_cameraSourceType");
            SerializedProperty cameraBindingIdProperty = FindRelativeProperty(clipProperty, "_cameraBindingId");
            SerializedProperty externalBindingKeyProperty = FindRelativeProperty(clipProperty, "_externalBindingKey");
            if (sourceTypeProperty == null || cameraBindingIdProperty == null)
                return;

            SequenceAsset sequenceAsset = clipProperty.serializedObject.targetObject as SequenceAsset;
            DrawCameraSelectionPopup(sequenceAsset, sourceTypeProperty, cameraBindingIdProperty, externalBindingKeyProperty);
        }

        protected override void InitializeAdditionalClipProperties(SerializedProperty clipProperty, double time)
        {
            if (clipProperty == null)
                return;

            SerializedProperty sourceTypeProperty = FindRelativeProperty(clipProperty, "_cameraSourceType");
            SerializedProperty cameraBindingIdProperty = FindRelativeProperty(clipProperty, "_cameraBindingId");
            SerializedProperty externalBindingKeyProperty = FindRelativeProperty(clipProperty, "_externalBindingKey");
            if (sourceTypeProperty == null || cameraBindingIdProperty == null)
                return;

            SequenceAsset sequenceAsset = clipProperty.serializedObject.targetObject as SequenceAsset;
            SequenceBindingTrackLookup.CollectCameraBindingIds(sequenceAsset, kSequenceCameraIdBuffer);
            if (kSequenceCameraIdBuffer.Count > 0)
            {
                sourceTypeProperty.enumValueIndex = (int)SequenceCameraSourceType.SequenceBinding;
                cameraBindingIdProperty.stringValue = kSequenceCameraIdBuffer[0];
            }
            else
            {
                sourceTypeProperty.enumValueIndex = (int)SequenceCameraSourceType.ActiveExternal;
                cameraBindingIdProperty.stringValue = string.Empty;
            }

            if (externalBindingKeyProperty != null)
                externalBindingKeyProperty.stringValue = string.Empty;
        }

        private static void DrawCameraSelectionPopup(SequenceAsset sequenceAsset, SerializedProperty sourceTypeProperty, SerializedProperty bindingIdProperty, SerializedProperty externalBindingKeyProperty)
        {
            SequenceBindingTrackLookup.CollectCameraBindingIds(sequenceAsset, kSequenceCameraIdBuffer);

            string[] options = new string[kSequenceCameraIdBuffer.Count + 1];
            options[0] = kExternalCameraLabel;
            for (int i = 0; i < kSequenceCameraIdBuffer.Count; i++)
                options[i + 1] = kSequenceCameraIdBuffer[i];

            int selectedIndex = 0;
            SequenceCameraSourceType sourceType = (SequenceCameraSourceType)sourceTypeProperty.enumValueIndex;
            if (sourceType == SequenceCameraSourceType.SequenceBinding && string.IsNullOrWhiteSpace(bindingIdProperty.stringValue) == false)
            {
                int bindingIndex = kSequenceCameraIdBuffer.IndexOf(bindingIdProperty.stringValue);
                if (bindingIndex >= 0)
                    selectedIndex = bindingIndex + 1;
            }

            int nextIndex = EditorGUILayout.Popup("Camera", selectedIndex, options);
            if (nextIndex <= 0)
            {
                sourceTypeProperty.enumValueIndex = (int)SequenceCameraSourceType.ActiveExternal;
                bindingIdProperty.stringValue = string.Empty;
                if (externalBindingKeyProperty != null)
                    externalBindingKeyProperty.stringValue = string.Empty;
                EditorGUILayout.HelpBox("Uses the camera that was live before the sequence camera override started.", MessageType.Info);
                return;
            }

            sourceTypeProperty.enumValueIndex = (int)SequenceCameraSourceType.SequenceBinding;
            bindingIdProperty.stringValue = options[nextIndex];
            if (externalBindingKeyProperty != null)
                externalBindingKeyProperty.stringValue = string.Empty;
        }
    }
}
