using UnityEngine;
using UnityEditor;
using System.Collections.Generic;
using System.Linq;

namespace GameFramework
{
[CustomEditor(typeof(AllyInfoData))]
public class AllyInfoDataEditor : Editor
{
    private Dictionary<int, bool> _allyInfoFoldouts = new Dictionary<int, bool>();
    private Dictionary<string, bool> _allyInfoSetFoldouts = new Dictionary<string, bool>();

    public override void OnInspectorGUI()
    {
        serializedObject.Update();

        var allyInfoArrayProp = serializedObject.FindProperty("_allyInfo");

        EditorGUILayout.Space(10);
        EditorGUILayout.LabelField("Ally Info List", EditorStyles.boldLabel);
        EditorGUILayout.Space(5);

        // AllyInfo 추가 버튼
        if (GUILayout.Button("Add AllyInfo", GUILayout.Height(30)))
        {
            AddAllyInfo(allyInfoArrayProp);
        }

        EditorGUILayout.Space(10);

        // AllyInfo 리스트 렌더링
        for (int i = 0; i < allyInfoArrayProp.arraySize; i++)
        {
            DrawAllyInfo(allyInfoArrayProp, i);
        }

        serializedObject.ApplyModifiedProperties();
    }

    private void AddAllyInfo(SerializedProperty allyInfoArrayProp)
    {
        int newIndex = allyInfoArrayProp.arraySize;
        allyInfoArrayProp.InsertArrayElementAtIndex(newIndex);

        var newAllyInfoProp = allyInfoArrayProp.GetArrayElementAtIndex(newIndex);
        var nameProp = newAllyInfoProp.FindPropertyRelative("_name");
        var allyInfoSetArrayProp = newAllyInfoProp.FindPropertyRelative("_allyInfoSet");

        // 기본 이름 설정 (중복 체크)
        string baseName = "New AllyInfo";
        nameProp.stringValue = GenerateUniqueName(allyInfoArrayProp, baseName, newIndex);

        // 자기 자신을 _allyInfoSet에 추가
        allyInfoSetArrayProp.ClearArray();
        AddAllyInfoSetWithSelf(allyInfoSetArrayProp, nameProp.stringValue);
    }

    private void DrawAllyInfo(SerializedProperty allyInfoArrayProp, int index)
    {
        var allyInfoProp = allyInfoArrayProp.GetArrayElementAtIndex(index);
        var nameProp = allyInfoProp.FindPropertyRelative("_name");
        var allyInfoSetArrayProp = allyInfoProp.FindPropertyRelative("_allyInfoSet");

        // Foldout 상태 가져오기
        if (!_allyInfoFoldouts.ContainsKey(index))
            _allyInfoFoldouts[index] = false;

        EditorGUILayout.BeginVertical("box");

        // Foldout 헤더
        EditorGUILayout.BeginHorizontal();
        _allyInfoFoldouts[index] = EditorGUILayout.Foldout(_allyInfoFoldouts[index], $"{nameProp.stringValue} (Index: {index})", true);
        
        // 삭제 버튼
        if (GUILayout.Button("Remove", GUILayout.Width(80)))
        {
            RemoveAllyInfo(allyInfoArrayProp, index, nameProp.stringValue);
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.EndVertical();
            return;
        }
        EditorGUILayout.EndHorizontal();

        if (_allyInfoFoldouts[index])
        {
            EditorGUI.indentLevel++;

            // Name 필드
            EditorGUI.BeginChangeCheck();
            string oldName = nameProp.stringValue;
            EditorGUILayout.PropertyField(nameProp, new GUIContent("Name"));
            if (EditorGUI.EndChangeCheck())
            {
                // 이름 중복 체크
                string newName = nameProp.stringValue;
                if (IsDuplicateName(allyInfoArrayProp, newName, index))
                {
                    Debug.LogWarning($"Duplicate name detected: '{newName}'. Name reverted to '{oldName}'.");
                    nameProp.stringValue = oldName;
                }
                else
                {
                    // 이름 변경 시 모든 AllyInfo의 _allyInfoSet 업데이트
                    UpdateAllyInfoSetNames(allyInfoArrayProp, oldName, newName);
                }
            }

            EditorGUILayout.Space(5);

            // AllyInfoSet 추가 버튼
            if (GUILayout.Button("Add AllyInfoSet"))
            {
                AddAllyInfoSet(allyInfoArrayProp, allyInfoSetArrayProp, nameProp.stringValue);
            }

            EditorGUILayout.Space(5);

            // AllyInfoSet 리스트 렌더링
            DrawAllyInfoSetList(allyInfoArrayProp, allyInfoSetArrayProp, index, nameProp.stringValue);

            EditorGUI.indentLevel--;
        }

        EditorGUILayout.EndVertical();
        EditorGUILayout.Space(5);
    }

    private void DrawAllyInfoSetList(SerializedProperty allyInfoArrayProp, SerializedProperty allyInfoSetArrayProp, int parentIndex, string parentName)
    {
        for (int i = 0; i < allyInfoSetArrayProp.arraySize; i++)
        {
            var allyInfoSetProp = allyInfoSetArrayProp.GetArrayElementAtIndex(i);
            var setNameProp = allyInfoSetProp.FindPropertyRelative("_name");
            var targetTypeProp = allyInfoSetProp.FindPropertyRelative("_targetType");

            string foldoutKey = $"{parentIndex}_{i}";
            if (!_allyInfoSetFoldouts.ContainsKey(foldoutKey))
                _allyInfoSetFoldouts[foldoutKey] = false;

            EditorGUILayout.BeginVertical("box");

            // Foldout 헤더
            EditorGUILayout.BeginHorizontal();
            _allyInfoSetFoldouts[foldoutKey] = EditorGUILayout.Foldout(_allyInfoSetFoldouts[foldoutKey], $"{setNameProp.stringValue} - {(TargetType)targetTypeProp.enumValueIndex}", true);
            
            // 삭제 버튼 (자기 자신은 삭제 불가)
            bool isSelf = setNameProp.stringValue == parentName;
            GUI.enabled = !isSelf;
            if (GUILayout.Button("Remove", GUILayout.Width(80)))
            {
                allyInfoSetArrayProp.DeleteArrayElementAtIndex(i);
                EditorGUILayout.EndHorizontal();
                EditorGUILayout.EndVertical();
                GUI.enabled = true;
                return;
            }
            GUI.enabled = true;
            EditorGUILayout.EndHorizontal();

            if (_allyInfoSetFoldouts[foldoutKey])
            {
                EditorGUI.indentLevel++;

                // 자기 자신은 Name 수정 불가
                if (isSelf)
                {
                    EditorGUI.BeginDisabledGroup(true);
                    EditorGUILayout.TextField("Name", setNameProp.stringValue);
                    EditorGUI.EndDisabledGroup();
                }
                else
                {
                    // Name 드롭다운
                    DrawAllyInfoNameDropdown(allyInfoArrayProp, setNameProp, parentName);
                }

                // TargetType 필드
                EditorGUILayout.PropertyField(targetTypeProp, new GUIContent("Target Type"));

                EditorGUI.indentLevel--;
            }

            EditorGUILayout.EndVertical();
        }
    }

    private void DrawAllyInfoNameDropdown(SerializedProperty allyInfoArrayProp, SerializedProperty setNameProp, string parentName)
    {
        // 사용 가능한 AllyInfo 이름 목록 생성 (부모와 자기 자신 제외)
        List<string> availableNames = new List<string>();
        for (int i = 0; i < allyInfoArrayProp.arraySize; i++)
        {
            var allyInfoProp = allyInfoArrayProp.GetArrayElementAtIndex(i);
            var nameProp = allyInfoProp.FindPropertyRelative("_name");
            string name = nameProp.stringValue;
            
            if (name != parentName) // 부모 자신은 제외
            {
                availableNames.Add(name);
            }
        }

        if (availableNames.Count == 0)
        {
            EditorGUILayout.LabelField("Name", "No other AllyInfo available");
            return;
        }

        // 현재 선택된 인덱스 찾기
        int currentIndex = availableNames.IndexOf(setNameProp.stringValue);
        if (currentIndex == -1)
            currentIndex = 0;

        // 드롭다운 표시
        int newIndex = EditorGUILayout.Popup("Name", currentIndex, availableNames.ToArray());
        if (newIndex != currentIndex)
        {
            setNameProp.stringValue = availableNames[newIndex];
        }
    }

    private void AddAllyInfoSet(SerializedProperty allyInfoArrayProp, SerializedProperty allyInfoSetArrayProp, string parentName)
    {
        // 추가 가능한 AllyInfo 찾기 (부모와 이미 추가된 것 제외)
        HashSet<string> existingNames = new HashSet<string>();
        for (int i = 0; i < allyInfoSetArrayProp.arraySize; i++)
        {
            var allyInfoSetProp = allyInfoSetArrayProp.GetArrayElementAtIndex(i);
            var setNameProp = allyInfoSetProp.FindPropertyRelative("_name");
            existingNames.Add(setNameProp.stringValue);
        }

        // 사용 가능한 이름 찾기
        string targetName = null;
        for (int i = 0; i < allyInfoArrayProp.arraySize; i++)
        {
            var allyInfoProp = allyInfoArrayProp.GetArrayElementAtIndex(i);
            var nameProp = allyInfoProp.FindPropertyRelative("_name");
            string name = nameProp.stringValue;

            if (name != parentName && !existingNames.Contains(name))
            {
                targetName = name;
                break;
            }
        }

        if (targetName == null)
        {
            Debug.LogWarning("No available AllyInfo to add.");
            return;
        }

        // 새 AllyInfoSet 추가
        int newIndex = allyInfoSetArrayProp.arraySize;
        allyInfoSetArrayProp.InsertArrayElementAtIndex(newIndex);

        var newAllyInfoSetProp = allyInfoSetArrayProp.GetArrayElementAtIndex(newIndex);
        var newSetNameProp = newAllyInfoSetProp.FindPropertyRelative("_name");
        var newTargetTypeProp = newAllyInfoSetProp.FindPropertyRelative("_targetType");

        newSetNameProp.stringValue = targetName;
        newTargetTypeProp.enumValueIndex = (int)TargetType.Neutral;
    }

    private void AddAllyInfoSetWithSelf(SerializedProperty allyInfoSetArrayProp, string selfName)
    {
        allyInfoSetArrayProp.InsertArrayElementAtIndex(0);

        var newAllyInfoSetProp = allyInfoSetArrayProp.GetArrayElementAtIndex(0);
        var newSetNameProp = newAllyInfoSetProp.FindPropertyRelative("_name");
        var newTargetTypeProp = newAllyInfoSetProp.FindPropertyRelative("_targetType");

        newSetNameProp.stringValue = selfName;
        newTargetTypeProp.enumValueIndex = (int)TargetType.Ally;
    }

    private void RemoveAllyInfo(SerializedProperty allyInfoArrayProp, int index, string name)
    {
        // 모든 AllyInfo의 _allyInfoSet에서 해당 이름 제거
        for (int i = 0; i < allyInfoArrayProp.arraySize; i++)
        {
            if (i == index) continue;

            var allyInfoProp = allyInfoArrayProp.GetArrayElementAtIndex(i);
            var allyInfoSetArrayProp = allyInfoProp.FindPropertyRelative("_allyInfoSet");

            for (int j = allyInfoSetArrayProp.arraySize - 1; j >= 0; j--)
            {
                var allyInfoSetProp = allyInfoSetArrayProp.GetArrayElementAtIndex(j);
                var setNameProp = allyInfoSetProp.FindPropertyRelative("_name");

                if (setNameProp.stringValue == name)
                {
                    allyInfoSetArrayProp.DeleteArrayElementAtIndex(j);
                }
            }
        }

        // AllyInfo 삭제
        allyInfoArrayProp.DeleteArrayElementAtIndex(index);

        // Foldout 상태 정리
        _allyInfoFoldouts.Remove(index);
    }

    private void UpdateAllyInfoSetNames(SerializedProperty allyInfoArrayProp, string oldName, string newName)
    {
        for (int i = 0; i < allyInfoArrayProp.arraySize; i++)
        {
            var allyInfoProp = allyInfoArrayProp.GetArrayElementAtIndex(i);
            var allyInfoSetArrayProp = allyInfoProp.FindPropertyRelative("_allyInfoSet");

            for (int j = 0; j < allyInfoSetArrayProp.arraySize; j++)
            {
                var allyInfoSetProp = allyInfoSetArrayProp.GetArrayElementAtIndex(j);
                var setNameProp = allyInfoSetProp.FindPropertyRelative("_name");

                if (setNameProp.stringValue == oldName)
                {
                    setNameProp.stringValue = newName;
                }
            }
        }
    }

    private bool IsDuplicateName(SerializedProperty allyInfoArrayProp, string name, int excludeIndex)
    {
        for (int i = 0; i < allyInfoArrayProp.arraySize; i++)
        {
            if (i == excludeIndex) continue;

            var allyInfoProp = allyInfoArrayProp.GetArrayElementAtIndex(i);
            var nameProp = allyInfoProp.FindPropertyRelative("_name");

            if (nameProp.stringValue == name)
                return true;
        }

        return false;
    }

    private string GenerateUniqueName(SerializedProperty allyInfoArrayProp, string baseName, int excludeIndex)
    {
        string newName = baseName;
        int counter = 1;

        while (IsDuplicateName(allyInfoArrayProp, newName, excludeIndex))
        {
            newName = $"{baseName} {counter}";
            counter++;
        }

        return newName;
    }
}
}