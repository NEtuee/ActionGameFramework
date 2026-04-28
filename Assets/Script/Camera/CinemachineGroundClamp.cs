using UnityEngine;
using Unity.Cinemachine;

namespace GameFramework
{
    [ExecuteInEditMode]
    [SaveDuringPlay]
    [AddComponentMenu("")]
    public class CinemachineGroundClamp : CinemachineExtension
    {
        [Range(0f, 2f)]
        public float _dampingTime = 0.3f;

        public EasingType _easingType = EasingType.Linear;

        public float _groundYOffset = 0f;

        [Min(0f)]
        public float _minSegmentWidth = 0f;

        private NavGroundSegment[] _groundSegments;
        private Vector3 _roomPivot;
        private bool _hasData;

        private float _lastRawGroundY;
        private float _transitionOffset;
        private float _transitionElapsed;
        private bool _hasActiveGround;

        public void SetGroundSegments(NavGroundSegment[] segments, Vector3 roomPivot)
        {
            _groundSegments = segments;
            _roomPivot = roomPivot;
            _hasData = segments != null && segments.Length > 0;
        }

        public void ClearGroundSegments()
        {
            _groundSegments = null;
            _hasData = false;
            ResetTransition();
        }

        private void ResetTransition()
        {
            _lastRawGroundY = 0f;
            _transitionOffset = 0f;
            _transitionElapsed = 0f;
            _hasActiveGround = false;
        }

        protected override void PostPipelineStageCallback(
            CinemachineVirtualCameraBase vcam,
            CinemachineCore.Stage stage,
            ref CameraState state,
            float deltaTime)
        {
            if (stage != CinemachineCore.Stage.Finalize)
                return;

            if (!_hasData)
                return;

            Vector3 finalPos = state.GetFinalPosition();
            float pipelineCameraY = finalPos.y;
            float orthoSize = state.Lens.OrthographicSize;

            float charX = GetCharacterX(vcam, finalPos.x);
            float charY = GetCharacterY(vcam, finalPos.y);

            bool foundGround = TryFindBestGroundY(charX, charY, out float rawGroundY);

            float dt = deltaTime >= 0f ? deltaTime : Time.deltaTime;

            if (!foundGround)
            {
                // 지면 없음: 보정 중이었으면 오차를 보간하여 정상 위치로 복귀
                if (_hasActiveGround)
                {
                    float oldRemaining = GetRemainingOffset();
                    float oldClampedBottomY = _lastRawGroundY + _groundYOffset + oldRemaining;
                    float pipelineBottomY = pipelineCameraY - orthoSize;
                    _transitionOffset = Mathf.Max(0f, oldClampedBottomY - pipelineBottomY);
                    _transitionElapsed = 0f;
                    _hasActiveGround = false;
                }

                if (_transitionOffset > 0.001f)
                {
                    _transitionElapsed += dt;
                    float remaining = GetRemainingOffset();
                    if (remaining > 0f)
                    {
                        state.PositionCorrection += new Vector3(0f, remaining, 0f);
                    }
                }
                return;
            }

            if (!_hasActiveGround)
            {
                _lastRawGroundY = rawGroundY;
                _transitionOffset = 0f;
                _transitionElapsed = 0f;
                _hasActiveGround = true;
            }
            else if (Mathf.Abs(rawGroundY - _lastRawGroundY) > 0.001f)
            {
                float oldRemaining = GetRemainingOffset();
                float oldClampedBottomY = _lastRawGroundY + _groundYOffset + oldRemaining;
                float effectiveCameraBottomY = Mathf.Max(pipelineCameraY - orthoSize, oldClampedBottomY);
                float newCameraBottomY = rawGroundY + _groundYOffset;
                _transitionOffset = effectiveCameraBottomY - newCameraBottomY;
                _transitionElapsed = 0f;
                _lastRawGroundY = rawGroundY;
            }

            _transitionElapsed += dt;

            float effectiveGroundY = rawGroundY + GetRemainingOffset();

            float minCameraY = effectiveGroundY + _groundYOffset + orthoSize;
            float correction = minCameraY - pipelineCameraY;

            if(correction > 0f)
                state.PositionCorrection += new Vector3(0f, correction , 0f);
        }

        private float GetRemainingOffset()
        {
            if (_dampingTime <= 0.001f || _transitionElapsed >= _dampingTime)
                return 0f;

            float t = Mathf.Clamp01(_transitionElapsed / _dampingTime);
            t = MathEx.Ease(t, _easingType);
            return _transitionOffset * (1f - t);
        }

        private float GetCharacterX(CinemachineVirtualCameraBase vcam, float fallbackX)
        {
            var cmCam = vcam as CinemachineCamera;
            if (cmCam != null && cmCam.Follow != null)
                return cmCam.Follow.position.x;

            return fallbackX;
        }

        private float GetCharacterY(CinemachineVirtualCameraBase vcam, float fallbackY)
        {
            var cmCam = vcam as CinemachineCamera;
            if (cmCam != null && cmCam.Follow != null)
                return cmCam.Follow.position.y;

            return fallbackY;
        }

        private bool TryFindBestGroundY(float charX, float charY, out float groundY)
        {
            groundY = float.MinValue;
            bool found = false;
            float pivotX = _roomPivot.x;
            float pivotY = _roomPivot.y;

            for (int i = 0; i < _groundSegments.Length; i++)
            {
                ref readonly NavGroundSegment seg = ref _groundSegments[i];

                float worldMinX = seg._minX + pivotX;
                float worldMaxX = seg._maxX + pivotX;

                if (worldMaxX - worldMinX < _minSegmentWidth)
                    continue;

                if (charX < worldMinX || charX > worldMaxX)
                    continue;

                float worldGroundY = seg._y + pivotY;

                if (worldGroundY > charY)
                    continue;

                if (worldGroundY > groundY)
                {
                    groundY = worldGroundY;
                    found = true;
                }
            }

            return found;
        }

        public override void OnTargetObjectWarped(
            CinemachineVirtualCameraBase vcam, Transform target, Vector3 positionDelta)
        {
            base.OnTargetObjectWarped(vcam, target, positionDelta);
            ResetTransition();
        }
    }
}
