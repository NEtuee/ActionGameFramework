using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace GameFramework.SequencerEditor
{
    internal abstract class SequenceBoolKeyframeTrackEditorBase : SequenceKeyframeTrackEditorBase<SequenceBoolKeyframeTrackEditorBase.BoolKeyData>
    {
        internal readonly struct BoolKeyData
        {
            public readonly int _id;
            public readonly float _time;
            public readonly bool _value;

            public BoolKeyData(int id, float time, bool value)
            {
                _id = id;
                _time = time;
                _value = value;
            }
        }

        private static readonly Color kLaneBackgroundColor = new Color(0f, 0f, 0f, 0.22f);
        private static readonly Color kTrueColor = new Color(0.40f, 0.94f, 0.52f, 1f);
        private static readonly Color kFalseColor = new Color(0.94f, 0.38f, 0.38f, 1f);
        public override string KeyframeMenuName => "Bool Keyframe";
        protected override string DefaultValuePropertyName => "_defaultValue";
        protected virtual bool InitialDefaultValue => true;
        protected virtual bool InitialKeyValue => false;
        protected virtual float LaneHeight => 18f;
        protected virtual float MarkerSize => 12f;

        public override void DrawClipKeyframes(Rect rect, SerializedProperty clipProperty, IReadOnlyList<SequenceClipKeyHandle> selectedKeyHandles)
        {
            SerializedProperty keysProperty = GetKeysProperty(clipProperty);
            Rect laneRect = GetLaneRect(rect);
            EditorGUI.DrawRect(laneRect, kLaneBackgroundColor);

            List<BoolKeyData> keyDataList = ReadKeyDataList(keysProperty);
            bool defaultValue = GetDefaultValue(clipProperty);
            float clipDuration = GetClipDuration(clipProperty);
            DrawLaneSegments(laneRect, keyDataList, clipDuration, defaultValue);
            DrawKeyMarkers(laneRect, keyDataList, clipDuration, selectedKeyHandles);
        }

        protected virtual Rect GetLaneRect(Rect clipRect)
        {
            float laneHeight = Mathf.Clamp(LaneHeight, 2f, clipRect.height);
            float laneY = clipRect.center.y - (laneHeight * 0.5f);
            return new Rect(clipRect.x, laneY, Mathf.Max(8f, clipRect.width), laneHeight);
        }

        protected virtual Rect BuildMarkerRect(Rect laneRect, float clipDuration, float keyTime)
        {
            float normalizedTime = clipDuration > 0.0001f ? Mathf.Clamp01(keyTime / clipDuration) : 0f;
            float markerX = laneRect.x + (laneRect.width * normalizedTime);
            float markerSize = Mathf.Clamp(MarkerSize, 4f, Mathf.Max(4f, laneRect.height + 2f));
            float markerY = laneRect.center.y - (markerSize * 0.5f);
            return new Rect(markerX - (markerSize * 0.5f), markerY, markerSize, markerSize);
        }

        protected virtual void DrawLaneSegments(Rect laneRect, List<BoolKeyData> keyDataList, float clipDuration, bool defaultValue)
        {
            bool currentValue = defaultValue;
            float previousX = laneRect.xMin;
            float centerY = laneRect.center.y - 1f;
            for (int i = 0; i < keyDataList.Count; i++)
            {
                float keyX = laneRect.xMin;
                if (clipDuration > 0.0001f)
                    keyX += laneRect.width * Mathf.Clamp01(keyDataList[i]._time / clipDuration);

                DrawSegment(previousX, keyX, centerY, currentValue);
                currentValue = keyDataList[i]._value;
                previousX = keyX;
            }

            DrawSegment(previousX, laneRect.xMax, centerY, currentValue);

            void DrawSegment(float startX, float endX, float y, bool value)
            {
                if (endX <= startX)
                    return;

                EditorGUI.DrawRect(new Rect(startX, y, endX - startX, 2f), value ? kTrueColor : kFalseColor);
            }
        }

        protected virtual void DrawKeyMarkers(Rect laneRect, List<BoolKeyData> keyDataList, float clipDuration, IReadOnlyList<SequenceClipKeyHandle> selectedKeyHandles)
        {
            for (int i = 0; i < keyDataList.Count; i++)
            {
                Rect markerRect = BuildMarkerRect(laneRect, clipDuration, keyDataList[i]._time);
                Handles.color = keyDataList[i]._value ? kTrueColor : kFalseColor;
                Handles.DrawSolidDisc(markerRect.center, Vector3.forward, markerRect.width * 0.5f);
                if (IsSelectedKey(keyDataList[i], selectedKeyHandles))
                {
                    Handles.color = Color.white;
                    Handles.DrawWireDisc(markerRect.center, Vector3.forward, (markerRect.width * 0.5f) + 1f);
                }
            }
        }

        private static bool IsSelectedKey(BoolKeyData keyData, IReadOnlyList<SequenceClipKeyHandle> selectedKeyHandles)
        {
            if (selectedKeyHandles == null || selectedKeyHandles.Count == 0)
                return false;

            for (int i = 0; i < selectedKeyHandles.Count; i++)
            {
                SequenceClipKeyHandle selectedKeyHandle = selectedKeyHandles[i];
                if (selectedKeyHandle._keyId != 0 && keyData._id == selectedKeyHandle._keyId)
                    return true;
            }

            return false;
        }

        protected bool GetDefaultValue(SerializedProperty clipProperty)
        {
            SerializedProperty defaultValueProperty = FindRelativeProperty(clipProperty, DefaultValuePropertyName);
            return defaultValueProperty != null && defaultValueProperty.boolValue;
        }

        protected override void DrawKeyframeInspectorFields(SerializedProperty keyProperty)
        {
            DrawPropertyFields(
                FindRelativeProperty(keyProperty, "_time"),
                FindRelativeProperty(keyProperty, "_value"));
        }

        protected override BoolKeyData ReadKeyData(SerializedProperty keyProperty)
        {
            SerializedProperty idProperty = keyProperty.FindPropertyRelative("_id");
            SerializedProperty timeProperty = keyProperty.FindPropertyRelative("_time");
            SerializedProperty valueProperty = keyProperty.FindPropertyRelative("_value");
            return new BoolKeyData(
                idProperty != null ? idProperty.intValue : 0,
                timeProperty != null ? Mathf.Max(0f, timeProperty.floatValue) : 0f,
                valueProperty != null && valueProperty.boolValue);
        }

        protected override void WriteKeyData(SerializedProperty keyProperty, BoolKeyData keyData)
        {
            SetIntPropertyValue(keyProperty, "_id", keyData._id);
            SetFloatPropertyValue(keyProperty, "_time", Mathf.Max(0f, keyData._time));
            SetBoolPropertyValue(keyProperty, "_value", keyData._value);
        }

        protected override int GetKeyId(BoolKeyData keyData)
        {
            return keyData._id;
        }

        protected override float GetKeyTime(BoolKeyData keyData)
        {
            return keyData._time;
        }

        protected override Rect BuildMarkerRect(Rect clipRect, SerializedProperty clipProperty, float clipDuration, List<BoolKeyData> keyDataList, int keyIndex)
        {
            Rect laneRect = GetLaneRect(clipRect);
            return BuildMarkerRect(laneRect, clipDuration, keyDataList[keyIndex]._time);
        }

        protected override BoolKeyData CreateKeyData(int keyId, float time, SerializedProperty clipProperty, List<BoolKeyData> keyDataList)
        {
            bool sampledValue = SampleValue(keyDataList, time, GetDefaultValue(clipProperty));
            return new BoolKeyData(keyId, time, sampledValue);
        }

        protected override BoolKeyData WithTime(BoolKeyData keyData, int keyId, float time)
        {
            return new BoolKeyData(keyId, time, keyData._value);
        }

        protected override void InitializeDefaultValue(SerializedProperty clipProperty)
        {
            SetBoolPropertyValue(clipProperty, DefaultValuePropertyName, InitialDefaultValue);
        }

        protected override BoolKeyData CreateInitialKeyData(int keyId)
        {
            return new BoolKeyData(keyId, 0f, InitialKeyValue);
        }

        protected bool SampleValue(List<BoolKeyData> keyDataList, float localTime, bool defaultValue)
        {
            bool sampledValue = defaultValue;
            float latestTime = float.MinValue;
            for (int i = 0; i < keyDataList.Count; i++)
            {
                if (keyDataList[i]._time > localTime)
                    continue;
                if (keyDataList[i]._time < latestTime)
                    continue;

                latestTime = keyDataList[i]._time;
                sampledValue = keyDataList[i]._value;
            }

            return sampledValue;
        }
    }
}