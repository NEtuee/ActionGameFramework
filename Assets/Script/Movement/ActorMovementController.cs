using System;
using UnityEngine;
using UnityEngine.TextCore.Text;

namespace GameFramework
{
    public class ActorMovementController
    {
        public Vector2 _velocity { get { return _combinedVelocity; } }


        private ActorMovementBase[] _actorMovements = new ActorMovementBase[System.Enum.GetValues(typeof(ActorMovementType)).Length];
        private ActorBase _actor = null;
        private ActorMovementType _currentMovement = ActorMovementType.None;

        private ActorMovementBase _movementOverride = null;
        public bool _hasMovementOverride => _movementOverride != null;

        private SimplePhysicsBody _physicsBody = new SimplePhysicsBody();
        private Vector2 _physicsMovementThisFrame = Vector2.zero;
        private Vector2 _externalVelocity = Vector2.zero;
        private Vector2 _combinedVelocity = Vector2.zero;


        public ActorMovementController(ActorBase actor)
        {
            _actor = actor;
            _physicsBody._friction = 5.0f;
            _physicsBody._airFriction = 1.0f;
        }

        private ActorMovementBase CreateMovement(ActorMovementType movementType)
        {
            ActorMovementBase movement = null;
            switch (movementType)
            {
                case ActorMovementType.FrameMove:
                    movement = new FrameActorMovement();
                    break;
                case ActorMovementType.RootMotion:
                    movement = new RootMotionActorMovement();
                    break;
                case ActorMovementType.RopeSwing:
                    movement = new RopeSwingActorMovement();
                    break;
                case ActorMovementType.WallUp:
                    movement = new WallUpActorMovement();
                    break;
                case ActorMovementType.Track:
                    movement = new TrackActorMovement();
                    break;
                default:
                    DebugUtill.Assert(false, $"존재하지 않는 무브먼트 타입!! [type: {movementType}]");
                    return null;
            }

            movement.OnMovementCreated(_actor);
            return movement;
        }

        public void Initialize()
        {
            _currentMovement = ActorMovementType.None;
            ClearMovementOverride();

            foreach (var movement in _actorMovements)
            {
                movement?.Initialize();
            }

            _externalVelocity = Vector2.zero;
            _combinedVelocity = Vector2.zero;
        }

        public void OnUpdateMovement(float deltaTime)
        {
            if (_actor != null && _actor._isAttached)
            {
                _externalVelocity = Vector2.zero;
                _combinedVelocity = Vector2.zero;
                _physicsBody._velocity = Vector2.zero;
                _physicsMovementThisFrame = Vector2.zero;

                ActorMovementBase attachedMovement = GetEffectiveMovement();
                attachedMovement?.SetVelocity(Vector2.zero);
                return;
            }

            ActorMovementBase movement = GetEffectiveMovement();
            movement?.OnUpdateMovement(deltaTime);

            Vector2 baseVelocity = movement?._velocity ?? Vector2.zero;
            _combinedVelocity = baseVelocity + _externalVelocity;
            _externalVelocity = Vector2.zero;

            if (movement != null)
                GizmoHelper.Instance.DrawArrow(_actor._transform.position, (Vector2)_actor._transform.position + movement._velocity, Color.green, 0f);

            ActorMovementType effectiveType = movement?.GetMovementType() ?? ActorMovementType.None;

            // RopeSwing은 로프 길이 제약이 있으므로 외부 물리 이동을 더하지 않는다.
            if (effectiveType == ActorMovementType.RopeSwing)
            {
                _physicsMovementThisFrame = Vector2.zero;
            }
            else
            {
                CharacterActorComponent characterComponent = _actor.GetActorComponent<CharacterActorComponent>();
                CharacterPhysicsController.PhysicsState physicsState = characterComponent != null ? characterComponent._physicsState : CharacterPhysicsController.PhysicsState.Ground;
                _physicsBody.UpdatePhysics(deltaTime, physicsState);
                _physicsMovementThisFrame = _physicsBody._velocity * deltaTime;
            }
        }

        public void OnTeleport(Vector3 position)
        {
            ClearMovementOverride();
            
            _physicsBody._velocity = Vector2.zero;
            foreach (var movement in _actorMovements)
            {
                movement?.OnTeleport(position);
            }
        }

        public void ApplyPhysicsResult(float blockRate, float yAxisBlockRate, bool collided, Vector2 collisionNormal)
        {
            ActorMovementBase movement = GetEffectiveMovement();
            movement?.ApplyPhysicsResult(blockRate, yAxisBlockRate, collided, collisionNormal);

            // override movement가 종료를 요청하면 자동 해제
            if (_movementOverride != null && _movementOverride.WantsEndOverride())
                ClearMovementOverride();
        }

        /// <summary>
        /// 실제로 이번 프레임에 적용되는 movement 반환.
        /// override가 활성이면 override, 아니면 state machine의 currentMovement.
        /// </summary>
        public ActorMovementBase GetEffectiveMovement()
        {
            return _movementOverride ?? GetActorMovement(_currentMovement);
        }

        /// <summary>
        /// state machine이 관리하는 base movement 반환 (override 무시).
        /// </summary>
        public ActorMovementBase GetCurrentMovement()
        {
            return GetActorMovement(_currentMovement);
        }

        public ActorMovementMoveType GetCurrentMoveType()
        {
            ActorMovementBase movement = GetEffectiveMovement();
            return movement != null ? movement.GetMoveType() : ActorMovementMoveType.Velocity;
        }

        public bool TryGetTeleportPosition(out Vector3 position)
        {
            ActorMovementBase movement = GetEffectiveMovement();
            if (movement == null)
            {
                position = Vector3.zero;
                return false;
            }

            return movement.TryGetTeleportPosition(out position);
        }

        public bool TryGetRotation(out float rotationDeg)
        {
            ActorMovementBase movement = GetEffectiveMovement();
            if (movement == null)
            {
                rotationDeg = 0f;
                return false;
            }

            return movement.TryGetRotation(out rotationDeg);
        }

        public bool TryGetAngularVelocity(out float angularVelocityDeg)
        {
            ActorMovementBase movement = GetEffectiveMovement();
            if (movement == null)
            {
                angularVelocityDeg = 0f;
                return false;
            }

            return movement.TryGetAngularVelocity(out angularVelocityDeg);
        }

        public ActorMovementBase GetActorMovement(ActorMovementType actorMovementType)
        {
            if (actorMovementType == ActorMovementType.None)
                return null;

            int index = (int)actorMovementType;
            if (_actorMovements[index] == null)
                _actorMovements[index] = CreateMovement(actorMovementType);

            return _actorMovements[index];
        }

        public void ChangeMovement(ActorMovementType movementType, MovementInputBase movementInput, ActorBase actor)
        {
            int index = (int)movementType;
            if (index < 0 || index >= _actorMovements.Length)
            {
                DebugUtill.Assert(false, $"존재하지 않는 무브먼트 타입!! [type: {movementType}]");
                return;
            }

            if (movementType == _currentMovement)
            {
                ActorMovementBase currMovement = GetActorMovement(movementType);
                if(currMovement != null)
                {
                    currMovement.SetMovementInput(movementInput);
                    currMovement.SustainVelocity(currMovement._velocity, _currentMovement);
                }
                return;
            }

            ActorMovementType prevMovementType = _currentMovement;
            ActorMovementBase prevMovement = GetActorMovement(_currentMovement);
            prevMovement?.OnMovementEnd();

            _currentMovement = movementType;
            if (movementType == ActorMovementType.None)
                return;

            ActorMovementBase movement = GetActorMovement(movementType);

            movement.SetMovementInput(movementInput);
            movement.Initialize();
            movement.SustainVelocity(prevMovement?._velocity ?? Vector2.zero, prevMovementType);
        }

        public void Push(Vector2 direction, float force)
        {
            if (_actor != null && _actor._isAttached)
                return;

            _physicsBody._velocity = direction.normalized * force;
        }

        public void AddExternalVelocity(Vector2 velocity)
        {
            if (_actor != null && _actor._isAttached)
                return;

            _externalVelocity += velocity;
        }

        public void AddVelocity(Vector2 velocity)
        {
            if (_actor != null && _actor._isAttached)
                return;

            ActorMovementBase movement = GetEffectiveMovement();
            movement?.AddVelocity(velocity);
        }

        public void SetVelocity(Vector2 velocity)
        {
            if (_actor != null && _actor._isAttached)
                return;

            ActorMovementBase movement = GetEffectiveMovement();
            movement?.SetVelocity(velocity);
        }

        // ─────────────────────────────────────────────
        // Movement Override
        // ─────────────────────────────────────────────

        /// <summary>
        /// movement override 설정. state machine의 base movement를 무시하고 이 movement를 사용.
        /// </summary>
        public void SetMovementOverride(ActorMovementBase overrideMovement)
        {
            if (_movementOverride != null)
            {
                CacheOverrideBodyMotion(_movementOverride);
                _movementOverride.OnMovementEnd();
            }

            _movementOverride = overrideMovement;

            if (_movementOverride != null)
            {
                _movementOverride.OnMovementCreated(_actor);
                _movementOverride.Initialize();
            }
        }

        /// <summary>
        /// movement override 해제. base movement로 자연 복귀.
        /// </summary>
        public void ClearMovementOverride()
        {
            if (_movementOverride == null)
                return;

            CacheOverrideBodyMotion(_movementOverride);
            _movementOverride.OnMovementEnd();
            _movementOverride = null;
        }

        /// <summary>
        /// Shot 이동 시작. override로 등록되므로 state와 독립적으로 동작.
        /// </summary>
        public void StartShot(in ShotParams shotParams, int maxBoundCount = 0)
        {
            ShotActorMovement shotMovement = new ShotActorMovement();
            SetMovementOverride(shotMovement);
            shotMovement.SetShotParams(in shotParams);

            if (maxBoundCount > 0)
                shotMovement.SetBoundParams(maxBoundCount);
            
            _actor.GetActorComponent<CatchActorComponent>().ReleaseCatch();
            _actor.Detach();

            if(_actor._actorType == ActorType.Character)
            {
                _actor.GetActorComponent<CharacterActorComponent>()?._characterPhysicsController.ChangePhysicsState(CharacterPhysicsController.PhysicsState.Air);
            }
            else
            {
                _actor.GetActorComponent<GimmickActorComponent>().ExecuteGimmickEvent(EventRegistryID.kEventRegistryID_OnShot);
            }
        }

        private void CacheOverrideBodyMotion(ActorMovementBase movement)
        {
            if (movement == null || movement is not ShotActorMovement)
                return;

            if (_actor is not GimmickActor gimmickActor)
                return;

            float angularVelocity = 0f;
            movement.TryGetAngularVelocity(out angularVelocity);
            gimmickActor.CachePendingBodyMotion(movement._velocity, angularVelocity);
        }

    }
}