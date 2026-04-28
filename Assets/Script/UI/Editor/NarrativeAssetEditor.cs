using UnityEditor;
using UnityEngine;

namespace GameFramework
{
	[CustomEditor(typeof(NarrativeAsset))]
	public sealed class NarrativeAssetEditor : Editor
	{
		public override void OnInspectorGUI()
		{
			serializedObject.Update();

			EditorGUILayout.PropertyField(serializedObject.FindProperty("_name"));
			SerializedProperty ownerTypeProperty = serializedObject.FindProperty("_ownerType");
			EditorGUILayout.PropertyField(ownerTypeProperty);

			NarrativeOwnerType ownerType = ownerTypeProperty != null
				? (NarrativeOwnerType)ownerTypeProperty.enumValueIndex
				: NarrativeOwnerType.None;
			switch (ownerType)
			{
				case NarrativeOwnerType.Room:
					EditorGUILayout.PropertyField(serializedObject.FindProperty("_ownerWorldMapData"));
					EditorGUILayout.PropertyField(serializedObject.FindProperty("_ownerRoomId"));
					break;
				case NarrativeOwnerType.Sequence:
					EditorGUILayout.PropertyField(serializedObject.FindProperty("_ownerSequenceAsset"));
					break;
			}

			EditorGUILayout.Space(8f);
			EditorGUILayout.HelpBox("Edit nodes, graph layout, and flow inside the Narrative Editor window.", MessageType.Info);

			if (GUILayout.Button("Open Narrative Editor"))
				NarrativeEditorWindow.Open(target as NarrativeAsset);

			if (serializedObject.ApplyModifiedProperties())
				EditorUtility.SetDirty(target);
		}
	}
}