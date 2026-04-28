using System;
using UnityEditor;
using UnityEngine;

namespace GameFramework
{
    [CustomEditor(typeof(GimmickData))]
    public class GimmickDataEditor : Editor
    {
        private GimmickData _targetData;

        private void OnEnable()
        {
            _targetData = (GimmickData)target;
        }

        public override void OnInspectorGUI()
        {
            if (_targetData == null)
                return;

            EditorGUI.BeginChangeCheck();

            base.OnInspectorGUI();

            EditorGUILayout.Space();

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
                if (newXmlFile != null && GimmickDataXmlImporter.IsGimmickXmlAsset(newXmlFile) == false)
                {
                    string xmlPath = AssetDatabase.GetAssetPath(newXmlFile);
                    DebugUtill.Assert(false,
                        "GimmickData에 연결할 수 없는 XML 파일입니다. {0} 형식의 파일만 자동 갱신을 지원합니다.\nGimmickData: {1}\n연결 파일: {2}",
                        ".gimmick.xml", _targetData.name, xmlPath);
                    newXmlFile = null;
                }

                _targetData._sourceXmlFile = newXmlFile;

                if (newXmlFile != null)
                {
                    string xmlPath = AssetDatabase.GetAssetPath(newXmlFile);
                    if (!string.IsNullOrEmpty(xmlPath) && xmlPath.EndsWith(".gimmick.xml", StringComparison.OrdinalIgnoreCase))
                    {
                        if (EditorUtility.DisplayDialog(
                            "XML 파싱",
                            "연결된 XML 파일로부터 GimmickData를 갱신하시겠습니까?\n\n기존 State/GlobalEvent 데이터가 덮어씌워집니다.",
                            "예",
                            "아니오"))
                        {
                            GimmickDataXmlImporter.RefreshGimmickData(_targetData);
                        }
                    }
                }

                EditorUtility.SetDirty(_targetData);
            }

            if (_targetData._sourceXmlFile != null)
            {
                EditorGUILayout.Space(5);

                EditorGUILayout.BeginHorizontal();

                if (GUILayout.Button("XML에서 갱신", GUILayout.Height(24)))
                {
                    if (EditorUtility.DisplayDialog(
                        "XML 갱신 확인",
                        "연결된 XML 파일로부터 GimmickData를 갱신하시겠습니까?\n\n기존 State/GlobalEvent 데이터가 덮어씌워집니다.",
                        "예",
                        "아니오"))
                    {
                        GimmickDataXmlImporter.RefreshGimmickData(_targetData);
                    }
                }

                if (GUILayout.Button("XML 파일 선택", GUILayout.Width(100), GUILayout.Height(24)))
                {
                    Selection.activeObject = _targetData._sourceXmlFile;
                    EditorGUIUtility.PingObject(_targetData._sourceXmlFile);
                }

                EditorGUILayout.EndHorizontal();

                EditorGUILayout.HelpBox(
                    "XML 파일(.gimmick.xml)이 수정되면 자동으로 GimmickData가 갱신됩니다.",
                    MessageType.Info);
            }
            else
            {
                EditorGUILayout.HelpBox(
                    "XML 파일을 연결하면 XML 수정 시 자동으로 GimmickData가 갱신됩니다.",
                    MessageType.None);
            }

            EditorGUILayout.EndVertical();
        }
    }
}
