using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace GameFramework
{
	[CustomEditor(typeof(CharacterInfoData))]
	public class CharacterInfoDataEditor : Editor
	{
		private CharacterInfoData _targetData;
		private System.Collections.Generic.Dictionary<int, bool> _foldoutStates = new System.Collections.Generic.Dictionary<int, bool>();
		private SerializedProperty _characterInfosProp;
		private int _selectedStatusTypeIndex = 0;

		private void OnEnable()
		{
			_targetData = (CharacterInfoData)target;
			_characterInfosProp = serializedObject.FindProperty("_characterInfos");
		}

		public override void OnInspectorGUI()
		{
			if (_targetData == null)
				return;

			serializedObject.Update();

			// Check for changes
			EditorGUI.BeginChangeCheck();

			DrawCharacterInfos();

			// Mark dirty if changed
			if (EditorGUI.EndChangeCheck())
			{
				serializedObject.ApplyModifiedProperties();
				EditorUtility.SetDirty(_targetData);
			}
			else
			{
				serializedObject.ApplyModifiedProperties();
			}
		}

		private SerializedProperty GetSummonCharacterNamesProperty(int characterIndex)
		{
			SerializedProperty element = GetCharacterInfoProperty(characterIndex);
			if (element == null)
				return null;

			return element.FindPropertyRelative("_summonCharacterNames");
		}

		private SerializedProperty GetSpawnSkillNamesProperty(int characterIndex)
		{
			SerializedProperty element = GetCharacterInfoProperty(characterIndex);
			if (element == null)
				return null;

			return element.FindPropertyRelative("_spawnSkillNames");
		}

		private SerializedProperty GetInteractionKeyStringsProperty(int characterIndex)
		{
			SerializedProperty element = GetCharacterInfoProperty(characterIndex);
			if (element == null)
				return null;

			return element.FindPropertyRelative("_interactionKeyStrings");
		}

		private SerializedProperty GetCharacterInfoProperty(int characterIndex)
		{
			if (_characterInfosProp == null || !_characterInfosProp.isArray)
				return null;
			if (characterIndex < 0 || characterIndex >= _characterInfosProp.arraySize)
				return null;

			SerializedProperty element = _characterInfosProp.GetArrayElementAtIndex(characterIndex);
			if (element == null)
				return null;

			return element;
		}

		private void DrawCharacterInfos()
		{
			if (_targetData._characterInfos == null)
			{
				_targetData._characterInfos = new CharacterInfo[0];
			}

			EditorGUILayout.BeginVertical("box");
			EditorGUILayout.LabelField("Character Infos", EditorStyles.boldLabel);

			EditorGUILayout.BeginHorizontal();
			GUILayout.FlexibleSpace();
			if (GUILayout.Button("+", GUILayout.Width(24f)))
			{
				AddCharacterInfo();
			}
			EditorGUILayout.EndHorizontal();

			if (_targetData._characterInfos.Length == 0)
			{
				EditorGUILayout.HelpBox("No character infos configured.", MessageType.Info);
			}

			for (int i = 0; i < _targetData._characterInfos.Length; i++)
			{
				if (DrawCharacterInfo(i))
				{
					break;
				}
			}

			EditorGUILayout.EndVertical();
		}

		private void AddCharacterInfo()
		{
			var list = new System.Collections.Generic.List<CharacterInfo>(_targetData._characterInfos);
			var newCharacterInfo = new CharacterInfo();
			InitializeCharacterInfo(newCharacterInfo);
			list.Add(newCharacterInfo);
			_targetData._characterInfos = list.ToArray();
		}

		private bool DrawCharacterInfo(int index)
		{
			SerializedProperty characterInfoProp = GetCharacterInfoProperty(index);
			if (characterInfoProp == null)
				return false;

			CharacterInfo characterInfo = _targetData._characterInfos[index];
			if (characterInfo == null)
				return false;

			EditorGUILayout.BeginVertical("box");

			EditorGUILayout.BeginHorizontal();
			
			if (!_foldoutStates.ContainsKey(index))
				_foldoutStates[index] = false;

			string displayName = string.IsNullOrEmpty(characterInfo._name) ? $"Character {index}" : characterInfo._name;
			_foldoutStates[index] = EditorGUILayout.Foldout(_foldoutStates[index], displayName, true);

			if (GUILayout.Button("View", EditorStyles.miniButton, GUILayout.Width(44f)))
			{
				CharacterPreviewWindow.Open(_targetData, index);
			}

			if (GUILayout.Button("▲", EditorStyles.miniButtonLeft, GUILayout.Width(24f)))
			{
				MoveArrayElement(index, index - 1);
				EditorGUILayout.EndHorizontal();
				EditorGUILayout.EndVertical();
				return true;
			}
			if (GUILayout.Button("▼", EditorStyles.miniButtonMid, GUILayout.Width(24f)))
			{
				MoveArrayElement(index, index + 1);
				EditorGUILayout.EndHorizontal();
				EditorGUILayout.EndVertical();
				return true;
			}
			if (GUILayout.Button("X", EditorStyles.miniButtonRight, GUILayout.Width(24f)))
			{
				RemoveArrayElement(index);
				EditorGUILayout.EndHorizontal();
				EditorGUILayout.EndVertical();
				return true;
			}

			EditorGUILayout.EndHorizontal();

			if (_foldoutStates[index])
			{
				EditorGUI.indentLevel++;

				characterInfo._name = EditorGUILayout.TextField("Character Name", characterInfo._name);
				DrawReferenceField(characterInfoProp, "_allyInfoDataName", "Ally Info Data Name");
				DrawReferenceField(characterInfoProp, "_physicsMaterialKey", "Physics Material Key");
				characterInfo._actionData = (ActionData)EditorGUILayout.ObjectField("Action Data", characterInfo._actionData, typeof(ActionData), false);
				characterInfo._aiData = (AIData)EditorGUILayout.ObjectField("AI Data", characterInfo._aiData, typeof(AIData), false);
				characterInfo._renderPrefab = (GameObject)EditorGUILayout.ObjectField("Render Prefab", characterInfo._renderPrefab, typeof(GameObject), false);
				DrawReferenceField(characterInfoProp, "_equipmentSlotProfileKey", "Equipment Slot Profile Key");
				DrawReferenceField(characterInfoProp, "_dropTableKey", "Drop Table Key");

				SerializedProperty spawnSkillNamesProp = GetSpawnSkillNamesProperty(index);
				if (spawnSkillNamesProp != null)
					EditorGUILayout.PropertyField(spawnSkillNamesProp, new GUIContent("Spawn Skill Names"), true);
				DrawReferenceField(characterInfoProp, "_contactAttackSkillName", "Contact Attack Skill Name");

				float capsuleRadius = EditorGUILayout.FloatField("CapsuleRadius", characterInfo._capsuleSize.x);
				float capsuleHeight = EditorGUILayout.FloatField("CapsuleHeight", characterInfo._capsuleSize.y);
				characterInfo._capsuleSize = new Vector2(capsuleRadius, capsuleHeight);

				characterInfo._navigationType = (ActorNavigationType)EditorGUILayout.EnumPopup("Navigation Type", characterInfo._navigationType);

				SerializedProperty summonNamesProp = GetSummonCharacterNamesProperty(index);
				if (summonNamesProp != null)
					EditorGUILayout.PropertyField(summonNamesProp, new GUIContent("Summon Character Names"), true);

				SerializedProperty interactionKeyStringsProp = GetInteractionKeyStringsProperty(index);
				if (interactionKeyStringsProp != null)
					EditorGUILayout.PropertyField(interactionKeyStringsProp, new GUIContent("Interaction Keys"), true);


				DrawStatusDatas(characterInfo);

				EditorGUI.indentLevel--;
			}

			EditorGUILayout.EndVertical();
			return false;
		}

		private static void DrawReferenceField(SerializedProperty parentProperty, string relativePropertyName, string label)
		{
			if (parentProperty == null)
				return;

			SerializedProperty property = parentProperty.FindPropertyRelative(relativePropertyName);
			if (property == null)
			{
				EditorGUILayout.HelpBox($"Cannot find '{relativePropertyName}' property.", MessageType.Warning);
				return;
			}

			EditorGUILayout.PropertyField(property, new GUIContent(label), true);
		}

		private void DrawStatusDatas(CharacterInfo characterInfo)
		{
			if (characterInfo == null)
				return;

			if (characterInfo._statusDatas == null)
				characterInfo._statusDatas = new StatusDataEntry[0];

			EditorGUILayout.BeginVertical("box");
			EditorGUILayout.LabelField("Status Datas", EditorStyles.boldLabel);

			DrawStatusAddSection(characterInfo);

			// Get all StatusType enum values
			Array statusTypes = Enum.GetValues(typeof(StatusType));

			// Draw each status data with its corresponding StatusType name
			for (int i = 0; i < characterInfo._statusDatas.Length; i++)
			{
				StatusDataEntry entry = characterInfo._statusDatas[i];
				if (entry == null)
				{
					entry = new StatusDataEntry
					{
						_statusType = StatusType.HP,
						_statusData = new StatusData()
					};
					characterInfo._statusDatas[i] = entry;
				}

				StatusType statusType = entry._statusType;
				StatusData statusData = entry._statusData ?? new StatusData();
				entry._statusData = statusData;

				EditorGUILayout.BeginVertical("box");
				EditorGUILayout.BeginHorizontal();
				EditorGUILayout.LabelField(statusType.ToString(), EditorStyles.miniBoldLabel);
				GUILayout.FlexibleSpace();
				if (GUILayout.Button("Remove", GUILayout.Width(70)))
				{
					RemoveStatusEntry(characterInfo, i);
					EditorGUILayout.EndHorizontal();
					EditorGUILayout.EndVertical();
					break;
				}
				EditorGUILayout.EndHorizontal();

				EditorGUI.indentLevel++;

				// Draw Stat fields as doubles
				double maxValue = statusData._maxValue.ToDouble();
				double minValue = statusData._minValue.ToDouble();
				double baseValue = statusData._baseValue.ToDouble();

				maxValue = EditorGUILayout.DoubleField("Max Value", maxValue);
				minValue = EditorGUILayout.DoubleField("Min Value", minValue);
				baseValue = EditorGUILayout.DoubleField("Base Value", baseValue);

				statusData._maxValue = (Stat)maxValue;
				statusData._minValue = (Stat)minValue;
				statusData._baseValue = (Stat)baseValue;

				EditorGUI.indentLevel--;

				EditorGUILayout.EndVertical();
			}

			EditorGUILayout.EndVertical();
		}

		private void DrawStatusAddSection(CharacterInfo characterInfo)
		{
			List<StatusType> availableTypes = GetAvailableStatusTypes(characterInfo);
			if (availableTypes.Count == 0)
			{
				EditorGUILayout.HelpBox("모든 StatusType이 이미 추가되었습니다.", MessageType.Info);
				return;
			}

			string[] names = new string[availableTypes.Count];
			for (int i = 0; i < availableTypes.Count; i++)	
				names[i] = availableTypes[i].ToString();

			EditorGUILayout.BeginHorizontal();
			int selectedIndex = Mathf.Clamp(_selectedStatusTypeIndex, 0, availableTypes.Count - 1);
			selectedIndex = EditorGUILayout.Popup("Add Status", selectedIndex, names);
			_selectedStatusTypeIndex = selectedIndex;

			if (GUILayout.Button("Add", GUILayout.Width(70)))
			{
				StatusType typeToAdd = availableTypes[selectedIndex];
				AddStatusEntry(characterInfo, typeToAdd);
			}
			EditorGUILayout.EndHorizontal();
		}

		private List<StatusType> GetAvailableStatusTypes(CharacterInfo characterInfo)
		{
			HashSet<StatusType> existing = new HashSet<StatusType>();
			if (characterInfo._statusDatas != null)
			{
				for (int i = 0; i < characterInfo._statusDatas.Length; i++)
				{
					var entry = characterInfo._statusDatas[i];
					if (entry != null)
						existing.Add(entry._statusType);
				}
			}

			List<StatusType> available = new List<StatusType>();
			Array types = Enum.GetValues(typeof(StatusType));
			for (int i = 0; i < types.Length; i++)
			{
				StatusType type = (StatusType)types.GetValue(i);
				if (existing.Contains(type) == false)
					available.Add(type);
			}

			return available;
		}

		private void AddStatusEntry(CharacterInfo characterInfo, StatusType type)
		{
			if (characterInfo._statusDatas == null)
				characterInfo._statusDatas = new StatusDataEntry[0];

			var list = new System.Collections.Generic.List<StatusDataEntry>(characterInfo._statusDatas);
			list.Add(new StatusDataEntry
			{
				_statusType = type,
				_statusData = new StatusData()
			});
			characterInfo._statusDatas = list.ToArray();
		}

		private void RemoveStatusEntry(CharacterInfo characterInfo, int index)
		{
			if (characterInfo._statusDatas == null || index < 0 || index >= characterInfo._statusDatas.Length)
				return;

			var list = new System.Collections.Generic.List<StatusDataEntry>(characterInfo._statusDatas);
			list.RemoveAt(index);
			characterInfo._statusDatas = list.ToArray();
		}

		private void InitializeCharacterInfo(CharacterInfo characterInfo)
		{
			characterInfo._name = "New Character";
			characterInfo._actionData = null;
			characterInfo._allyInfoDataName = "";
			characterInfo._physicsMaterialKey = "Default";
			characterInfo._equipmentSlotProfileKey = "";
			characterInfo._dropTableKey = "";
			characterInfo._spawnSkillNames = new string[0];
			characterInfo._contactAttackSkillName = "";

			characterInfo._statusDatas = new StatusDataEntry[0];
		}

		private void MoveArrayElement(int from, int to)
		{
			int length = _targetData._characterInfos.Length;
			if (from < 0 || from >= length || to < 0 || to >= length)
				return;

			var list = new System.Collections.Generic.List<CharacterInfo>(_targetData._characterInfos);
			var item = list[from];
			list.RemoveAt(from);
			list.Insert(to, item);
			_targetData._characterInfos = list.ToArray();
		}

		private void RemoveArrayElement(int index)
		{
			if (index < 0 || index >= _targetData._characterInfos.Length)
				return;

			var list = new System.Collections.Generic.List<CharacterInfo>(_targetData._characterInfos);
			list.RemoveAt(index);
			_targetData._characterInfos = list.ToArray();
		}

	}
}