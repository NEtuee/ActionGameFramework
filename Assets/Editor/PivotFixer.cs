using UnityEngine;
using UnityEditor;

public class SpritePivotFixer : EditorWindow
{
    // 피봇 프리셋 정의
    public enum PivotPreset { Center, Bottom, Top, Left, Right, Custom }
    
    private PivotPreset selectedPreset = PivotPreset.Center;
    private Vector2 customOriginalPivot = new Vector2(0.5f, 0.5f);

    [MenuItem("Tools/Sprite Pivot Fixer GUI")]
    public static void ShowWindow()
    {
        GetWindow<SpritePivotFixer>("Pivot Fixer");
    }

    void OnGUI()
    {
        GUILayout.Label("1. 이전(기준) 피봇 설정", EditorStyles.boldLabel);
        selectedPreset = (PivotPreset)EditorGUILayout.EnumPopup("원래 피봇 위치", selectedPreset);

        // Custom 선택 시 입력창 활성화
        if (selectedPreset == PivotPreset.Custom)
        {
            customOriginalPivot = EditorGUILayout.Vector2Field("직접 입력 (0~1)", customOriginalPivot);
        }

        EditorGUILayout.Space(10);
        GUILayout.Label("2. 보정 실행", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("피봇 변경으로 인해 어긋난 오브젝트들을 선택하고 아래 버튼을 누르세요.", MessageType.Info);

        if (GUILayout.Button("선택한 스프라이트 위치 보정", GUILayout.Height(40)))
        {
            FixPositions();
        }
    }

    private void FixPositions()
    {
        GameObject[] selectedObjects = Selection.gameObjects;
        if (selectedObjects.Length == 0)
        {
            Debug.LogWarning("보정할 오브젝트를 선택해주세요.");
            return;
        }

        // 프리셋에 따른 원래 피봇 좌표 설정
        Vector2 originalPivot = GetPresetVector(selectedPreset);

        Undo.RecordObjects(Selection.transforms, "Fix Sprite Pivot Position");

        int count = 0;
        foreach (GameObject obj in selectedObjects)
        {
            SpriteRenderer sr = obj.GetComponent<SpriteRenderer>();
            if (sr == null || sr.sprite == null) continue;

            float ppu = sr.sprite.pixelsPerUnit;
            Vector2 sizeInPixels = sr.sprite.rect.size;

            // 현재(바뀐) 피봇 계산 (0~1)
            Vector2 currentPivotNormalized = new Vector2(
                sr.sprite.pivot.x / sizeInPixels.x,
                sr.sprite.pivot.y / sizeInPixels.y
            );

            // 원래 피봇과 현재 피봇의 차이 (피봇 이동량)
            Vector2 pivotOffset = currentPivotNormalized - originalPivot;

            // 월드 좌표로 변환 (Scale 고려)
            Vector3 worldOffset = new Vector3(
                pivotOffset.x * sizeInPixels.x / ppu * obj.transform.localScale.x,
                pivotOffset.y * sizeInPixels.y / ppu * obj.transform.localScale.y,
                0
            );

            // 오브젝트를 피봇 이동 방향만큼 똑같이 옮겨서 이미지 위치를 고정
            obj.transform.position += worldOffset;
            count++;
        }

        Debug.Log($"{count}개의 오브젝트 보정 완료. (기준 피봇: {selectedPreset})");
    }

    private Vector2 GetPresetVector(PivotPreset preset)
    {
        switch (preset)
        {
            case PivotPreset.Center: return new Vector2(0.5f, 0.5f);
            case PivotPreset.Bottom: return new Vector2(0.5f, 0f);
            case PivotPreset.Top: return new Vector2(0.5f, 1f);
            case PivotPreset.Left: return new Vector2(0f, 0.5f);
            case PivotPreset.Right: return new Vector2(1f, 0.5f);
            case PivotPreset.Custom: return customOriginalPivot;
            default: return new Vector2(0.5f, 0.5f);
        }
    }
}