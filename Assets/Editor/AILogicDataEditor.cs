using UnityEditor;
using UnityEngine;

namespace GameFramework
{
    [CustomEditor(typeof(AILogicData))]
    public class AILogicDataEditor : Editor
    {
        private AILogicData _targetData;

        private void OnEnable()
        {
            _targetData = (AILogicData)target;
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
                if (newXmlFile != null && AIDataXmlImporter.IsAILogicXmlAsset(newXmlFile) == false)
                {
                    string xmlPath = AssetDatabase.GetAssetPath(newXmlFile);
                    DebugUtill.Assert(false,
                        "AILogicData에 연결할 수 없는 XML 파일입니다. {0} 형식의 파일만 자동 갱신을 지원합니다.\nAILogicData: {1}\n연결 파일: {2}",
                        ".ailogic.xml", _targetData.name, xmlPath);
                    newXmlFile = null;
                }

                _targetData._sourceXmlFile = newXmlFile;

                if (newXmlFile != null)
                {
                    // 새 XML 파일이 연결되면 자동으로 파싱
                    string xmlPath = AssetDatabase.GetAssetPath(newXmlFile);
                    if (!string.IsNullOrEmpty(xmlPath) && xmlPath.EndsWith(".ailogic.xml", System.StringComparison.OrdinalIgnoreCase))
                    {
                        if (EditorUtility.DisplayDialog("XML 파싱",
                            "연결된 XML 파일로부터 AILogicData를 갱신하시겠습니까?\n\n기존 LogicState 데이터가 덮어씌워집니다.",
                            "예", "아니오"))
                        {
                            AIDataXmlImporter.RefreshLogicData(_targetData);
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
                        "연결된 XML 파일로부터 AILogicData를 갱신하시겠습니까?\n\n기존 LogicState 데이터가 덮어씌워집니다.",
                        "예", "아니오"))
                    {
                        AIDataXmlImporter.RefreshLogicData(_targetData);
                    }
                }

                if (GUILayout.Button("XML 파일 선택", GUILayout.Width(100), GUILayout.Height(24)))
                {
                    Selection.activeObject = _targetData._sourceXmlFile;
                    EditorGUIUtility.PingObject(_targetData._sourceXmlFile);
                }

                EditorGUILayout.EndHorizontal();

                EditorGUILayout.HelpBox(
                    "XML 파일(.ailogic.xml)이 수정되면 자동으로 AILogicData가 갱신됩니다.",
                    MessageType.Info);
            }
            else
            {
                EditorGUILayout.HelpBox(
                    "XML 파일을 연결하면 XML 수정 시 자동으로 AILogicData가 갱신됩니다.",
                    MessageType.None);
            }

            EditorGUILayout.EndVertical();
        }
    }
}
