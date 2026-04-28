using UnityEngine;
using Unity.Cinemachine;

namespace GameFramework
{
    public class CameraManager
    {
        private CinemachineBrain _mainCameraBrain;
        private CinemachineCamera _gameCamera;
        private CinemachineBasicMultiChannelPerlin _noiseComponent;
        private CinemachineCameraOffset _offsetComponent;
        private CinemachineNoiseRotator _noiseRotatorComponent;
        private CinemachineConfiner2D _confiner2DComponent;
        private CinemachineGroundClamp _groundClampComponent;

        private bool _zoomPunchActive;
        private bool _zoomPunchUseUnscaledTime = true;
        private float _zoomPunchBaseOrthoSize;
        private float _zoomPunchStrength01;
        private float _zoomPunchInSeconds;
        private float _zoomPunchOutSeconds;
        private float _zoomPunchElapsed;
        private EasingType _zoomPunchInEasing = EasingType.OutQuad;
        private EasingType _zoomPunchOutEasing = EasingType.OutQuad;

        private bool _hasLastFollowTargetPosition;
        private Vector3 _lastFollowTargetPosition;

        public CinemachineCamera GameCamera => _gameCamera;

        public void Initialize()
        {
            if (Camera.main != null)
            {
                _mainCameraBrain = Camera.main.GetComponent<CinemachineBrain>();
                DebugUtill.Assert(_mainCameraBrain != null, "Main Camera does not have CinemachineBrain component.");
            }
            else
            {
                DebugUtill.Assert(false, "Main Camera not found.");
            }

            GameObject gameCameraObj = GameObject.FindGameObjectWithTag("GameCamera");
            if (gameCameraObj != null)
            {
                _gameCamera = gameCameraObj.GetComponent<CinemachineCamera>();
                if (_gameCamera != null)
                {
                    _noiseComponent = _gameCamera.GetComponent<CinemachineBasicMultiChannelPerlin>();
                    _offsetComponent = _gameCamera.GetComponent<CinemachineCameraOffset>();
                    _noiseRotatorComponent = _gameCamera.GetComponent<CinemachineNoiseRotator>();
                    _confiner2DComponent = _gameCamera.GetComponent<CinemachineConfiner2D>();
                    _groundClampComponent = _gameCamera.GetComponent<CinemachineGroundClamp>();
                }
                else
                {
                    DebugUtill.Assert(false, "Object with tag 'GameCamera' does not have CinemachineCamera component.");
                }
            }
            else
            {
                DebugUtill.Assert(false, "GameObject with tag 'GameCamera' not found.");
            }

            _zoomPunchActive = false;
            _zoomPunchElapsed = 0f;
            _zoomPunchStrength01 = 0f;
            _zoomPunchInSeconds = 0f;
            _zoomPunchOutSeconds = 0f;
            _zoomPunchBaseOrthoSize = _gameCamera != null ? _gameCamera.Lens.OrthographicSize : 10f;

            _hasLastFollowTargetPosition = false;
            CacheFollowTargetPosition();
        }

        public void OnUpdateFrame(float deltaTime)
        {
            if (_gameCamera == null)
                return;

            if (_zoomPunchActive)
                UpdateZoomPunch(deltaTime);

            UpdateGroundClamp();

            CacheFollowTargetPosition();
        }

        private void UpdateGroundClamp()
        {
            if (_groundClampComponent == null)
                return;

            WorldMapManager worldMap = GameMaster.Instance._worldMapManager;
            RoomData roomData = worldMap?._currentRoomData;

            if (roomData == null || roomData._navBakeData._groundSegments == null || roomData._navBakeData._groundSegments.Length == 0)
            {
                _groundClampComponent.ClearGroundSegments();
                return;
            }

            _groundClampComponent.SetGroundSegments(roomData._navBakeData._groundSegments, roomData.GetRoomPosition());
        }

        public void ShakeCamera()
        {
            
        }

        public void ZoomPunch(
            float strength01,
            float inSeconds,
            float outSeconds,
            EasingType inEasing = EasingType.OutQuad,
            EasingType outEasing = EasingType.OutQuad,
            bool useUnscaledTime = true)
        {
            if (_gameCamera == null)
                return;

            strength01 = Mathf.Clamp01(strength01);
            inSeconds = Mathf.Max(0f, inSeconds);
            outSeconds = Mathf.Max(0f, outSeconds);

            if (strength01 <= 0f || (inSeconds <= 0f && outSeconds <= 0f))
                return;

            if (_zoomPunchActive)
            {
                if (strength01 <= _zoomPunchStrength01)
                    return;

                ResetZoomPunch();
            }

            _zoomPunchActive = true;
            _zoomPunchUseUnscaledTime = useUnscaledTime;
            _zoomPunchBaseOrthoSize = _gameCamera.Lens.OrthographicSize;
            _zoomPunchStrength01 = strength01;
            _zoomPunchInSeconds = inSeconds;
            _zoomPunchOutSeconds = outSeconds;
            _zoomPunchElapsed = 0f;
            _zoomPunchInEasing = inEasing;
            _zoomPunchOutEasing = outEasing;

            float initialStrengthT = _zoomPunchInSeconds <= 0f ? 1f : 0f;
            ApplyZoomPunch(initialStrengthT);
        }

        private void UpdateZoomPunch(float scaledDeltaTime)
        {
            float dt = _zoomPunchUseUnscaledTime ? Time.unscaledDeltaTime : scaledDeltaTime;
            if (dt <= 0f)
                return;

            _zoomPunchElapsed += dt;

            float inSeconds = _zoomPunchInSeconds;
            float outSeconds = _zoomPunchOutSeconds;
            float total = inSeconds + outSeconds;

            if (total <= 0f)
            {
                ResetZoomPunch();
                return;
            }

            float strengthT;
            if (inSeconds > 0f && _zoomPunchElapsed < inSeconds)
            {
                float t = Mathf.Clamp01(_zoomPunchElapsed / inSeconds);
                strengthT = MathEx.Ease(t, _zoomPunchInEasing);
            }
            else
            {
                float elapsedOut = _zoomPunchElapsed - inSeconds;
                if (outSeconds <= 0f)
                {
                    ResetZoomPunch();
                    return;
                }

                float t = Mathf.Clamp01(elapsedOut / outSeconds);
                strengthT = 1f - MathEx.Ease(t, _zoomPunchOutEasing);
            }

            ApplyZoomPunch(strengthT);

            if (_zoomPunchElapsed >= total)
                ResetZoomPunch();
        }

        private void ApplyZoomPunch(float strengthT)
        {
            strengthT = Mathf.Clamp01(strengthT);
            float multiplier = 1f - (_zoomPunchStrength01 * strengthT);
            multiplier = Mathf.Max(0.01f, multiplier);

            _gameCamera.Lens.OrthographicSize = Mathf.Max(0.01f, _zoomPunchBaseOrthoSize * multiplier);
        }

        private void ResetZoomPunch()
        {
            _zoomPunchActive = false;
            _gameCamera.Lens.OrthographicSize = _zoomPunchBaseOrthoSize;
        }

        public void SetNoiseRotation(float angle)
        {
            _noiseRotatorComponent._noiseRotationAngle = angle;
        }

        public void SetFollowTarget(Transform target)
        {
            _gameCamera.Follow = target;
            _hasLastFollowTargetPosition = false;
            CacheFollowTargetPosition();
        }

        public void SetCameraOffset(Vector3 offset)
        {
            if (_offsetComponent != null)
            {
                _offsetComponent.Offset = offset;
            }
            else
            {
                // If CinemachineCameraOffset is missing, try adding it or warn
                DebugUtill.Assert(false, "CinemachineCameraOffset component is missing on GameCamera.");
            }
        }

        public void SetCameraPosition(Vector3 position)
        {
            if (_gameCamera != null)
            {
                position.z = _gameCamera.transform.position.z;

                Vector3 followDelta = Vector3.zero;
                bool hasFollowDelta = false;
                Transform followTarget = _gameCamera.Follow;
                if (followTarget != null && _hasLastFollowTargetPosition)
                {
                    followDelta = followTarget.position - _lastFollowTargetPosition;
                    hasFollowDelta = followDelta.sqrMagnitude > 0.000001f;
                }

                if (hasFollowDelta)
                    _gameCamera.OnTargetObjectWarped(followTarget, followDelta);
                
                _gameCamera.PreviousStateIsValid = false;
                _gameCamera.ForceCameraPosition(position, _gameCamera.transform.rotation);

                CacheFollowTargetPosition();
            }
        }

        public void IgnoreCameraMovementOnce()
        {
            _gameCamera.PreviousStateIsValid = false;
        }

        private void CacheFollowTargetPosition()
        {
            if (_gameCamera == null || _gameCamera.Follow == null)
            {
                _hasLastFollowTargetPosition = false;
                return;
            }

            _lastFollowTargetPosition = _gameCamera.Follow.position;
            _hasLastFollowTargetPosition = true;
        }

        public Vector3 GetCameraPosition()
        {
            if (_gameCamera != null)
                return _gameCamera.transform.position;

            return Vector3.zero;
        }

        public void SetCameraBoundCollider(Collider2D collider)
        {
            if (_confiner2DComponent != null)
                _confiner2DComponent.BoundingShape2D = collider;
        }
    }
}
