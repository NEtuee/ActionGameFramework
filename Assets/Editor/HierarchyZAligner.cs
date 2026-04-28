using UnityEngine;
using UnityEditor;
using System.Linq;

public class HierarchyZAligner : EditorWindow
{
    private enum ReferenceMode { Manual, ParentRelative }
    private enum AlignmentDirection { Forward, Backward, Centered }

    private ReferenceMode refMode = ReferenceMode.Manual;
    private AlignmentDirection alignDir = AlignmentDirection.Forward;
    
    private float manualStartZ = 0f;
    private float spacing = 0.1f;

    [MenuItem("Tools/Hierarchy Z-Aligner Pro")]
    public static void ShowWindow() => GetWindow<HierarchyZAligner>("Z-Aligner Pro");

    private void OnGUI()
    {
        EditorGUILayout.Space(5);
        EditorGUILayout.LabelField("Z-Alignment Settings", EditorStyles.boldLabel);
        
        // 1. 기준점 설정
        refMode = (ReferenceMode)EditorGUILayout.EnumPopup("Z Reference Mode", refMode);
        if (refMode == ReferenceMode.Manual)
        {
            manualStartZ = EditorGUILayout.FloatField("Manual Start Z", manualStartZ);
        }

        // 2. 정렬 방향 설정
        alignDir = (AlignmentDirection)EditorGUILayout.EnumPopup("Alignment Direction", alignDir);
        
        // 3. 간격 설정
        spacing = EditorGUILayout.FloatField("Spacing Gap", spacing);

        EditorGUILayout.Space(10);

        if (GUILayout.Button("Align Selected Objects", GUILayout.Height(40)))
        {
            AlignByHierarchy();
        }
    }

    private void AlignByHierarchy()
    {
        GameObject[] selected = Selection.gameObjects;
        if (selected.Length == 0) return;

        // 하이어라키 순서 정렬
        var sortedList = selected.OrderBy(obj => obj.transform.GetSiblingIndex()).ToList();
        Undo.RecordObjects(selected.Select(obj => obj.transform).ToArray(), "Pro Z Alignment");

        for (int i = 0; i < sortedList.Count; i++)
        {
            Transform t = sortedList[i].transform;
            float targetZ = CalculateTargetZ(i, sortedList.Count, t.parent);
            
            Vector3 pos = t.position;
            pos.z = targetZ;
            t.position = pos;
        }

        Debug.Log($"[TA] {sortedList.Count}개 오브젝트 정렬 완료 (모드: {refMode}, 방향: {alignDir})");
    }

    private float CalculateTargetZ(int index, int totalCount, Transform parent)
    {
        // 1. 기준 Z값 결정
        float baseZ = (refMode == ReferenceMode.ParentRelative && parent != null) 
                      ? parent.position.z 
                      : manualStartZ;

        // 2. 방향에 따른 오프셋 계산
        float offset = 0f;
        switch (alignDir)
        {
            case AlignmentDirection.Forward: // 앞으로 (점점 커짐)
                offset = index * spacing;
                break;
            case AlignmentDirection.Backward: // 뒤로 (점점 작아짐)
                offset = -(index * spacing);
                break;
            case AlignmentDirection.Centered: // 부모/기준점을 중심으로 앞뒤 배분
                float halfTotal = (totalCount - 1) * spacing * 0.5f;
                offset = (index * spacing) - halfTotal;
                break;
        }

        return baseZ + offset;
    }
}