using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace GameFramework
{
	[CustomEditor(typeof(BuffInfoData))]
	public class BuffInfoDataEditor : Editor
	{
		private SerializedProperty _buffsProp;
		private string _searchText = string.Empty;
		private int _newBuffTypeIndex = 0;
		private static readonly List<Type> _buffTypes = new List<Type>();
		private static readonly List<string> _buffTypeNames = new List<string>();
		private static readonly Dictionary<string, bool> _foldoutStates = new Dictionary<string, bool>();

		private void OnEnable()
		{
			_buffsProp = serializedObject.FindProperty("_buffs");
			CacheBuffTypes();
		}

		public override void OnInspectorGUI()
		{
			serializedObject.Update();

			DrawSearchBar();
			EditorGUILayout.Space(4);

			DrawAddBuffSection();
			EditorGUILayout.Space(6);

			DrawBuffList();

			serializedObject.ApplyModifiedProperties();
		}

		private void DrawSearchBar()
		{
			EditorGUILayout.BeginHorizontal();
			EditorGUILayout.LabelField("Search", GUILayout.Width(50));
			_searchText = EditorGUILayout.TextField(_searchText);
			EditorGUILayout.EndHorizontal();
		}

		private void DrawAddBuffSection()
		{
			EditorGUILayout.BeginVertical("box");
			EditorGUILayout.LabelField("Add Buff", EditorStyles.boldLabel);

			if (_buffTypeNames.Count == 0)
			{
				EditorGUILayout.HelpBox("등록 가능한 Buff 타입이 없습니다.", MessageType.Info);
				EditorGUILayout.EndVertical();
				return;
			}

			_newBuffTypeIndex = EditorGUILayout.Popup("Buff Type", _newBuffTypeIndex, _buffTypeNames.ToArray());
			if (GUILayout.Button("Add", GUILayout.Height(22)))
			{
				AddNewBuff(_buffTypes[_newBuffTypeIndex]);
			}

			EditorGUILayout.EndVertical();
		}

		private void DrawBuffList()
		{
			if (_buffsProp == null)
				return;

			Dictionary<string, int> keyCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
			for (int i = 0; i < _buffsProp.arraySize; i++)
			{
				SerializedProperty buffProp = _buffsProp.GetArrayElementAtIndex(i);
				if (buffProp == null)
					continue;

				SerializedProperty keyProp = buffProp.FindPropertyRelative("_buffKey");
				if (keyProp == null)
					continue;

				string key = keyProp.stringValue ?? string.Empty;
				if (string.IsNullOrEmpty(key))
					continue;

				if (keyCounts.TryGetValue(key, out int count))
					keyCounts[key] = count + 1;
				else
					keyCounts[key] = 1;
			}

			for (int i = 0; i < _buffsProp.arraySize; i++)
			{
				SerializedProperty buffProp = _buffsProp.GetArrayElementAtIndex(i);
				if (buffProp == null)
					continue;

				ExtractedBuffProps props = ExtractProps(buffProp);
				string key = props.Key ?? string.Empty;
				string typeName = props.TypeName;

				if (IsSearchFiltered(key, typeName))
					continue;

				EditorGUILayout.BeginVertical("box");

				string header = string.IsNullOrEmpty(key) ? "(Empty BuffKey)" : key;
				string foldoutKey = GetFoldoutKey(buffProp, "main");
				bool isOpen = GetFoldoutState(foldoutKey, false);
				isOpen = EditorGUILayout.Foldout(isOpen, header, true);
				SetFoldoutState(foldoutKey, isOpen);

				if (isOpen)
				{
					EditorGUILayout.BeginHorizontal();
					GUILayout.FlexibleSpace();
					if (GUILayout.Button("Remove", GUILayout.Width(70)))
					{
						_buffsProp.DeleteArrayElementAtIndex(i);
						EditorGUILayout.EndHorizontal();
						EditorGUILayout.EndVertical();
						break;
					}
					EditorGUILayout.EndHorizontal();

					DrawHashLabel(props.HashProp);

					if (!string.IsNullOrEmpty(key) && keyCounts.TryGetValue(key, out int count) && count > 1)
						EditorGUILayout.HelpBox($"중복된 BuffKey: {key}", MessageType.Warning);

					EditorGUILayout.BeginVertical("box");
					EditorGUILayout.LabelField("Base", EditorStyles.boldLabel);
					DrawBaseFields(props.BaseProps, props.HashProp);
					EditorGUILayout.EndVertical();

					EditorGUILayout.BeginVertical("box");
					EditorGUILayout.LabelField(typeName, EditorStyles.boldLabel);
					DrawDerivedFields(props.DerivedProps);
					EditorGUILayout.EndVertical();
				}

				EditorGUILayout.EndVertical();
			}
		}

		private bool IsSearchFiltered(string key, string typeName)
		{
			if (string.IsNullOrEmpty(_searchText))
				return false;

			string search = _searchText.Trim();
			if (string.IsNullOrEmpty(search))
				return false;

			return (key?.IndexOf(search, StringComparison.OrdinalIgnoreCase) ?? -1) < 0
				&& (typeName?.IndexOf(search, StringComparison.OrdinalIgnoreCase) ?? -1) < 0;
		}

		private void UpdateBuffKeyHash(SerializedProperty hashProp, string key)
		{
			if (hashProp == null)
				return;

			uint desiredHash = 0;
			if (string.IsNullOrEmpty(key) == false)
				desiredHash = MathEx.ComputeHash(key);

			long hashValue = hashProp.longValue;
			if (hashValue != desiredHash)
				hashProp.longValue = desiredHash;
		}

		private void DrawBaseFields(List<SerializedProperty> baseProps, SerializedProperty hashProp)
		{
			BuffDurationType durationType = BuffDurationType.Instant;
			BuffDuplicatePolicy policy = BuffDuplicatePolicy.AllowMultiple;
			for (int i = 0; i < baseProps.Count; i++)
			{
				if (baseProps[i].name == "_durationType")
				{
					durationType = (BuffDurationType)baseProps[i].enumValueIndex;
					continue;
				}

				if (baseProps[i].name == "_duplicatePolicy")
				{
					policy = (BuffDuplicatePolicy)baseProps[i].enumValueIndex;
					break;
				}
			}

			for (int i = 0; i < baseProps.Count; i++)
			{
				if (baseProps[i].name == "_buffKey")
				{
					EditorGUI.BeginChangeCheck();
					string newValue = EditorGUILayout.DelayedTextField("Buff Key", baseProps[i].stringValue ?? string.Empty);
					if (EditorGUI.EndChangeCheck())
					{
						baseProps[i].stringValue = newValue;
						UpdateBuffKeyHash(hashProp, newValue);
					}
					continue;
				}

				if (baseProps[i].name == "_durationSeconds")
				{
					if (durationType == BuffDurationType.Instant)
						continue;

					EditorGUI.indentLevel++;
					EditorGUILayout.PropertyField(baseProps[i], true);
					EditorGUI.indentLevel--;
					continue;
				}

				if (baseProps[i].name == "_tickIntervalSeconds" || baseProps[i].name == "_maxStack")
                {
					if (durationType == BuffDurationType.Instant)
						continue;

					EditorGUI.indentLevel++;
					EditorGUILayout.PropertyField(baseProps[i], true);
					EditorGUI.indentLevel--;
					continue;
                }


				if (baseProps[i].name == "_duplicateHandleFlags")
				{
                    if(durationType == BuffDurationType.Instant || policy == BuffDuplicatePolicy.Ignore)
                        continue;

                    EditorGUI.indentLevel++;
					EditorGUILayout.PropertyField(baseProps[i], true);
					EditorGUI.indentLevel--;
					continue;
                }

                if (baseProps[i].name == "_duplicatePolicy")
				{
                    if (durationType == BuffDurationType.Instant)
                        continue;

                    EditorGUI.indentLevel++;
					EditorGUILayout.PropertyField(baseProps[i], true);
					EditorGUI.indentLevel--;
					continue;
                }

				EditorGUILayout.PropertyField(baseProps[i], true);
			}
		}

		private void DrawDerivedFields(List<SerializedProperty> derivedProps)
		{
			for (int i = 0; i < derivedProps.Count; i++)
			{
				EditorGUILayout.PropertyField(derivedProps[i], true);
			}
		}


		private static string GetFoldoutKey(SerializedProperty buffProp, string suffix)
		{
			return $"{buffProp.propertyPath}_{suffix}";
		}

		private static bool GetFoldoutState(string key, bool defaultValue)
		{
			if (_foldoutStates.TryGetValue(key, out bool value))
				return value;

			return defaultValue;
		}

		private static void SetFoldoutState(string key, bool value)
		{
			_foldoutStates[key] = value;
		}

		private static bool IsBaseField(string fieldName)
		{
			switch (fieldName)
			{
				case "_buffKey":
				case "_buffKeyHash":
				case "_durationType":
				case "_durationSeconds":
				case "_tickIntervalSeconds":
				case "_maxStack":
				case "_duplicatePolicy":
				case "_duplicateHandleFlags":
					return true;
				default:
					return false;
			}
		}

		private void DrawHashLabel(SerializedProperty hashProp)
		{
			if (hashProp == null)
				return;

			EditorGUI.BeginDisabledGroup(true);
			EditorGUILayout.LongField("Buff Key Hash", hashProp.longValue);
			EditorGUI.EndDisabledGroup();
		}

		private struct ExtractedBuffProps
		{
			public string Key;
			public string TypeName;
			public SerializedProperty HashProp;
			public List<SerializedProperty> BaseProps;
			public List<SerializedProperty> DerivedProps;
		}

		private static ExtractedBuffProps ExtractProps(SerializedProperty buffProp)
		{
			ExtractedBuffProps props = new ExtractedBuffProps
			{
				TypeName = buffProp.managedReferenceValue != null ? buffProp.managedReferenceValue.GetType().Name : "(Null)",
				BaseProps = new List<SerializedProperty>(8),
				DerivedProps = new List<SerializedProperty>(8)
			};

			SerializedProperty iterator = buffProp.Copy();
			SerializedProperty endProperty = buffProp.GetEndProperty();
			bool enterChildren = true;
			while (iterator.NextVisible(enterChildren) && !SerializedProperty.EqualContents(iterator, endProperty))
			{
				enterChildren = false;
				if (iterator.name == "_buffKey")
					props.Key = iterator.stringValue;

				if (iterator.name == "_buffKeyHash")
					props.HashProp = iterator.Copy();

				if (IsBaseField(iterator.name))				
					props.BaseProps.Add(iterator.Copy());
				else
					props.DerivedProps.Add(iterator.Copy());
			}

			return props;
		}

		private void AddNewBuff(Type type)
		{
			if (type == null || _buffsProp == null)
				return;

			object instance = Activator.CreateInstance(type);
			int newIndex = _buffsProp.arraySize;
			_buffsProp.InsertArrayElementAtIndex(newIndex);
			SerializedProperty newElement = _buffsProp.GetArrayElementAtIndex(newIndex);
			newElement.managedReferenceValue = instance;
		}

		private static void CacheBuffTypes()
		{
			_buffTypes.Clear();
			_buffTypeNames.Clear();

			foreach (Type type in TypeCache.GetTypesDerivedFrom<BuffInfo>())
			{
				if (type.IsAbstract)
					continue;

				_buffTypes.Add(type);
				_buffTypeNames.Add(type.Name);
			}
		}
	}
}
