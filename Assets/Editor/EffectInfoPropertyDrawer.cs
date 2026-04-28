using UnityEditor;
using UnityEngine;

namespace GameFramework
{
[CustomPropertyDrawer(typeof(EffectInfo))]
public class EffectInfoPropertyDrawer : PropertyDrawer
{
    private const float kSpacing = 2f;

    public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
    {
        EditorGUI.BeginProperty(position, label, property);

        SerializedProperty keyProperty = property.FindPropertyRelative("_key");
        SerializedProperty keyHashProperty = property.FindPropertyRelative("_keyHash");
        SerializedProperty effectTypeProperty = property.FindPropertyRelative("_effectType");
        SerializedProperty prefabProperty = property.FindPropertyRelative("_prefab");
        SerializedProperty prewarmCountProperty = property.FindPropertyRelative("_prewarmCount");
        SerializedProperty spriteSheetPackProperty = property.FindPropertyRelative("_spriteSheetPack");
        SerializedProperty animationNameProperty = property.FindPropertyRelative("_animationName");
        SerializedProperty durationProperty = property.FindPropertyRelative("_duration");
        SerializedProperty sortingOrderProperty = property.FindPropertyRelative("_sortingOrder");

        Rect lineRect = new Rect(position.x, position.y, position.width, EditorGUIUtility.singleLineHeight);
        property.isExpanded = EditorGUI.Foldout(lineRect, property.isExpanded, GetHeaderLabel(label, keyProperty, effectTypeProperty), true);
        if (property.isExpanded == false)
        {
            EditorGUI.EndProperty();
            return;
        }

        EditorGUI.indentLevel++;

        lineRect.y += lineRect.height + kSpacing;
        EditorGUI.PropertyField(lineRect, keyProperty);

        lineRect.y += lineRect.height + kSpacing;
        EditorGUI.PropertyField(lineRect, effectTypeProperty);

        lineRect.y += lineRect.height + kSpacing;
        using (new EditorGUI.DisabledScope(true))
        {
            EditorGUI.PropertyField(lineRect, keyHashProperty);
        }

        EffectType effectType = (EffectType)effectTypeProperty.enumValueIndex;
        switch (effectType)
        {
            case EffectType.Particle:
                lineRect.y += lineRect.height + kSpacing;
                EditorGUI.PropertyField(lineRect, prefabProperty, new GUIContent("Prefab"));

                lineRect.y += lineRect.height + kSpacing;
                EditorGUI.PropertyField(lineRect, prewarmCountProperty);
                break;

            case EffectType.Sprite:
                lineRect.y += lineRect.height + kSpacing;
                EditorGUI.PropertyField(lineRect, spriteSheetPackProperty, new GUIContent("Sprite Sheet Pack"));

                lineRect.y += lineRect.height + kSpacing;
                EditorGUI.PropertyField(lineRect, animationNameProperty, new GUIContent("Animation Name"));

                lineRect.y += lineRect.height + kSpacing;
                EditorGUI.PropertyField(lineRect, durationProperty, new GUIContent("Duration"));

                lineRect.y += lineRect.height + kSpacing;
                EditorGUI.PropertyField(lineRect, sortingOrderProperty, new GUIContent("Sorting Order"));
                break;
        }

        EditorGUI.indentLevel--;
        EditorGUI.EndProperty();
    }

    public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
    {
        float lineHeight = EditorGUIUtility.singleLineHeight;
        if (property.isExpanded == false)
            return lineHeight;

        SerializedProperty effectTypeProperty = property.FindPropertyRelative("_effectType");
        EffectType effectType = effectTypeProperty != null ? (EffectType)effectTypeProperty.enumValueIndex : EffectType.Particle;

        int lineCount = 4;
        switch (effectType)
        {
            case EffectType.Particle:
                lineCount += 2;
                break;

            case EffectType.Sprite:
                lineCount += 4;
                break;
        }

        return (lineHeight * lineCount) + (kSpacing * (lineCount - 1));
    }

    private static GUIContent GetHeaderLabel(GUIContent label, SerializedProperty keyProperty, SerializedProperty effectTypeProperty)
    {
        string key = keyProperty != null ? keyProperty.stringValue : string.Empty;
        string effectTypeName = effectTypeProperty != null ? effectTypeProperty.enumDisplayNames[effectTypeProperty.enumValueIndex] : string.Empty;
        if (string.IsNullOrWhiteSpace(key))
            return new GUIContent($"{label.text} ({effectTypeName})");

        return new GUIContent($"{label.text} - {key} ({effectTypeName})");
    }
}
}