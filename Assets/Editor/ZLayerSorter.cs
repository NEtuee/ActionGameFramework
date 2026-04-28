using UnityEngine;
using UnityEditor;

public class Custom2DUtils : EditorWindow
{
    // 1. 좌우 반전 기능 (단축키: Ctrl + H)
    [MenuItem("Tools/2D Utils/Flip Horizontal %h")]
    static void FlipHorizontal()
    {
        foreach (GameObject obj in Selection.gameObjects)
        {
            Undo.RecordObject(obj.transform, "Flip Horizontal");
            Vector3 scale = obj.transform.localScale;
            scale.x *= -1; // X축 스케일 반전
            obj.transform.localScale = scale;
        }
    }

    // 2. Z축 조절 (단축키: Ctrl + Up/Down)
    [MenuItem("Tools/2D Utils/Move Forward (Z -0.1) %UP")]
    static void MoveForward() => AdjustZ(-0.1f);

    [MenuItem("Tools/2D Utils/Move Backward (Z +0.1) %DOWN")]
    static void MoveBackward() => AdjustZ(0.1f);

    static void AdjustZ(float delta)
    {
        foreach (GameObject obj in Selection.gameObjects)
        {
            Undo.RecordObject(obj.transform, "Adjust Z Layer");
            Vector3 pos = obj.transform.position;
            pos.z = Mathf.Round((pos.z + delta) * 10f) / 10f;
            obj.transform.position = pos;
        }
    }
}