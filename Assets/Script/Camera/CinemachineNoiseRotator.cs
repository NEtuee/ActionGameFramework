using UnityEngine;
using Unity.Cinemachine;

[ExecuteInEditMode]
[SaveDuringPlay]
[AddComponentMenu("")] // 컴포넌트 메뉴에서 숨김 (Extensions 버튼으로 추가)
public class CinemachineNoiseRotator : CinemachineExtension
{
    public float _noiseRotationAngle = 0f;

    protected override void PostPipelineStageCallback(CinemachineVirtualCameraBase vcam, CinemachineCore.Stage stage, ref CameraState state, float deltaTime)
    {
        if (stage == CinemachineCore.Stage.Noise)
        {
            if (state.PositionCorrection.sqrMagnitude == 0)
                return;

            Quaternion rotation = Quaternion.Euler(0, 0, _noiseRotationAngle);
            Vector3 rotatedShake = rotation * state.PositionCorrection;
            state.PositionCorrection = rotatedShake;
        }
    }
}