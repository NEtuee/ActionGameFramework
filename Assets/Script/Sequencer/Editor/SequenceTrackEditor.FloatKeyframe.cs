using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace GameFramework.SequencerEditor
{
    internal abstract class SequenceFloatKeyframeTrackEditorBase : SequenceKeyframeTrackEditorBase<SequenceFloatKeyframeTrackEditorBase.FloatKeyData>
    {
        internal readonly struct FloatKeyData
        {
            public readonly int _id;
            public readonly float _time;
            public readonly float _value;
            public readonly SequenceFloatInterpolationMode _interpolation;

            public FloatKeyData(int id, float time, float value, SequenceFloatInterpolationMode interpolation)
            {
                _id = id;
                _time = time;
                _value = value;
                _interpolation = interpolation;
            }
        }

        private static readonly Color kLaneBackgroundColor = new Color(0f, 0f, 0f, 0.22f);
        private static readonly Color kCurveColor = new Color(0.36f, 0.82f, 0.98f, 1f);
        private static readonly Color kMarkerColor = new Color(0.94f, 0.96f, 1f, 1f);
        public override string KeyframeMenuName => "Float Keyframe";
        protected override string DefaultValuePropertyName => "_defaultValue";
        protected virtual float InitialDefaultValue => 0f;
        protected virtual float InitialKeyValue => 0f;
        protected virtual float LaneHeight => 18f;
        protected virtual float MarkerSize => 10f;

        public override void DrawClipKeyframes(Rect rect, SerializedProperty clipProperty, IReadOnlyList<SequenceClipKeyHandle> selectedKeyHandles)
        {
            SerializedProperty keysProperty = GetKeysProperty(clipProperty);
            Rect laneRect = GetLaneRect(rect);
            EditorGUI.DrawRect(laneRect, kLaneBackgroundColor);

            List<FloatKeyData> keyDataList = ReadKeyDataList(keysProperty);
            float clipDuration = GetClipDuration(clipProperty);
            DrawCenterLine(laneRect);
            DrawKeyMarkers(laneRect, keyDataList, clipDuration, selectedKeyHandles);
        }

        protected virtual Rect GetLaneRect(Rect clipRect)
        {
            float laneHeight = Mathf.Clamp(LaneHeight, 4f, clipRect.height);
            float laneY = clipRect.center.y - (laneHeight * 0.5f);
            return new Rect(clipRect.x, laneY, Mathf.Max(8f, clipRect.width), laneHeight);
        }

        protected virtual Rect BuildMarkerRect(Rect laneRect, float clipDuration, FloatKeyData keyData)
        {
            float normalizedTime = clipDuration > 0.0001f ? Mathf.Clamp01(keyData._time / clipDuration) : 0f;
            float markerX = laneRect.x + (laneRect.width * normalizedTime);
            float markerSize = Mathf.Clamp(MarkerSize, 4f, Mathf.Max(4f, laneRect.height + 2f));
            float markerY = laneRect.center.y - (markerSize * 0.5f);
            return new Rect(markerX - (markerSize * 0.5f), markerY, markerSize, markerSize);
        }

        protected virtual void DrawCenterLine(Rect laneRect)
        {
            Handles.color = kCurveColor;
            Handles.DrawAAPolyLine(
                2f,
                new Vector3(laneRect.xMin, laneRect.center.y, 0f),
                new Vector3(laneRect.xMax, laneRect.center.y, 0f));
        }

        protected virtual void DrawKeyMarkers(Rect laneRect, List<FloatKeyData> keyDataList, float clipDuration, IReadOnlyList<SequenceClipKeyHandle> selectedKeyHandles)
        {
            for (int i = 0; i < keyDataList.Count; i++)
            {
                Rect markerRect = BuildMarkerRect(laneRect, clipDuration, keyDataList[i]);
                Handles.color = kMarkerColor;
                Handles.DrawSolidDisc(markerRect.center, Vector3.forward, markerRect.width * 0.5f);
                if (IsSelectedKey(keyDataList[i], selectedKeyHandles))
                {
                    Handles.color = Color.white;
                    Handles.DrawWireDisc(markerRect.center, Vector3.forward, (markerRect.width * 0.5f) + 1f);
                }
            }
        }

        protected float GetDefaultValue(SerializedProperty clipProperty)
        {
            SerializedProperty defaultValueProperty = FindRelativeProperty(clipProperty, DefaultValuePropertyName);
            return defaultValueProperty != null ? defaultValueProperty.floatValue : 0f;
        }

        protected override void DrawKeyframeInspectorFields(SerializedProperty keyProperty)
        {
            DrawPropertyFields(
                FindRelativeProperty(keyProperty, "_time"),
                FindRelativeProperty(keyProperty, "_value"),
                FindRelativeProperty(keyProperty, "_interpolation"));
        }

        protected override FloatKeyData ReadKeyData(SerializedProperty keyProperty)
        {
            SerializedProperty idProperty = keyProperty.FindPropertyRelative("_id");
            SerializedProperty timeProperty = keyProperty.FindPropertyRelative("_time");
            SerializedProperty valueProperty = keyProperty.FindPropertyRelative("_value");
            SerializedProperty interpolationProperty = keyProperty.FindPropertyRelative("_interpolation");
            return new FloatKeyData(
                idProperty != null ? idProperty.intValue : 0,
                timeProperty != null ? Mathf.Max(0f, timeProperty.floatValue) : 0f,
                valueProperty != null ? valueProperty.floatValue : 0f,
                interpolationProperty != null ? (SequenceFloatInterpolationMode)interpolationProperty.enumValueIndex : SequenceFloatInterpolationMode.Linear);
        }

        protected override void WriteKeyData(SerializedProperty keyProperty, FloatKeyData keyData)
        {
            SetIntPropertyValue(keyProperty, "_id", keyData._id);
            SetFloatPropertyValue(keyProperty, "_time", Mathf.Max(0f, keyData._time));
            SetFloatPropertyValue(keyProperty, "_value", keyData._value);
            SetEnumPropertyValue(keyProperty, "_interpolation", (int)keyData._interpolation);
        }

        protected override int GetKeyId(FloatKeyData keyData)
        {
            return keyData._id;
        }

        protected override float GetKeyTime(FloatKeyData keyData)
        {
            return keyData._time;
        }

        protected override Rect BuildMarkerRect(Rect clipRect, SerializedProperty clipProperty, float clipDuration, List<FloatKeyData> keyDataList, int keyIndex)
        {
            Rect laneRect = GetLaneRect(clipRect);
            return BuildMarkerRect(laneRect, clipDuration, keyDataList[keyIndex]);
        }

        protected override FloatKeyData CreateKeyData(int keyId, float time, SerializedProperty clipProperty, List<FloatKeyData> keyDataList)
        {
            float sampledValue = SampleValue(keyDataList, time, GetDefaultValue(clipProperty));
            return new FloatKeyData(keyId, time, sampledValue, SequenceFloatInterpolationMode.Linear);
        }

        protected override FloatKeyData WithTime(FloatKeyData keyData, int keyId, float time)
        {
            return new FloatKeyData(keyId, time, keyData._value, keyData._interpolation);
        }

        protected override void InitializeDefaultValue(SerializedProperty clipProperty)
        {
            SetFloatPropertyValue(clipProperty, DefaultValuePropertyName, InitialDefaultValue);
        }

        protected override FloatKeyData CreateInitialKeyData(int keyId)
        {
            return new FloatKeyData(keyId, 0f, InitialKeyValue, SequenceFloatInterpolationMode.Linear);
        }

        protected float SampleValue(List<FloatKeyData> keyDataList, float localTime, float defaultValue)
        {
            if (keyDataList == null || keyDataList.Count == 0)
                return defaultValue;

            int previousKeyIndex = -1;
            int nextKeyIndex = -1;
            for (int i = 0; i < keyDataList.Count; i++)
            {
                if (keyDataList[i]._time <= localTime)
                    previousKeyIndex = i;

                if (keyDataList[i]._time >= localTime)
                {
                    nextKeyIndex = i;
                    break;
                }
            }

            if (previousKeyIndex < 0)
                return defaultValue;
            if (nextKeyIndex < 0)
                return keyDataList[previousKeyIndex]._value;
            if (previousKeyIndex == nextKeyIndex)
                return keyDataList[previousKeyIndex]._value;

            FloatKeyData previousKey = keyDataList[previousKeyIndex];
            FloatKeyData nextKey = keyDataList[nextKeyIndex];
            if (previousKey._interpolation == SequenceFloatInterpolationMode.Constant)
                return previousKey._value;

            float span = nextKey._time - previousKey._time;
            if (span <= 0.0001f)
                return previousKey._value;

            float t = Mathf.Clamp01((localTime - previousKey._time) / span);
            return Mathf.Lerp(previousKey._value, nextKey._value, t);
        }

        protected bool ProcessRecordedFloatKeyframe(SerializedProperty clipProperty, float localTime, float value, bool applyChange)
        {
            SerializedProperty keysProperty = GetKeysProperty(clipProperty);
            if (keysProperty == null)
                return false;

            List<FloatKeyData> keyDataList = ReadKeyDataList(keysProperty);
            NormalizeKeyIds(keyDataList);
            for (int i = 0; i < keyDataList.Count; i++)
            {
                if (Mathf.Abs(keyDataList[i]._time - localTime) > 0.0001f)
                    continue;

                FloatKeyData keyData = keyDataList[i];
                if (Mathf.Abs(keyData._value - value) <= 0.0001f)
                    return false;

                if (applyChange == false)
                    return true;

                keyDataList[i] = new FloatKeyData(keyData._id, keyData._time, value, keyData._interpolation);
                WriteKeyDataList(keysProperty, keyDataList);
                return true;
            }

            float sampledValue = SampleValue(keyDataList, localTime, GetDefaultValue(clipProperty));
            if (Mathf.Abs(sampledValue - value) <= 0.0001f)
                return false;

            if (applyChange == false)
                return true;

            int keyId = GetNextKeyId(keyDataList);
            keyDataList.Add(new FloatKeyData(keyId, localTime, value, SequenceFloatInterpolationMode.Linear));
            keyDataList.Sort((left, right) =>
            {
                int timeCompare = left._time.CompareTo(right._time);
                if (timeCompare != 0)
                    return timeCompare;

                return left._id.CompareTo(right._id);
            });
            WriteKeyDataList(keysProperty, keyDataList);
            return true;
        }

        protected static void SetEnumPropertyValue(SerializedProperty parentProperty, string propertyName, int value)
        {
            SerializedProperty enumProperty = FindRelativeProperty(parentProperty, propertyName);
            if (enumProperty != null)
                enumProperty.enumValueIndex = value;
        }

        private static bool IsSelectedKey(FloatKeyData keyData, IReadOnlyList<SequenceClipKeyHandle> selectedKeyHandles)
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
    }
}