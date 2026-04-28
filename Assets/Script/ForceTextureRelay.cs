using UnityEngine;

[ExecuteInEditMode]
public class ForceTextureRelay : MonoBehaviour
{
    public RenderTexture forceRT;   // 아까 만든 T_WindForceRT를 드래그 앤 드롭
    public Camera forceCamera;      // 현재 이 스크립트가 붙은 카메라 자신을 드래그 앤 드롭

    void Update()
    {
        if (forceRT != null && forceCamera != null)
        {
            Shader.SetGlobalTexture("_GlobalForceTex", forceRT);
            
            float height = forceCamera.orthographicSize * 2f;
            // 카메라의 aspect(가로/세로 비율)를 곱해줘야 실제 가로 월드 폭이 나옵니다.
            float width = height * forceCamera.aspect; 

            // x, y는 카메라의 중심 좌표
            // z, w는 카메라가 비추는 실제 가로, 세로 월드 크기
            Vector4 posInfo = new Vector4(transform.position.x, transform.position.y, width, height);
            
            Shader.SetGlobalVector("_GlobalForcePosInfo", posInfo);
        }
    }
}