using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace GameFramework
{
	[CustomEditor(typeof(ActionData))]
	public class ActionDataEditor : Editor
	{
		private ActionData _targetData;
		private static readonly Dictionary<string, string> _hashInputCache = new Dictionary<string, string>();
		private static readonly Dictionary<string, uint> _hashValueCache = new Dictionary<string, uint>();

		private void OnEnable()
		{
			_targetData = (ActionData)target;
		}

		public override void OnInspectorGUI()
		{
			if (_targetData == null)
				return;

			EditorGUI.BeginChangeCheck();

			base.OnInspectorGUI();

			EditorGUILayout.Space();

			// XML Source File 섹션
			DrawXmlSourceSection();

			if (EditorGUI.EndChangeCheck())
				EditorUtility.SetDirty(_targetData);
		}

		private void DrawXmlSourceSection()
		{
			EditorGUILayout.BeginVertical("box");
			EditorGUILayout.LabelField("XML Source", EditorStyles.boldLabel);

			EditorGUI.BeginChangeCheck();
			TextAsset newXmlFile = (TextAsset)EditorGUILayout.ObjectField(
				"Source XML File",
				_targetData._sourceXmlFile,
				typeof(TextAsset),
				false);

			if (EditorGUI.EndChangeCheck())
			{
				// XML 파일이 변경되었을 때
				if (newXmlFile != null && ActionDataXmlImporter.IsActionXmlAsset(newXmlFile) == false)
				{
					string xmlPath = AssetDatabase.GetAssetPath(newXmlFile);
					DebugUtill.Assert(false,
						"ActionData에 연결할 수 없는 XML 파일입니다. {0} 형식의 파일만 자동 갱신을 지원합니다.\nActionData: {1}\n연결 파일: {2}",
						".action.xml", _targetData.name, xmlPath);
					newXmlFile = null;
				}

				_targetData._sourceXmlFile = newXmlFile;

				if (newXmlFile != null)
				{
					// 새 XML 파일이 연결되면 자동으로 파싱
					string xmlPath = AssetDatabase.GetAssetPath(newXmlFile);
					if (!string.IsNullOrEmpty(xmlPath) && xmlPath.EndsWith(".action.xml", System.StringComparison.OrdinalIgnoreCase))
					{
						if (EditorUtility.DisplayDialog("XML 파싱",
							"연결된 XML 파일로부터 ActionData를 갱신하시겠습니까?\n\n기존 ActionState 데이터가 덮어씌워집니다.",
							"예", "아니오"))
						{
							ActionDataXmlImporter.RefreshActionData(_targetData);
						}
					}
				}

				EditorUtility.SetDirty(_targetData);
			}

			// XML 파일이 연결되어 있을 때 수동 갱신 버튼 표시
			if (_targetData._sourceXmlFile != null)
			{
				EditorGUILayout.Space(5);

				EditorGUILayout.BeginHorizontal();

				if (GUILayout.Button("XML에서 갱신", GUILayout.Height(24)))
				{
					if (EditorUtility.DisplayDialog("XML 갱신 확인",
						"연결된 XML 파일로부터 ActionData를 갱신하시겠습니까?\n\n기존 ActionState 데이터가 덮어씌워집니다.",
						"예", "아니오"))
					{
						ActionDataXmlImporter.RefreshActionData(_targetData);
					}
				}

				if (GUILayout.Button("XML 파일 선택", GUILayout.Width(100), GUILayout.Height(24)))
				{
					Selection.activeObject = _targetData._sourceXmlFile;
					EditorGUIUtility.PingObject(_targetData._sourceXmlFile);
				}

				EditorGUILayout.EndHorizontal();

				EditorGUILayout.HelpBox(
					"XML 파일이 수정되면 자동으로 ActionData가 갱신됩니다.\nSpriteSheetPack 참조는 유지됩니다.",
					MessageType.Info);
			}
			else
			{
				EditorGUILayout.HelpBox(
					"XML 파일을 연결하면 XML 수정 시 자동으로 ActionData가 갱신됩니다.",
					MessageType.None);
			}

			EditorGUILayout.EndVertical();
		}

		public static void DrawGameEventDataStatic(GameEventDataBase eventData, int eventIndex, Dictionary<string, bool> animationDataFoldouts)
		{
			EditorGUILayout.BeginVertical("box");
			EditorGUILayout.LabelField("Event Data", EditorStyles.boldLabel);

			EditorGUI.indentLevel++;

			var fields = eventData.GetType().GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
			foreach (var field in fields)
			{
				// Base class fields are skipped if needed, but usually we want to see derived class fields.
				// If you want to skip base class fields, check field.DeclaringType.

				if (field.DeclaringType == typeof(GameEventDataBase))
					continue;

				object value = field.GetValue(eventData);
				string label = ObjectNames.NicifyVariableName(field.Name);

				var loadStringToHash = (LoadStringToHashAttribute)Attribute.GetCustomAttribute(field, typeof(LoadStringToHashAttribute));
				if (loadStringToHash != null)
				{
					string displayLabel = (loadStringToHash._aliase != null && loadStringToHash._aliase.Length > 0)
						? loadStringToHash._aliase
						: label;

					string cacheKey = $"{eventData.GetType().FullName}:{eventIndex}:{field.Name}";
					uint currentHash = GetUIntFieldValue(field, eventData);
					_hashValueCache.TryGetValue(cacheKey, out uint cachedHash);
					if (cachedHash != currentHash)
					{
						_hashInputCache[cacheKey] = string.Empty;
						_hashValueCache[cacheKey] = currentHash;
					}

					_hashInputCache.TryGetValue(cacheKey, out string cachedInput);
					string newInput = EditorGUILayout.TextField(displayLabel, cachedInput ?? string.Empty);

					if (newInput != cachedInput)
					{
						_hashInputCache[cacheKey] = newInput;
						uint hashValue = string.IsNullOrEmpty(newInput) ? 0u : MathEx.ComputeHash(newInput);
						SetUIntFieldValue(field, eventData, hashValue);
						_hashValueCache[cacheKey] = hashValue;
					}

					currentHash = GetUIntFieldValue(field, eventData);
					EditorGUI.BeginDisabledGroup(true);
					EditorGUILayout.LongField("Hash", currentHash);
					EditorGUI.EndDisabledGroup();
					continue;
				}

				if (field.FieldType == typeof(int))
				{
					field.SetValue(eventData, EditorGUILayout.IntField(label, (int)value));
				}
				else if (field.FieldType == typeof(float))
				{
					field.SetValue(eventData, EditorGUILayout.FloatField(label, (float)value));
				}
				else if (field.FieldType == typeof(string))
				{
					field.SetValue(eventData, EditorGUILayout.TextField(label, (string)value));
				}
				else if (field.FieldType == typeof(uint))
				{
					long newValue = EditorGUILayout.LongField(label, (uint)value);
					newValue = Math.Max(0, newValue);
					if (newValue > uint.MaxValue)
						newValue = uint.MaxValue;
					field.SetValue(eventData, (uint)newValue);
				}
				else if (field.FieldType == typeof(bool))
				{
					field.SetValue(eventData, EditorGUILayout.Toggle(label, (bool)value));
				}
				else if (field.FieldType == typeof(Vector2))
				{
					field.SetValue(eventData, EditorGUILayout.Vector2Field(label, (Vector2)value));
				}
				else if (field.FieldType == typeof(Vector3))
				{
					field.SetValue(eventData, EditorGUILayout.Vector3Field(label, (Vector3)value));
				}
				else if (field.FieldType.IsEnum)
				{
					field.SetValue(eventData, EditorGUILayout.EnumPopup(label, (Enum)value));
				}
				else if (typeof(UnityEngine.Object).IsAssignableFrom(field.FieldType))
				{
					field.SetValue(eventData, EditorGUILayout.ObjectField(label, (UnityEngine.Object)value, field.FieldType, false));
				}
			}

			EditorGUI.indentLevel--;

			EditorGUILayout.EndVertical();
		}

		private static void SetUIntFieldValue(System.Reflection.FieldInfo field, GameEventDataBase eventData, uint value)
		{
			if (field.FieldType == typeof(uint))	
				field.SetValue(eventData, value);
			else if (field.FieldType == typeof(int))
				field.SetValue(eventData, unchecked((int)value));
		}

		private static uint GetUIntFieldValue(System.Reflection.FieldInfo field, GameEventDataBase eventData)
		{
			object raw = field.GetValue(eventData);
			if (raw == null)
				return 0u;

			if (field.FieldType == typeof(uint))
				return (uint)raw;
			if (field.FieldType == typeof(int))
				return unchecked((uint)(int)raw);

			return 0u;
		}


	}
}