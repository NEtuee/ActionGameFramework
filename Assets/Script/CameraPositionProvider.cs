// CameraPositionProvider.cs (메인 카메라에 부착)
using UnityEngine;

[ExecuteInEditMode]
public class CameraPositionProvider : MonoBehaviour
{
    void LateUpdate()
    {
        // 모든 셰이더가 공유하는 글로벌 변수로 카메라 위치 전달
        // "_CameraWorldPos"라는 Reference를 가진 모든 셰이더가 이 값을 참조합니다.
        Shader.SetGlobalVector("_CameraWorldPos", (Vector2)transform.position);
    }
}