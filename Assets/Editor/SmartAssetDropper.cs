using UnityEngine;
using UnityEditor;
using System.Linq;

[InitializeOnLoad]
public class SmartAssetDropper
{
    static SmartAssetDropper()
    {
        SceneView.duringSceneGui += OnSceneGUI;
    }

    private static void OnSceneGUI(SceneView sceneView)
    {
        Event e = Event.current;

        // 드래그 중이거나 드롭했을 때
        if (e.type == EventType.DragUpdated || e.type == EventType.DragPerform)
        {
            // 컨트롤 키가 눌려있을 때만 개입
            if (e.control)
            {
                // 유니티 기본 로직 차단
                DragAndDrop.visualMode = DragAndDropVisualMode.Copy;

                if (e.type == EventType.DragPerform)
                {
                    // 드래그된 에셋 확보
                    var rawReferences = DragAndDrop.objectReferences;
                    var sprites = rawReferences.OfType<Sprite>().OrderBy(s => s.name).ToList();

                    // Texture2D로 들어온 경우 Sprite로 변환 시도
                    if (sprites.Count == 0)
                    {
                        foreach (var obj in rawReferences)
                        {
                            if (obj is Texture2D tex)
                            {
                                string path = AssetDatabase.GetAssetPath(tex);
                                var assets = AssetDatabase.LoadAllAssetsAtPath(path);
                                sprites.AddRange(assets.OfType<Sprite>());
                            }
                        }
                    }

                    if (sprites.Count > 0)
                    {
                        // 유니티 시스템에 드롭 수락 알림
                        DragAndDrop.AcceptDrag();
                        
                        // 실제 배치 실행
                        PlaceSpritesInLine(sprites, GetMouseWorldPosition(e.mousePosition));
                        
                        // 이벤트 완전 소모
                        e.Use();
                    }
                }
                
                // 업데이트 중에도 이벤트를 소모하여 애니메이션 창 팝업 방지
                if (e.type == EventType.DragUpdated)
                {
                    e.Use();
                }
            }
        }
    }

    private static void PlaceSpritesInLine(System.Collections.Generic.List<Sprite> sprites, Vector3 startPos)
    {
        Undo.IncrementCurrentGroup();
        int groupId = Undo.GetCurrentGroup();
        
        Vector3 currentPos = startPos;
        float spacingMultiplier = 1.0f; // 딱 붙여서 배치

        foreach (var sprite in sprites)
        {
            GameObject go = new GameObject(sprite.name);
            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            
            // 픽셀 퍼 유닛(PPU)에 따른 월드 크기 계산
            float width = sprite.rect.width / sprite.pixelsPerUnit;
            
            // 피벗 위치 보정: 생성되는 위치를 스프라이트의 왼쪽 끝으로 정렬
            // 기본 피벗이 Center(0.5)인 경우를 대비해 보정치를 넣습니다.
            float pivotOffset = (sprite.pivot.x / sprite.rect.width) * width;
            go.transform.position = new Vector3(currentPos.x + pivotOffset, currentPos.y, 0);
            
            currentPos += Vector3.right * (width * spacingMultiplier);

            Undo.RegisterCreatedObjectUndo(go, "Batch Sprite Placement");
        }

        Undo.CollapseUndoOperations(groupId);
        // 배치 직후 씬 뷰 갱신
        SceneView.RepaintAll();
        Debug.Log($"<color=cyan>[TA]</color> {sprites.Count}개의 스프라이트 배치 완료 (Ctrl 배치 모드)");
    }

    private static Vector3 GetMouseWorldPosition(Vector2 mousePos)
    {
        // 씬 뷰 카메라를 통해 마우스 위치를 월드 좌표로 변환
        Ray ray = HandleUtility.GUIPointToWorldRay(mousePos);
        Plane plane = new Plane(Vector3.forward, Vector3.zero); // Z=0 평면
        if (plane.Raycast(ray, out float distance))
        {
            return ray.GetPoint(distance);
        }
        return ray.origin + ray.direction * 10f; // 예외 상황 대응
    }
}