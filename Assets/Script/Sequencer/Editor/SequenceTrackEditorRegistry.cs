using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace GameFramework.SequencerEditor
{
    [System.Flags]
    public enum SequenceRecordableTransformChangeKind
    {
        None = 0,
        Position = 1 << 0,
        Rotation = 1 << 1,
    }

    public readonly struct SequenceClipKeyHandle
    {
        public readonly string _keysPropertyPath;
        public readonly int _keyId;
        public readonly int _keyIndexHint;

        public SequenceClipKeyHandle(string keysPropertyPath, int keyId, int keyIndexHint)
        {
            _keysPropertyPath = keysPropertyPath;
            _keyId = keyId;
            _keyIndexHint = keyIndexHint;
        }

        public bool IsValid => string.IsNullOrWhiteSpace(_keysPropertyPath) == false && (_keyId != 0 || _keyIndexHint >= 0);
    }

    public readonly struct SequenceClipboardKeyframePayload
    {
        public readonly string _keysPropertyName;
        public readonly object _keyData;

        public SequenceClipboardKeyframePayload(string keysPropertyName, object keyData)
        {
            _keysPropertyName = keysPropertyName;
            _keyData = keyData;
        }

        public bool IsValid => string.IsNullOrWhiteSpace(_keysPropertyName) == false && _keyData != null;
    }

    public interface ISequenceClipKeyEditor
    {
        string KeyframeMenuName { get; }

        void DrawClipKeyframes(Rect rect, SerializedProperty clipProperty, IReadOnlyList<SequenceClipKeyHandle> selectedKeyHandles);
        void DrawKeyframeInspector(SerializedProperty clipProperty, SequenceClipKeyHandle keyHandle);
        bool TryGetKeyframeAtPosition(Rect rect, SerializedProperty clipProperty, Vector2 contentMousePosition, out SequenceClipKeyHandle keyHandle);
        void CollectKeyframesInRect(Rect rect, SerializedProperty clipProperty, Rect selectionRect, List<SequenceClipKeyHandle> keyHandles);
        bool ContainsKeyframe(SerializedProperty clipProperty, SequenceClipKeyHandle keyHandle);
        bool TryGetKeyframeTime(SerializedProperty clipProperty, SequenceClipKeyHandle keyHandle, out double localTime);
        bool TryCopyKeyframe(SerializedProperty clipProperty, SequenceClipKeyHandle keyHandle, out SequenceClipboardKeyframePayload payload, out double localTime);
        bool TryPasteKeyframe(SerializedProperty clipProperty, SequenceClipboardKeyframePayload payload, double localTime, out SequenceClipKeyHandle keyHandle);
        bool AddKeyframe(SerializedProperty clipProperty, double localTime, out SequenceClipKeyHandle keyHandle);
        bool MoveKeyframe(SerializedObject serializedObject, SequenceClipKeyHandle keyHandle, double localTime, double clipDuration);
        bool DeleteKeyframe(SerializedObject serializedObject, SequenceClipKeyHandle keyHandle);
    }

    public interface ISequenceLaneAwareClipKeyEditor
    {
        bool AddKeyframeAtPosition(Rect rect, SerializedProperty clipProperty, Vector2 contentMousePosition, double localTime, out SequenceClipKeyHandle keyHandle);
    }

    public interface ISequenceRecordableClipTrackEditor
    {
        SequenceRecordableTransformChangeKind RecordableChangeKind { get; }
        bool HasRecordableChange(SerializedProperty clipProperty, GameObject boundObject, double localTime);
        bool TryRecordAtTime(SerializedProperty clipProperty, GameObject boundObject, double localTime);
    }

    public readonly struct SequenceClipAlert
    {
        public readonly Color _borderColor;
        public readonly string _tooltip;

        public SequenceClipAlert(Color borderColor, string tooltip)
        {
            _borderColor = borderColor;
            _tooltip = tooltip;
        }

        public bool HasTooltip => string.IsNullOrWhiteSpace(_tooltip) == false;
    }

    public interface ISequenceClipAlertProvider
    {
        bool TryGetClipAlert(SerializedProperty trackProperty, SerializedProperty clipProperty, out SequenceClipAlert clipAlert);
    }

    public interface ISequenceTrackEditor
    {
        Type TrackType { get; }
        string MenuName { get; }
        string ClipMenuName { get; }
        Color TrackColor { get; }
        float TrackHeight { get; }

        SerializedProperty GetClipsProperty(SerializedProperty trackProperty);
        string GetTrackLabel(SerializedProperty trackProperty);
        string GetClipLabel(SerializedProperty clipProperty, int clipIndex);
        void DrawTrackInspector(SerializedProperty trackProperty);
        void DrawClipContents(Rect rect, SerializedProperty clipProperty, bool isSelected);
        void DrawClipInspector(SerializedProperty clipProperty);
        void InitializeNewClip(SerializedProperty clipProperty, double time);
    }

    public abstract class SequenceTrackEditorBase : ISequenceTrackEditor
    {
        private static readonly string[] kPreferredClipLabelPropertyNames = { "_name", "_message", "_label", "_title" };
        private static GUIStyle s_clipLabelStyle;

        public abstract Type TrackType { get; }
        public abstract string MenuName { get; }
        public abstract string ClipMenuName { get; }
        public abstract Color TrackColor { get; }
        public virtual float TrackHeight => 32f;

        protected abstract string DefaultTrackLabel { get; }
        protected abstract string DefaultClipLabel { get; }

        protected virtual string ClipsPropertyName => "_clips";
        protected virtual string TrackNamePropertyName => "_name";
        protected virtual string ClipStartTimePropertyName => "_startTime";
        protected virtual string ClipDurationPropertyName => "_duration";
        protected virtual float DefaultClipDuration => 1f;

        public virtual SerializedProperty GetClipsProperty(SerializedProperty trackProperty)
        {
            return FindRelativeProperty(trackProperty, ClipsPropertyName);
        }

        public virtual string GetTrackLabel(SerializedProperty trackProperty)
        {
            string trackName = GetStringPropertyValue(trackProperty, TrackNamePropertyName);
            if (string.IsNullOrWhiteSpace(trackName))
                return DefaultTrackLabel;

            return $"{DefaultTrackLabel} - {trackName}";
        }

        public virtual string GetClipLabel(SerializedProperty clipProperty, int clipIndex)
        {
            string clipLabel = GetClipLabelText(clipProperty, clipIndex);
            return string.IsNullOrWhiteSpace(clipLabel) ? $"{DefaultClipLabel} {clipIndex + 1}" : clipLabel;
        }

        public virtual void DrawTrackInspector(SerializedProperty trackProperty)
        {
        }

        public virtual void DrawClipContents(Rect rect, SerializedProperty clipProperty, bool isSelected)
        {
            string clipLabel = GetClipLabelText(clipProperty, 0);
            if (string.IsNullOrWhiteSpace(clipLabel))
                return;

            GUI.Label(rect, clipLabel, GetClipLabelStyle(isSelected));
        }

        public abstract void DrawClipInspector(SerializedProperty clipProperty);

        public virtual void InitializeNewClip(SerializedProperty clipProperty, double time)
        {
            if (clipProperty == null)
                return;

            SetFloatPropertyValue(clipProperty, ClipStartTimePropertyName, (float)time);
            SetFloatPropertyValue(clipProperty, ClipDurationPropertyName, DefaultClipDuration);
            InitializeAdditionalClipProperties(clipProperty, time);
        }

        protected virtual string GetClipLabelText(SerializedProperty clipProperty, int clipIndex)
        {
            return string.Empty;
        }

        protected virtual void InitializeAdditionalClipProperties(SerializedProperty clipProperty, double time)
        {
        }

        protected static SerializedProperty FindRelativeProperty(SerializedProperty parentProperty, string propertyName)
        {
            return parentProperty != null ? parentProperty.FindPropertyRelative(propertyName) : null;
        }

        protected static string GetStringPropertyValue(SerializedProperty parentProperty, string propertyName, string fallbackValue = "")
        {
            SerializedProperty stringProperty = FindRelativeProperty(parentProperty, propertyName);
            if (stringProperty == null)
                return fallbackValue;

            return string.IsNullOrWhiteSpace(stringProperty.stringValue) ? fallbackValue : stringProperty.stringValue;
        }

        protected static void SetFloatPropertyValue(SerializedProperty parentProperty, string propertyName, float value)
        {
            SerializedProperty floatProperty = FindRelativeProperty(parentProperty, propertyName);
            if (floatProperty != null)
                floatProperty.floatValue = value;
        }

        protected static void SetStringPropertyValue(SerializedProperty parentProperty, string propertyName, string value)
        {
            SerializedProperty stringProperty = FindRelativeProperty(parentProperty, propertyName);
            if (stringProperty != null)
                stringProperty.stringValue = value;
        }

        protected static void SetBoolPropertyValue(SerializedProperty parentProperty, string propertyName, bool value)
        {
            SerializedProperty boolProperty = FindRelativeProperty(parentProperty, propertyName);
            if (boolProperty != null)
                boolProperty.boolValue = value;
        }

        protected static void SetIntPropertyValue(SerializedProperty parentProperty, string propertyName, int value)
        {
            SerializedProperty intProperty = FindRelativeProperty(parentProperty, propertyName);
            if (intProperty != null)
                intProperty.intValue = value;
        }

        protected static void DrawDefaultClipTimingInspector(SerializedProperty clipProperty)
        {
            DrawPropertyFields(
                FindRelativeProperty(clipProperty, "_startTime"),
                FindRelativeProperty(clipProperty, "_duration"));
        }

        protected static void DrawPropertyFields(params SerializedProperty[] properties)
        {
            if (properties == null)
                return;

            for (int i = 0; i < properties.Length; i++)
            {
                if (properties[i] != null)
                    EditorGUILayout.PropertyField(properties[i]);
            }
        }

        protected static void DrawAllChildProperties(SerializedProperty parentProperty)
        {
            if (parentProperty == null)
                return;

            SerializedProperty iterator = parentProperty.Copy();
            SerializedProperty endProperty = iterator.GetEndProperty();
            bool enterChildren = true;
            while (iterator.NextVisible(enterChildren) && SerializedProperty.EqualContents(iterator, endProperty) == false)
            {
                EditorGUILayout.PropertyField(iterator, true);
                enterChildren = false;
            }
        }

        protected static string GetBestEffortClipLabel(SerializedProperty clipProperty, string fallbackValue)
        {
            if (clipProperty == null)
                return fallbackValue;

            for (int i = 0; i < kPreferredClipLabelPropertyNames.Length; i++)
            {
                string label = GetStringPropertyValue(clipProperty, kPreferredClipLabelPropertyNames[i]);
                if (string.IsNullOrWhiteSpace(label) == false)
                    return label;
            }

            SerializedProperty iterator = clipProperty.Copy();
            SerializedProperty endProperty = iterator.GetEndProperty();
            bool enterChildren = true;
            while (iterator.NextVisible(enterChildren) && SerializedProperty.EqualContents(iterator, endProperty) == false)
            {
                enterChildren = false;
                if (iterator.propertyType != SerializedPropertyType.String)
                    continue;
                if (string.IsNullOrWhiteSpace(iterator.stringValue))
                    continue;

                return iterator.stringValue;
            }

            return fallbackValue;
        }

        protected static string GetDisplayNameFromType(Type type, string suffixToTrim = null)
        {
            if (type == null)
                return string.Empty;

            string typeName = type.Name;
            if (string.IsNullOrWhiteSpace(suffixToTrim) == false && typeName.EndsWith(suffixToTrim, StringComparison.Ordinal))
                typeName = typeName.Substring(0, typeName.Length - suffixToTrim.Length);

            return ObjectNames.NicifyVariableName(typeName);
        }

        private static GUIStyle GetClipLabelStyle(bool isSelected)
        {
            if (s_clipLabelStyle == null)
            {
                s_clipLabelStyle = new GUIStyle(EditorStyles.label)
                {
                    alignment = TextAnchor.MiddleCenter,
                    clipping = TextClipping.Clip,
                };
            }

            s_clipLabelStyle.normal.textColor = isSelected ? Color.white : new Color(0.1f, 0.1f, 0.1f);
            return s_clipLabelStyle;
        }
    }

    public static class SequenceTrackEditorRegistry
    {
        private static readonly List<ISequenceTrackEditor> kAllTrackEditors = BuildTrackEditors();
        private static readonly List<ISequenceTrackEditor> kRootTrackEditors = BuildRootTrackEditors(kAllTrackEditors);
        private static readonly Dictionary<Type, ISequenceTrackEditor> kTrackEditorsByType = BuildTrackEditorMap(kAllTrackEditors);
        private static readonly Dictionary<Type, IReadOnlyList<ISequenceTrackEditor>> kChildTrackEditorsByParentType = new Dictionary<Type, IReadOnlyList<ISequenceTrackEditor>>();
        private static readonly IReadOnlyList<ISequenceTrackEditor> kEmptyTrackEditors = Array.Empty<ISequenceTrackEditor>();

        public static IReadOnlyList<ISequenceTrackEditor> TrackEditors => kRootTrackEditors;

        public static ISequenceTrackEditor FindEditor(SequenceTrackBase track)
        {
            if (track == null)
                return null;

            kTrackEditorsByType.TryGetValue(track.GetType(), out ISequenceTrackEditor editor);
            return editor;
        }

        public static ISequenceTrackEditor FindEditor(SerializedProperty trackProperty)
        {
            if (trackProperty == null)
                return null;

            SequenceTrackBase track = trackProperty.managedReferenceValue as SequenceTrackBase;
            return FindEditor(track);
        }

        public static IReadOnlyList<ISequenceTrackEditor> GetChildTrackEditors(Type parentTrackType)
        {
            if (parentTrackType == null)
                return kEmptyTrackEditors;

            if (kChildTrackEditorsByParentType.TryGetValue(parentTrackType, out IReadOnlyList<ISequenceTrackEditor> childEditors))
                return childEditors;

            List<ISequenceTrackEditor> matchingEditors = new List<ISequenceTrackEditor>();
            for (int i = 0; i < kAllTrackEditors.Count; i++)
            {
                ISequenceTrackEditor editor = kAllTrackEditors[i];
                if (editor?.TrackType == null)
                    continue;
                if (IsChildTrackTypeForParent(editor.TrackType, parentTrackType) == false)
                    continue;

                matchingEditors.Add(editor);
            }

            IReadOnlyList<ISequenceTrackEditor> result = matchingEditors.Count > 0 ? matchingEditors : kEmptyTrackEditors;
            kChildTrackEditorsByParentType.Add(parentTrackType, result);
            return result;
        }

        private static List<ISequenceTrackEditor> BuildTrackEditors()
        {
            Dictionary<Type, ISequenceTrackEditor> customEditors = DiscoverCustomEditors();
            List<ISequenceTrackEditor> editors = new List<ISequenceTrackEditor>();
            List<Type> trackTypes = DiscoverTrackTypes();
            for (int i = 0; i < trackTypes.Count; i++)
            {
                Type trackType = trackTypes[i];
                if (customEditors.TryGetValue(trackType, out ISequenceTrackEditor editor) == false)
                    editor = new ConventionSequenceTrackEditor(trackType);

                editors.Add(editor);
            }

            editors.Sort(CompareTrackEditors);
            return editors;
        }

        private static Dictionary<Type, ISequenceTrackEditor> BuildTrackEditorMap(IReadOnlyList<ISequenceTrackEditor> trackEditors)
        {
            Dictionary<Type, ISequenceTrackEditor> editorsByType = new Dictionary<Type, ISequenceTrackEditor>();
            if (trackEditors == null)
                return editorsByType;

            for (int i = 0; i < trackEditors.Count; i++)
            {
                ISequenceTrackEditor editor = trackEditors[i];
                if (editor?.TrackType == null)
                    continue;
                if (editorsByType.ContainsKey(editor.TrackType))
                    continue;

                editorsByType.Add(editor.TrackType, editor);
            }

            return editorsByType;
        }

        private static List<ISequenceTrackEditor> BuildRootTrackEditors(IReadOnlyList<ISequenceTrackEditor> trackEditors)
        {
            List<ISequenceTrackEditor> rootTrackEditors = new List<ISequenceTrackEditor>();
            if (trackEditors == null)
                return rootTrackEditors;

            for (int i = 0; i < trackEditors.Count; i++)
            {
                ISequenceTrackEditor editor = trackEditors[i];
                if (editor?.TrackType == null)
                    continue;
                if (HasChildTrackAttribute(editor.TrackType))
                    continue;

                rootTrackEditors.Add(editor);
            }

            return rootTrackEditors;
        }

        private static Dictionary<Type, ISequenceTrackEditor> DiscoverCustomEditors()
        {
            Dictionary<Type, ISequenceTrackEditor> customEditors = new Dictionary<Type, ISequenceTrackEditor>();
            foreach (Type editorType in TypeCache.GetTypesDerivedFrom<ISequenceTrackEditor>())
            {
                if (IsCustomEditorType(editorType) == false)
                    continue;

                ISequenceTrackEditor editor = CreateTrackEditor(editorType);
                if (editor?.TrackType == null)
                    continue;
                if (customEditors.ContainsKey(editor.TrackType))
                {
                    Debug.LogWarning($"Duplicated SequenceTrack editor found for '{editor.TrackType.FullName}'. Keeping the first editor instance.");
                    continue;
                }

                customEditors.Add(editor.TrackType, editor);
            }

            return customEditors;
        }

        private static List<Type> DiscoverTrackTypes()
        {
            List<Type> trackTypes = new List<Type>();
            foreach (Type trackType in TypeCache.GetTypesDerivedFrom<SequenceTrackBase>())
            {
                if (IsCreatableTrackType(trackType) == false)
                    continue;

                trackTypes.Add(trackType);
            }

            trackTypes.Sort(CompareTrackTypes);
            return trackTypes;
        }

        private static bool IsCustomEditorType(Type editorType)
        {
            if (editorType == null)
                return false;
            if (editorType.IsAbstract || editorType.IsInterface)
                return false;
            if (editorType.ContainsGenericParameters)
                return false;
            if (editorType == typeof(ConventionSequenceTrackEditor))
                return false;

            return HasDefaultConstructor(editorType);
        }

        private static bool IsCreatableTrackType(Type trackType)
        {
            if (trackType == null)
                return false;
            if (trackType.IsAbstract || trackType.IsInterface)
                return false;
            if (trackType.ContainsGenericParameters)
                return false;

            return HasDefaultConstructor(trackType);
        }

        private static bool HasDefaultConstructor(Type type)
        {
            if (type == null)
                return false;
            if (type.IsValueType)
                return true;

            return type.GetConstructor(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null) != null;
        }

        private static bool HasChildTrackAttribute(Type trackType)
        {
            return GetChildTrackAttributes(trackType).Length > 0;
        }

        private static bool IsChildTrackTypeForParent(Type trackType, Type parentTrackType)
        {
            SequenceBindingChildTrackAttribute[] attributes = GetChildTrackAttributes(trackType);
            for (int i = 0; i < attributes.Length; i++)
            {
                if (attributes[i].SupportsParentTrack(parentTrackType))
                    return true;
            }

            return false;
        }

        private static SequenceBindingChildTrackAttribute[] GetChildTrackAttributes(Type trackType)
        {
            if (trackType == null)
                return Array.Empty<SequenceBindingChildTrackAttribute>();

            object[] attributes = trackType.GetCustomAttributes(typeof(SequenceBindingChildTrackAttribute), false);
            if (attributes == null || attributes.Length == 0)
                return Array.Empty<SequenceBindingChildTrackAttribute>();

            SequenceBindingChildTrackAttribute[] childAttributes = new SequenceBindingChildTrackAttribute[attributes.Length];
            for (int i = 0; i < attributes.Length; i++)
                childAttributes[i] = attributes[i] as SequenceBindingChildTrackAttribute;

            return childAttributes;
        }

        private static ISequenceTrackEditor CreateTrackEditor(Type editorType)
        {
            try
            {
                return Activator.CreateInstance(editorType, true) as ISequenceTrackEditor;
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"Failed to create SequenceTrack editor '{editorType.FullName}'. {exception.Message}");
                return null;
            }
        }

        private static int CompareTrackTypes(Type left, Type right)
        {
            string leftName = left != null ? left.FullName : string.Empty;
            string rightName = right != null ? right.FullName : string.Empty;
            return string.Compare(leftName, rightName, StringComparison.Ordinal);
        }

        private static int CompareTrackEditors(ISequenceTrackEditor left, ISequenceTrackEditor right)
        {
            string leftMenuName = left != null ? left.MenuName : string.Empty;
            string rightMenuName = right != null ? right.MenuName : string.Empty;
            int compare = string.Compare(leftMenuName, rightMenuName, StringComparison.Ordinal);
            if (compare != 0)
                return compare;

            string leftTypeName = left?.TrackType != null ? left.TrackType.FullName : string.Empty;
            string rightTypeName = right?.TrackType != null ? right.TrackType.FullName : string.Empty;
            return string.Compare(leftTypeName, rightTypeName, StringComparison.Ordinal);
        }

        internal static FieldInfo FindClipArrayField(Type trackType)
        {
            const BindingFlags kFieldFlags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

            FieldInfo fallbackField = null;
            Type currentType = trackType;
            while (currentType != null && currentType != typeof(object))
            {
                FieldInfo[] fields = currentType.GetFields(kFieldFlags);
                for (int i = 0; i < fields.Length; i++)
                {
                    FieldInfo field = fields[i];
                    Type fieldType = field.FieldType;
                    if (fieldType.IsArray == false)
                        continue;

                    Type elementType = fieldType.GetElementType();
                    if (elementType == null || typeof(SequenceClipBase).IsAssignableFrom(elementType) == false)
                        continue;

                    if (field.Name == "_clips")
                        return field;
                    if (fallbackField == null)
                        fallbackField = field;
                }

                currentType = currentType.BaseType;
            }

            return fallbackField;
        }
    }
}
