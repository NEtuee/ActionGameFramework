using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using GameFramework.EditorTools;

namespace GameFramework.SequencerEditor
{
    internal sealed class GameObjectTranslationTrackEditor : SequenceTrackEditorBase, ISequenceClipKeyEditor, ISequenceLaneAwareClipKeyEditor, ISequenceRecordableClipTrackEditor
    {
        private readonly struct FloatKeyData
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

        private readonly struct TranslationLaneDefinition
        {
            public readonly string _label;
            public readonly string _defaultValuePropertyName;
            public readonly string _keysPropertyName;
            public readonly Color _color;

            public TranslationLaneDefinition(string label, string defaultValuePropertyName, string keysPropertyName, Color color)
            {
                _label = label;
                _defaultValuePropertyName = defaultValuePropertyName;
                _keysPropertyName = keysPropertyName;
                _color = color;
            }
        }

        private static readonly Color kTrackColor = new Color(0.28f, 0.67f, 0.45f, 1f);
        private static readonly Color kLaneBackgroundColor = new Color(0f, 0f, 0f, 0.22f);
        private static readonly Color kSelectedMarkerOutlineColor = Color.white;
        private const float kMarkerSize = 10f;
        private static readonly TranslationLaneDefinition[] kLaneDefinitions =
        {
            new TranslationLaneDefinition("X", "_defaultX", "_xKeys", new Color(0.98f, 0.63f, 0.20f, 1f)),
            new TranslationLaneDefinition("Y", "_defaultY", "_yKeys", new Color(0.30f, 0.80f, 0.98f, 1f)),
        };

        public override Type TrackType => typeof(GameObjectTranslationTrack);
        public SequenceRecordableTransformChangeKind RecordableChangeKind => SequenceRecordableTransformChangeKind.Position;
        public override string MenuName => "Binding/GameObject Translation Track";
        public override string ClipMenuName => "GameObject Translation Clip";
        public override Color TrackColor => kTrackColor;
        public override float TrackHeight => 52f;
        public string KeyframeMenuName => "Translation Keyframe";

        protected override string DefaultTrackLabel => "Translation";
        protected override string DefaultClipLabel => "Translation Clip";

        protected override string GetClipLabelText(SerializedProperty clipProperty, int clipIndex)
        {
            return string.Empty;
        }

        public bool TryRecordAtTime(SerializedProperty clipProperty, GameObject boundObject, double localTime)
        {
            if (clipProperty == null || boundObject == null)
                return false;

            float recordedTime = Mathf.Max(0f, (float)localTime);
            return ProcessRecordedTranslationKeys(clipProperty, boundObject.transform.position, recordedTime, true);
        }

        public bool HasRecordableChange(SerializedProperty clipProperty, GameObject boundObject, double localTime)
        {
            if (clipProperty == null || boundObject == null)
                return false;

            float recordedTime = Mathf.Max(0f, (float)localTime);
            return ProcessRecordedTranslationKeys(clipProperty, boundObject.transform.position, recordedTime, false);
        }

        public override void DrawClipContents(Rect rect, SerializedProperty clipProperty, bool isSelected)
        {
        }

        public override void DrawClipInspector(SerializedProperty clipProperty)
        {
            if (clipProperty == null)
                return;

            DrawDefaultClipTimingInspector(clipProperty);
            DrawPropertyFields(
                FindRelativeProperty(clipProperty, "_defaultX"),
                FindRelativeProperty(clipProperty, "_defaultY"),
                FindRelativeProperty(clipProperty, "_xKeys"),
                FindRelativeProperty(clipProperty, "_yKeys"));
        }

        protected override void InitializeAdditionalClipProperties(SerializedProperty clipProperty, double time)
        {
            Vector2 initialPosition = ResolveInitialPosition(clipProperty);
            SetFloatPropertyValue(clipProperty, "_defaultX", initialPosition.x);
            SetFloatPropertyValue(clipProperty, "_defaultY", initialPosition.y);
            InitializeLaneKeys(clipProperty, kLaneDefinitions[0], initialPosition.x);
            InitializeLaneKeys(clipProperty, kLaneDefinitions[1], initialPosition.y);
        }

        public void DrawClipKeyframes(Rect rect, SerializedProperty clipProperty, IReadOnlyList<SequenceClipKeyHandle> selectedKeyHandles)
        {
            float clipDuration = GetClipDuration(clipProperty);
            EditorGUI.DrawRect(GetLaneBoundsRect(rect), kLaneBackgroundColor);
            for (int laneIndex = 0; laneIndex < kLaneDefinitions.Length; laneIndex++)
            {
                TranslationLaneDefinition laneDefinition = kLaneDefinitions[laneIndex];
                Rect laneRect = GetLaneRect(rect, laneIndex);
                DrawLaneCenterLine(laneRect, laneDefinition);
                DrawLaneLabel(laneRect, laneDefinition);

                SerializedProperty keysProperty = GetKeysProperty(clipProperty, laneDefinition);
                List<FloatKeyData> keyDataList = ReadKeyDataList(keysProperty);
                DrawKeyMarkers(laneRect, clipDuration, keyDataList, laneDefinition, selectedKeyHandles);
            }
        }

        public void DrawKeyframeInspector(SerializedProperty clipProperty, SequenceClipKeyHandle keyHandle)
        {
            SerializedProperty keyProperty = GetKeyProperty(clipProperty, keyHandle, out TranslationLaneDefinition laneDefinition);
            if (keyProperty == null)
            {
                EditorGUILayout.HelpBox("Selected keyframe is no longer available.", MessageType.Info);
                return;
            }

            using (new EditorGUI.DisabledScope(true))
            {
                EditorGUILayout.TextField("Axis", laneDefinition._label);
            }

            DrawPropertyFields(
                FindRelativeProperty(keyProperty, "_time"),
                FindRelativeProperty(keyProperty, "_value"),
                FindRelativeProperty(keyProperty, "_interpolation"));
        }

        public bool TryGetKeyframeAtPosition(Rect rect, SerializedProperty clipProperty, Vector2 contentMousePosition, out SequenceClipKeyHandle keyHandle)
        {
            keyHandle = default;
            float clipDuration = GetClipDuration(clipProperty);
            for (int laneIndex = kLaneDefinitions.Length - 1; laneIndex >= 0; laneIndex--)
            {
                TranslationLaneDefinition laneDefinition = kLaneDefinitions[laneIndex];
                Rect laneRect = GetLaneRect(rect, laneIndex);
                SerializedProperty keysProperty = GetKeysProperty(clipProperty, laneDefinition);
                if (keysProperty == null)
                    continue;

                List<FloatKeyData> keyDataList = ReadKeyDataList(keysProperty);
                for (int keyIndex = keyDataList.Count - 1; keyIndex >= 0; keyIndex--)
                {
                    Rect markerRect = BuildMarkerRect(laneRect, clipDuration, keyDataList[keyIndex]);
                    markerRect = new Rect(markerRect.x - 3f, markerRect.y - 3f, markerRect.width + 6f, markerRect.height + 6f);
                    if (markerRect.Contains(contentMousePosition) == false)
                        continue;

                    keyHandle = new SequenceClipKeyHandle(keysProperty.propertyPath, keyDataList[keyIndex]._id, keyIndex);
                    return true;
                }
            }

            return false;
        }

        public void CollectKeyframesInRect(Rect rect, SerializedProperty clipProperty, Rect selectionRect, List<SequenceClipKeyHandle> keyHandles)
        {
            if (keyHandles == null)
                return;

            float clipDuration = GetClipDuration(clipProperty);
            for (int laneIndex = 0; laneIndex < kLaneDefinitions.Length; laneIndex++)
            {
                TranslationLaneDefinition laneDefinition = kLaneDefinitions[laneIndex];
                Rect laneRect = GetLaneRect(rect, laneIndex);
                SerializedProperty keysProperty = GetKeysProperty(clipProperty, laneDefinition);
                if (keysProperty == null)
                    continue;

                List<FloatKeyData> keyDataList = ReadKeyDataList(keysProperty);
                for (int keyIndex = 0; keyIndex < keyDataList.Count; keyIndex++)
                {
                    Rect markerRect = BuildMarkerRect(laneRect, clipDuration, keyDataList[keyIndex]);
                    markerRect = new Rect(markerRect.x - 3f, markerRect.y - 3f, markerRect.width + 6f, markerRect.height + 6f);
                    if (selectionRect.Overlaps(markerRect) == false)
                        continue;

                    keyHandles.Add(new SequenceClipKeyHandle(keysProperty.propertyPath, keyDataList[keyIndex]._id, keyIndex));
                }
            }
        }

        public bool ContainsKeyframe(SerializedProperty clipProperty, SequenceClipKeyHandle keyHandle)
        {
            return GetKeyProperty(clipProperty, keyHandle, out _) != null;
        }

        public bool TryGetKeyframeTime(SerializedProperty clipProperty, SequenceClipKeyHandle keyHandle, out double localTime)
        {
            localTime = 0d;

            SerializedProperty keysProperty = GetKeysProperty(clipProperty.serializedObject, keyHandle);
            if (keysProperty == null)
                return false;

            List<FloatKeyData> keyDataList = ReadKeyDataList(keysProperty);
            int keyIndex = FindKeyIndex(keyDataList, keyHandle._keyId, keyHandle._keyIndexHint);
            if (keyIndex < 0)
                return false;

            localTime = keyDataList[keyIndex]._time;
            return true;
        }

        public bool TryCopyKeyframe(SerializedProperty clipProperty, SequenceClipKeyHandle keyHandle, out SequenceClipboardKeyframePayload payload, out double localTime)
        {
            payload = default;
            localTime = 0d;

            SerializedProperty keysProperty = GetKeysProperty(clipProperty.serializedObject, keyHandle);
            if (keysProperty == null)
                return false;

            List<FloatKeyData> keyDataList = ReadKeyDataList(keysProperty);
            int keyIndex = FindKeyIndex(keyDataList, keyHandle._keyId, keyHandle._keyIndexHint);
            if (keyIndex < 0)
                return false;

            FloatKeyData keyData = keyDataList[keyIndex];
            localTime = keyData._time;
            string keysPropertyName = GetKeysPropertyName(keyHandle._keysPropertyPath);
            if (string.IsNullOrWhiteSpace(keysPropertyName))
                return false;

            payload = new SequenceClipboardKeyframePayload(keysPropertyName, keyData);
            return true;
        }

        public bool TryPasteKeyframe(SerializedProperty clipProperty, SequenceClipboardKeyframePayload payload, double localTime, out SequenceClipKeyHandle keyHandle)
        {
            keyHandle = default;
            if (payload.IsValid == false)
                return false;
            if (payload._keyData is FloatKeyData copiedKeyData == false)
                return false;

            SerializedProperty keysProperty = FindRelativeProperty(clipProperty, payload._keysPropertyName);
            if (keysProperty == null)
                return false;

            float clipDuration = GetClipDuration(clipProperty);
            float clampedTime = Mathf.Clamp((float)localTime, 0f, Mathf.Max(0f, clipDuration));
            List<FloatKeyData> keyDataList = ReadKeyDataList(keysProperty);
            NormalizeKeyIds(keyDataList);
            if (HasKeyAtTime(keyDataList, clampedTime))
                return false;

            int keyId = GetNextKeyId(keyDataList);
            FloatKeyData pastedKeyData = new FloatKeyData(keyId, clampedTime, copiedKeyData._value, copiedKeyData._interpolation);
            keyDataList.Add(pastedKeyData);
            keyDataList.Sort(CompareKeyData);
            WriteKeyDataList(keysProperty, keyDataList);
            keyHandle = new SequenceClipKeyHandle(keysProperty.propertyPath, keyId, FindKeyIndex(keyDataList, keyId, -1));
            return true;
        }

        public bool AddKeyframe(SerializedProperty clipProperty, double localTime, out SequenceClipKeyHandle keyHandle)
        {
            return AddKeyframeToLane(clipProperty, kLaneDefinitions[0], localTime, out keyHandle);
        }

        public bool AddKeyframeAtPosition(Rect rect, SerializedProperty clipProperty, Vector2 contentMousePosition, double localTime, out SequenceClipKeyHandle keyHandle)
        {
            return AddKeyframeToLane(clipProperty, ResolveLaneDefinition(rect, contentMousePosition), localTime, out keyHandle);
        }

        public bool MoveKeyframe(SerializedObject serializedObject, SequenceClipKeyHandle keyHandle, double localTime, double clipDuration)
        {
            SerializedProperty keysProperty = GetKeysProperty(serializedObject, keyHandle);
            if (keysProperty == null)
                return false;

            List<FloatKeyData> keyDataList = ReadKeyDataList(keysProperty);
            NormalizeKeyIds(keyDataList);
            int keyIndex = FindKeyIndex(keyDataList, keyHandle._keyId, keyHandle._keyIndexHint);
            if (keyIndex < 0)
                return false;

            FloatKeyData keyData = keyDataList[keyIndex];
            int keyId = keyData._id != 0 ? keyData._id : GetNextKeyId(keyDataList);
            float clampedTime = Mathf.Clamp((float)localTime, 0f, Mathf.Max(0f, (float)clipDuration));
            keyDataList[keyIndex] = new FloatKeyData(keyId, clampedTime, keyData._value, keyData._interpolation);
            keyDataList.Sort(CompareKeyData);
            WriteKeyDataList(keysProperty, keyDataList);
            return true;
        }

        public bool DeleteKeyframe(SerializedObject serializedObject, SequenceClipKeyHandle keyHandle)
        {
            SerializedProperty keysProperty = GetKeysProperty(serializedObject, keyHandle);
            if (keysProperty == null)
                return false;

            List<FloatKeyData> keyDataList = ReadKeyDataList(keysProperty);
            NormalizeKeyIds(keyDataList);
            int keyIndex = FindKeyIndex(keyDataList, keyHandle._keyId, keyHandle._keyIndexHint);
            if (keyIndex < 0)
                return false;

            keyDataList.RemoveAt(keyIndex);
            WriteKeyDataList(keysProperty, keyDataList);
            return true;
        }

        private static int CompareKeyData(FloatKeyData left, FloatKeyData right)
        {
            int timeCompare = left._time.CompareTo(right._time);
            if (timeCompare != 0)
                return timeCompare;

            return left._id.CompareTo(right._id);
        }

        private static bool HasKeyAtTime(List<FloatKeyData> keyDataList, float targetTime)
        {
            if (keyDataList == null)
                return false;

            for (int i = 0; i < keyDataList.Count; i++)
            {
                if (Mathf.Abs(keyDataList[i]._time - targetTime) > 0.0001f)
                    continue;

                return true;
            }

            return false;
        }

        private static string GetKeysPropertyName(string keysPropertyPath)
        {
            if (string.IsNullOrWhiteSpace(keysPropertyPath))
                return string.Empty;

            int markerIndex = keysPropertyPath.LastIndexOf('.');
            if (markerIndex < 0 || markerIndex >= keysPropertyPath.Length - 1)
                return keysPropertyPath;

            return keysPropertyPath.Substring(markerIndex + 1);
        }

        private static int FindKeyIndex(List<FloatKeyData> keyDataList, int keyId, int keyIndexHint)
        {
            if (keyDataList == null || keyDataList.Count == 0)
                return -1;

            if (keyId != 0)
            {
                for (int i = 0; i < keyDataList.Count; i++)
                {
                    if (keyDataList[i]._id == keyId)
                        return i;
                }
            }

            return keyIndexHint >= 0 && keyIndexHint < keyDataList.Count ? keyIndexHint : -1;
        }

        private void InitializeLaneKeys(SerializedProperty clipProperty, TranslationLaneDefinition laneDefinition, float initialValue)
        {
            SerializedProperty keysProperty = GetKeysProperty(clipProperty, laneDefinition);
            if (keysProperty == null)
                return;

            WriteKeyDataList(keysProperty, new List<FloatKeyData>(1)
            {
                new FloatKeyData(1, 0f, initialValue, SequenceFloatInterpolationMode.Linear),
            });
        }

        private Vector2 ResolveInitialPosition(SerializedProperty clipProperty)
        {
            SequenceBindingTrackBase bindingTrack = GetBindingTrack(clipProperty);
            if (bindingTrack is GameObjectBindingTrack gameObjectBindingTrack && gameObjectBindingTrack.HasDefaultState)
                return new Vector2(gameObjectBindingTrack._defaultState._position.x, gameObjectBindingTrack._defaultState._position.y);

            GameObject boundObject = ResolveBoundGameObject(clipProperty);
            if (boundObject == null)
                return Vector2.zero;

            Vector3 position = boundObject.transform.position;
            return new Vector2(position.x, position.y);
        }

        private bool AddKeyframeToLane(SerializedProperty clipProperty, TranslationLaneDefinition laneDefinition, double localTime, out SequenceClipKeyHandle keyHandle)
        {
            keyHandle = default;
            SerializedProperty keysProperty = GetKeysProperty(clipProperty, laneDefinition);
            if (keysProperty == null)
                return false;

            List<FloatKeyData> keyDataList = ReadKeyDataList(keysProperty);
            NormalizeKeyIds(keyDataList);
            int keyId = GetNextKeyId(keyDataList);
            float clampedTime = Mathf.Max(0f, (float)localTime);
            float defaultValue = GetDefaultValue(clipProperty, laneDefinition);
            float sampledValue = SampleValue(keyDataList, clampedTime, defaultValue);
            keyDataList.Add(new FloatKeyData(keyId, clampedTime, sampledValue, SequenceFloatInterpolationMode.Linear));
            keyDataList.Sort(CompareKeyData);
            WriteKeyDataList(keysProperty, keyDataList);
            keyHandle = new SequenceClipKeyHandle(keysProperty.propertyPath, keyId, FindKeyIndex(keyDataList, keyId, -1));
            return true;
        }

        private Rect GetLaneRect(Rect clipRect, int laneIndex)
        {
            const float kVerticalPadding = 2f;
            const float kLaneSpacing = 2f;

            float laneHeight = Mathf.Max(6f, (clipRect.height - (kVerticalPadding * 2f) - kLaneSpacing) * 0.5f);
            float laneY = clipRect.y + kVerticalPadding + (laneIndex * (laneHeight + kLaneSpacing));
            return new Rect(clipRect.x, laneY, Mathf.Max(8f, clipRect.width), laneHeight);
        }

        private Rect BuildMarkerRect(Rect laneRect, float clipDuration, FloatKeyData keyData)
        {
            float normalizedTime = clipDuration > 0.0001f ? Mathf.Clamp01(keyData._time / clipDuration) : 0f;
            float markerX = laneRect.x + (laneRect.width * normalizedTime);
            float markerSize = Mathf.Clamp(kMarkerSize, 4f, Mathf.Max(4f, laneRect.height + 2f));
            float markerY = laneRect.center.y - (markerSize * 0.5f);
            return new Rect(markerX - (markerSize * 0.5f), markerY, markerSize, markerSize);
        }

        private bool ProcessRecordedTranslationKeys(SerializedProperty clipProperty, Vector3 position, float localTime, bool applyChange)
        {
            bool hasRecordedChange = false;
            hasRecordedChange |= ProcessRecordedLaneKey(clipProperty, kLaneDefinitions[0], localTime, position.x, applyChange);
            hasRecordedChange |= ProcessRecordedLaneKey(clipProperty, kLaneDefinitions[1], localTime, position.y, applyChange);
            return hasRecordedChange;
        }

        private bool ProcessRecordedLaneKey(SerializedProperty clipProperty, TranslationLaneDefinition laneDefinition, float localTime, float value, bool applyChange)
        {
            SerializedProperty keysProperty = GetKeysProperty(clipProperty, laneDefinition);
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

            float defaultValue = GetDefaultValue(clipProperty, laneDefinition);
            float sampledValue = SampleValue(keyDataList, localTime, defaultValue);
            if (Mathf.Abs(sampledValue - value) <= 0.0001f)
                return false;

            if (applyChange == false)
                return true;

            int keyId = GetNextKeyId(keyDataList);
            keyDataList.Add(new FloatKeyData(keyId, localTime, value, SequenceFloatInterpolationMode.Linear));
            keyDataList.Sort(CompareKeyData);
            WriteKeyDataList(keysProperty, keyDataList);
            return true;
        }

        private Rect GetLaneBoundsRect(Rect clipRect)
        {
            Rect firstLaneRect = GetLaneRect(clipRect, 0);
            Rect lastLaneRect = GetLaneRect(clipRect, kLaneDefinitions.Length - 1);
            return Rect.MinMaxRect(firstLaneRect.xMin, firstLaneRect.yMin, firstLaneRect.xMax, lastLaneRect.yMax);
        }

        private void DrawLaneCenterLine(Rect laneRect, TranslationLaneDefinition laneDefinition)
        {
            Handles.color = laneDefinition._color;
            Handles.DrawAAPolyLine(
                2f,
                new Vector3(laneRect.xMin, laneRect.center.y, 0f),
                new Vector3(laneRect.xMax, laneRect.center.y, 0f));
        }

        private void DrawLaneLabel(Rect laneRect, TranslationLaneDefinition laneDefinition)
        {
            Rect labelRect = new Rect(laneRect.xMax - 14f, laneRect.y - 1f, 12f, laneRect.height + 2f);
            GUI.Label(labelRect, laneDefinition._label, EditorStyles.whiteMiniLabel);
        }

        private void DrawKeyMarkers(Rect laneRect, float clipDuration, List<FloatKeyData> keyDataList, TranslationLaneDefinition laneDefinition, IReadOnlyList<SequenceClipKeyHandle> selectedKeyHandles)
        {
            for (int i = 0; i < keyDataList.Count; i++)
            {
                Rect markerRect = BuildMarkerRect(laneRect, clipDuration, keyDataList[i]);
                Handles.color = laneDefinition._color;
                Handles.DrawSolidDisc(markerRect.center, Vector3.forward, markerRect.width * 0.5f);
                if (IsSelectedKey(keyDataList[i], laneDefinition, selectedKeyHandles))
                {
                    Handles.color = kSelectedMarkerOutlineColor;
                    Handles.DrawWireDisc(markerRect.center, Vector3.forward, (markerRect.width * 0.5f) + 1f);
                }
            }
        }

        private static bool IsSelectedKey(FloatKeyData keyData, TranslationLaneDefinition laneDefinition, IReadOnlyList<SequenceClipKeyHandle> selectedKeyHandles)
        {
            if (selectedKeyHandles == null || selectedKeyHandles.Count == 0)
                return false;

            for (int i = 0; i < selectedKeyHandles.Count; i++)
            {
                SequenceClipKeyHandle selectedKeyHandle = selectedKeyHandles[i];
                if (selectedKeyHandle._keyId == 0 || keyData._id != selectedKeyHandle._keyId)
                    continue;

                if (selectedKeyHandle._keysPropertyPath.EndsWith(laneDefinition._keysPropertyName, StringComparison.Ordinal))
                    return true;
            }

            return false;
        }

        private static float GetClipDuration(SerializedProperty clipProperty)
        {
            SerializedProperty durationProperty = FindRelativeProperty(clipProperty, "_duration");
            return durationProperty != null ? Mathf.Max(0f, durationProperty.floatValue) : 0f;
        }

        private static SerializedProperty GetKeysProperty(SerializedProperty clipProperty, TranslationLaneDefinition laneDefinition)
        {
            return FindRelativeProperty(clipProperty, laneDefinition._keysPropertyName);
        }

        private static SerializedProperty GetKeysProperty(SerializedObject serializedObject, SequenceClipKeyHandle keyHandle)
        {
            if (serializedObject == null || keyHandle.IsValid == false)
                return null;

            return serializedObject.FindProperty(keyHandle._keysPropertyPath);
        }

        private SerializedProperty GetKeyProperty(SerializedProperty clipProperty, SequenceClipKeyHandle keyHandle, out TranslationLaneDefinition laneDefinition)
        {
            laneDefinition = GetLaneDefinition(keyHandle._keysPropertyPath);
            if (clipProperty == null || keyHandle.IsValid == false)
                return null;

            SerializedProperty keysProperty = GetKeysProperty(clipProperty.serializedObject, keyHandle);
            if (keysProperty == null)
                return null;

            List<FloatKeyData> keyDataList = ReadKeyDataList(keysProperty);
            int keyIndex = FindKeyIndex(keyDataList, keyHandle._keyId, keyHandle._keyIndexHint);
            if (keyIndex < 0 || keyIndex >= keysProperty.arraySize)
                return null;

            return keysProperty.GetArrayElementAtIndex(keyIndex);
        }

        private static TranslationLaneDefinition ResolveLaneDefinition(Rect clipRect, Vector2 contentMousePosition)
        {
            Rect xLaneRect = GetLaneRectStatic(clipRect, 0);
            Rect yLaneRect = GetLaneRectStatic(clipRect, 1);
            if (xLaneRect.Contains(contentMousePosition))
                return kLaneDefinitions[0];
            if (yLaneRect.Contains(contentMousePosition))
                return kLaneDefinitions[1];

            float xDistance = Mathf.Abs(contentMousePosition.y - xLaneRect.center.y);
            float yDistance = Mathf.Abs(contentMousePosition.y - yLaneRect.center.y);
            return xDistance <= yDistance ? kLaneDefinitions[0] : kLaneDefinitions[1];
        }

        private static Rect GetLaneRectStatic(Rect clipRect, int laneIndex)
        {
            const float kVerticalPadding = 2f;
            const float kLaneSpacing = 2f;

            float laneHeight = Mathf.Max(6f, (clipRect.height - (kVerticalPadding * 2f) - kLaneSpacing) * 0.5f);
            float laneY = clipRect.y + kVerticalPadding + (laneIndex * (laneHeight + kLaneSpacing));
            return new Rect(clipRect.x, laneY, Mathf.Max(8f, clipRect.width), laneHeight);
        }

        private static TranslationLaneDefinition GetLaneDefinition(string keysPropertyPath)
        {
            if (string.IsNullOrWhiteSpace(keysPropertyPath) == false)
            {
                for (int i = 0; i < kLaneDefinitions.Length; i++)
                {
                    if (keysPropertyPath.EndsWith(kLaneDefinitions[i]._keysPropertyName, StringComparison.Ordinal))
                        return kLaneDefinitions[i];
                }
            }

            return kLaneDefinitions[0];
        }

        private static GameObject ResolveBoundGameObject(SerializedProperty clipProperty)
        {
            SequenceBindingTrackBase bindingTrack = GetBindingTrack(clipProperty);
            SequenceAsset sequenceAsset = GetSequenceAsset(clipProperty);
            if (bindingTrack == null || sequenceAsset == null)
                return null;

            return SequenceBindingDefaultStateEditorUtility.TryResolveEditingTargetGameObject(sequenceAsset, bindingTrack, out GameObject boundGameObject)
                ? boundGameObject
                : null;
        }

        private static SequenceBindingTrackBase GetBindingTrack(SerializedProperty clipProperty)
        {
            SerializedProperty bindingTrackProperty = GetBindingTrackProperty(clipProperty);
            return bindingTrackProperty != null ? bindingTrackProperty.managedReferenceValue as SequenceBindingTrackBase : null;
        }

        private static SerializedProperty GetBindingTrackProperty(SerializedProperty clipProperty)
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
            return clipProperty.serializedObject.FindProperty(bindingTrackPath);
        }

        private static SequenceAsset GetSequenceAsset(SerializedProperty clipProperty)
        {
            return clipProperty != null ? clipProperty.serializedObject.targetObject as SequenceAsset : null;
        }

        private static float GetDefaultValue(SerializedProperty clipProperty, TranslationLaneDefinition laneDefinition)
        {
            SerializedProperty defaultValueProperty = FindRelativeProperty(clipProperty, laneDefinition._defaultValuePropertyName);
            return defaultValueProperty != null ? defaultValueProperty.floatValue : 0f;
        }

        private static List<FloatKeyData> ReadKeyDataList(SerializedProperty keysProperty)
        {
            List<FloatKeyData> keyDataList = new List<FloatKeyData>();
            if (keysProperty == null)
                return keyDataList;

            for (int i = 0; i < keysProperty.arraySize; i++)
            {
                SerializedProperty keyProperty = keysProperty.GetArrayElementAtIndex(i);
                if (keyProperty == null)
                    continue;

                keyDataList.Add(ReadKeyData(keyProperty));
            }

            keyDataList.Sort(CompareKeyData);
            return keyDataList;
        }

        private static FloatKeyData ReadKeyData(SerializedProperty keyProperty)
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

        private static void WriteKeyDataList(SerializedProperty keysProperty, List<FloatKeyData> keyDataList)
        {
            if (keysProperty == null)
                return;

            keysProperty.arraySize = keyDataList != null ? keyDataList.Count : 0;
            if (keyDataList == null)
                return;

            for (int i = 0; i < keyDataList.Count; i++)
            {
                SerializedProperty keyProperty = keysProperty.GetArrayElementAtIndex(i);
                if (keyProperty == null)
                    continue;

                WriteKeyData(keyProperty, keyDataList[i]);
            }
        }

        private static void WriteKeyData(SerializedProperty keyProperty, FloatKeyData keyData)
        {
            SetIntPropertyValue(keyProperty, "_id", keyData._id);
            SetFloatPropertyValue(keyProperty, "_time", Mathf.Max(0f, keyData._time));
            SetFloatPropertyValue(keyProperty, "_value", keyData._value);

            SerializedProperty interpolationProperty = FindRelativeProperty(keyProperty, "_interpolation");
            if (interpolationProperty != null)
                interpolationProperty.enumValueIndex = (int)keyData._interpolation;
        }

        private static int GetNextKeyId(List<FloatKeyData> keyDataList)
        {
            int nextKeyId = 1;
            if (keyDataList == null)
                return nextKeyId;

            for (int i = 0; i < keyDataList.Count; i++)
            {
                int keyId = keyDataList[i]._id;
                if (keyId >= nextKeyId)
                    nextKeyId = keyId + 1;
            }

            return nextKeyId;
        }

        private static void NormalizeKeyIds(List<FloatKeyData> keyDataList)
        {
            if (keyDataList == null || keyDataList.Count == 0)
                return;

            HashSet<int> usedKeyIds = new HashSet<int>();
            int nextKeyId = 1;
            for (int i = 0; i < keyDataList.Count; i++)
            {
                FloatKeyData keyData = keyDataList[i];
                if (keyData._id > 0 && usedKeyIds.Add(keyData._id))
                {
                    if (keyData._id >= nextKeyId)
                        nextKeyId = keyData._id + 1;

                    continue;
                }

                while (usedKeyIds.Contains(nextKeyId))
                    nextKeyId++;

                keyDataList[i] = new FloatKeyData(nextKeyId, keyData._time, keyData._value, keyData._interpolation);
                usedKeyIds.Add(nextKeyId);
                nextKeyId++;
            }
        }

        private static float SampleValue(List<FloatKeyData> keyDataList, float localTime, float defaultValue)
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
    }
}