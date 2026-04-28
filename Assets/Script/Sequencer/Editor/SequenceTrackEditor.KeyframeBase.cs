using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace GameFramework.SequencerEditor
{
    internal abstract class SequenceKeyframeTrackEditorBase<TKeyData> : SequenceTrackEditorBase, ISequenceClipKeyEditor
        where TKeyData : struct
    {
        public abstract string KeyframeMenuName { get; }

        protected virtual string KeysPropertyName => "_keys";
        protected abstract string DefaultValuePropertyName { get; }

        protected override string GetClipLabelText(SerializedProperty clipProperty, int clipIndex)
        {
            SerializedProperty keysProperty = GetKeysProperty(clipProperty);
            int keyCount = keysProperty != null ? keysProperty.arraySize : 0;
            return $"Keys ({keyCount})";
        }

        public override void DrawClipContents(Rect rect, SerializedProperty clipProperty, bool isSelected)
        {
        }

        public abstract void DrawClipKeyframes(Rect rect, SerializedProperty clipProperty, IReadOnlyList<SequenceClipKeyHandle> selectedKeyHandles);

        public void DrawKeyframeInspector(SerializedProperty clipProperty, SequenceClipKeyHandle keyHandle)
        {
            SerializedProperty keyProperty = GetKeyProperty(clipProperty, keyHandle);
            if (keyProperty == null)
            {
                EditorGUILayout.HelpBox("Selected keyframe is no longer available.", MessageType.Info);
                return;
            }

            DrawKeyframeInspectorFields(keyProperty);
        }

        public bool TryGetKeyframeAtPosition(Rect rect, SerializedProperty clipProperty, Vector2 contentMousePosition, out SequenceClipKeyHandle keyHandle)
        {
            keyHandle = default;
            SerializedProperty keysProperty = GetKeysProperty(clipProperty);
            if (keysProperty == null)
                return false;

            List<TKeyData> keyDataList = ReadKeyDataList(keysProperty);
            float clipDuration = GetClipDuration(clipProperty);
            for (int i = keyDataList.Count - 1; i >= 0; i--)
            {
                Rect markerRect = BuildMarkerRect(rect, clipProperty, clipDuration, keyDataList, i);
                markerRect = new Rect(markerRect.x - 3f, markerRect.y - 3f, markerRect.width + 6f, markerRect.height + 6f);
                if (markerRect.Contains(contentMousePosition) == false)
                    continue;

                keyHandle = new SequenceClipKeyHandle(keysProperty.propertyPath, GetKeyId(keyDataList[i]), i);
                return true;
            }

            return false;
        }

        public void CollectKeyframesInRect(Rect rect, SerializedProperty clipProperty, Rect selectionRect, List<SequenceClipKeyHandle> keyHandles)
        {
            if (keyHandles == null)
                return;

            SerializedProperty keysProperty = GetKeysProperty(clipProperty);
            if (keysProperty == null)
                return;

            List<TKeyData> keyDataList = ReadKeyDataList(keysProperty);
            float clipDuration = GetClipDuration(clipProperty);
            for (int i = 0; i < keyDataList.Count; i++)
            {
                Rect markerRect = BuildMarkerRect(rect, clipProperty, clipDuration, keyDataList, i);
                markerRect = new Rect(markerRect.x - 3f, markerRect.y - 3f, markerRect.width + 6f, markerRect.height + 6f);
                if (selectionRect.Overlaps(markerRect) == false)
                    continue;

                keyHandles.Add(new SequenceClipKeyHandle(keysProperty.propertyPath, GetKeyId(keyDataList[i]), i));
            }
        }

        public bool ContainsKeyframe(SerializedProperty clipProperty, SequenceClipKeyHandle keyHandle)
        {
            return GetKeyProperty(clipProperty, keyHandle) != null;
        }

        public bool TryGetKeyframeTime(SerializedProperty clipProperty, SequenceClipKeyHandle keyHandle, out double localTime)
        {
            localTime = 0d;

            SerializedProperty keysProperty = GetKeysProperty(clipProperty.serializedObject, keyHandle);
            if (keysProperty == null)
                return false;

            List<TKeyData> keyDataList = ReadKeyDataList(keysProperty);
            int keyIndex = FindKeyIndex(keyDataList, keyHandle._keyId, keyHandle._keyIndexHint);
            if (keyIndex < 0)
                return false;

            localTime = GetKeyTime(keyDataList[keyIndex]);
            return true;
        }

        public bool TryCopyKeyframe(SerializedProperty clipProperty, SequenceClipKeyHandle keyHandle, out SequenceClipboardKeyframePayload payload, out double localTime)
        {
            payload = default;
            localTime = 0d;

            SerializedProperty keysProperty = GetKeysProperty(clipProperty.serializedObject, keyHandle);
            if (keysProperty == null)
                return false;

            List<TKeyData> keyDataList = ReadKeyDataList(keysProperty);
            int keyIndex = FindKeyIndex(keyDataList, keyHandle._keyId, keyHandle._keyIndexHint);
            if (keyIndex < 0)
                return false;

            TKeyData keyData = keyDataList[keyIndex];
            localTime = GetKeyTime(keyData);
            payload = new SequenceClipboardKeyframePayload(KeysPropertyName, keyData);
            return true;
        }

        public bool TryPasteKeyframe(SerializedProperty clipProperty, SequenceClipboardKeyframePayload payload, double localTime, out SequenceClipKeyHandle keyHandle)
        {
            keyHandle = default;
            if (payload.IsValid == false)
                return false;
            if (payload._keyData is TKeyData copiedKeyData == false)
                return false;

            SerializedProperty keysProperty = FindRelativeProperty(clipProperty, payload._keysPropertyName);
            if (keysProperty == null)
                return false;

            float clipDuration = GetClipDuration(clipProperty);
            float clampedTime = Mathf.Clamp((float)localTime, 0f, Mathf.Max(0f, clipDuration));
            List<TKeyData> keyDataList = ReadKeyDataList(keysProperty);
            NormalizeKeyIds(keyDataList);
            if (HasKeyAtTime(keyDataList, clampedTime))
                return false;

            int keyId = GetNextKeyId(keyDataList);
            TKeyData pastedKeyData = WithTime(copiedKeyData, keyId, clampedTime);
            keyDataList.Add(pastedKeyData);
            keyDataList.Sort(CompareKeyData);
            WriteKeyDataList(keysProperty, keyDataList);
            keyHandle = new SequenceClipKeyHandle(keysProperty.propertyPath, keyId, FindKeyIndex(keyDataList, keyId, -1));
            return true;
        }

        public bool AddKeyframe(SerializedProperty clipProperty, double localTime, out SequenceClipKeyHandle keyHandle)
        {
            keyHandle = default;
            SerializedProperty keysProperty = GetKeysProperty(clipProperty);
            if (keysProperty == null)
                return false;

            List<TKeyData> keyDataList = ReadKeyDataList(keysProperty);
            NormalizeKeyIds(keyDataList);
            int keyId = GetNextKeyId(keyDataList);
            float clampedTime = Mathf.Max(0f, (float)localTime);
            keyDataList.Add(CreateKeyData(keyId, clampedTime, clipProperty, keyDataList));
            keyDataList.Sort(CompareKeyData);
            WriteKeyDataList(keysProperty, keyDataList);
            keyHandle = new SequenceClipKeyHandle(keysProperty.propertyPath, keyId, FindKeyIndex(keyDataList, keyId, -1));
            return true;
        }

        public bool MoveKeyframe(SerializedObject serializedObject, SequenceClipKeyHandle keyHandle, double localTime, double clipDuration)
        {
            SerializedProperty keysProperty = GetKeysProperty(serializedObject, keyHandle);
            if (keysProperty == null)
                return false;

            List<TKeyData> keyDataList = ReadKeyDataList(keysProperty);
            NormalizeKeyIds(keyDataList);
            int keyIndex = FindKeyIndex(keyDataList, keyHandle._keyId, keyHandle._keyIndexHint);
            if (keyIndex < 0)
                return false;

            TKeyData keyData = keyDataList[keyIndex];
            int keyId = GetKeyId(keyData);
            if (keyId == 0)
                keyId = GetNextKeyId(keyDataList);

            float clampedTime = Mathf.Clamp((float)localTime, 0f, Mathf.Max(0f, (float)clipDuration));
            keyDataList[keyIndex] = WithTime(keyData, keyId, clampedTime);
            keyDataList.Sort(CompareKeyData);
            WriteKeyDataList(keysProperty, keyDataList);
            return true;
        }

        public bool DeleteKeyframe(SerializedObject serializedObject, SequenceClipKeyHandle keyHandle)
        {
            SerializedProperty keysProperty = GetKeysProperty(serializedObject, keyHandle);
            if (keysProperty == null)
                return false;

            List<TKeyData> keyDataList = ReadKeyDataList(keysProperty);
            NormalizeKeyIds(keyDataList);
            int keyIndex = FindKeyIndex(keyDataList, keyHandle._keyId, keyHandle._keyIndexHint);
            if (keyIndex < 0)
                return false;

            keyDataList.RemoveAt(keyIndex);
            WriteKeyDataList(keysProperty, keyDataList);
            return true;
        }

        public override void DrawClipInspector(SerializedProperty clipProperty)
        {
            if (clipProperty == null)
                return;

            DrawDefaultClipTimingInspector(clipProperty);
            DrawPropertyFields(
                FindRelativeProperty(clipProperty, DefaultValuePropertyName),
                FindRelativeProperty(clipProperty, KeysPropertyName));
        }

        protected override void InitializeAdditionalClipProperties(SerializedProperty clipProperty, double time)
        {
            InitializeDefaultValue(clipProperty);

            SerializedProperty keysProperty = GetKeysProperty(clipProperty);
            if (keysProperty == null)
                return;

            List<TKeyData> keyDataList = new List<TKeyData>(1)
            {
                CreateInitialKeyData(1),
            };
            WriteKeyDataList(keysProperty, keyDataList);
        }

        protected SerializedProperty GetKeysProperty(SerializedProperty clipProperty)
        {
            return FindRelativeProperty(clipProperty, KeysPropertyName);
        }

        protected SerializedProperty GetKeysProperty(SerializedObject serializedObject, SequenceClipKeyHandle keyHandle)
        {
            if (serializedObject == null || keyHandle.IsValid == false)
                return null;

            return serializedObject.FindProperty(keyHandle._keysPropertyPath);
        }

        protected SerializedProperty GetKeyProperty(SerializedProperty clipProperty, SequenceClipKeyHandle keyHandle)
        {
            if (clipProperty == null || keyHandle.IsValid == false)
                return null;

            SerializedProperty keysProperty = GetKeysProperty(clipProperty.serializedObject, keyHandle);
            if (keysProperty == null)
                return null;

            List<TKeyData> keyDataList = ReadKeyDataList(keysProperty);
            int keyIndex = FindKeyIndex(keyDataList, keyHandle._keyId, keyHandle._keyIndexHint);
            if (keyIndex < 0 || keyIndex >= keysProperty.arraySize)
                return null;

            return keysProperty.GetArrayElementAtIndex(keyIndex);
        }

        protected float GetClipDuration(SerializedProperty clipProperty)
        {
            SerializedProperty durationProperty = FindRelativeProperty(clipProperty, "_duration");
            return durationProperty != null ? Mathf.Max(0f, durationProperty.floatValue) : 0f;
        }

        protected List<TKeyData> ReadKeyDataList(SerializedProperty keysProperty)
        {
            List<TKeyData> keyDataList = new List<TKeyData>();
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

        protected void WriteKeyDataList(SerializedProperty keysProperty, List<TKeyData> keyDataList)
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

        protected int FindKeyIndex(List<TKeyData> keyDataList, int keyId, int keyIndexHint)
        {
            if (keyDataList == null || keyDataList.Count == 0)
                return -1;

            if (keyId != 0)
            {
                for (int i = 0; i < keyDataList.Count; i++)
                {
                    if (GetKeyId(keyDataList[i]) == keyId)
                        return i;
                }
            }

            return keyIndexHint >= 0 && keyIndexHint < keyDataList.Count ? keyIndexHint : -1;
        }

        protected int GetNextKeyId(List<TKeyData> keyDataList)
        {
            int nextKeyId = 1;
            if (keyDataList == null)
                return nextKeyId;

            for (int i = 0; i < keyDataList.Count; i++)
            {
                int keyId = GetKeyId(keyDataList[i]);
                if (keyId >= nextKeyId)
                    nextKeyId = keyId + 1;
            }

            return nextKeyId;
        }

        private int CompareKeyData(TKeyData left, TKeyData right)
        {
            int timeCompare = GetKeyTime(left).CompareTo(GetKeyTime(right));
            if (timeCompare != 0)
                return timeCompare;

            return GetKeyId(left).CompareTo(GetKeyId(right));
        }

        protected bool HasKeyAtTime(List<TKeyData> keyDataList, float targetTime)
        {
            if (keyDataList == null)
                return false;

            for (int i = 0; i < keyDataList.Count; i++)
            {
                if (Mathf.Abs(GetKeyTime(keyDataList[i]) - targetTime) > 0.0001f)
                    continue;

                return true;
            }

            return false;
        }

        protected void NormalizeKeyIds(List<TKeyData> keyDataList)
        {
            if (keyDataList == null || keyDataList.Count == 0)
                return;

            HashSet<int> usedKeyIds = new HashSet<int>();
            int nextKeyId = 1;
            for (int i = 0; i < keyDataList.Count; i++)
            {
                TKeyData keyData = keyDataList[i];
                int keyId = GetKeyId(keyData);
                if (keyId > 0 && usedKeyIds.Add(keyId))
                {
                    if (keyId >= nextKeyId)
                        nextKeyId = keyId + 1;

                    continue;
                }

                while (usedKeyIds.Contains(nextKeyId))
                    nextKeyId++;

                keyDataList[i] = WithTime(keyData, nextKeyId, GetKeyTime(keyData));
                usedKeyIds.Add(nextKeyId);
                nextKeyId++;
            }
        }

        protected abstract void DrawKeyframeInspectorFields(SerializedProperty keyProperty);
        protected abstract TKeyData ReadKeyData(SerializedProperty keyProperty);
        protected abstract void WriteKeyData(SerializedProperty keyProperty, TKeyData keyData);
        protected abstract int GetKeyId(TKeyData keyData);
        protected abstract float GetKeyTime(TKeyData keyData);
        protected abstract Rect BuildMarkerRect(Rect clipRect, SerializedProperty clipProperty, float clipDuration, List<TKeyData> keyDataList, int keyIndex);
        protected abstract TKeyData CreateKeyData(int keyId, float time, SerializedProperty clipProperty, List<TKeyData> keyDataList);
        protected abstract TKeyData WithTime(TKeyData keyData, int keyId, float time);
        protected abstract void InitializeDefaultValue(SerializedProperty clipProperty);
        protected abstract TKeyData CreateInitialKeyData(int keyId);
    }
}