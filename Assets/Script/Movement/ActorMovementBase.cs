using System;
using Unity.VisualScripting;
using UnityEngine;

namespace GameFramework
{
    public enum ActorMovementType
    {
        None,
        FrameMove,
        RootMotion,
        RopeSwing,
        WallUp,
        Track,
    }

    public enum ActorMovementMoveType
    {
        Velocity,
        Teleport,
    }

    public enum FrameMovementMode
    {
        Normal,
        WallStick,
        AIPath,
        GraphLemniscate,
        SurfaceWalk,
    }

    [Serializable]
    public abstract class MovementInputBase
    {
        public abstract ActorMovementType GetMovementType();
        public ActorMoveInputType _moveInputType = ActorMoveInputType.Direction;
    }

    [Serializable]
    public class FrameMovementInput : MovementInputBase
    {
        public override ActorMovementType GetMovementType() => ActorMovementType.FrameMove;
        public FrameMovementMode _mode = FrameMovementMode.Normal;
        public EasingType _accEasingType = EasingType.Linear;
        public CustomFloat _targetSpeedRate = new CustomFloat(0.0f);
        public CustomFloat _accTime = new CustomFloat(0.0f);
        public CustomFloat _accSpeed = new CustomFloat(0.0f);
        public CustomFloat _friction = new CustomFloat(0.0f);
        public CustomFloat _startSpeed = new CustomFloat(-1f);
        public CustomFloat _ySpeed = new CustomFloat(0f);
        public CustomFloat _yStartSpeed = new CustomFloat(float.MaxValue);
        public CustomFloat _yAccSpeed = new CustomFloat(0f);

        public bool _ignoreGravity = false;
        public Vector2 _graphCenterOffset = Vector2.zero;
        public CustomFloat _graphScale = new CustomFloat(1f);
        public CustomFloat _graphLookAheadDistance = new CustomFloat(0.5f);
    }

    [Serializable]
    public class RootMotionMovementInput : MovementInputBase
    {
        public override ActorMovementType GetMovementType() => ActorMovementType.RootMotion;
        public string _rootBoneName = "rootmotion";
        public bool _usePositionX = true;
        public bool _usePositionY = false;
        public CustomFloat _scaleX = new CustomFloat(1f);
        public CustomFloat _scaleY = new CustomFloat(1f);
    }

    [Serializable]
    public class RopeSwingMovementInput : MovementInputBase
    {
        public override ActorMovementType GetMovementType() => ActorMovementType.RopeSwing;
        public CustomFloat _swingForce = new CustomFloat(0.0f);
        public CustomFloat _maxSpeedOnInput = new CustomFloat(0.0f);
        public CustomFloat _ropeLengthAdjustSpeed = new CustomFloat(0.0f);
        public CustomFloat _detachTensionThreshold = new CustomFloat(0.0f);
    }

    [Serializable]
    public class TrackMovementInput : MovementInputBase
    {
        public override ActorMovementType GetMovementType() => ActorMovementType.Track;
        public CustomFloat _speed = new CustomFloat(0f);
        public bool _stopOnPoint = false;
    }

    public enum WallUpPhase
    {
        Start,
        End,
    }

    [Serializable]
    public class WallUpMovementInput : MovementInputBase
    {
        public override ActorMovementType GetMovementType() => ActorMovementType.WallUp;
        public WallUpPhase _phase = WallUpPhase.Start;
    }

    public abstract class ActorMovementBase
    {
        public abstract ActorMovementType GetMovementType();

        public virtual ActorMovementMoveType GetMoveType() => ActorMovementMoveType.Velocity;
        public virtual bool TryGetTeleportPosition(out Vector3 position)
        {
            position = Vector3.zero;
            return false;
        }

        public virtual bool TryGetRotation(out float rotationDeg)
        {
            rotationDeg = 0f;
            return false;
        }

        public virtual bool TryGetAngularVelocity(out float angularVelocityDeg)
        {
            angularVelocityDeg = 0f;
            return false;
        }

        public Vector2 _velocity { get; protected set; } = Vector2.zero;
        protected ActorBase _actor { get; private set; } = null;
        protected CharacterActorComponent _characterActorComponent { get; private set; } = null;
        protected GimmickActorComponent _gimmickActorComponent { get; private set; } = null;
        protected MovementInputBase _movementInput = null;

        public virtual void OnMovementCreated(ActorBase actor)
        {
            _actor = actor;
            _characterActorComponent = actor.GetActorComponent<CharacterActorComponent>();
            _gimmickActorComponent = actor.GetActorComponent<GimmickActorComponent>();
        }

        public virtual void SetMovementInput(MovementInputBase movementInput)
        {
            if (movementInput == null || movementInput.GetMovementType() != GetMovementType())
            {
                DebugUtill.Assert(false, $"무브먼트 인풋 타입 불일치!! [MovementType: {GetMovementType()}]");
                return;
            }

            _movementInput = movementInput;
        }

        public abstract void Initialize();
        public abstract void OnUpdateMovement(float deltaTime);
        public abstract void OnMovementEnd();
        public virtual void OnTeleport(Vector3 position) { }
        public virtual void SustainVelocity(Vector2 velocity, ActorMovementType prevMovementType)
        {
            _velocity = velocity;
        }
        
        public virtual void ApplyPhysicsResult(float blockRate, float yAxisBlockRate, bool collided, Vector2 collisionNormal) { }
        public virtual bool WantsEndOverride() => false;
        public virtual void AddVelocity(Vector2 velocity) { }
        public virtual void SetVelocity(Vector2 velocity) { }
        public virtual bool IsWallAttachedMovement() { return false; }

        protected Vector2 GetMoveDirection(bool includeVerticalAxisForInput = false)
        {
            if(_movementInput == null)
                return Vector2.zero;

            ActorMoveInputType inputType = _movementInput._moveInputType;

            if(inputType == ActorMoveInputType.Input && _actor._effectiveControlType == ActorControlType.None)
                inputType = ActorMoveInputType.Direction;

            switch(inputType)
            {
                case ActorMoveInputType.Direction:
                {
                    return _actor._direction;
                }
                case ActorMoveInputType.CounterDirection:
                {
                    return -_actor._direction;
                }
                case ActorMoveInputType.Input:
                {
                    InputActorComponent inputComponent = _actor.GetActorComponent<InputActorComponent>();
                    Vector2 inputAxis = _actor._direction;
                    if(inputComponent != null)
                    {
                        inputAxis = inputComponent.GetInputAxis();
                    }

                    return new Vector2(inputAxis.x, includeVerticalAxisForInput ? inputAxis.y : 0f).normalized;
                }
                default:
                    DebugUtill.Assert(false, $"알수없는 무브 인풋 타입!! [Type: {inputType}]");
                    return Vector2.zero;
            }
        }
    }

    public class RootMotionActorMovement : ActorMovementBase
    {
        public override ActorMovementType GetMovementType() => ActorMovementType.RootMotion;

        public override void Initialize()
        {
            _velocity = Vector2.zero;
        }

        public override void OnUpdateMovement(float deltaTime)
        {
            _velocity = Vector2.zero;

            if (deltaTime <= 0f)
                return;

            RootMotionMovementInput input = _movementInput as RootMotionMovementInput;
            if (input == null)
                return;

            if (_characterActorComponent == null)
                return;

            if (_characterActorComponent.TryGetSpineRootMotionVelocity(input, deltaTime, out Vector2 rootMotionVelocity) == false)
                return;

            _velocity = rootMotionVelocity;
        }

        public override void OnMovementEnd()
        {
            _velocity = Vector2.zero;
        }

        public override void SustainVelocity(Vector2 velocity, ActorMovementType prevMovementType)
        {
            _velocity = Vector2.zero;
        }
    }

    public class FrameActorMovement : ActorMovementBase
    {
        public override ActorMovementType GetMovementType() => ActorMovementType.FrameMove;

        public bool _isMaxSpeed { get { return _targetSpeed.sqrMagnitude <= _velocity.sqrMagnitude; } }

        private Vector2 _currentVelocity;
        private Vector2 _currentAirPhysicsVelocity;
        private Vector2 _externalVelocity;
        //private float _airExternalFriction = 0f;

        private Vector2 _targetSpeed = Vector2.zero;
        private float _elapsedTime = 0.0f;
        private Vector2 _startSpeed = Vector2.zero;
        
        private float _physicsBlockRate = 0.0f;
        private float _yAxisPhysicsBlockRate = 0.0f;

        private bool _prevOnGround = true;
        private float _prevGroundFriction = 0f;
        private Vector2 _lastGroundVelocity = Vector2.zero;

        private bool _wasYSpeedActive = false;

        private bool _hasWallStickPosition = false;
        private Vector3 _wallStickPosition = Vector3.zero;
        private Vector2 _graphCenterPosition = Vector2.zero;
        private float _graphParameter = 0f;
        private bool _graphInitialized = false;
        private Vector2 _surfaceUpDirection = Vector2.up;
        private float _surfaceRotationDeg = 0f;
        private Vector2 _pendingSurfaceNormal = Vector2.zero;
        private bool _hasPendingSurfaceNormal = false;
        private float _surfaceTangentSign = 1f;

        private const float kEpsilon = 0.0001f;
        private const float kEpsilonSqr = 0.00000001f;
        private const float kGraphFullTurn = Mathf.PI * 2f;
        private const int kGraphClosestSampleCount = 96;
        private const float kSurfaceProbeDistance = 0.05f;
        private const float kSurfaceProbeExtraDistance = 0.02f;
        private const float kPredictedSurfaceContinuationThreshold = 0.5f;

        public override void Initialize()
        {
            _startSpeed = Vector2.zero;
            _velocity = Vector2.zero;
            _targetSpeed = Vector2.zero;
            _elapsedTime = 0.0f;
            _physicsBlockRate = 0.0f;
            _yAxisPhysicsBlockRate = 0.0f;
            _currentAirPhysicsVelocity = Vector2.zero;
            _currentVelocity = Vector2.zero;
            _externalVelocity = Vector2.zero;

            _wasYSpeedActive = false;
            _hasWallStickPosition = false;
            _wallStickPosition = Vector3.zero;
            ResetGraphState();
            ResetSurfaceState();

            if (_actor._actorType != ActorType.Gimmick && _characterActorComponent != null)
            {
                _prevOnGround = _characterActorComponent._onGround;
                _prevGroundFriction = _characterActorComponent._characterPhysicsController._groundFriction;
            }
            else
            {
                _prevOnGround = true;
                _prevGroundFriction = 1f;
            }
            _lastGroundVelocity = Vector2.zero;
        }

        public override void SetMovementInput(MovementInputBase movementInput)
        {
            FrameMovementInput prevInput = _movementInput as FrameMovementInput;
            FrameMovementInput nextInput = movementInput as FrameMovementInput;
            bool preserveGraphState = ShouldPreserveGraphState(prevInput, nextInput);
            bool preserveSurfaceState = ShouldPreserveSurfaceState(prevInput, nextInput);

            base.SetMovementInput(movementInput);
            _startSpeed = _currentVelocity;
            _elapsedTime = 0.0f;

            if (preserveGraphState)
            {
                ApplyGraphInputDelta(prevInput, nextInput);
                return;
            }

            ResetGraphState();

            if (preserveSurfaceState == false)
                ResetSurfaceState();
        }

        public override void SustainVelocity(Vector2 velocity, ActorMovementType prevMovementType)
        {
            FrameMovementInput frameMovementInput = _movementInput as FrameMovementInput;
            if (frameMovementInput == null)
                return;

            if (frameMovementInput._mode == FrameMovementMode.SurfaceWalk)
            {
                SustainSurfaceVelocity(velocity, prevMovementType, frameMovementInput);
                return;
            }

            float startSpeed = frameMovementInput._startSpeed.Resolve(_actor);
            float yStartSpeed = frameMovementInput._yStartSpeed.Resolve(_actor);
            float friction = frameMovementInput._friction.Resolve(_actor);

            if(prevMovementType != ActorMovementType.FrameMove)
                _currentAirPhysicsVelocity = velocity;

            if(startSpeed >= 0f)
                _currentVelocity = _actor._direction * startSpeed;

            if(yStartSpeed != float.MaxValue)
            {
                _currentVelocity.y = yStartSpeed;
                _currentAirPhysicsVelocity.y = 0f;
            }
            
            if(friction != 0f)
            {
                _currentVelocity += _currentAirPhysicsVelocity;
                _currentAirPhysicsVelocity = Vector2.zero;
            }

            _startSpeed = _currentVelocity;
        }

        public override void OnUpdateMovement(float deltaTime)
        {
            FrameMovementInput input = _movementInput as FrameMovementInput;
            if (input == null)
            {
                _velocity = Vector2.zero;
                _wasYSpeedActive = false;
                return;
            }

            if (input._mode == FrameMovementMode.AIPath)
            {
                UpdateAiPathMovement(deltaTime);
                return;
            }

            if (input._mode == FrameMovementMode.GraphLemniscate)
            {
                UpdateGraphLemniscateMovement(input, deltaTime);
                return;
            }

            if (input._mode == FrameMovementMode.SurfaceWalk)
            {
                UpdateSurfaceMovement(input, deltaTime);
                return;
            }

            if (input._mode == FrameMovementMode.WallStick)
            {
                ApplyBlockRates(ref _currentVelocity, ref _currentAirPhysicsVelocity);
                UpdateWallStickPosition();

                float startY = _currentVelocity.y;
                float finalY = CalculateControlledYVelocity(startY, input, deltaTime);
                float targetX = _actor._transform.position.x;
                if (_hasWallStickPosition)
                    targetX = _wallStickPosition.x;

                Vector2 moveDirection = GetMoveDirection();

                float currentX = _actor._transform.position.x;
                float xVelocity = (deltaTime > 0f ? (targetX - currentX) / deltaTime : 0f);

                _currentVelocity = new Vector2(xVelocity, finalY);
                _currentAirPhysicsVelocity = Vector2.zero;
                _velocity = _currentVelocity;

                _wasYSpeedActive = (input._ySpeed.Resolve(_actor) != 0f);
                return;
            }

            ApplyBlockRates(ref _currentVelocity, ref _currentAirPhysicsVelocity);

            bool isYSpeedActive = (input._ySpeed.Resolve(_actor) != 0f);
            if(isYSpeedActive == false && _wasYSpeedActive)
                _currentAirPhysicsVelocity.y = _currentVelocity.y;

            if (_actor._actorType == ActorType.Gimmick || _characterActorComponent == null)
            {
                UpdateNonPhysicsMovement(input, deltaTime);
                _wasYSpeedActive = isYSpeedActive;
                return;
            }

            CharacterPhysicsController controller = _characterActorComponent._characterPhysicsController;
            bool onGround = _characterActorComponent._onGround;

            // 1. 공중/지상 상태 변화 체크 및 AirPhysics 초기화
            UpdateGroundState(onGround);

            // 2. 수평 이동 목표 속도 계산
            CalculateTargetSpeed(input);
            
            // 3. Air Sliding 체크 (공중에서 관성 유지 여부)
            bool hasAirSlidingX = CheckAirSlidingX(onGround);
            if (hasAirSlidingX)
                _targetSpeed.x = 0f; // 슬라이딩 중엔 입력에 의한 가속 차단

            // 4. 수평 속도 갱신 (마찰, 가속 등)
            UpdateVelocityLogic(input, deltaTime);

            // 5. Physics 보정 (Intent로 반대 방향 Physics 상쇄)
            if (!hasAirSlidingX)
                CompensateOpposingPhysics();

            // 6. 수직 속도 처리 (Gravity 또는 YSpeed 제어)
            UpdateVerticalVelocity(input, deltaTime, onGround, ref _currentVelocity, ref _currentAirPhysicsVelocity);

            // 7. 최종 Velocity 결정 (지상 마찰 적용 또는 공중 Clamp 처리는 이곳에서 통합)
            ResolveFinalVelocity(input, deltaTime, onGround, hasAirSlidingX, controller._groundFriction);

            _prevOnGround = onGround;
            _prevGroundFriction = controller._groundFriction;
            _wasYSpeedActive = isYSpeedActive;
        }

        private void UpdateNonPhysicsMovement(FrameMovementInput input, float deltaTime)
        {
            CalculateTargetSpeed(input);
            UpdateVelocityLogic(input, deltaTime);
            
            if (input._ySpeed.Resolve(_actor) != 0f)
            {
                float startY = _currentVelocity.y; 
                float finalY = CalculateControlledYVelocity(startY, input, deltaTime);
                _currentVelocity.y = finalY;
            }

            _velocity = ResolveAnimationAdjustedControlVelocity(input, _currentVelocity);
        }

        private void ApplyBlockRates(ref Vector2 velocity, ref Vector2 airPhysicsVelocity)
        {
            if (_physicsBlockRate > 0f)
            {
                float factor = 1f - _physicsBlockRate;
                velocity.x *= factor;
                airPhysicsVelocity.x *= factor;
                _externalVelocity.x *= factor;
                
                _startSpeed = velocity;
                _elapsedTime = 0f;
                _physicsBlockRate = 0f;
            }

            if (_yAxisPhysicsBlockRate > 0f)
            {
                float factor = 1f - _yAxisPhysicsBlockRate;
                velocity.y *= factor;
                airPhysicsVelocity.y *= factor;
                _externalVelocity.y *= factor;
                _yAxisPhysicsBlockRate = 0f;
            }
        }

        private void UpdateGroundState(bool onGround)
        {
            bool landedThisFrame = (!_prevOnGround && onGround);
            if (landedThisFrame)
                _currentAirPhysicsVelocity = Vector2.zero;

            if (_prevOnGround && !onGround && _prevGroundFriction < 0.999f)
            {
                if (Mathf.Abs(_lastGroundVelocity.x) > kEpsilon)
                    _currentAirPhysicsVelocity.x = _lastGroundVelocity.x;
            }
        }

        private void UpdateSurfaceMovement(FrameMovementInput input, float deltaTime)
        {
            if (_actor._actorType == ActorType.Gimmick || _characterActorComponent == null)
            {
                UpdateNonPhysicsMovement(input, deltaTime);
                return;
            }

            CharacterPhysicsController controller = _characterActorComponent._characterPhysicsController;
            if (controller == null)
            {
                _velocity = Vector2.zero;
                return;
            }

            bool onGround = _characterActorComponent._onGround;
            Vector2 previewUpDirection = GetSurfaceUpDirection();
            Vector2 previewRightDirection = GetSurfaceRightDirection(previewUpDirection);
            float moveSpeed = ResolveMoveSpeed(input);
            float previewMoveInputScalar = ResolveSurfaceMoveInputScalar(previewRightDirection);
            float previewTargetTangentSpeed = moveSpeed * previewMoveInputScalar;

            bool hasSurfaceReference = HasSurfaceReference(onGround);
            if (hasSurfaceReference)
                SyncSurfaceOrientation(controller, onGround, previewTargetTangentSpeed, deltaTime);
            else
                SetSurfaceOrientation(Vector2.up, controller);

            Vector2 upDirection = GetSurfaceUpDirection();
            Vector2 rightDirection = GetSurfaceRightDirection(upDirection);

            ApplySurfaceBlockRates(upDirection, rightDirection);
            UpdateSurfaceGroundState(onGround, rightDirection);

            float moveInputScalar = ResolveSurfaceMoveInputScalar(rightDirection);
            if (Mathf.Abs(moveInputScalar) > kEpsilon)
                _surfaceTangentSign = Mathf.Sign(moveInputScalar);

            float targetTangentSpeed = moveSpeed * moveInputScalar;

            float currentTangentSpeed = Vector2.Dot(_currentVelocity, rightDirection);
            float currentNormalSpeed = Vector2.Dot(_currentVelocity, upDirection);
            float airTangentSpeed = Vector2.Dot(_currentAirPhysicsVelocity, rightDirection);
            float airNormalSpeed = Vector2.Dot(_currentAirPhysicsVelocity, upDirection);

            if (ShouldBlockSurfaceGapMove(controller, onGround, rightDirection, targetTangentSpeed, deltaTime))
            {
                targetTangentSpeed = 0f;

                if (Mathf.Abs(currentTangentSpeed) > kEpsilon && Mathf.Sign(currentTangentSpeed) == Mathf.Sign(moveInputScalar))
                    currentTangentSpeed = 0f;

                if (Mathf.Abs(airTangentSpeed) > kEpsilon && Mathf.Sign(airTangentSpeed) == Mathf.Sign(moveInputScalar))
                    airTangentSpeed = 0f;
            }

            currentTangentSpeed = UpdateSurfaceTangentSpeed(currentTangentSpeed, targetTangentSpeed, input, deltaTime, rightDirection);

            bool isNormalControlActive = input._ySpeed.Resolve(_actor) != 0f;
            if (isNormalControlActive)
            {
                currentNormalSpeed = CalculateControlledYVelocity(currentNormalSpeed, input, deltaTime);
                airNormalSpeed = 0f;
            }
            else if (onGround)
            {
                currentNormalSpeed = 0f;
                airNormalSpeed = 0f;
            }
            else if (input._ignoreGravity == false)
            {
                airNormalSpeed += GlobalVariables.Instance.gv_Gravity * deltaTime;
                if (airNormalSpeed < GlobalVariables.Instance.gv_MaxGravitySpeed)
                    airNormalSpeed = GlobalVariables.Instance.gv_MaxGravitySpeed;
            }
            else
            {
                airNormalSpeed = 0f;
            }

            _currentVelocity = (rightDirection * currentTangentSpeed) + (upDirection * currentNormalSpeed);
            _currentAirPhysicsVelocity = (rightDirection * airTangentSpeed) + (upDirection * airNormalSpeed);

            Vector2 adjustedControlVelocity = ResolveSurfaceAdjustedControlVelocity(_currentVelocity, rightDirection, upDirection);
            Vector2 targetVelocity = adjustedControlVelocity + _currentAirPhysicsVelocity;
            ApplyExternalVelocity(ref targetVelocity, deltaTime, onGround, controller._groundFriction);

            float resolvedTangentSpeed = Vector2.Dot(targetVelocity, rightDirection);
            float resolvedNormalSpeed = Vector2.Dot(targetVelocity, upDirection);
            if (onGround)
            {
                if (controller._groundFriction < 0.999f)
                {
                    float t = 1f - Mathf.Pow(1f - controller._groundFriction, deltaTime * 30f);
                    float prevTangentSpeed = Vector2.Dot(_velocity, rightDirection);
                    resolvedTangentSpeed = Mathf.Lerp(prevTangentSpeed, resolvedTangentSpeed, t);
                }

                _velocity = (rightDirection * resolvedTangentSpeed) + (upDirection * resolvedNormalSpeed);
                _lastGroundVelocity = _velocity;
            }
            else
            {
                _velocity = targetVelocity;
            }

            controller.SetBodyUpDirection(upDirection);

            _prevOnGround = onGround;
            _prevGroundFriction = controller._groundFriction;
            _wasYSpeedActive = isNormalControlActive;
        }

        private void ApplySurfaceBlockRates(Vector2 upDirection, Vector2 rightDirection)
        {
            if (_physicsBlockRate > 0f)
            {
                float factor = 1f - _physicsBlockRate;
                ScaleVectorOnAxis(ref _currentVelocity, rightDirection, factor);
                ScaleVectorOnAxis(ref _currentAirPhysicsVelocity, rightDirection, factor);
                ScaleVectorOnAxis(ref _externalVelocity, rightDirection, factor);

                _startSpeed = _currentVelocity;
                _elapsedTime = 0f;
                _physicsBlockRate = 0f;
            }

            if (_yAxisPhysicsBlockRate > 0f)
            {
                float factor = 1f - _yAxisPhysicsBlockRate;
                ScaleVectorOnAxis(ref _currentVelocity, upDirection, factor);
                ScaleVectorOnAxis(ref _currentAirPhysicsVelocity, upDirection, factor);
                ScaleVectorOnAxis(ref _externalVelocity, upDirection, factor);
                _yAxisPhysicsBlockRate = 0f;
            }
        }

        private void UpdateSurfaceGroundState(bool onGround, Vector2 rightDirection)
        {
            bool landedThisFrame = (!_prevOnGround && onGround);
            if (landedThisFrame)
                _currentAirPhysicsVelocity = Vector2.zero;

            if (_prevOnGround == false || onGround)
                return;

            if (_prevGroundFriction >= 0.999f)
                return;

            float tangentSpeed = Vector2.Dot(_lastGroundVelocity, rightDirection);
            if (Mathf.Abs(tangentSpeed) <= kEpsilon)
                return;

            _currentAirPhysicsVelocity = rightDirection * tangentSpeed;
        }

        private float UpdateSurfaceTangentSpeed(float currentSpeed, float targetSpeed, FrameMovementInput input, float deltaTime, Vector2 rightDirection)
        {
            if (Mathf.Abs(targetSpeed - currentSpeed) <= kEpsilon)
                return currentSpeed;

            float friction = input._friction.Resolve(_actor);
            if (Mathf.Abs(targetSpeed) <= kEpsilon && friction != 0f)
                return Mathf.MoveTowards(currentSpeed, 0f, friction * deltaTime);

            float accTime = input._accTime.Resolve(_actor);
            float accSpeed = input._accSpeed.Resolve(_actor);
            if (accTime > 0f)
            {
                if (_elapsedTime < accTime)
                    _elapsedTime = Mathf.Clamp(_elapsedTime + deltaTime, 0f, accTime);

                float startTangentSpeed = Vector2.Dot(_startSpeed, rightDirection);
                float t = MathEx.Ease(_elapsedTime / accTime, input._accEasingType);
                return Mathf.Lerp(startTangentSpeed, targetSpeed, t);
            }

            if (accSpeed != 0f)
                return Mathf.MoveTowards(currentSpeed, targetSpeed, accSpeed * deltaTime);

            return targetSpeed;
        }

        private float ResolveSurfaceMoveInputScalar(Vector2 rightDirection)
        {
            if (_movementInput == null || _actor == null)
                return 0f;

            ActorMoveInputType inputType = _movementInput._moveInputType;
            if (inputType == ActorMoveInputType.Input && _actor._effectiveControlType == ActorControlType.None)
                inputType = ActorMoveInputType.Direction;

            switch (inputType)
            {
                case ActorMoveInputType.Direction:
                    return ResolveSurfaceDirectionScalar(_actor._direction, rightDirection);
                case ActorMoveInputType.CounterDirection:
                    return -ResolveSurfaceDirectionScalar(_actor._direction, rightDirection);
                case ActorMoveInputType.Input:
                    {
                        InputActorComponent inputComponent = _actor.GetActorComponent<InputActorComponent>();
                        float horizontalInput = inputComponent != null ? inputComponent.GetInputAxis().x : 0f;
                        if (Mathf.Abs(horizontalInput) <= kEpsilon)
                            return 0f;

                        return Mathf.Clamp(horizontalInput, -1f, 1f);
                    }
                default:
                    DebugUtill.Assert(false, $"알수없는 무브 인풋 타입!! [Type: {inputType}]");
                    return 0f;
            }
        }

        private float ResolveSurfaceDirectionScalar(Vector2 direction, Vector2 rightDirection)
        {
            if (direction.sqrMagnitude <= kEpsilonSqr)
                return _surfaceTangentSign;

            float directionDot = Vector2.Dot(direction.normalized, rightDirection);
            if (Mathf.Abs(directionDot) <= 0.01f)
                return _surfaceTangentSign;

            return Mathf.Sign(directionDot);
        }

        private bool HasSurfaceReference(bool onGround)
        {
            return onGround || _hasPendingSurfaceNormal;
        }

        private bool ShouldBlockSurfaceGapMove(CharacterPhysicsController controller, bool onGround, Vector2 rightDirection, float targetTangentSpeed, float deltaTime)
        {
            if (controller == null || onGround == false)
                return false;

            if (Mathf.Abs(targetTangentSpeed) <= kEpsilon || deltaTime <= 0f)
                return false;

            float moveDistance = Mathf.Abs(targetTangentSpeed) * deltaTime;
            if (moveDistance <= kEpsilon)
                return false;

            Vector2 moveDirection = rightDirection * Mathf.Sign(targetTangentSpeed);
            float groundProbeDistance = Mathf.Max(kSurfaceProbeDistance, controller.SkinWidth + kSurfaceProbeExtraDistance);
            Vector3 predictedPosition = _actor._transform.position + (Vector3)(moveDirection * moveDistance);

            if (controller.CheckGround(predictedPosition, groundProbeDistance, out Collider2D _, out float _, out Vector3 _))
                return false;

            float forwardProbeDistance = moveDistance + controller.SkinWidth + kSurfaceProbeExtraDistance;
            if (controller.TryGetSurfaceHit(_actor._transform.position, moveDirection, forwardProbeDistance, out RaycastHit2D surfaceHit))
                return surfaceHit.normal.sqrMagnitude <= kEpsilonSqr;

            return true;
        }

        private void SyncSurfaceOrientation(CharacterPhysicsController controller, bool onGround, float targetTangentSpeed, float deltaTime)
        {
            if (_hasPendingSurfaceNormal)
            {
                ApplySurfaceNormal(_pendingSurfaceNormal, controller);
                _hasPendingSurfaceNormal = false;
                return;
            }

            if (TryGetPredictedSurfaceNormal(controller, onGround, targetTangentSpeed, deltaTime, out Vector2 predictedSurfaceNormal))
            {
                ApplySurfaceNormal(predictedSurfaceNormal, controller);
                return;
            }

            if (onGround && controller._groundNormal.sqrMagnitude > kEpsilonSqr)
            {
                Vector2 groundNormal = controller._groundNormal.normalized;
                if (Vector2.Dot(groundNormal, GetSurfaceUpDirection()) < 0.999f)
                    ReorientSurfaceVectors(groundNormal);

                SetSurfaceOrientation(groundNormal, controller);
                return;
            }

            SetSurfaceOrientation(GetSurfaceUpDirection(), controller);
        }

        private bool TryGetPredictedSurfaceNormal(CharacterPhysicsController controller, bool onGround, float targetTangentSpeed, float deltaTime, out Vector2 surfaceNormal)
        {
            surfaceNormal = Vector2.zero;

            if (controller == null || onGround == false)
                return false;

            if (Mathf.Abs(targetTangentSpeed) <= kEpsilon || deltaTime <= 0f)
                return false;

            float moveDistance = Mathf.Abs(targetTangentSpeed) * deltaTime;
            if (moveDistance <= kEpsilon)
                return false;

            Vector2 currentUpDirection = GetSurfaceUpDirection();
            Vector2 currentRightDirection = GetSurfaceRightDirection(currentUpDirection);
            Vector2 moveDirection = currentRightDirection * Mathf.Sign(targetTangentSpeed);
            float groundProbeDistance = Mathf.Max(kSurfaceProbeDistance, controller.SkinWidth + kSurfaceProbeExtraDistance);
            Vector3 predictedPosition = _actor._transform.position + (Vector3)(moveDirection * moveDistance);

            if (controller.CheckGround(predictedPosition, groundProbeDistance, out Collider2D _, out float _, out Vector3 predictedGroundNormal) == false)
                return false;

            if (((Vector2)predictedGroundNormal).sqrMagnitude <= kEpsilonSqr)
                return false;

            surfaceNormal = ((Vector2)predictedGroundNormal).normalized;
            if (Vector2.Dot(surfaceNormal, currentUpDirection) >= 0.999f)
                return false;

            Vector2 predictedRightDirection = GetSurfaceRightDirection(surfaceNormal);
            float continuationAlignment = Mathf.Abs(Vector2.Dot(moveDirection, predictedRightDirection));
            float supportFacing = Vector2.Dot(surfaceNormal, -moveDirection);

            if (continuationAlignment < kPredictedSurfaceContinuationThreshold)
                return false;

            return supportFacing > kEpsilon;
        }

        private void ApplySurfaceNormal(Vector2 surfaceNormal, CharacterPhysicsController controller)
        {
            if (surfaceNormal.sqrMagnitude <= kEpsilonSqr)
                return;

            surfaceNormal.Normalize();
            ReorientSurfaceVectors(surfaceNormal);
            SetSurfaceOrientation(surfaceNormal, controller, true);
        }

        private void ReorientSurfaceVectors(Vector2 newUpDirection)
        {
            Vector2 oldUpDirection = GetSurfaceUpDirection();
            Vector2 oldRightDirection = GetSurfaceRightDirection(oldUpDirection);
            Vector2 normalizedNewUp = newUpDirection.normalized;
            Vector2 newRightDirection = GetSurfaceRightDirection(normalizedNewUp);

            _currentVelocity = ReprojectVector(_currentVelocity, oldRightDirection, oldUpDirection, newRightDirection, normalizedNewUp);
            _currentAirPhysicsVelocity = ReprojectVector(_currentAirPhysicsVelocity, oldRightDirection, oldUpDirection, newRightDirection, normalizedNewUp);
            _startSpeed = ReprojectVector(_startSpeed, oldRightDirection, oldUpDirection, newRightDirection, normalizedNewUp);
            _targetSpeed = ReprojectVector(_targetSpeed, oldRightDirection, oldUpDirection, newRightDirection, normalizedNewUp);

            float tangentSpeed = Vector2.Dot(_currentVelocity, newRightDirection);
            if (Mathf.Abs(tangentSpeed) > kEpsilon)
                _surfaceTangentSign = Mathf.Sign(tangentSpeed);

            _elapsedTime = 0f;
        }

        private Vector2 ReprojectVector(Vector2 vector, Vector2 oldRightDirection, Vector2 oldUpDirection, Vector2 newRightDirection, Vector2 newUpDirection)
        {
            float tangentComponent = Vector2.Dot(vector, oldRightDirection);
            float normalComponent = Vector2.Dot(vector, oldUpDirection);
            return (newRightDirection * tangentComponent) + (newUpDirection * normalComponent);
        }

        private void SetSurfaceOrientation(Vector2 upDirection, CharacterPhysicsController controller, bool preserveBodyCenter = false)
        {
            if (upDirection.sqrMagnitude <= kEpsilonSqr)
                upDirection = Vector2.up;

            _surfaceUpDirection = upDirection.normalized;
            _surfaceRotationDeg = Vector2.SignedAngle(Vector2.up, _surfaceUpDirection);

            if (preserveBodyCenter && _actor != null && Vector2.Dot(controller.UpDirection, _surfaceUpDirection) < 0.999f)
            {
                Vector3 actorPosition = _actor._transform.position;
                Vector2 previousBodyCenter = controller.GetBodyCenter(actorPosition);

                controller.SetBodyUpDirection(_surfaceUpDirection);

                Vector2 rotatedBodyCenter = controller.GetBodyCenter(actorPosition);
                Vector2 centerDelta = previousBodyCenter - rotatedBodyCenter;
                if (centerDelta.sqrMagnitude > kEpsilonSqr)
                    _actor._transform.position = actorPosition + (Vector3)centerDelta;

                return;
            }

            controller.SetBodyUpDirection(_surfaceUpDirection);
        }

        private static void ScaleVectorOnAxis(ref Vector2 vector, Vector2 axis, float factor)
        {
            float component = Vector2.Dot(vector, axis);
            vector += axis * (component * (factor - 1f));
        }

        private void UpdateGraphLemniscateMovement(FrameMovementInput input, float deltaTime)
        {
            ApplyBlockRates(ref _currentVelocity, ref _currentAirPhysicsVelocity);

            bool isYSpeedActive = (input._ySpeed.Resolve(_actor) != 0f);
            if (isYSpeedActive == false && _wasYSpeedActive)
                _currentAirPhysicsVelocity.y = _currentVelocity.y;

            CalculateGraphTargetSpeed(input, deltaTime);

            if (_actor._actorType == ActorType.Gimmick || _characterActorComponent == null)
            {
                UpdateGraphNonPhysicsMovement(input, deltaTime);
                _wasYSpeedActive = isYSpeedActive;
                return;
            }

            CharacterPhysicsController controller = _characterActorComponent._characterPhysicsController;
            bool onGround = _characterActorComponent._onGround;

            UpdateGroundState(onGround);

            bool hasAirSlidingX = CheckAirSlidingX(onGround);
            if (hasAirSlidingX)
                _targetSpeed.x = 0f;

            UpdateVelocityLogic(input, deltaTime);

            if (!hasAirSlidingX)
                CompensateOpposingPhysics();

            UpdateVerticalVelocity(input, deltaTime, onGround, ref _currentVelocity, ref _currentAirPhysicsVelocity);
            ResolveFinalVelocity(input, deltaTime, onGround, hasAirSlidingX, controller._groundFriction);

            _prevOnGround = onGround;
            _prevGroundFriction = controller._groundFriction;
            _wasYSpeedActive = isYSpeedActive;
        }

        private void UpdateGraphNonPhysicsMovement(FrameMovementInput input, float deltaTime)
        {
            UpdateVelocityLogic(input, deltaTime);

            if (input._ySpeed.Resolve(_actor) != 0f)
            {
                float startY = _currentVelocity.y;
                float finalY = CalculateControlledYVelocity(startY, input, deltaTime);
                _currentVelocity.y = finalY;
            }

            _velocity = _currentVelocity;
        }

        private void CalculateGraphTargetSpeed(FrameMovementInput input, float deltaTime)
        {
            float moveSpeed = ResolveMoveSpeed(input);
            if (moveSpeed <= 0f || TryGetGraphMoveDirection(input, moveSpeed, deltaTime, out Vector2 moveDirection) == false)
            {
                _targetSpeed = Vector2.zero;
                return;
            }

            _targetSpeed = moveDirection * moveSpeed;
        }

        private void CalculateTargetSpeed(FrameMovementInput input)
        {
            float currentSpeed = ResolveMoveSpeed(input);
            Vector2 moveInput = GetMoveDirection();
            _targetSpeed = moveInput * currentSpeed;
        }

        private float ResolveMoveSpeed(FrameMovementInput input)
        {
            if (input == null)
                return 0f;

            float speedRate = input._targetSpeedRate.Resolve(_actor);
            StatusActorComponent statusActorComponent = _actor.GetActorComponent<StatusActorComponent>();
            float baseSpeed = statusActorComponent != null ? statusActorComponent.GetStat(StatusType.MoveSpeed).ToFloat() : 1f;
            float currentSpeed = statusActorComponent != null ? baseSpeed * speedRate : speedRate;

            return Mathf.Max(0f, currentSpeed);
        }

        private float GetAnimationMoveSpeedScale()
        {
            if (_characterActorComponent == null)
                return 1f;

            return Mathf.Max(0f, _characterActorComponent._currentAnimationMoveSpeedRate);
        }

        private Vector2 ResolveAnimationAdjustedControlVelocity(FrameMovementInput input, Vector2 controlVelocity)
        {
            float moveSpeedScale = GetAnimationMoveSpeedScale();
            if (Mathf.Approximately(moveSpeedScale, 1f))
                return controlVelocity;

            if (input != null)
            {
                switch (input._mode)
                {
                    case FrameMovementMode.GraphLemniscate:
                    case FrameMovementMode.AIPath:
                        return controlVelocity * moveSpeedScale;
                }
            }

            return new Vector2(controlVelocity.x * moveSpeedScale, controlVelocity.y);
        }

        private Vector2 ResolveSurfaceAdjustedControlVelocity(Vector2 controlVelocity, Vector2 rightDirection, Vector2 upDirection)
        {
            float moveSpeedScale = GetAnimationMoveSpeedScale();
            if (Mathf.Approximately(moveSpeedScale, 1f))
                return controlVelocity;

            float tangentSpeed = Vector2.Dot(controlVelocity, rightDirection) * moveSpeedScale;
            float normalSpeed = Vector2.Dot(controlVelocity, upDirection);
            return (rightDirection * tangentSpeed) + (upDirection * normalSpeed);
        }

        private bool CheckAirSlidingX(bool onGround)
        {
            return (onGround == false) && (Mathf.Abs(_currentAirPhysicsVelocity.x) > kEpsilon);
        }

        private void UpdateVelocityLogic(FrameMovementInput input, float deltaTime)
        {
            bool isYSpeedActive = input._ySpeed.Resolve(_actor) != 0f;
            float friction = input._friction.Resolve(_actor);
            float preservedY = _currentVelocity.y;

            if (isYSpeedActive)
                _currentVelocity.y = 0f;

            if ((_targetSpeed - _currentVelocity).sqrMagnitude > kEpsilon)
            {
                if (_targetSpeed == Vector2.zero && friction != 0f)
                {
                    float speed = _currentVelocity.magnitude;
                    speed -= friction * deltaTime;
                    if (speed < 0f) speed = 0f;

                    _currentVelocity = speed > 0f ? (_currentVelocity.normalized * speed) : Vector2.zero;
                }
                else
                {
                    ApplyAcceleration(input, deltaTime);
                }
            }
            
            if (isYSpeedActive)
                _currentVelocity.y = preservedY;
        }

        private void ApplyAcceleration(FrameMovementInput input, float deltaTime)
        {
            float accTime = input._accTime.Resolve(_actor);
            float accSpeed = input._accSpeed.Resolve(_actor);

            if (accTime > 0f)
            {
                if (_elapsedTime < accTime)
                    _elapsedTime = Mathf.Clamp(_elapsedTime + deltaTime, 0f, accTime);

                float t = MathEx.Ease(_elapsedTime / accTime, input._accEasingType);
                _currentVelocity = Vector2.Lerp(_startSpeed, _targetSpeed, t);
            }
            else if (accSpeed != 0f)
            {
                _currentVelocity = Vector2.MoveTowards(_currentVelocity, _targetSpeed, accSpeed * deltaTime);
            }
            else
            {
                _currentVelocity = _targetSpeed;
            }
        }

        private void CompensateOpposingPhysics()
        {
            float intentSpeed = _currentVelocity.magnitude;
            if (intentSpeed > kEpsilon && _currentAirPhysicsVelocity.sqrMagnitude > kEpsilonSqr)
            {
                Vector2 intentDir = _currentVelocity / intentSpeed;
                float physicsAlongIntent = Vector2.Dot(_currentAirPhysicsVelocity, intentDir);
                if (physicsAlongIntent < 0f)
                {
                    float opposingSpeed = -physicsAlongIntent;
                    float cancelSpeed = Mathf.Min(opposingSpeed, intentSpeed);
                    _currentAirPhysicsVelocity += intentDir * cancelSpeed;
                }
            }
        }

        private void UpdateVerticalVelocity(FrameMovementInput input, float deltaTime, bool onGround, ref Vector2 currentVelocity, ref Vector2 airPhysicsVelocity)
        {
            bool isYSpeedActive = input._ySpeed.Resolve(_actor) != 0f;

            if (isYSpeedActive)
            {
                float startY = currentVelocity.y;
                float finalY = CalculateControlledYVelocity(startY, input, deltaTime);

                currentVelocity.y = finalY;
                airPhysicsVelocity.y = 0f;
            }
            else
            {
                bool ignoreGravity = input._ignoreGravity;
                if (ignoreGravity == false)
                {
                    if (onGround == false)
                    {
                        airPhysicsVelocity += Vector2.up * GlobalVariables.Instance.gv_Gravity * deltaTime;
                        if (airPhysicsVelocity.y < GlobalVariables.Instance.gv_MaxGravitySpeed)
                            airPhysicsVelocity.y = GlobalVariables.Instance.gv_MaxGravitySpeed;
                    }
                    else
                    {
                        airPhysicsVelocity.y = 0f;
                    }
                }
                else
                {
                    airPhysicsVelocity.y = 0f;
                }
            }
        }

        private float CalculateControlledYVelocity(float startY, FrameMovementInput input, float deltaTime)
        {
            float targetY = input._ySpeed.Resolve(_actor);
            float yAccSpeed = input._yAccSpeed.Resolve(_actor);
            if (yAccSpeed > 0f)
            {
                return Mathf.MoveTowards(startY, targetY, Mathf.Abs(yAccSpeed) * deltaTime);
            }
            else
            {
                return targetY;
            }
        }

        private void ResolveFinalVelocity(FrameMovementInput input, float deltaTime, bool onGround, bool hasAirSlidingX, float groundFriction)
        {
            Vector2 adjustedControlVelocity = ResolveAnimationAdjustedControlVelocity(input, _currentVelocity);
            Vector2 targetVelocity = adjustedControlVelocity + _currentAirPhysicsVelocity;

            ApplyExternalVelocity(ref targetVelocity, deltaTime, onGround, groundFriction);

            if (onGround)
            {
                // Ground Smoothing
                if (groundFriction < 0.999f)
                {
                    float t = 1f - Mathf.Pow(1f - groundFriction, deltaTime * 30f);
                    float x = Mathf.Lerp(_velocity.x, targetVelocity.x, t);
                    _velocity = new Vector2(x, targetVelocity.y);
                }
                else
                {
                    _velocity = targetVelocity;
                }
                _lastGroundVelocity = _velocity;
            }
            else
            {
                // Air Logic
                if (hasAirSlidingX)
                {
                    // 슬라이딩 중이면 X축은 Physics가 지배
                    targetVelocity.x = _currentAirPhysicsVelocity.x;
                }
                else
                {
                    // 공중 이동 제어 (반대 방향 입력 시 Physics 감속 처리 등)
                    float desiredX = adjustedControlVelocity.x;
                    if (Mathf.Abs(desiredX) > kEpsilon)
                    {
                        float maxAbsX = Mathf.Abs(desiredX);
                        float combinedX = targetVelocity.x;

                        float clampedX;
                        if (desiredX > 0f) clampedX = Mathf.Clamp(combinedX, 0f, maxAbsX);
                        else clampedX = Mathf.Clamp(combinedX, -maxAbsX, 0f);

                        if (!Mathf.Approximately(clampedX, combinedX))
                        {
                            // 차이만큼 Physics에서 뺌 (제어력을 넘어서는 외부 힘만 남김)
                            _currentAirPhysicsVelocity.x = clampedX - desiredX;
                            targetVelocity.x = clampedX;
                        }
                    }
                }
                _velocity = targetVelocity;
            }
        }

        public override void OnTeleport(Vector3 position)
        {
            base.OnTeleport(position);
            Initialize();
        }

        public void Jump(float maxHeight)
        {
            float initialSpeed = Mathf.Sqrt(2f * Mathf.Abs(GlobalVariables.Instance.gv_Gravity) * maxHeight);
            if (IsSurfaceWalkMode())
                _currentAirPhysicsVelocity = GetSurfaceUpDirection() * initialSpeed;
            else
                _currentAirPhysicsVelocity.y = initialSpeed;

            if (_characterActorComponent != null)
                _characterActorComponent._characterPhysicsController.ChangePhysicsState(CharacterPhysicsController.PhysicsState.Air);
        }

        public void SetContinuousJump(float speed)
        {
            if (IsSurfaceWalkMode())
                _currentAirPhysicsVelocity = GetSurfaceUpDirection() * speed;
            else
                _currentAirPhysicsVelocity.y = speed;

            if (_characterActorComponent != null)
                _characterActorComponent._characterPhysicsController.ChangePhysicsState(CharacterPhysicsController.PhysicsState.Air);
        }

        public override void OnMovementEnd()
        {

        }

        public override bool TryGetRotation(out float rotationDeg)
        {
            if (IsSurfaceWalkMode())
            {
                rotationDeg = _surfaceRotationDeg;
                return true;
            }

            return base.TryGetRotation(out rotationDeg);
        }

        public override void ApplyPhysicsResult(float blockRate, float yAxisBlockRate, bool collided, Vector2 collisionNormal)
        {
            if (IsSurfaceWalkMode())
            {
                bool blocked = blockRate > 0f || yAxisBlockRate > 0f || collided;
                if (blocked && collisionNormal.sqrMagnitude > kEpsilonSqr)
                    QueueSurfaceNormal(collisionNormal.normalized);
            }

            if (TryReflectAirCollision(blockRate, yAxisBlockRate, collided, collisionNormal))
            {
                _physicsBlockRate = 0f;
                _yAxisPhysicsBlockRate = 0f;
                return;
            }

            _physicsBlockRate = Mathf.Clamp01(blockRate);
            _yAxisPhysicsBlockRate = Mathf.Clamp01(yAxisBlockRate);
        }

        public override bool IsWallAttachedMovement()
        {
            FrameMovementInput input = _movementInput as FrameMovementInput;
            return input != null && input._mode == FrameMovementMode.WallStick;
        }

        public bool IsSurfaceWalkMode()
        {
            FrameMovementInput input = _movementInput as FrameMovementInput;
            return input != null && input._mode == FrameMovementMode.SurfaceWalk;
        }

        public override void AddVelocity(Vector2 velocity)
        {
            if (IsSurfaceWalkMode())
            {
                _externalVelocity += velocity;
                return;
            }

            _externalVelocity.x += velocity.x;
            _currentAirPhysicsVelocity.y += velocity.y;
        }

        public override void SetVelocity(Vector2 velocity) 
        {
            if (IsSurfaceWalkMode())
            {
                _externalVelocity = velocity;
                _currentAirPhysicsVelocity = Vector2.zero;
                return;
            }

            _externalVelocity.x = velocity.x;
            _currentAirPhysicsVelocity.y = velocity.y;
        }

        private void ApplyExternalVelocity(ref Vector2 targetVelocity, float deltaTime, bool onGround, float groundFriction)
        {
            if (_externalVelocity.sqrMagnitude < kEpsilonSqr)
            {
                _externalVelocity = Vector2.zero;
                return;
            }

            float friction = 0.35f;// onGround ? Mathf.Clamp01(groundFriction) : Mathf.Clamp01(_airExternalFriction);
            if (friction > 0f)
            {
                float t = 1f - Mathf.Pow(1f - friction, deltaTime * 30f);
                _externalVelocity = Vector2.Lerp(_externalVelocity, Vector2.zero, t);
            }

            targetVelocity += _externalVelocity;

            if (_externalVelocity.sqrMagnitude < kEpsilonSqr)
                _externalVelocity = Vector2.zero;
        }

        private bool TryReflectAirCollision(float blockRate, float yAxisBlockRate, bool collided, Vector2 collisionNormal)
        {
            if (IsAirCollisionReflectState() == false)
                return false;

            bool blocked = blockRate > 0f || yAxisBlockRate > 0f || collided;
            if (blocked == false)
                return false;

            if (collisionNormal.sqrMagnitude <= kEpsilonSqr)
                return false;

            Vector2 currentVelocity = _velocity;
            if (currentVelocity.sqrMagnitude <= kEpsilonSqr)
                currentVelocity = _currentVelocity + _currentAirPhysicsVelocity + _externalVelocity;

            if (currentVelocity.sqrMagnitude <= kEpsilonSqr)
                return false;

            Vector2 normal = collisionNormal.normalized;
            float inwardSpeed = Vector2.Dot(currentVelocity, normal);
            if (inwardSpeed >= -kEpsilon)
                return false;

            Vector2 reflectedVelocity = currentVelocity - (2f * inwardSpeed * normal);
            _currentVelocity = reflectedVelocity;
            _currentAirPhysicsVelocity = Vector2.zero;
            _externalVelocity = Vector2.zero;
            _startSpeed = reflectedVelocity;
            _targetSpeed = reflectedVelocity;
            _elapsedTime = 0f;
            _velocity = reflectedVelocity;
            return true;
        }

        private bool IsAirCollisionReflectState()
        {
            if (_characterActorComponent == null)
                return false;

            if (_characterActorComponent._physicsState != CharacterPhysicsController.PhysicsState.Air)
                return false;

            if (IsAirNavigation() == false)
                return false;

            FrameMovementInput input = _movementInput as FrameMovementInput;
            if (input == null)
                return false;

            return input._mode != FrameMovementMode.WallStick && input._mode != FrameMovementMode.SurfaceWalk;
        }

        public bool TryGetWallStickPosition(out Vector3 position)
        {
            position = _wallStickPosition;
            return _hasWallStickPosition;
        }

        private void UpdateWallStickPosition()
        {
            _hasWallStickPosition = false;

            if (_characterActorComponent == null || _characterActorComponent._characterInfo == null)
                return;

            EnvironmentActorComponent env = _actor.GetActorComponent<EnvironmentActorComponent>();
            if (env == null || env._wallValid == false)
                return;

            Vector3 wallNormal = env._wallNormal;
            if (wallNormal.sqrMagnitude < 0.0001f)
            {
                Vector2 dir = _actor._direction;
                if (dir.sqrMagnitude < 0.0001f)
                    return;

                wallNormal = new Vector3(-Mathf.Sign(dir.x), 0f, 0f);
            }

            float capsuleRadius = _characterActorComponent._characterInfo._capsuleSize.x;
            float capsuleHeight = _characterActorComponent._characterInfo._capsuleSize.y;

            Vector3 capsuleCenter = env._wallPosition + wallNormal.normalized * capsuleRadius;
            Vector3 targetPosition = capsuleCenter - Vector3.up * (capsuleHeight * 0.5f);
            targetPosition.z = _actor._transform.position.z;

            _wallStickPosition = targetPosition;
            _hasWallStickPosition = true;
        }

        private void ResetGraphState()
        {
            _graphCenterPosition = Vector2.zero;
            _graphParameter = 0f;
            _graphInitialized = false;
        }

        private void ResetSurfaceState()
        {
            _surfaceUpDirection = GetControllerUpDirection();
            _surfaceRotationDeg = Vector2.SignedAngle(Vector2.up, _surfaceUpDirection);
            _pendingSurfaceNormal = Vector2.zero;
            _hasPendingSurfaceNormal = false;

            Vector2 rightDirection = GetSurfaceRightDirection(_surfaceUpDirection);
            float tangentSpeed = Vector2.Dot(_currentVelocity, rightDirection);
            if (Mathf.Abs(tangentSpeed) > kEpsilon)
                _surfaceTangentSign = Mathf.Sign(tangentSpeed);
            else
                _surfaceTangentSign = 1f;
        }

        private bool ShouldPreserveSurfaceState(FrameMovementInput prevInput, FrameMovementInput nextInput)
        {
            if (prevInput == null || nextInput == null)
                return false;

            return prevInput._mode == FrameMovementMode.SurfaceWalk &&
                nextInput._mode == FrameMovementMode.SurfaceWalk;
        }

        private void QueueSurfaceNormal(Vector2 collisionNormal)
        {
            if (collisionNormal.sqrMagnitude <= kEpsilonSqr)
                return;

            if (Vector2.Dot(collisionNormal, GetSurfaceUpDirection()) > 0.999f)
                return;

            _pendingSurfaceNormal = collisionNormal.normalized;
            _hasPendingSurfaceNormal = true;
        }

        private void SustainSurfaceVelocity(Vector2 velocity, ActorMovementType prevMovementType, FrameMovementInput frameMovementInput)
        {
            Vector2 upDirection = GetSurfaceUpDirection();
            Vector2 rightDirection = GetSurfaceRightDirection(upDirection);
            float startSpeed = frameMovementInput._startSpeed.Resolve(_actor);
            float yStartSpeed = frameMovementInput._yStartSpeed.Resolve(_actor);
            float friction = frameMovementInput._friction.Resolve(_actor);

            if(prevMovementType != ActorMovementType.FrameMove)
                _currentAirPhysicsVelocity = velocity;

            if (startSpeed >= 0f)
            {
                float inputScalar = ResolveSurfaceMoveInputScalar(rightDirection);
                if (Mathf.Abs(inputScalar) > kEpsilon)
                    _surfaceTangentSign = Mathf.Sign(inputScalar);

                _currentVelocity = rightDirection * (_surfaceTangentSign * startSpeed);
            }
            else
            {
                _currentVelocity = velocity;
            }

            if(yStartSpeed != float.MaxValue)
            {
                float tangentSpeed = Vector2.Dot(_currentVelocity, rightDirection);
                _currentVelocity = (rightDirection * tangentSpeed) + (upDirection * yStartSpeed);
                _currentAirPhysicsVelocity -= upDirection * Vector2.Dot(_currentAirPhysicsVelocity, upDirection);
            }
            
            if(friction != 0f)
            {
                _currentVelocity += _currentAirPhysicsVelocity;
                _currentAirPhysicsVelocity = Vector2.zero;
            }

            _startSpeed = _currentVelocity;
        }

        private Vector2 GetControllerUpDirection()
        {
            CharacterPhysicsController controller = _characterActorComponent != null ? _characterActorComponent._characterPhysicsController : null;
            if (controller == null || controller.UpDirection.sqrMagnitude <= kEpsilonSqr)
                return Vector2.up;

            return controller.UpDirection;
        }

        private Vector2 GetSurfaceUpDirection()
        {
            if (_surfaceUpDirection.sqrMagnitude <= kEpsilonSqr)
                _surfaceUpDirection = GetControllerUpDirection();

            return _surfaceUpDirection;
        }

        private static Vector2 GetSurfaceRightDirection(Vector2 upDirection)
        {
            return new Vector2(upDirection.y, -upDirection.x);
        }

        private bool ShouldPreserveGraphState(FrameMovementInput prevInput, FrameMovementInput nextInput)
        {
            if (prevInput == null || nextInput == null)
                return false;

            if (_graphInitialized == false)
                return false;

            return prevInput._mode == FrameMovementMode.GraphLemniscate &&
                nextInput._mode == FrameMovementMode.GraphLemniscate;
        }

        private void ApplyGraphInputDelta(FrameMovementInput prevInput, FrameMovementInput nextInput)
        {
            Vector2 offsetDelta = nextInput._graphCenterOffset - prevInput._graphCenterOffset;
            if (offsetDelta.sqrMagnitude <= kEpsilonSqr)
                return;

            _graphCenterPosition += offsetDelta;
        }

        private bool TryGetGraphMoveDirection(FrameMovementInput input, float moveSpeed, float deltaTime, out Vector2 moveDirection)
        {
            moveDirection = Vector2.zero;

            if (_actor == null)
                return false;

            EnsureGraphState(input);

            float graphScale = Mathf.Max(0.01f, input._graphScale.Resolve(_actor));
            float travelDistance = Mathf.Max(0f, moveSpeed * Mathf.Max(0f, deltaTime));
            if (travelDistance > 0f)
                _graphParameter = AdvanceGraphParameterByDistance(_graphParameter, travelDistance, graphScale);

            float lookAheadDistance = Mathf.Max(0.05f, input._graphLookAheadDistance.Resolve(_actor));
            float targetParameter = AdvanceGraphParameterByDistance(_graphParameter, lookAheadDistance, graphScale);

            Vector2 currentPosition = _actor._transform.position;
            Vector2 targetWorld = _graphCenterPosition + EvaluateLemniscateLocal(targetParameter, graphScale);
            Vector2 toTarget = targetWorld - currentPosition;

            if (toTarget.sqrMagnitude <= kEpsilonSqr)
            {
                float fallbackParameter = AdvanceGraphParameterByDistance(targetParameter, 0.05f, graphScale);
                Vector2 fallbackWorld = _graphCenterPosition + EvaluateLemniscateLocal(fallbackParameter, graphScale);
                toTarget = fallbackWorld - currentPosition;
                if (toTarget.sqrMagnitude <= kEpsilonSqr)
                    return false;
            }

            moveDirection = toTarget.normalized;
            return true;
        }

        private void EnsureGraphState(FrameMovementInput input)
        {
            if (_graphInitialized)
                return;

            float graphScale = Mathf.Max(0.01f, input._graphScale.Resolve(_actor));
            _graphCenterPosition = (Vector2)_actor._transform.position + input._graphCenterOffset;

            Vector2 actorLocal = (Vector2)_actor._transform.position - _graphCenterPosition;
            _graphParameter = 0f;
            _graphInitialized = true;
        }

        private float AdvanceGraphParameterByDistance(float startParameter, float distance, float graphScale)
        {
            float parameter = WrapGraphParameter(startParameter);
            float clampedDistance = Mathf.Max(0f, distance);
            if (clampedDistance <= 0f)
                return parameter;

            float parameterStep = EstimateGraphParameterStep(parameter, clampedDistance, graphScale);
            float midpointParameter = WrapGraphParameter(parameter + (parameterStep * 0.5f));
            parameterStep = EstimateGraphParameterStep(midpointParameter, clampedDistance, graphScale);
            return WrapGraphParameter(parameter + parameterStep);
        }

        private float EstimateGraphParameterStep(float parameter, float distance, float graphScale)
        {
            float wrappedParameter = WrapGraphParameter(parameter);
            float safeScale = Mathf.Max(0.01f, graphScale);
            float sinT = Mathf.Sin(wrappedParameter);
            float parameterRate = Mathf.Sqrt(1f + (sinT * sinT)) / safeScale;
            return distance * parameterRate;
        }

        private float WrapGraphParameter(float parameter)
        {
            while (parameter < 0f)
                parameter += kGraphFullTurn;

            while (parameter >= kGraphFullTurn)
                parameter -= kGraphFullTurn;

            return parameter;
        }

        private static Vector2 EvaluateLemniscateLocal(float parameter, float graphScale)
        {
            float sinT = Mathf.Sin(parameter);
            float cosT = Mathf.Cos(parameter);
            float denominator = 1f + (sinT * sinT);
            if (denominator <= 0.0001f)
                return Vector2.zero;

            float x = (graphScale * cosT) / denominator;
            float y = (graphScale * sinT * cosT) / denominator;
            return new Vector2(x, y);
        }

        private void UpdateAiPathMovement(float deltaTime)
        {
            FrameMovementInput input = _movementInput as FrameMovementInput;
            if (input == null)
            {
                _velocity = Vector2.zero;
                return;
            }

            if (_actor == null)
            {
                _velocity = Vector2.zero;
                return;
            }

            AIActorComponent aiComponent = _actor.GetActorComponent<AIActorComponent>();
            if (aiComponent == null || aiComponent._pathValid == false || aiComponent._pathFollowActive == false)
            {
                _velocity = Vector2.zero;
                return;
            }

            if (IsAirNavigation())
            {
                UpdateAiAirPathMovement(input, aiComponent, deltaTime);
                return;
            }

            Vector2 targetWorld = aiComponent._pathCurrentWorld;

            Vector2 currentPos = _actor._transform.position;
            if (deltaTime <= 0f)
            {
                _velocity = Vector2.zero;
                return;
            }

            _velocity = (targetWorld - currentPos) / deltaTime;
        }

        private void UpdateAiAirPathMovement(FrameMovementInput input, AIActorComponent aiComponent, float deltaTime)
        {
            if (deltaTime <= 0f)
            {
                _velocity = Vector2.zero;
                return;
            }

            ApplyBlockRates(ref _currentVelocity, ref _currentAirPhysicsVelocity);

            Vector2 currentPos = _actor._transform.position;
            Vector2 targetWorld = aiComponent._pathCurrentWorld;
            Vector2 toTarget = targetWorld - currentPos;

            CalculateAiAirTargetSpeed(input, toTarget);
            UpdateAiAirVelocityLogic(input, deltaTime);

            Vector2 adjustedControlVelocity = ResolveAnimationAdjustedControlVelocity(input, _currentVelocity);
            Vector2 targetVelocity = adjustedControlVelocity + _currentAirPhysicsVelocity;
            ApplyExternalVelocity(ref targetVelocity, deltaTime, false, 1f);
            _velocity = targetVelocity;
        }

        private void CalculateAiAirTargetSpeed(FrameMovementInput input, Vector2 toTarget)
        {
            float targetSpeedMagnitude = ResolveMoveSpeed(input);

            if (toTarget.sqrMagnitude <= kEpsilonSqr || targetSpeedMagnitude <= 0f)
            {
                _targetSpeed = Vector2.zero;
                return;
            }

            _targetSpeed = toTarget.normalized * targetSpeedMagnitude;
        }

        private void UpdateAiAirVelocityLogic(FrameMovementInput input, float deltaTime)
        {
            float friction = input._friction.Resolve(_actor);
            if ((_targetSpeed - _currentVelocity).sqrMagnitude <= kEpsilonSqr)
                return;

            if (_targetSpeed == Vector2.zero && friction > 0f)
            {
                float speed = _currentVelocity.magnitude;
                speed -= friction * deltaTime;
                _currentVelocity = speed > 0f ? _currentVelocity.normalized * speed : Vector2.zero;
                return;
            }

            ApplyAiSteeringAcceleration(input, deltaTime);
        }

        private void ApplyAiSteeringAcceleration(FrameMovementInput input, float deltaTime)
        {
            float accTime = input._accTime.Resolve(_actor);
            float accSpeed = input._accSpeed.Resolve(_actor);

            if (accTime > 0f)
            {
                float t = MathEx.Ease(Mathf.Clamp01(deltaTime / accTime), input._accEasingType);
                _currentVelocity = Vector2.Lerp(_currentVelocity, _targetSpeed, t);
                return;
            }

            if (accSpeed > 0f)
            {
                _currentVelocity = Vector2.MoveTowards(_currentVelocity, _targetSpeed, accSpeed * deltaTime);
                return;
            }

            _currentVelocity = _targetSpeed;
        }

        private bool IsAirNavigation()
        {
            return _characterActorComponent != null &&
                _characterActorComponent._characterInfo != null &&
                _characterActorComponent._characterInfo._navigationType == ActorNavigationType.Air;
        }
    }

    public class RopeSwingActorMovement : ActorMovementBase
    {
        public override ActorMovementType GetMovementType() => ActorMovementType.RopeSwing;

        private const float kFixedDeltaTime = 1f / 120f;
        private const int kMaxSubStepsPerFrame = 8;

        private Vector2 _anchorPosition = Vector2.zero;
        private Vector2 _simulatedPosition = Vector2.zero;
        private Vector2 _linearVelocity = Vector2.zero;

        private float _ropeLength = 0f;
        private float _ropeMaxLength = 0f;

        private float _angleRad = 0f;
        private float _angularVelocity = 0f;

        private float _timeAccumulator = 0f;
        private float _pendingPhysicsBlockRate = 0f;

        private bool _isDetached = false;

        private static Vector2 GetRopeDir(float angleRad)
        {
            return new Vector2(Mathf.Sin(angleRad), -Mathf.Cos(angleRad));
        }

        private static Vector2 GetTangentDir(float angleRad)
        {
            return new Vector2(Mathf.Cos(angleRad), Mathf.Sin(angleRad));
        }

        private static float AngularVelocityToTangentialSpeed(float angularVelocity, float ropeLength)
        {
            return angularVelocity * ropeLength;
        }

        private static float TangentialSpeedToAngularVelocity(float tangentialSpeed, float ropeLength)
        {
            if (ropeLength <= 0f)
                return 0f;
            return tangentialSpeed / ropeLength;
        }

        private static Vector2 AngularVelocityToLinearVelocity(float angleRad, float angularVelocity, float ropeLength)
        {
            return GetTangentDir(angleRad) * AngularVelocityToTangentialSpeed(angularVelocity, ropeLength);
        }

        private float SpeedAndDirectionToAngularVelocity(float speed, Vector2 direction)
        {
            if (_ropeLength <= 0f)
                return 0f;

            float speedAbs = Mathf.Abs(speed);
            if (speedAbs < 0.00001f)
                return 0f;

            if (direction.sqrMagnitude < 0.00001f)
                return 0f;

            Vector2 dir = direction.normalized;
            Vector2 ropeDir = GetRopeDir(_angleRad);

            float crossZ = (ropeDir.x * dir.y) - (ropeDir.y * dir.x);
            crossZ = Mathf.Clamp(crossZ, -1f, 1f);
            float signedTangentialSpeed = speedAbs * crossZ;

            return TangentialSpeedToAngularVelocity(signedTangentialSpeed, _ropeLength);
        }

        private static float LinearVelocityToAngularVelocity(float angleRad, Vector2 linearVelocity, float ropeLength)
        {
            float tangentialSpeed = Vector2.Dot(linearVelocity, GetTangentDir(angleRad));
            return TangentialSpeedToAngularVelocity(tangentialSpeed, ropeLength);
        }

        private static float ClampRopeLength(float ropeLength)
        {
            return Mathf.Max(ropeLength, 0.05f);
        }

        private void ApplyRopeLengthControl(RopeSwingMovementInput input, float dt, float verticalInput)
        {
            if (input == null)
                return;

            float ropeLengthAdjustSpeed = input._ropeLengthAdjustSpeed.Resolve(_actor);

            if (ropeLengthAdjustSpeed <= 0f)
                return;

            if (Mathf.Abs(verticalInput) < 0.0001f)
                return;

            float oldLength = _ropeLength;
            float delta = -verticalInput * ropeLengthAdjustSpeed * dt;

            float newLength = ClampRopeLength(oldLength + delta);
            if (_ropeMaxLength > 0f)
                newLength = Mathf.Clamp(newLength, GlobalVariables.Instance.gv_RopeSwingMinLength, _ropeMaxLength);

            if (Mathf.Approximately(newLength, oldLength))
                return;

            float tangentialSpeed = AngularVelocityToTangentialSpeed(_angularVelocity, oldLength);
            _ropeLength = newLength;
            _angularVelocity = TangentialSpeedToAngularVelocity(tangentialSpeed, _ropeLength);
        }

        private float ComputeAngularAcceleration(RopeSwingMovementInput input, Vector2 controlDir)
        {
            if (_ropeLength <= 0f)
                return 0f;

            float gravity = GlobalVariables.Instance.gv_RopeSwingGravity;
            float damping = GlobalVariables.Instance.gv_RopeSwingFrictionDamping;

            float inputAccel = 0f;
            float swingForce = input != null ? input._swingForce.Resolve(_actor) : 0f;
            Vector2 swingDir = new Vector2(controlDir.x, 0f);
            bool hasSwingInput = swingDir.sqrMagnitude > 0.0001f;
            if (hasSwingInput && input != null)
            {
                Vector2 ropeDir = GetRopeDir(_angleRad);
                float crossZ = (ropeDir.x * swingDir.y) - (ropeDir.y * swingDir.x);
                float signed = Mathf.Sign(crossZ);
                float inputMagnitude = Mathf.Clamp01(swingDir.magnitude);
                inputAccel = (swingForce * signed * inputMagnitude) / _ropeLength;
            }

            return (gravity / _ropeLength) * Mathf.Sin(_angleRad) - (damping * _angularVelocity) + inputAccel;
        }

        private Vector2 GetExtrapolatedPosition(RopeSwingMovementInput input, float dt)
        {
            if (dt <= 0f)
                return _simulatedPosition;

            if (_isDetached)
            {
                float gravity = GlobalVariables.Instance.gv_RopeSwingGravity;
                Vector2 gravityAccel = new Vector2(0f, gravity);
                return _simulatedPosition + (_linearVelocity * dt) + (0.5f * gravityAccel * dt * dt);
            }

            Vector2 controlDir = GetMoveDirection(includeVerticalAxisForInput: true);
            float alpha = ComputeAngularAcceleration(input, controlDir);
            float predictedAngle = _angleRad + (_angularVelocity * dt) + (0.5f * alpha * dt * dt);
            return _anchorPosition + GetRopeDir(predictedAngle) * _ropeLength;
        }

        public override void SetMovementInput(MovementInputBase movementInput)
        {
            base.SetMovementInput(movementInput);
        }

        public override void SustainVelocity(Vector2 velocity, ActorMovementType prevMovementType)
        {
            if(prevMovementType == ActorMovementType.RopeSwing)
                return;

            _angularVelocity = SpeedAndDirectionToAngularVelocity(velocity.magnitude, velocity.normalized);
        }

        public override void Initialize()
        {
            EnvironmentActorComponent env = _actor.GetActorComponent<EnvironmentActorComponent>();
            if (env == null)
            {
                if (_actor._actorType == ActorType.Gimmick)
                {
                    _anchorPosition = _actor._transform.position;
                    _ropeLength = 0f;
                    _ropeMaxLength = 0f;
                    _angularVelocity = 0f;
                    _linearVelocity = Vector2.zero;
                    _simulatedPosition = _actor._transform.position;
                    _isDetached = true;
                    _timeAccumulator = 0f;
                    _pendingPhysicsBlockRate = 0f;
                    return;
                }

                DebugUtill.Assert(false, "EnvironmentActorComponent가 없습니다. RopeSwing의 앵커 정보를 찾을 수 없습니다.");
                return;
            }

            _anchorPosition = (Vector2)env._ropeAnchorPosition;

            Vector2 currentPos = _actor._transform.position;
            Vector2 toBob = currentPos - _anchorPosition;
            _ropeLength = ClampRopeLength(toBob.magnitude);
            _ropeMaxLength = _ropeLength;

            _angleRad = Mathf.Atan2(toBob.x, -toBob.y);

            _angularVelocity = 0f;
            _linearVelocity = Vector2.zero;
            _simulatedPosition = currentPos;
            _isDetached = false;
            _timeAccumulator = 0f;
            _pendingPhysicsBlockRate = 0f;

            _actor.GetActorComponent<EffectActorComponent>()?.CreateRopeLine();
        }

        public override void OnUpdateMovement(float deltaTime)
        {
            RopeSwingMovementInput movementInput = _movementInput as RopeSwingMovementInput;
            if (movementInput == null)
            {
                _velocity = Vector2.zero;

                return;
            }

            // 큰 dt로 인한 발산 방지
            deltaTime = Mathf.Min(deltaTime, 0.1f);

            Vector2 controlDirForRope = GetMoveDirection(includeVerticalAxisForInput: true);
            ApplyRopeLengthControl(movementInput, deltaTime, controlDirForRope.y);

            _timeAccumulator += deltaTime;

            Vector2 startPos = _actor._transform.position;
            _simulatedPosition = startPos;

            int steps = 0;
            while (_timeAccumulator >= kFixedDeltaTime && steps < kMaxSubStepsPerFrame)
            {
                if (_isDetached)
                    StepDetached(movementInput, kFixedDeltaTime);
                else
                    StepPendulum(movementInput, kFixedDeltaTime);
                _timeAccumulator -= kFixedDeltaTime;
                steps++;
            }

            float remainderDt = Mathf.Clamp(_timeAccumulator, 0f, kFixedDeltaTime);
            Vector2 endPos = GetExtrapolatedPosition(movementInput, remainderDt);

            _velocity = deltaTime > 0f ? ((endPos - startPos) / deltaTime) : Vector2.zero;

            var effect = _actor.GetActorComponent<EffectActorComponent>();
            if (effect != null)
            {
                float z = _actor._transform.position.z;
                effect.UpdateRopeLine(new Vector3(_anchorPosition.x, _anchorPosition.y, z), new Vector3(endPos.x, endPos.y, z));
            }
        }

        public override void OnMovementEnd()
        {
            _actor.GetActorComponent<EffectActorComponent>()?.DestroyRopeLine();
        }

        public override void ApplyPhysicsResult(float blockRate, float yAxisBlockRate, bool collided, Vector2 collisionNormal)
        {
            _pendingPhysicsBlockRate = Mathf.Clamp01(blockRate + yAxisBlockRate);
        }

        private void StepPendulum(RopeSwingMovementInput input, float dt)
        {
            if (_ropeLength <= 0f)
                return;

            float swingForce = input._swingForce.Resolve(_actor);
            float maxSpeedOnInput = input._maxSpeedOnInput.Resolve(_actor);
            float detachTensionThreshold = input._detachTensionThreshold.Resolve(_actor);

            if (_pendingPhysicsBlockRate > 0f)
            {
                _angularVelocity *= (1f - _pendingPhysicsBlockRate);
                _pendingPhysicsBlockRate = 0f;
            }

            float gravity = GlobalVariables.Instance.gv_RopeSwingGravity;
            float gravityMagnitude = Mathf.Abs(gravity);
            float inputAccel = 0f;

            Vector2 controlDir = GetMoveDirection(true);
            bool hasAnyInput = controlDir.sqrMagnitude > 0.0001f;

            Vector2 swingDir = new Vector2(controlDir.x, 0f);
            bool hasSwingInput = swingDir.sqrMagnitude > 0.0001f;
            if (hasSwingInput)
            {
                Vector2 ropeDir = GetRopeDir(_angleRad);

                float crossZ = (ropeDir.x * swingDir.y) - (ropeDir.y * swingDir.x);
                float signed = Mathf.Sign(crossZ);

                float inputMagnitude = Mathf.Clamp01(swingDir.magnitude);
                inputAccel = (swingForce * signed * inputMagnitude) / _ropeLength;
            }

            float damping = GlobalVariables.Instance.gv_RopeSwingFrictionDamping;
            float angularAccel = (gravity / _ropeLength) * Mathf.Sin(_angleRad) - (damping * _angularVelocity) + inputAccel;

            _angularVelocity += angularAccel * dt;
            _angleRad += _angularVelocity * dt;

            if (hasAnyInput && maxSpeedOnInput > 0f)
            {
                float maxOmega = maxSpeedOnInput / _ropeLength;
                _angularVelocity = Mathf.Clamp(_angularVelocity, -maxOmega, maxOmega);
            }

            _simulatedPosition = _anchorPosition + GetRopeDir(_angleRad) * _ropeLength;

            float tensionPerMass = (_angularVelocity * _angularVelocity) * _ropeLength + (gravityMagnitude * Mathf.Cos(_angleRad));
            if (tensionPerMass <= detachTensionThreshold)
            {
                DetachFromRope();
                return;
            }

            if (Mathf.Abs(_angularVelocity) < 0.0005f && Mathf.Abs(_angleRad) < 0.0005f && Mathf.Abs(inputAccel) < 0.0005f)
            {
                _angularVelocity = 0f;
                _angleRad = 0f;
                _simulatedPosition = _anchorPosition + new Vector2(0f, -1f) * _ropeLength;
            }
        }

        private void DetachFromRope()
        {
            _linearVelocity = AngularVelocityToLinearVelocity(_angleRad, _angularVelocity, _ropeLength);

            _angularVelocity = 0f;
            _isDetached = true;
        }

        private void StepDetached(RopeSwingMovementInput input, float dt)
        {
            if (_pendingPhysicsBlockRate > 0f)
            {
                _linearVelocity *= (1f - _pendingPhysicsBlockRate);
                _pendingPhysicsBlockRate = 0f;
            }

            float gravity = GlobalVariables.Instance.gv_RopeSwingGravity;
            Vector2 gravityAccel = new Vector2(0f, gravity);

            _linearVelocity += gravityAccel * dt;
            _simulatedPosition += _linearVelocity * dt;

            Vector2 toBob = _simulatedPosition - _anchorPosition;
            float dist = toBob.magnitude;
            if (dist >= _ropeLength && dist > 0.00001f)
            {
                Vector2 dir = toBob / dist;

                _simulatedPosition = _anchorPosition + dir * _ropeLength;

                float radialSpeed = Vector2.Dot(_linearVelocity, dir);
                if (radialSpeed > 0f)
                    _linearVelocity -= dir * radialSpeed;

                _angleRad = Mathf.Atan2(dir.x, -dir.y);
                _angularVelocity = LinearVelocityToAngularVelocity(_angleRad, _linearVelocity, _ropeLength);

                _isDetached = false;
            }
        }
    }

    public class TrackActorMovement : ActorMovementBase
    {
        public override ActorMovementType GetMovementType() => ActorMovementType.Track;

        private TrackComponent _track;

        // Circular 상태
        private bool _hasAngle = false;
        private float _angleRad = 0f;

        // Linear 상태 — 세그먼트(point[i] → point[i+1]) 기반 진행
        private int _segmentIndex = 0;
        private float _segmentT = 0f;
        public bool _stoppedOnPoint{get; private set;} = false;

        private const float kArriveEpsilon = 0.0005f;

        public override void OnMovementCreated(ActorBase actor)
        {
            base.OnMovementCreated(actor);

            InitializeTrackState();
        }

        public override void Initialize()
        {
            _velocity = Vector2.zero;
            _hasAngle = false;
            _stoppedOnPoint = false;
            _segmentIndex = 0;
            _segmentT = 0f;
            _track = GetTrackFromActor();

            if (_actor != null && _actor._actorType != ActorType.Gimmick)
                DebugUtill.Assert(false, "TrackMovement는 Gimmick 전용입니다.");

            SyncTrackStateFromCurrentPosition();
        }

        public override void SetMovementInput(MovementInputBase movementInput)
        {
            base.SetMovementInput(movementInput);
            _hasAngle = false;
            _stoppedOnPoint = false;
            _track = GetTrackFromActor();
        }

        public override void OnUpdateMovement(float deltaTime)
        {
            if (_actor == null)
            {
                _velocity = Vector2.zero;
                return;
            }

            if (_actor._actorType != ActorType.Gimmick)
            {
                DebugUtill.Assert(false, "TrackMovement는 Gimmick 전용입니다.");
                _velocity = Vector2.zero;
                return;
            }

            TrackMovementInput input = _movementInput as TrackMovementInput;
            if (input == null || _track == null)
            {
                _velocity = Vector2.zero;
                return;
            }

            if (deltaTime <= 0f)
            {
                _velocity = Vector2.zero;
                return;
            }

            if (_track.Type == TrackType.Circular)
                UpdateCircular(input, deltaTime);
            else
                UpdateLinear(input, deltaTime);
        }

        public override void OnMovementEnd()
        {
        }

        private void InitializeTrackState()
        {
            if (_track == null)
                return;

            GimmickActor gimmickActor = _actor as GimmickActor;
            float segmentT = gimmickActor != null ? Mathf.Clamp01(gimmickActor.InitialTrackSegmentT) : 0f;

            if (_track.Type == TrackType.Circular)
            {
                if (gimmickActor != null)
                {
                    _angleRad = segmentT * Mathf.PI * 2f;
                    _hasAngle = true;

                    Vector3 center = _track.transform.position;
                    Vector3 snapPos = new Vector3(
                        center.x + Mathf.Cos(_angleRad) * _track.Radius,
                        center.y + Mathf.Sin(_angleRad) * _track.Radius,
                        _actor._transform.position.z
                    );
                    _actor._transform.position = snapPos;
                }
                else
                {
                    _hasAngle = false;
                }
                return;
            }

            if (_track.Points == null || _track.Points.Count < 2)
                return;

            if (gimmickActor != null)
            {
                int pointIndex = gimmickActor.InitialTrackPointIndex;
                int pointCount = _track.Points.Count;
                if (pointIndex >= 0 && pointIndex < pointCount)
                {
                    if (_track.Loop)
                    {
                        _segmentIndex = pointIndex;
                        _segmentT = segmentT;
                    }
                    else
                    {
                        if (pointIndex >= pointCount - 1)
                        {
                            _segmentIndex = pointCount - 2;
                            _segmentT = 1f;
                        }
                        else
                        {
                            _segmentIndex = pointIndex;
                            _segmentT = segmentT;
                        }
                    }

                    Vector3 snapPos = GetCurrentWorldPosition();
                    snapPos.z = _actor._transform.position.z;
                    _actor._transform.position = snapPos;
                    return;
                }
            }

            ProjectOntoNearestSegment(_actor._transform.position);
        }

        private void SyncTrackStateFromCurrentPosition()
        {
            if (_track == null)
                return;

            if (_track.Type == TrackType.Circular)
            {
                _hasAngle = false;
                return;
            }

            if (_track.Points == null || _track.Points.Count < 2)
                return;

            ProjectOntoNearestSegment(_actor._transform.position);
        }

        /// <summary>
        /// 월드 좌표를 트랙 위 가장 가까운 세그먼트에 투영하여 _segmentIndex/_segmentT를 설정
        /// </summary>
        private void ProjectOntoNearestSegment(Vector3 worldPos)
        {
            int pointCount = _track.Points.Count;
            int segmentCount = _track.Loop ? pointCount : pointCount - 1;

            float bestDistSqr = float.MaxValue;
            int bestSeg = 0;
            float bestT = 0f;

            for (int i = 0; i < segmentCount; i++)
            {
                int nextI = (i + 1) % pointCount;
                Vector3 a = _track.GetPointWorld(i);
                Vector3 b = _track.GetPointWorld(nextI);

                Vector3 ab = b - a;
                float segLenSqr = ab.sqrMagnitude;
                float t;
                if (segLenSqr < kArriveEpsilon * kArriveEpsilon)
                    t = 0f;
                else
                    t = Mathf.Clamp01(Vector3.Dot(worldPos - a, ab) / segLenSqr);

                Vector3 projected = a + ab * t;
                float distSqr = (worldPos - projected).sqrMagnitude;
                if (distSqr < bestDistSqr)
                {
                    bestDistSqr = distSqr;
                    bestSeg = i;
                    bestT = t;
                }
            }

            _segmentIndex = bestSeg;
            _segmentT = bestT;
        }

        private void UpdateCircular(TrackMovementInput input, float deltaTime)
        {
            float speed = input._speed.Resolve(_actor);
            if (Mathf.Abs(speed) < kArriveEpsilon)
            {
                _velocity = Vector2.zero;
                return;
            }

            float radius = _track.Radius;
            if (radius <= 0f)
            {
                _velocity = Vector2.zero;
                return;
            }

            Vector3 center = _track.transform.position;
            Vector3 currentPos = _actor._transform.position;

            if (!_hasAngle)
            {
                Vector3 offset = currentPos - center;
                _angleRad = Mathf.Atan2(offset.y, offset.x);
                _hasAngle = true;
            }

            float angularSpeed = speed / radius;
            _angleRad += angularSpeed * deltaTime;

            Vector3 targetPos = new Vector3(
                center.x + Mathf.Cos(_angleRad) * radius,
                center.y + Mathf.Sin(_angleRad) * radius,
                currentPos.z
            );

            _velocity = (targetPos - currentPos) / deltaTime;
        }

        private void UpdateLinear(TrackMovementInput input, float deltaTime)
        {
            if (_track.Points == null || _track.Points.Count < 2)
            {
                _velocity = Vector2.zero;
                return;
            }

            float speed = input._speed.Resolve(_actor);

            // stopOnPoint에 의해 포인트에서 정지 중 — speed가 0이 되어야 해제
            if (_stoppedOnPoint)
            {
                if (Mathf.Abs(speed) < kArriveEpsilon)
                    _stoppedOnPoint = false;

                _velocity = Vector2.zero;
                return;
            }

            if (Mathf.Abs(speed) < kArriveEpsilon)
            {
                _velocity = Vector2.zero;
                return;
            }

            Vector3 startPos = GetCurrentWorldPosition();
            float remainDist = Mathf.Abs(speed) * deltaTime;
            bool forward = speed > 0f;

            // 무한 루프 방지 (전체 포인트 수 * 2 + 여유)
            int safetyCounter = _track.Points.Count * 2 + 4;

            while (remainDist > kArriveEpsilon && safetyCounter > 0)
            {
                safetyCounter--;

                float segLength = GetCurrentSegmentLength();

                // 퇴화 세그먼트(길이 0) — 건너뛰기
                if (segLength < kArriveEpsilon)
                {
                    if (!TryAdvanceSegment(forward))
                        break;
                    continue;
                }

                float distToEnd = forward
                    ? (1f - _segmentT) * segLength
                    : _segmentT * segLength;

                if (remainDist < distToEnd - kArriveEpsilon)
                {
                    // 세그먼트 끝에 도달하지 않음 — 중간에서 정지
                    float tDelta = remainDist / segLength;
                    _segmentT += forward ? tDelta : -tDelta;
                    _segmentT = Mathf.Clamp01(_segmentT);
                    remainDist = 0f;
                }
                else
                {
                    // 세그먼트 끝(= 포인트)에 도달
                    remainDist -= distToEnd;
                    bool actuallyMoved = distToEnd > kArriveEpsilon;

                    SnapToSegmentEndpoint(forward);

                    // stopOnPoint: 실제로 이동하여 포인트에 도달한 경우만 정지
                    if (input._stopOnPoint && actuallyMoved)
                    {
                        TryAdvanceSegment(forward);
                        _stoppedOnPoint = true;
                        remainDist = 0f;
                        break;
                    }

                    // 다음 세그먼트로 진행 (트랙 끝이면 정지)
                    if (!TryAdvanceSegment(forward))
                    {
                        remainDist = 0f;
                        break;
                    }
                }
            }

            Vector3 endPos = GetCurrentWorldPosition();
            _velocity = (endPos - startPos) / deltaTime;
        }

        private Vector3 GetCurrentWorldPosition()
        {
            int pointCount = _track.Points.Count;
            int segA = _segmentIndex;
            int segB = (segA + 1) % pointCount;
            Vector3 a = _track.GetPointWorld(segA);
            Vector3 b = _track.GetPointWorld(segB);
            Vector3 pos = Vector3.Lerp(a, b, _segmentT);
            pos.z = _actor._transform.position.z;
            return pos;
        }

        private float GetCurrentSegmentLength()
        {
            int pointCount = _track.Points.Count;
            int segA = _segmentIndex;
            int segB = (segA + 1) % pointCount;
            Vector3 a = _track.GetPointWorld(segA);
            Vector3 b = _track.GetPointWorld(segB);
            return (b - a).magnitude;
        }

        private void SnapToSegmentEndpoint(bool forward)
        {
            _segmentT = forward ? 1f : 0f;
        }

        /// <summary>
        /// 현재 세그먼트에서 다음(forward) 또는 이전(backward) 세그먼트로 이동.
        /// 트랙 끝에 도달하여 더 진행할 수 없으면 false 반환.
        /// Loop 트랙이면 순환하여 항상 true 반환.
        /// </summary>
        private bool TryAdvanceSegment(bool forward)
        {
            int segmentCount = _track.Loop ? _track.Points.Count : _track.Points.Count - 1;

            if (forward)
            {
                int nextSeg = _segmentIndex + 1;
                if (nextSeg >= segmentCount)
                {
                    if (!_track.Loop)
                    {
                        _segmentT = 1f;
                        return false;
                    }
                    nextSeg = 0;
                }

                _segmentIndex = nextSeg;
                _segmentT = 0f;
            }
            else
            {
                int prevSeg = _segmentIndex - 1;
                if (prevSeg < 0)
                {
                    if (!_track.Loop)
                    {
                        _segmentT = 0f;
                        return false;
                    }
                    prevSeg = segmentCount - 1;
                }

                _segmentIndex = prevSeg;
                _segmentT = 1f;
            }

            return true;
        }

        private TrackComponent GetTrackFromActor()
        {
            if (_actor == null)
                return null;

            GimmickActor gimmickActor = _actor as GimmickActor;
            TrackComponent track = gimmickActor != null ? gimmickActor._trackComponent : null;
            if (track == null)
                track = _actor.GetComponent<TrackComponent>();

            if (track == null)
                DebugUtill.Assert(false, "TrackComponent가 없습니다. GimmickActor에 할당해주세요.");

            return track;
        }
    }

    public class WallUpActorMovement : ActorMovementBase
    {
        public override ActorMovementType GetMovementType() => ActorMovementType.WallUp;
        public override ActorMovementMoveType GetMoveType() => ActorMovementMoveType.Teleport;

        private Vector3 _teleportPosition = Vector3.zero;
        private bool _hasTeleportPosition = false;

        private Vector3 _localStartPosition = Vector3.zero;
        private Vector3 _localEndPosition = Vector3.zero;
        private bool _hasLocalPositions = false;
        private ActorID _wallGimmickActorId = ActorID.Invalid;

        public override bool TryGetTeleportPosition(out Vector3 position)
        {
            position = _teleportPosition;
            return _hasTeleportPosition;
        }

        public override void Initialize()
        {
            _velocity = Vector2.zero;
            _teleportPosition = Vector3.zero;
            _hasTeleportPosition = false;
            _hasLocalPositions = false;
            _wallGimmickActorId = ActorID.Invalid;

            EnvironmentActorComponent env = _actor.GetActorComponent<EnvironmentActorComponent>();
            if (env != null && env._wallUpValid)
            {
                _localStartPosition = env._wallUpStartPosition;
                _localEndPosition = env._wallUpEndPosition;
                _wallGimmickActorId = env._wallActorId;
                _hasLocalPositions = true;
            }
        }

        public override void OnUpdateMovement(float deltaTime)
        {
            _velocity = Vector2.zero;
            _hasTeleportPosition = false;

            WallUpMovementInput input = _movementInput as WallUpMovementInput;
            if (input == null || !_hasLocalPositions)
                return;

            ApplyWallGimmickDelta();

            _teleportPosition = input._phase == WallUpPhase.Start ? _localStartPosition : _localEndPosition;
            _hasTeleportPosition = true;
        }

        private void ApplyWallGimmickDelta()
        {
            if (_wallGimmickActorId == ActorID.Invalid)
                return;

            ActorBase wallActor = GameMaster.Instance._actorManager.GetActorById(_wallGimmickActorId);
            if (wallActor == null || wallActor._actorType != ActorType.Gimmick)
                return;

            GimmickActorComponent gimmickComponent = wallActor.GetActorComponent<GimmickActorComponent>();
            if (gimmickComponent == null)
                return;

            Vector3 delta = gimmickComponent._moveDeltaPosition;
            if (delta.sqrMagnitude < Mathf.Epsilon)
                return;

            _localStartPosition += delta;
            _localEndPosition += delta;
        }

        public override void OnMovementEnd()
        {

        }

        public override bool IsWallAttachedMovement() => true;
    }
}