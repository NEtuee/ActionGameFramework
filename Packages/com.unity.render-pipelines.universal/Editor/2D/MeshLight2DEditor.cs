using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace UnityEditor.Rendering.Universal
{
    [CustomEditor(typeof(global::MeshLight2D))]
    [CanEditMultipleObjects]
    internal sealed class MeshLight2DEditor : Editor
    {
        private static class Styles
        {
            public static readonly GUIContent TargetSortingLayers = EditorGUIUtility.TrTextContent(
                "Target Sorting Layers",
                "Determines which sorting layers this mesh light affects. Empty = Everything.");

            public static readonly GUIContent SortingLayerAll = EditorGUIUtility.TrTextContent("Everything");
            public static readonly GUIContent SortingLayerMixed = EditorGUIUtility.TrTextContent("Mixed...");
        }

        SerializedProperty m_TargetSortingLayers;
        SerializedProperty m_LightOrder;
        SerializedProperty m_Mesh;
        SerializedProperty m_Material;

        SortingLayer[] m_AllSortingLayers;
        GUIContent[] m_AllSortingLayerNames;

        void OnEnable()
        {
            m_TargetSortingLayers = serializedObject.FindProperty("_targetSortingLayers");
            m_LightOrder = serializedObject.FindProperty("_lightOrder");
            m_Mesh = serializedObject.FindProperty("_mesh");
            m_Material = serializedObject.FindProperty("_material");

            m_AllSortingLayers = SortingLayer.layers;
            m_AllSortingLayerNames = m_AllSortingLayers.Select(x => new GUIContent(x.name)).ToArray();
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            EditorGUILayout.PropertyField(m_LightOrder);
            EditorGUILayout.PropertyField(m_Mesh);
            EditorGUILayout.PropertyField(m_Material);

            DrawTargetSortingLayersDropdown();

            serializedObject.ApplyModifiedProperties();
        }

        private void DrawTargetSortingLayersDropdown()
        {
            Rect totalPosition = EditorGUILayout.GetControlRect();
            GUIContent actualLabel = EditorGUI.BeginProperty(totalPosition, Styles.TargetSortingLayers, m_TargetSortingLayers);
            Rect position = EditorGUI.PrefixLabel(totalPosition, actualLabel);

            var selected = new List<int>(m_TargetSortingLayers.arraySize);
            for (int i = 0; i < m_TargetSortingLayers.arraySize; ++i)
            {
                int layerId = m_TargetSortingLayers.GetArrayElementAtIndex(i).intValue;
                if (SortingLayer.IsValid(layerId) && !selected.Contains(layerId))
                    selected.Add(layerId);
            }

            // Semantics for MeshLight2D:
            // - Empty array => Everything.
            GUIContent selectedLayers;
            if (selected.Count == 0)
                selectedLayers = Styles.SortingLayerAll;
            else if (selected.Count == 1)
                selectedLayers = new GUIContent(SortingLayer.IDToName(selected[0]));
            else
                selectedLayers = Styles.SortingLayerMixed;

            if (EditorGUI.DropdownButton(position, selectedLayers, FocusType.Keyboard, EditorStyles.popup))
            {
                var menu = new GenericMenu { allowDuplicateNames = true };

                menu.AddItem(Styles.SortingLayerAll, selected.Count == 0, () =>
                {
                    m_TargetSortingLayers.ClearArray();
                    serializedObject.ApplyModifiedProperties();
                });

                menu.AddSeparator(string.Empty);

                for (int i = 0; i < m_AllSortingLayers.Length; ++i)
                {
                    var sortingLayer = m_AllSortingLayers[i];
                    bool isOn = selected.Contains(sortingLayer.id);
                    int capturedId = sortingLayer.id;

                    menu.AddItem(m_AllSortingLayerNames[i], isOn, () =>
                    {
                        // If we were in "Everything" mode (empty array), start from a single selection.
                        var next = new List<int>(selected);
                        if (next.Count == 0)
                            next.Add(capturedId);
                        else if (next.Contains(capturedId))
                            next.RemoveAll(id => id == capturedId);
                        else
                            next.Add(capturedId);

                        // Normalize: remove invalids, de-dup.
                        next = next.Where(SortingLayer.IsValid).Distinct().ToList();

                        m_TargetSortingLayers.ClearArray();
                        for (int n = 0; n < next.Count; ++n)
                        {
                            m_TargetSortingLayers.InsertArrayElementAtIndex(n);
                            m_TargetSortingLayers.GetArrayElementAtIndex(n).intValue = next[n];
                        }

                        serializedObject.ApplyModifiedProperties();
                    });
                }

                menu.DropDown(position);
            }

            EditorGUI.EndProperty();
        }
    }
}
