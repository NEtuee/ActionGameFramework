using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

[CustomEditor(typeof(MaterialColorSetter))]
public class MaterialColorSetterEditor : Editor
{
    private SerializedProperty materialColorSetsProp;

    private void OnEnable()
    {
        materialColorSetsProp = serializedObject.FindProperty("materialColorSets");
    }

    public override void OnInspectorGUI()
    {
        serializedObject.Update();

        EditorGUILayout.LabelField("Material Color Sets", EditorStyles.boldLabel);

        for (int i = 0; i < materialColorSetsProp.arraySize; i++)
        {
            var setProp = materialColorSetsProp.GetArrayElementAtIndex(i);
            var targetMaterialProp = setProp.FindPropertyRelative("_targetMaterial");
            var colorDataProp = setProp.FindPropertyRelative("_colorData");

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField($"Set {i + 1}", EditorStyles.boldLabel);
                    if (GUILayout.Button("Remove", GUILayout.Width(70)))
                    {
                        materialColorSetsProp.DeleteArrayElementAtIndex(i);
                        break;
                    }
                }

                EditorGUILayout.PropertyField(targetMaterialProp, new GUIContent("Target Material"));

                var material = targetMaterialProp.objectReferenceValue as Material;
                if (material != null && material.shader != null)
                {
                    var colorProps = GetShaderColorProperties(material.shader);
                    if (colorProps.Count != 0)
                    {
                        foreach (var colorProp in colorProps)
                        {
                            var element = GetOrCreateColorData(colorDataProp, colorProp.Name);
                            var enableProp = element.FindPropertyRelative("_enable");
                            var gradientProp = element.FindPropertyRelative("_gradient");
                            var label = string.IsNullOrEmpty(colorProp.DisplayName) ? colorProp.Name : colorProp.DisplayName;

                            using (new EditorGUILayout.HorizontalScope())
                            {
                                if (enableProp != null)
                                {
                                    enableProp.boolValue = EditorGUILayout.Toggle(enableProp.boolValue, GUILayout.Width(16));
                                }
                                using (new EditorGUI.DisabledGroupScope(enableProp != null && !enableProp.boolValue))
                                {
                                    EditorGUILayout.PropertyField(gradientProp, new GUIContent(label));
                                }
                            }
                        }
                    }
                }
            }
        }

        if (GUILayout.Button("Add Material Set"))
        {
            materialColorSetsProp.arraySize++;
        }

        serializedObject.ApplyModifiedProperties();
    }

    private struct ShaderColorProperty
    {
        public string Name;
        public string DisplayName;
    }

    private static List<ShaderColorProperty> GetShaderColorProperties(Shader shader)
    {
        var list = new List<ShaderColorProperty>();
        int count = shader.GetPropertyCount();
        for (int i = 0; i < count; i++)
        {
            if (shader.GetPropertyType(i) == ShaderPropertyType.Color)
            {
                list.Add(new ShaderColorProperty
                {
                    Name = shader.GetPropertyName(i),
                    DisplayName = shader.GetPropertyDescription(i)
                });
            }
        }
        return list;
    }

    private static SerializedProperty GetOrCreateColorData(SerializedProperty colorDataProp, string colorName)
    {
        for (int i = 0; i < colorDataProp.arraySize; i++)
        {
            var element = colorDataProp.GetArrayElementAtIndex(i);
            var nameProp = element.FindPropertyRelative("colorName");
            if (nameProp != null && nameProp.stringValue == colorName)
            {
                return element;
            }
        }

        int newIndex = colorDataProp.arraySize;
        colorDataProp.arraySize++;
        var newElement = colorDataProp.GetArrayElementAtIndex(newIndex);
        var namePropNew = newElement.FindPropertyRelative("colorName");
        if (namePropNew != null)
        {
            namePropNew.stringValue = colorName;
        }
        return newElement;
    }
}
