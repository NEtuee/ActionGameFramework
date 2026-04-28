using UnityEngine;
using UnityEditor;

namespace GameFramework
{
[CustomEditor(typeof(SkillInfoData))]
public class SkillInfoDataEditor : Editor
{
    private SkillInfoData _targetData;
    private string _searchFilter = "";

    private void OnEnable()
    {
        _targetData = (SkillInfoData)target;
    }

    public override void OnInspectorGUI()
    {
        if (_targetData._skills == null)
        {
            _targetData._skills = new SkillInfo[0];
        }

        EditorGUILayout.Space(10);

        // XML Source File 섹션
        DrawXmlSourceSection();

        EditorGUILayout.Space(10);
        
        // Search field
        EditorGUILayout.BeginHorizontal();
        EditorGUILayout.LabelField("Search:", GUILayout.Width(50));
        _searchFilter = EditorGUILayout.TextField(_searchFilter);
        if (GUILayout.Button("Clear", GUILayout.Width(50)))
        {
            _searchFilter = "";
            GUI.FocusControl(null);
        }
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.Space(10);

        // Skill list
        int displayedCount = 0;
        for (int i = 0; i < _targetData._skills.Length; i++)
        {
            if (ShouldDisplaySkill(_targetData._skills[i]))
            {
                DrawSkillEntry(i);
                displayedCount++;
            }
        }
        
        if (displayedCount == 0 && !string.IsNullOrEmpty(_searchFilter))
        {
            EditorGUILayout.HelpBox($"No skills found matching '{_searchFilter}'", MessageType.Info);
        }
    }
    
    private bool ShouldDisplaySkill(SkillInfo skill)
    {
        if (string.IsNullOrEmpty(_searchFilter))
            return true;
        
        return skill._name.IndexOf(_searchFilter, System.StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private void DrawSkillEntry(int index)
    {
        SkillInfo skill = _targetData._skills[index];
        if (skill == null)
            return;

        EditorGUILayout.BeginVertical("box");

        EditorGUILayout.BeginHorizontal();

        EditorGUILayout.LabelField(skill._name, EditorStyles.boldLabel);

        GUI.enabled = Application.isPlaying;
        if (GUILayout.Button("Apply", GUILayout.Width(50)))
        {
            GameMaster.Instance._playerActor
                .GetActorComponent<SkillActorComponent>()
                .ApplySkillFromSource(GameMaster.Instance._playerActor, skill, new SkillApplySource(SkillApplySourceType.Direct));
        }
        GUI.enabled = true;

        EditorGUILayout.EndHorizontal();

        EditorGUILayout.BeginHorizontal();
        EditorGUILayout.LabelField($"Type: {skill._skillProcessorType}", EditorStyles.miniLabel);
        EditorGUILayout.LabelField($"Buffs: {(skill._buffKeyHashes?.Length ?? 0)}", EditorStyles.miniLabel, GUILayout.Width(60));
        EditorGUILayout.LabelField($"Events: {(skill._skillEvents?.Length ?? 0)}", EditorStyles.miniLabel, GUILayout.Width(60));
        EditorGUILayout.EndHorizontal();

        EditorGUI.BeginChangeCheck();
        Sprite newSkillIcon = (Sprite)EditorGUILayout.ObjectField("Skill Icon", skill._skillIcon, typeof(Sprite), false);
        if (EditorGUI.EndChangeCheck())
        {
            Undo.RecordObject(_targetData, "Change Skill Icon");
            skill._skillIcon = newSkillIcon;
            EditorUtility.SetDirty(_targetData);
        }

        EditorGUI.BeginChangeCheck();
        float newCooltimeSeconds = EditorGUILayout.FloatField("Cooltime Seconds", skill._cooltimeSeconds);
        if (EditorGUI.EndChangeCheck())
        {
            Undo.RecordObject(_targetData, "Change Skill Cooltime");
            skill._cooltimeSeconds = Mathf.Max(0f, newCooltimeSeconds);
            EditorUtility.SetDirty(_targetData);
        }

        EditorGUILayout.EndVertical();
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
            if (newXmlFile != null && SkillInfoDataXmlImporter.IsSkillInfoXmlAsset(newXmlFile) == false)
            {
                string xmlPath = AssetDatabase.GetAssetPath(newXmlFile);
                DebugUtill.Assert(false,
                    "SkillInfoData에 연결할 수 없는 XML 파일입니다. {0} 또는 {1} 형식의 파일만 자동 갱신을 지원합니다.\nSkillInfoData: {2}\n연결 파일: {3}",
                    ".skill.xml", ".skillinfo.xml", _targetData.name, xmlPath);
                newXmlFile = null;
            }

            _targetData._sourceXmlFile = newXmlFile;

            if (newXmlFile != null)
            {
                string xmlPath = AssetDatabase.GetAssetPath(newXmlFile);
                if (!string.IsNullOrEmpty(xmlPath) &&
                    (xmlPath.EndsWith(".skill.xml", System.StringComparison.OrdinalIgnoreCase) ||
                    xmlPath.EndsWith(".skillinfo.xml", System.StringComparison.OrdinalIgnoreCase)))
                {
                    if (EditorUtility.DisplayDialog("XML 파싱",
                        "연결된 XML 파일로부터 SkillInfoData를 갱신하시겠습니까?\n\n기존 스킬 데이터가 덮어씌워집니다.",
                        "예", "아니오"))
                    {
                        SkillInfoDataXmlImporter.RefreshSkillInfoData(_targetData);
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
                if (EditorUtility.DisplayDialog("XML 갱신 확인",
                    "연결된 XML 파일로부터 SkillInfoData를 갱신하시겠습니까?\n\n기존 스킬 데이터가 덮어씌워집니다.",
                    "예", "아니오"))
                {
                    SkillInfoDataXmlImporter.RefreshSkillInfoData(_targetData);
                }
            }

            if (GUILayout.Button("XML 파일 선택", GUILayout.Width(100), GUILayout.Height(24)))
            {
                Selection.activeObject = _targetData._sourceXmlFile;
                EditorGUIUtility.PingObject(_targetData._sourceXmlFile);
            }

            EditorGUILayout.EndHorizontal();

            EditorGUILayout.HelpBox(
                "XML 파일(.skill.xml 또는 .skillinfo.xml)이 수정되면 자동으로 SkillInfoData가 갱신됩니다.",
                MessageType.Info);
        }
        else
        {
            EditorGUILayout.HelpBox(
                "XML 파일을 연결하면 XML 수정 시 자동으로 SkillInfoData가 갱신됩니다.",
                MessageType.None);
        }

        EditorGUILayout.EndVertical();
    }
}
}
