using UnityEngine;
using Spine;
using System.Text;
using System.Collections.Generic;

namespace GameFramework
{
    public class CharacterActorComponent : ActorComponentBase
    {
        public override ActorComponentType GetActorComponentType() => ActorComponentType.Character;

        public bool _flipState { get; private set; } = false;
        public ActorDefenceResultType _defenceResult { get; private set; } = ActorDefenceResultType.None;
        public Vector2 _characterDirection{get; set;} = Vector2.right;
        
        public CharacterInfo _characterInfo{get; private set;} = null;
        public CharacterPhysicsController _characterPhysicsController{get; private set;} = null;
        public CharacterPhysicsController.PhysicsState _physicsState { get { return _characterPhysicsController._physicsState; } }
        public Vector2 _capsuleAABB
        {
            get
            {
                if (_characterInfo == null)
                    return Vector2.zero;

                if (_characterPhysicsController != null && _ownerActor != null)
                {
                    _characterPhysicsController.GetBodyAabb(_ownerActor._transform.position, out Vector2 center, out Vector2 size);
                    return size;
                }

                return new Vector2(_characterInfo._capsuleSize.x * 2f, _characterInfo._capsuleSize.y);
            }
        }
        public bool _isAnimationEnd { get { return _isSpineMode ? _spineAnimationPlayer._IsAnimationEnd : _animationPlayer._isAnimationEnd; } }
        public bool _isActionEndRaw { get { return (_isSpineMode ? _spineAnimationPlayer._IsActionEnd : _animationPlayer._isActionEnd) && _actionStateMachine._nextStateIndex == -1; } }
        public bool _isActionEnd { get { return _isActionEndRaw && _actionStateMachine.IsActionFlowContinuing(_ownerActor) == false; } }
        public bool _hasPendingActionChange { get { return _actionStateMachine != null && _actionStateMachine._nextStateIndex >= 0; } }
        public bool _isOnPlatform { get { return _characterPhysicsController._isOnPlatform; } }
        public bool _isIgnoreCollision { get { return _characterPhysicsController._ignoreCollision; } }
        public bool _isIgnoreCharacterCollision
        {
            get
            {
                ActionStateData actionStateData = _actionStateMachine != null ? _actionStateMachine.GetCurrentState() : null;
                return actionStateData != null && actionStateData._ignoreCharacterCollision;
            }
        }
        public bool _onGround { get { return _characterPhysicsController._physicsState == CharacterPhysicsController.PhysicsState.Ground; } }
        public bool _aiLogicTerminated { get { return _ownerActor.GetActorComponent<AIActorComponent>()?._aiLogicTerminated ?? false; } }
        public float _actionElapsedTime{ get { return _actionStateMachine._actionElapsedTime; } }
        public uint _currentActionNameHash
        {
            get
            {
                ActionStateData actionStateData = _actionStateMachine.GetCurrentState();
                return actionStateData != null ? actionStateData._nameHash : 0u;
            }
        }
        public float _lastMoveBlockRate { get { return _characterPhysicsController._lastMoveBlockRate; } }
        public float _lastYAxisMoveBlockRate { get { return _characterPhysicsController._lastYAxisMoveBlockRate; } }
        public bool _lastMoveCollided { get { return _characterPhysicsController._lastMoveCollided; } }
        public float _groundDistance { get { return _characterPhysicsController._groundDistance; } }
        public bool _canCoyoteJump { get { return _coyoteTimer > 0f; } }
        public float _currentAnimationMoveSpeedRate { get { return _animationMoveSpeedRate; } }

        public ActorMovementType _currentMovementType { get { return _movementController.GetCurrentMovement()?.GetMovementType() ?? ActorMovementType.None; } }

        private bool _isSpineMode = false;

        // Animation time accessors that work regardless of render mode
        private bool _animIsEnd => _isSpineMode ? _spineAnimationPlayer._IsAnimationEnd : _animationPlayer._isAnimationEnd;
        private bool _animIsEndThisFrame => _isSpineMode ? _spineAnimationPlayer._IsAnimationEndThisFrame : _animationPlayer._isAnimationEndThisFrame;
        private float _animPrevTime => _isSpineMode ? _spineAnimationPlayer._PrevAnimationTime : _animationPlayer._prevAnimationTime;
        private float _animCurrentTime => _isSpineMode ? _spineAnimationPlayer._CurrentAnimationTime : _animationPlayer._currentAnimationTime;
        private float _animPrevActionTime => _isSpineMode ? _spineAnimationPlayer._PrevActionTime : _animationPlayer._prevActionTime;
        private float _animCurrentActionTime => _isSpineMode ? _spineAnimationPlayer._CurrentActionTime : _animationPlayer._currentActionTime;
        private int _animLoopCount => _isSpineMode ? _spineAnimationPlayer._TotalLoopCountPerFrame : _animationPlayer._totalLoopCountPerFrame;
        private float _animTotalDuration => _isSpineMode ? _spineAnimationPlayer._AnimationTotalDuration : _animationPlayer._animationTotalDuration;

        private float ConvertEventTime(float frameRate)
        {
            if (_isSpineMode)
                return _spineAnimationPlayer.ConvertTimeFromFrameRate(frameRate);
            else
                return _animationPlayer.ConvertTimeFromFrameRate(frameRate);
        }

        private float ConvertAnimationTimeToFrame(float time)
        {
            if (_isSpineMode)
                return _spineAnimationPlayer.ConvertFrameRateFromTime(time);
            else
                return _animationPlayer.ConvertFrameRateFromTime(time);
        }

        private float GetAnimationFrameCount()
        {
            if (_isSpineMode)
                return _spineAnimationPlayer != null ? _spineAnimationPlayer._AnimationFrameCount : 0f;

            return _animationPlayer != null ? _animationPlayer._animationFrameCount : 0f;
        }

        private float ResolveAnimationBlendTime(float blendTime, float blendFrame)
        {
            if (blendTime > 0f)
                return blendTime;

            if (blendFrame <= 0f)
                return 0f;

            return ConvertEventTime(blendFrame);
        }

        private void SetAnimationPlaybackSpeed(float speed)
        {
            float resolvedSpeed = Mathf.Max(0.01f, speed);

            if (_isSpineMode)
                _spineAnimationPlayer?.SetAnimationSpeed(resolvedSpeed);
            else
                _animationPlayer?.SetAnimationSpeed(resolvedSpeed);
        }

        private void ApplyCurrentAnimationSpeed(ActionStateData actionStateData)
        {
            if (actionStateData == null)
                return;

            float currentTime = _animCurrentTime;
            float currentFrame = ConvertAnimationTimeToFrame(currentTime);
            float animationSpeed = actionStateData.ResolveAnimationSpeed(_currentAnimationIndex, currentFrame, currentTime);
            SetAnimationPlaybackSpeed(animationSpeed);
        }

        private ActionStateMachine _actionStateMachine = null;
        private AnimationPlayer _animationPlayer = null;
        private SpineAnimationPlayer _spineAnimationPlayer = null;
        public ActorMovementController _movementController { get; private set; } = null;

        private int _currentAnimationIndex = 0;
        private float _animationMoveSpeedRate = 1f;

        private const float kCoyoteJumpDuration = 0.05f;
        private const float kSoftCharacterSeparationResponseRate = 12f;
        private const float kSoftCharacterSeparationMaxHorizontalSpeed = 2.5f;
        private const float kSoftCharacterSeparationMaxVerticalSpeed = 2.5f;
        private const float kSoftCharacterSeparationBias = 0.001f;
        private const float kSoftCharacterQueryPadding = 0.5f;
        private float _coyoteTimer = 0f;
        private bool _prevOnGround = false;
        private bool _hasDroppedDeathItems = false;
        private object _sequenceAnimationOwner = null;
        private uint _sequenceRestoreActionNameHash = 0u;
        private bool _hasSequenceControlOverride = false;

        private ActorID _registeredGimmickId = ActorID.Invalid;
        private Vector2 _surfaceDirectionBasisRight = Vector2.right;
        private Vector2 _surfaceDirectionBasisUp = Vector2.up;
        private bool _hasSurfaceDirectionBasis = false;
        private HashSet<ActorID> _contactAttackOverlappingActorIds = new HashSet<ActorID>();
        private HashSet<ActorID> _contactAttackFrameActorIds = new HashSet<ActorID>();
        private SkillInfo _contactAttackSkillInfo = null;
        private string _resolvedContactAttackSkillName = string.Empty;
        private bool _contactAttackSkillLookupFailed = false;


#if UNITY_EDITOR
        public bool _showDebugInfo = false;
    private readonly List<ActionAnimationFrameTagData> _debugFrameTags = new List<ActionAnimationFrameTagData>();
    private readonly List<uint> _debugFrameTagNameHashes = new List<uint>();
    private readonly StringBuilder _debugStringBuilder = new StringBuilder();
#endif
    private readonly List<float> _moveSpeedRangeBreakpoints = new List<float>();

        public override void OnComponentAdded()
        {
            base.OnComponentAdded();

            _animationPlayer = new AnimationPlayer();
            _actionStateMachine = new ActionStateMachine();
            _movementController = new ActorMovementController(_ownerActor);
            _characterPhysicsController = new CharacterPhysicsController();
        }

        public void SetCharacterInfo(CharacterInfo characterInfo)
        {
            _characterInfo = characterInfo;
            _characterInfo?.NormalizeCapsuleSize();
            ResetContactAttackState();
        }

        public override void OnActorCreated()
        {
            base.OnActorCreated();

            _actionStateMachine.Initialize();
            _animationPlayer.Initialize();
            _movementController.Initialize();

            RenderActorComponent renderComponent = _ownerActor.GetActorComponent<RenderActorComponent>();
            renderComponent.SetupRenderer(_characterInfo);
            _isSpineMode = renderComponent._isSpine;

            if (_isSpineMode)
            {
                _spineAnimationPlayer = new SpineAnimationPlayer();
                _spineAnimationPlayer.Initialize(renderComponent._skeletonAnimation, renderComponent._defaultSpineFlip);
            }
        }

        public override void OnInitialize()
        {
            if (_characterInfo == null)
            {
                DebugUtill.Assert(false, "CharacterInfo가 null입니다.");
                return;
            }

            StatusActorComponent statusComponent = _ownerActor.GetActorComponent<StatusActorComponent>();
            if (statusComponent != null)
                statusComponent.InitializeStatusInfos(_characterInfo._statusDatas);
            else
            {
                DebugUtill.Assert(false, "StatusActorComponent가 없음");
            }

            _flipState = false;
            _defenceResult = ActorDefenceResultType.None;
            ReleaseSequenceAnimationState(false);

            _actionStateMachine.SetActionData(_characterInfo._actionData);
            _ownerActor.InitializeCustomValues(EventExecutionSource.Action, _characterInfo._actionData._actionValues);
            _characterPhysicsController.Initialize(_characterInfo._capsuleSize.y, _characterInfo._capsuleSize.x, _characterInfo._navigationType);

            ActionStateData actionStateData = _actionStateMachine.GetCurrentState();
            if (actionStateData != null)
                OnActionChanged(actionStateData);

            _characterDirection = Vector2.right;
            _ownerActor.SetDirection(_characterDirection);
            _surfaceDirectionBasisRight = Vector2.right;
            _surfaceDirectionBasisUp = Vector2.up;
            _hasSurfaceDirectionBasis = false;

            _coyoteTimer = 0f;
            _prevOnGround = _onGround;
            _hasDroppedDeathItems = false;
            UnregisterFromCurrentGimmick();
            ResolveContactAttackSkillInfo();
            _animationMoveSpeedRate = 1f;

#if UNITY_EDITOR
            _showDebugInfo = false;
#endif

        }

        public override void OnUpdateFrame(float deltaTime)
        {
            float prevRotationDeg = _ownerActor._transform.rotation.eulerAngles.z;

            if (_actionStateMachine.UpdateStateChange(deltaTime, _ownerActor))
            {
                ActionStateData actionStateData = _actionStateMachine.GetCurrentState();
                if (actionStateData != null)
                {
                    OnActionChanged(actionStateData);
                }
                else
                {
                    DebugUtill.Assert(false, "현재 ActionStateData가 없습니다. 치명적인 오류");
                    return;
                }
            }

            ApplyCurrentAnimationSpeed(_actionStateMachine.GetCurrentState());

            if (_isSpineMode)
                _spineAnimationPlayer.OnUpdateAnimation(deltaTime);
            else
                _animationPlayer.OnUpdateAnimation(deltaTime);

            ExecuteGameEvents();
            UpdateCurrentAnimationMoveSpeedRate(_actionStateMachine.GetCurrentState());

            _movementController.OnUpdateMovement(deltaTime);
            UpdateMovementDrivenRotation();

            ActionStateData state = _actionStateMachine.GetCurrentState();
            if (state._directionUpdateOnce == false)
                UpdateCharacterActorDirection(state._directionOffsetAngle, state._directionType);
            if (state._flipTypeUpdateOnce == false)
                UpdateActorFlipState(state._flipType);

            Vector3 prevPosition = _ownerActor._transform.position;
            Vector3 spinePhysicsMotionDelta = Vector3.zero;
            if(_actionStateMachine.GetCurrentState()._freezePosition == false)
            {
                if (_movementController.GetCurrentMoveType() == ActorMovementMoveType.Teleport)
                {
                    if (_movementController.TryGetTeleportPosition(out Vector3 teleportPosition))
                    {
                        _ownerActor._transform.position = teleportPosition;
                        _characterPhysicsController._position = teleportPosition;
                        _characterPhysicsController._velocity = Vector2.zero;
                        _characterPhysicsController.UpdatePhysicsState(0f);
                    }
                }
                else
                {
                    _characterPhysicsController._position = prevPosition;
                    _characterPhysicsController._velocity = _movementController._velocity;
                    ApplyPlatformMovementDelta();
                    _characterPhysicsController.UpdateCeilingIgnoreState();
                    _characterPhysicsController.DepenetrateCapsule();
                    _characterPhysicsController.UpdatePhysicsState(deltaTime);
                    spinePhysicsMotionDelta = _characterPhysicsController._position - prevPosition;

                    // Physics 결과를 Movement에 반영 (벽에 막힌 정도를 다음 프레임 속도에 적용)
                    _movementController.ApplyPhysicsResult(_characterPhysicsController._lastMoveBlockRate, _characterPhysicsController._lastYAxisMoveBlockRate, _characterPhysicsController._lastMoveCollided, _characterPhysicsController._lastCollisionNormal);

                    _ownerActor._transform.position = _characterPhysicsController._position;
                    ResolveSoftCharacterOverlap(deltaTime);
                }
            }

            if (_isSpineMode)
            {
                float currentRotationDeg = _ownerActor._transform.rotation.eulerAngles.z;
                float spinePhysicsRotationDelta = Mathf.DeltaAngle(prevRotationDeg, currentRotationDeg);
                _spineAnimationPlayer?.SetPhysicsMotion(spinePhysicsMotionDelta, spinePhysicsRotationDelta);
            }

            _ownerActor.SetVelocity(_characterPhysicsController._velocity);

            if(_ownerActor._effectiveControlType == ActorControlType.Input)
                GameMaster.Instance._worldMapManager.RequestRoomTransition(prevPosition, _ownerActor._transform.position);

            UpdateCoyoteTimer(deltaTime);

            if(_prevOnGround != _onGround && _onGround)
                ExecuteActionEventRegistry(EventRegistryID.kEventRegistryID_OnGround);

            RenderActorComponent renderActorComponent = _ownerActor.GetActorComponent<RenderActorComponent>();
            if (renderActorComponent != null)
            {
                if (_isSpineMode)
                {
                    _spineAnimationPlayer.SetFlip(_flipState);
                }
                else
                {
                    renderActorComponent.SetSprite(_animationPlayer.GetCurrentSprite());
                    bool flip = _animationPlayer.GetCurrentFlip();
                    renderActorComponent._spriteRenderer.flipX = _flipState ? !flip : flip;
                }
            }
            
            _prevOnGround = _onGround;

#if UNITY_EDITOR

            if(_showDebugInfo)
            {
                Vector2 size = _capsuleAABB;
                Vector2 capsuleCenter = _ownerActor.GetCenterPosition();
                float capsuleRotation = 0f;

                if (_characterPhysicsController != null)
                    _characterPhysicsController.GetBodyCapsule(_ownerActor._transform.position, out capsuleCenter, out size, out capsuleRotation);

                GizmoHelper.Instance.DrawCapsule(capsuleCenter, size, Color.green, capsuleRotation);
                GizmoHelper.Instance.DrawArrow(_ownerActor._transform.position, (Vector2)_ownerActor._transform.position + _ownerActor._direction, Color.red, 0f);
                DebugTextManager.Instance.ShowObjectText("PhysicsState", _ownerActor.gameObject, $"PhysicsState: {_characterPhysicsController._physicsState}", 0f, Color.black);
                DebugTextManager.Instance.ShowObjectText("ControlType", _ownerActor.gameObject, $"ControlType: {_ownerActor._effectiveControlType} (Base: {_ownerActor._controlType})", 0f, Color.black);
                DebugTextManager.Instance.ShowObjectText("ActionState", _ownerActor.gameObject, $"ActionState: {_actionStateMachine.GetCurrentState()._name}", 0f, Color.black);
                AIActorComponent aiComponent = _ownerActor.GetActorComponent<AIActorComponent>();
                string aiStateName = aiComponent?.GetCurrentState()?._name ?? "NULL";
                string aiLogicStateName = aiComponent?.GetCurrentLogicState()?._name ?? "NULL";
                DebugTextManager.Instance.ShowObjectText("AIState", _ownerActor.gameObject, $"AIState: {aiStateName}", 0f, Color.black);
                DebugTextManager.Instance.ShowObjectText("AILogicState", _ownerActor.gameObject, $"AILogicState: {aiLogicStateName}", 0f, Color.black);

                SkillActorComponent skillComponent = _ownerActor.GetActorComponent<SkillActorComponent>();
                string buffText = BuildBuffDebugText(skillComponent);
                DebugTextManager.Instance.ShowObjectText("BuffList", _ownerActor.gameObject, buffText, 0f, Color.black);
                DebugTextManager.Instance.ShowObjectText("FrameTags", _ownerActor.gameObject, BuildFrameTagDebugText(), 0f, Color.black);
            }
#endif
        }

        public override void OnTeleport(Vector3 position)
        {
            base.OnTeleport(position);

            Vector3 prevPosition = _characterPhysicsController._position;

            _characterPhysicsController._position = position;
            _characterPhysicsController._velocity = Vector2.zero;
            _characterPhysicsController.DepenetrateCapsule();
            _characterPhysicsController.UpdatePhysicsState(0f);

            _movementController.OnTeleport(position);

            if(_prevOnGround != _onGround && _onGround)
                ExecuteActionEventRegistry(EventRegistryID.kEventRegistryID_OnGround);

            _coyoteTimer = 0f;
            _prevOnGround = _onGround;

            if(_ownerActor._effectiveControlType == ActorControlType.Input)
                GameMaster.Instance._worldMapManager.RequestRoomTransition(prevPosition, position);
        }

        public override void OnAfterUpdateFrame(float deltaTime)
        {
            base.OnAfterUpdateFrame(deltaTime);

            if (_isSpineMode)
                _spineAnimationPlayer?.ApplyAnimationPose();

            _defenceResult = ActorDefenceResultType.None;

        }

        private void UpdateCoyoteTimer(float deltaTime)
        {
            bool currentOnGround = _onGround;
            bool transitionedToAir = _prevOnGround && !currentOnGround;

            if (transitionedToAir)
                _coyoteTimer = kCoyoteJumpDuration;
            else if (currentOnGround)
                _coyoteTimer = 0f;
            else
                _coyoteTimer = Mathf.Max(0f, _coyoteTimer - deltaTime);

        }

        private void ResetContactAttackState()
        {
            _contactAttackSkillInfo = null;
            _resolvedContactAttackSkillName = string.Empty;
            _contactAttackSkillLookupFailed = false;
            ClearContactAttackOverlapState();
        }

        private void ResolveContactAttackSkillInfo()
        {
            string skillName = _characterInfo != null ? _characterInfo._contactAttackSkillName : string.Empty;
            if (_resolvedContactAttackSkillName == skillName)
            {
                if (_contactAttackSkillInfo != null || string.IsNullOrWhiteSpace(skillName) || _contactAttackSkillLookupFailed)
                    return;
            }

            _resolvedContactAttackSkillName = skillName ?? string.Empty;
            _contactAttackSkillInfo = null;
            _contactAttackSkillLookupFailed = false;

            if (string.IsNullOrWhiteSpace(_resolvedContactAttackSkillName))
                return;

            SkillInfoData skillInfoData = GameMaster.InstanceOrNull != null ? GameMaster.InstanceOrNull._skillInfoData : null;
            if (skillInfoData == null)
                return;

            _contactAttackSkillInfo = skillInfoData.FindSkillInfo(_resolvedContactAttackSkillName);
            if (_contactAttackSkillInfo != null)
                return;

            _contactAttackSkillLookupFailed = true;
            DebugUtill.Assert(false, $"Character[{_characterInfo._name}]의 접촉 공격 스킬을 찾을 수 없습니다. [name: {_resolvedContactAttackSkillName}]");
        }

        private void ClearContactAttackOverlapState()
        {
            _contactAttackOverlappingActorIds.Clear();
            _contactAttackFrameActorIds.Clear();
        }

        private void FinalizeContactAttackOverlapState()
        {
            HashSet<ActorID> temp = _contactAttackOverlappingActorIds;
            _contactAttackOverlappingActorIds = _contactAttackFrameActorIds;
            _contactAttackFrameActorIds = temp;
            _contactAttackFrameActorIds.Clear();
        }

        private void TryProcessContactAttack(AttackActorComponent attackComponent, ActorBase otherActor, CharacterActorComponent otherCharacter)
        {
            if (attackComponent == null || otherActor == null || otherCharacter == null || otherCharacter._characterPhysicsController == null)
                return;

            TargetActorComponent targetComponent = otherActor.GetActorComponent<TargetActorComponent>();
            if (targetComponent == null || targetComponent.IsEnemy(_ownerActor) == false)
                return;

            OBB2D selfBodyObb = _characterPhysicsController.GetBodyObb(_ownerActor._transform.position);
            OBB2D otherBodyObb = otherCharacter._characterPhysicsController.GetBodyObb(otherActor._transform.position);
            SweepContactResult2D contact = OBB2D.OverlapContact(in selfBodyObb, in otherBodyObb);
            if (contact.hit == false)
                return;

            ActorID otherActorId = otherActor._actorId;
            if (otherActorId.IsValid() == false)
                return;

            _contactAttackFrameActorIds.Add(otherActorId);
            if (_contactAttackOverlappingActorIds.Contains(otherActorId))
                return;

            Vector2 attackDirection = contact.normal;
            if (attackDirection.sqrMagnitude <= 0.0001f)
            {
                attackDirection = otherBodyObb.center - selfBodyObb.center;
                if (attackDirection.sqrMagnitude > 0.0001f)
                    attackDirection.Normalize();
                else
                    attackDirection = _ownerActor._direction;
            }

            attackComponent.ProcessContactAttackTarget(_contactAttackSkillInfo, AttackLevel.Light, selfBodyObb, selfBodyObb.center, attackDirection, otherActor);
        }

        private void ResolveSoftCharacterOverlap(float deltaTime)
        {
            if (_characterInfo == null || _characterPhysicsController == null)
            {
                ClearContactAttackOverlapState();
                return;
            }

            if (_characterPhysicsController._ignoreCollision || _isIgnoreCharacterCollision || _ownerActor.IsDead())
            {
                ClearContactAttackOverlapState();
                return;
            }

            ResolveContactAttackSkillInfo();
            bool canProcessContactAttack = _contactAttackSkillInfo != null;
            bool canResolveSoftSeparation = deltaTime > 0f;
            if (GlobalVariables.Instance != null && GlobalVariables.Instance.gv_EnableSoftCharacterSeparation == false)
                canResolveSoftSeparation = false;

            if (canProcessContactAttack)
                _contactAttackFrameActorIds.Clear();
            else
                ClearContactAttackOverlapState();

            if (canProcessContactAttack == false && canResolveSoftSeparation == false)
                return;

            ActorManager actorManager = GameMaster.Instance?._actorManager;
            if (actorManager == null)
            {
                ClearContactAttackOverlapState();
                return;
            }

            Vector3 centerPosition = _ownerActor.GetCenterPosition();
            Vector2 querySize = _capsuleAABB + Vector2.one * kSoftCharacterQueryPadding;
            List<ActorBase> nearbyActors = actorManager.GetActorsInRect(centerPosition, querySize);
            if (nearbyActors == null || nearbyActors.Count == 0)
            {
                ClearContactAttackOverlapState();
                return;
            }

            Vector2 selfSize = _capsuleAABB;
            float accumulatedPushX = 0f;
            float accumulatedPushY = 0f;
            bool useVerticalSeparation = _characterInfo._navigationType == ActorNavigationType.Air;

            for (int i = 0; i < nearbyActors.Count; i++)
            {
                ActorBase otherActor = nearbyActors[i];
                if (otherActor == null || otherActor == _ownerActor)
                    continue;

                if (otherActor._actorType != ActorType.Character || otherActor._released || otherActor.IsDead())
                    continue;

                CharacterActorComponent otherCharacter = otherActor.GetActorComponent<CharacterActorComponent>();
                if (otherCharacter == null || otherCharacter._characterInfo == null)
                    continue;

                if (otherCharacter._isIgnoreCollision || otherCharacter._isIgnoreCharacterCollision)
                    continue;

                Vector3 otherCenterPosition = otherActor.GetCenterPosition();
                Vector2 otherSize = otherCharacter._capsuleAABB;

                float overlapX = (selfSize.x + otherSize.x) * 0.5f - Mathf.Abs(centerPosition.x - otherCenterPosition.x);
                if (overlapX <= kSoftCharacterSeparationBias)
                    continue;

                float overlapY = (selfSize.y + otherSize.y) * 0.5f - Mathf.Abs(centerPosition.y - otherCenterPosition.y);
                if (overlapY <= kSoftCharacterSeparationBias)
                    continue;

                // if (canProcessContactAttack)
                //     TryProcessContactAttack(_ownerActor.GetActorComponent<AttackActorComponent>(), otherActor, otherCharacter);

                if (canResolveSoftSeparation == false)
                    continue;

                float pushDirectionX = centerPosition.x - otherCenterPosition.x;
                if (Mathf.Abs(pushDirectionX) <= kSoftCharacterSeparationBias)
                    pushDirectionX = _ownerActor._actorId < otherActor._actorId ? -1f : 1f;

                accumulatedPushX += Mathf.Sign(pushDirectionX) * (overlapX * 0.5f);

                if (useVerticalSeparation == false)
                    continue;

                float pushDirectionY = centerPosition.y - otherCenterPosition.y;
                if (Mathf.Abs(pushDirectionY) <= kSoftCharacterSeparationBias)
                    pushDirectionY = _ownerActor._actorId < otherActor._actorId ? 1f : -1f;

                accumulatedPushY += Mathf.Sign(pushDirectionY) * (overlapY * 0.5f);
            }

            if (canProcessContactAttack)
                FinalizeContactAttackOverlapState();

            if (canResolveSoftSeparation == false)
                return;

            Vector2 targetPush = new Vector2(accumulatedPushX, accumulatedPushY);
            if (targetPush.sqrMagnitude <= kSoftCharacterSeparationBias * kSoftCharacterSeparationBias)
                return;

            float responseFactor = 1f - Mathf.Exp(-kSoftCharacterSeparationResponseRate * deltaTime);
            Vector2 pushDelta = targetPush * responseFactor;

            float maxHorizontalDistance = kSoftCharacterSeparationMaxHorizontalSpeed * deltaTime;
            float maxVerticalDistance = useVerticalSeparation ? kSoftCharacterSeparationMaxVerticalSpeed * deltaTime : 0f;

            pushDelta.x = Mathf.Clamp(pushDelta.x, -maxHorizontalDistance, maxHorizontalDistance);
            pushDelta.y = Mathf.Clamp(pushDelta.y, -maxVerticalDistance, maxVerticalDistance);

            if (pushDelta.sqrMagnitude <= kSoftCharacterSeparationBias * kSoftCharacterSeparationBias)
                return;

            _characterPhysicsController.ApplyPlatformDelta(pushDelta, null);
            _characterPhysicsController.DepenetrateCapsule();
            _ownerActor._transform.position = _characterPhysicsController._position;
        }

        private void UpdateMovementDrivenRotation()
        {
            if (_ownerActor._isAttached || _characterPhysicsController == null)
                return;

            float rotationDeg = 0f;
            if (_movementController == null || _movementController.TryGetRotation(out rotationDeg) == false)
                rotationDeg = 0f;

            _ownerActor._transform.rotation = Quaternion.Euler(0f, 0f, rotationDeg);

            if (IsSurfaceWalkMovementActive())
                _characterPhysicsController.SetBodyRotation(rotationDeg);
            else
                _characterPhysicsController.SetBodyRotation(0f);
        }

        private bool IsSurfaceWalkMovementActive()
        {
            FrameActorMovement frameMovement = _movementController?.GetCurrentMovement() as FrameActorMovement;
            return frameMovement != null && frameMovement.IsSurfaceWalkMode();
        }

        private bool TryGetSurfaceAxes(out Vector2 surfaceRight, out Vector2 surfaceUp)
        {
            surfaceRight = Vector2.right;
            surfaceUp = Vector2.up;

            if (IsSurfaceWalkMovementActive() == false || _characterPhysicsController == null)
            {
                _hasSurfaceDirectionBasis = false;
                return false;
            }

            surfaceRight = _characterPhysicsController.RightDirection;
            surfaceUp = _characterPhysicsController.UpDirection;
            return true;
        }

        private Vector2 ResolveKeptSurfaceDirection(Vector2 cachedDirection, Vector2 surfaceRight, Vector2 surfaceUp)
        {
            if (_hasSurfaceDirectionBasis == false)
                return cachedDirection;

            Vector2 direction = ReprojectSurfaceDirection(cachedDirection, _surfaceDirectionBasisRight, _surfaceDirectionBasisUp, surfaceRight, surfaceUp);
            if (direction.sqrMagnitude > 0.0001f)
                return direction.normalized;

            float tangentComponent = Vector2.Dot(cachedDirection, _surfaceDirectionBasisRight);
            if (Mathf.Abs(tangentComponent) > 0.0001f)
                return surfaceRight * Mathf.Sign(tangentComponent);

            float normalComponent = Vector2.Dot(cachedDirection, _surfaceDirectionBasisUp);
            if (Mathf.Abs(normalComponent) > 0.0001f)
                return surfaceUp * Mathf.Sign(normalComponent);

            return cachedDirection;
        }

        private static Vector2 ReprojectSurfaceDirection(Vector2 direction, Vector2 previousSurfaceRight, Vector2 previousSurfaceUp, Vector2 currentSurfaceRight, Vector2 currentSurfaceUp)
        {
            float tangentComponent = Vector2.Dot(direction, previousSurfaceRight);
            float normalComponent = Vector2.Dot(direction, previousSurfaceUp);
            return (currentSurfaceRight * tangentComponent) + (currentSurfaceUp * normalComponent);
        }

        private void CacheSurfaceDirectionBasis(Vector2 surfaceRight, Vector2 surfaceUp)
        {
            _surfaceDirectionBasisRight = surfaceRight;
            _surfaceDirectionBasisUp = surfaceUp;
            _hasSurfaceDirectionBasis = true;
        }

        private bool TryUpdateSurfaceAlignedDirection(ref Vector2 cachedDirection, float offsetAngle, ActorDirectionType actorDirectionType)
        {
            if (TryGetSurfaceAxes(out Vector2 surfaceRight, out Vector2 surfaceUp) == false)
                return false;

            Vector2 direction = cachedDirection;
            switch (actorDirectionType)
            {
                case ActorDirectionType.Left:
                    direction = -surfaceRight;
                    break;
                case ActorDirectionType.Right:
                    direction = surfaceRight;
                    break;
                case ActorDirectionType.Up:
                    direction = surfaceUp;
                    break;
                case ActorDirectionType.Down:
                    direction = -surfaceUp;
                    break;
                case ActorDirectionType.Keep:
                    direction = ResolveKeptSurfaceDirection(cachedDirection, surfaceRight, surfaceUp);
                    break;
                case ActorDirectionType.StickInput:
                    {
                        if (_ownerActor._effectiveControlType != ActorControlType.Input)
                            direction = cachedDirection;
                        else
                        {
                            InputActorComponent inputActorComponent = _ownerActor.GetActorComponent<InputActorComponent>();
                            float horizontalInput = inputActorComponent != null ? inputActorComponent.GetInputAxis().x : 0f;
                            if (Mathf.Abs(horizontalInput) > 0.0001f)
                                direction = surfaceRight * Mathf.Sign(horizontalInput);
                            else
                                direction = cachedDirection;
                        }
                    }
                    break;
                case ActorDirectionType.MoveDirection:
                    if (_movementController != null && _movementController._velocity.sqrMagnitude > 0.0001f)
                        direction = _movementController._velocity.normalized;
                    else if (_ownerActor._velocity.sqrMagnitude > 0.0001f)
                        direction = _ownerActor._velocity.normalized;
                    break;
                default:
                    return false;
            }

            if (direction.sqrMagnitude <= 0f)
                direction = cachedDirection.sqrMagnitude > 0f ? cachedDirection : surfaceRight;

            cachedDirection = direction.normalized;
            float facingDot = Vector2.Dot(cachedDirection, surfaceRight);
            float signedOffset = facingDot < 0f ? -offsetAngle : offsetAngle;
            Vector2 finalDirection = Quaternion.Euler(0f, 0f, signedOffset) * cachedDirection;
            CacheSurfaceDirectionBasis(surfaceRight, surfaceUp);
            _ownerActor.SetDirection(finalDirection);
            return true;
        }

        private void ApplyPlatformMovementDelta()
        {
            if (_characterPhysicsController._physicsState == CharacterPhysicsController.PhysicsState.Ground)
            {
                ApplyGroundPlatformDelta();
                return;
            }

            ActorMovementBase currentMovement = _movementController.GetCurrentMovement();
            if (currentMovement != null && currentMovement.IsWallAttachedMovement())
            {
                ApplyWallPlatformDelta();
                return;
            }

            UnregisterFromCurrentGimmick();
        }

        private void ApplyGroundPlatformDelta()
        {
            ActorID actorId = _characterPhysicsController._currentGroundActorId;
            UpdateGimmickRiderRegistration(actorId);

            if (actorId == ActorID.Invalid)
                return;

            ActorBase actor = GameMaster.Instance._actorManager.GetActorById(actorId);
            if(actor == null || actor._actorType != ActorType.Gimmick)
                return;

            GimmickActorComponent gimmickComponent = actor.GetActorComponent<GimmickActorComponent>();

            Vector3 delta = gimmickComponent._moveDeltaPosition;
            if (delta.sqrMagnitude < Mathf.Epsilon)
                return;

            _characterPhysicsController.ApplyPlatformDelta(delta, _characterPhysicsController._currentGround);
        }

        private void ApplyWallPlatformDelta()
        {
            EnvironmentActorComponent envComponent = _ownerActor.GetActorComponent<EnvironmentActorComponent>();
            if (envComponent == null || !envComponent._wallValid || envComponent._wallActorId == ActorID.Invalid)
            {
                UnregisterFromCurrentGimmick();
                return;
            }

            ActorID wallActorId = envComponent._wallActorId;
            UpdateGimmickRiderRegistration(wallActorId);

            ActorBase wallActor = GameMaster.Instance._actorManager.GetActorById(wallActorId);
            if (wallActor == null || wallActor._actorType != ActorType.Gimmick)
                return;

            GimmickActorComponent gimmickComponent = wallActor.GetActorComponent<GimmickActorComponent>();

            Vector3 delta = gimmickComponent._moveDeltaPosition;
            if (delta.sqrMagnitude < Mathf.Epsilon)
                return;

            _characterPhysicsController.ApplyPlatformDelta(delta, envComponent._wallCollider);
        }

        private void UpdateGimmickRiderRegistration(ActorID newGimmickId)
        {
            if (_registeredGimmickId == newGimmickId)
                return;

            UnregisterFromCurrentGimmick();

            if (newGimmickId == ActorID.Invalid)
                return;

            ActorBase newGimmick = GameMaster.Instance._actorManager.GetActorById(newGimmickId);
            if (newGimmick == null || newGimmick._actorType != ActorType.Gimmick)
                return;

            GimmickActorComponent gimmickComponent = newGimmick.GetActorComponent<GimmickActorComponent>();
            if (gimmickComponent == null)
                return;

            gimmickComponent.RegisterRider(_ownerActor._actorId);
            _registeredGimmickId = newGimmickId;
        }

        private void UnregisterFromCurrentGimmick()
        {
            if (_registeredGimmickId == ActorID.Invalid)
                return;

            ActorBase gimmick = GameMaster.Instance._actorManager.GetActorById(_registeredGimmickId);
            if (gimmick != null)
            {
                GimmickActorComponent gimmickComponent = gimmick.GetActorComponent<GimmickActorComponent>();
                if (gimmickComponent != null)
                    gimmickComponent.UnregisterRider(_ownerActor._actorId);
            }

            _registeredGimmickId = ActorID.Invalid;
        }

#if UNITY_EDITOR
        private static string BuildBuffDebugText(SkillActorComponent skillComponent)
        {
            if (skillComponent == null)
                return "Buffs: None";

            var buffs = skillComponent.GetActiveBuffs();
            if (buffs == null || buffs.Count == 0)
                return "Buffs: None";

            StringBuilder builder = new StringBuilder();
            builder.Append("Buffs: ");

            bool hasAny = false;
            for (int i = 0; i < buffs.Count; i++)
            {
                BuffRuntime runtime = buffs[i];
                if (runtime == null || runtime._info == null)
                    continue;

                if (hasAny)
                    builder.Append(", ");

                string typeName = runtime._info.GetType().Name;
                string displayName = typeName;

                if (!string.IsNullOrEmpty(runtime._info._buffKey))
                    displayName = $"{runtime._info._buffKey}({typeName})";

                builder.Append(displayName);

                if (runtime._stackCount > 1)
                    builder.Append($" x{runtime._stackCount}");

                hasAny = true;
            }

            if (!hasAny)
                return "Buffs: None";

            return builder.ToString();
        }

        private string BuildFrameTagDebugText()
        {
            _debugFrameTags.Clear();
            if (CollectCurrentAnimationFrameTags(_debugFrameTags) == 0)
                return "FrameTags: None";

            _debugFrameTagNameHashes.Clear();
            _debugStringBuilder.Clear();
            _debugStringBuilder.Append("FrameTags: ");

            bool hasAny = false;
            for (int i = 0; i < _debugFrameTags.Count; i++)
            {
                ActionAnimationFrameTagData frameTag = _debugFrameTags[i];
                if (frameTag == null || frameTag._nameHash == 0u)
                    continue;

                if (_debugFrameTagNameHashes.Contains(frameTag._nameHash))
                    continue;

                if (hasAny)
                    _debugStringBuilder.Append(", ");

                _debugFrameTagNameHashes.Add(frameTag._nameHash);
                _debugStringBuilder.Append(MathEx.HashToString(frameTag._nameHash));
                hasAny = true;
            }

            if (hasAny == false)
                return "FrameTags: None";

            return _debugStringBuilder.ToString();
        }
#endif

        private void OnActionChanged(ActionStateData actionStateData)
        {
            OnActionChanged_GameEvent();

            _ownerActor.GetActorComponent<AttackActorComponent>()?.OnActionChanged();

            bool isLoopingCurrentAction = _actionStateMachine._isSameActionPrev;
            if (isLoopingCurrentAction == false || actionStateData._directionUpdateOnce == false)
                UpdateCharacterActorDirection(actionStateData._directionOffsetAngle, actionStateData._directionType);
            if (isLoopingCurrentAction == false || actionStateData._flipTypeUpdateOnce == false)
                UpdateActorFlipState(actionStateData._flipType);

            _currentAnimationIndex = GetCurrentAnimationNameIndex();
            string animationName = _actionStateMachine.GetCurrentState()._animationNames[_currentAnimationIndex];
            bool keepAnimationRateOnBranch = _actionStateMachine._keepAnimationRateOnStateEnter
                && _actionStateMachine.GetPrevState() != null;
            float animationBlendTimeOnBranch = ResolveAnimationBlendTime(
                _actionStateMachine._animationBlendTimeOnStateEnter,
                _actionStateMachine._animationBlendFrameOnStateEnter);

            if (_isSpineMode)
            {
                bool loop = ShouldLoopSpineAnimation(animationName, actionStateData._actionTime, _actionStateMachine.IsDummyStateActive);
                if (keepAnimationRateOnBranch)
                    _spineAnimationPlayer.ChangeAnimationKeepRate(animationName, loop, animationBlendTimeOnBranch);
                else
                    _spineAnimationPlayer.ChangeAnimation(animationName, loop, actionStateData._actionTime, animationBlendTimeOnBranch);
            }
            else
            {
                SpriteSheetAnimationData nextAnimationData = _actionStateMachine.FindAnimationData(animationName);
                if (keepAnimationRateOnBranch)
                    _animationPlayer.ChangeAnimationKeepRate(nextAnimationData);
                else
                    _animationPlayer.ChangeAnimation(nextAnimationData, actionStateData._actionTime, _actionStateMachine.IsDummyStateActive);
            }

            ApplyCurrentAnimationSpeed(actionStateData);
            _animationMoveSpeedRate = 1f;

            _movementController.ChangeMovement(actionStateData._movementType, actionStateData._movementInput, _ownerActor);
            UpdateSpineRootMotionCompensation(actionStateData);
            _characterPhysicsController._ignoreCollision = actionStateData._ignoreCollision;
            _characterPhysicsController._ignoreCeil = actionStateData._ignoreCeil;

            if (actionStateData._cooltime > 0f)
            {
                CooltimeActorComponent cooltimeComponent = _ownerActor.GetActorComponent<CooltimeActorComponent>();
                if (cooltimeComponent != null)
                {
                    if (actionStateData._nameHash != 0u)
                        cooltimeComponent.StartCooltime((ulong)actionStateData._nameHash, actionStateData._cooltime, CooltimeSourceType.Action);
                }
            }
        }

        private bool ShouldLoopSpineAnimation(string animationName, float actionTime, bool isSequenceDummyState)
        {
            if (actionTime <= 0f)
                return false;

            Spine.Animation animation = _spineAnimationPlayer?.FindAnimation(animationName);
            if (animation == null)
                return true;

            if (isSequenceDummyState)
                return actionTime > animation.Duration;

            return actionTime <= animation.Duration;
        }

        private void OnActionChanged_GameEvent()
        {
            ActionStateData prevState = _actionStateMachine.GetPrevState();

            if (prevState != null && prevState._gameEvents != null)
            {
                // 애니메이션이 끝까지 실행되지 않고 중간에 바뀌는 경우
                // 현재 시간보다 뒤에 끝나는 이벤트들을 강제 종료
                foreach (var gameEvent in prevState._gameEvents)
                {
                    if (gameEvent == null || gameEvent._gameEventData == null)
                        continue;

                    if (gameEvent._eventEndFrame <= 0f || Mathf.Approximately(gameEvent._eventTriggerFrame, gameEvent._eventEndFrame))
                        continue;

                    float triggerTime = gameEvent._useTriggerTime ? gameEvent._eventTriggerFrame : ConvertEventTime(gameEvent._eventTriggerFrame);
                    float endTimeInSec = gameEvent._useTriggerTime ? gameEvent._eventEndFrame : ConvertEventTime(gameEvent._eventEndFrame);
                    float currentTime = gameEvent._useTriggerTime ? _animCurrentActionTime : _animCurrentTime;

                    // 이미 시작되었고 아직 끝나지 않은 이벤트
                    if (currentTime >= triggerTime && currentTime < endTimeInSec)
                    {
                        EventExecutionDesc executionDesc = new EventExecutionDesc(EventExecutionSource.Action, true);
                        gameEvent._gameEventData.ExecuteEventEnd(endTimeInSec - triggerTime, _ownerActor, _ownerActor, in executionDesc);
                    }
                }
            }
        }

        private int GetCurrentAnimationNameIndex()
        {
            ActionStateData currentState = _actionStateMachine.GetCurrentState();
            if (currentState == null)
                return 0;

            if (currentState._animationNames.Length == 0)
                return 0;

            if (currentState._animationNames.Length == 1)
                return 0;

            float sectorSize = 360f / currentState._animationNames.Length;
            float angle = MathEx.GetAngleFromDirection(_ownerActor._direction);
            int sectorIndex = Mathf.FloorToInt((angle + sectorSize / 2f) / sectorSize) % currentState._animationNames.Length;
            return sectorIndex;
        }

        private void ExecuteGameEvents()
        {
            ActionStateData currentState = _actionStateMachine.GetCurrentState();
            if (currentState == null || currentState._gameEvents == null || currentState._gameEvents.Length == 0)
                return;

            float prevTime = _animPrevTime;
            float currentTime = _animCurrentTime;
            float prevActionTime = _animPrevActionTime;
            float currentActionTime = _animCurrentActionTime;
            int loopCount = _animLoopCount;
            float totalDuration = _animTotalDuration;

            ExecuteGameEventsInRange(currentState._gameEvents, prevActionTime, currentActionTime, true);

            if (totalDuration <= 0f)
                return;

            if (_animIsEnd && _animIsEndThisFrame == false)
                return;

            if (loopCount > 1)
            {
                ExecuteGameEventsInRange(currentState._gameEvents, prevTime, totalDuration, false);

                for (int i = 0; i < loopCount - 1; i++)
                {
                    ExecuteGameEventsInRange(currentState._gameEvents, 0f, totalDuration, false);
                }

                ExecuteGameEventsInRange(currentState._gameEvents, 0f, currentTime, false);
            }
            else
            {
                if (_animIsEnd == false && loopCount > 0)
                    prevTime = 0f;

                ExecuteGameEventsInRange(currentState._gameEvents, prevTime, currentTime, false);
            }
        }

        private bool HasReachedGameEventTrigger(float prevTime, float currentTime, float triggerTime)
        {
            if (Mathf.Approximately(triggerTime, 0f))
                return prevTime <= 0f && currentTime >= 0f;

            return triggerTime > prevTime && triggerTime <= currentTime;
        }

        private void ExecuteGameEventsInRange(ActionGameEventData[] gameEvents, float prevTime, float currentTime, bool useTriggerTime)
        {
            if (gameEvents == null || gameEvents.Length == 0)
                return;

            foreach (var gameEvent in gameEvents)
            {
                if (gameEvent == null || gameEvent._gameEventData == null)
                    continue;

                if (gameEvent._useTriggerTime != useTriggerTime)
                    continue;

                float triggerTime = gameEvent._useTriggerTime ? gameEvent._eventTriggerFrame : ConvertEventTime(gameEvent._eventTriggerFrame);
                bool triggerReached = HasReachedGameEventTrigger(prevTime, currentTime, triggerTime);

                if (gameEvent._eventEndFrame <= 0f || Mathf.Approximately(gameEvent._eventTriggerFrame, gameEvent._eventEndFrame))
                {
                    if (triggerReached)
                    {
                        EventExecutionDesc executionDesc = new EventExecutionDesc(EventExecutionSource.Action, false);
                        gameEvent._gameEventData.ExecuteEvent(_ownerActor, in executionDesc);
                    }
                }
                else
                {
                    float endTimeInSec = gameEvent._useTriggerTime ? gameEvent._eventEndFrame : ConvertEventTime(gameEvent._eventEndFrame);
                    float currentEventTime = currentTime - triggerTime;
                    float endEventTime = endTimeInSec - triggerTime;

                    EventExecutionDesc executionDesc = new EventExecutionDesc(EventExecutionSource.Action, true);

                    if (triggerReached)
                        gameEvent._gameEventData.ExecuteEventStart(0f, endEventTime, _ownerActor, in executionDesc);

                    float overlapStart = Mathf.Max(prevTime, triggerTime);
                    float overlapEnd = Mathf.Min(currentTime, endTimeInSec);

                    if (overlapStart < overlapEnd)
                        gameEvent._gameEventData.ExecuteEvent(currentEventTime, endEventTime, _ownerActor, in executionDesc);
                    else if (triggerReached)
                        gameEvent._gameEventData.ExecuteEvent(currentEventTime, endEventTime, _ownerActor, in executionDesc);

                    // 이벤트 종료 시점 처리
                    if (endTimeInSec > prevTime && endTimeInSec <= currentTime)
                        gameEvent._gameEventData.ExecuteEventEnd(endEventTime, _ownerActor, _ownerActor, in executionDesc);
                }
            }
        }

        public void SetAction(uint actionNameHash)
        {
            _actionStateMachine.RequestActionChange(actionNameHash);
        }

        public bool PlaySequenceAnimation(object ownerToken, SequenceCharacterAnimationRuntimeSpec runtimeSpec)
        {
            if (ownerToken == null || runtimeSpec == null || runtimeSpec.IsValid() == false || _characterInfo == null)
                return false;

            if (_sequenceAnimationOwner == null)
                _sequenceRestoreActionNameHash = _currentActionNameHash;

            if (_hasSequenceControlOverride == false)
            {
                _ownerActor.PushControlOverride(ActorControlType.Sequence, ActorControlOverridePriority.SequencePlayback);
                _hasSequenceControlOverride = true;
            }

            _sequenceAnimationOwner = ownerToken;

            ActionStateData actionStateData = _actionStateMachine.PrepareDummyState();
            SequenceCharacterAnimationRuntimeUtility.ApplyToActionState(actionStateData, runtimeSpec);
            _actionStateMachine.ActivateDummyState();
            OnActionChanged(actionStateData);
            return true;
        }

        public bool StopSequenceAnimation(object ownerToken)
        {
            if (ownerToken == null || object.ReferenceEquals(_sequenceAnimationOwner, ownerToken) == false)
                return false;

            ReleaseSequenceAnimationState(true);
            return true;
        }

        public void Push(Vector2 direction, float force)
        {
            _movementController.Push(direction, force);
        }

        public void Jump(float height)
        {
            ActorMovementBase movement = _movementController.GetCurrentMovement();
            if(movement == null || movement.GetMovementType() != ActorMovementType.FrameMove)
            {
                DebugUtill.Assert(false, "FrameMove 무브먼트가 아닐때 점프를 시도했습니다.");
                return;
            }

            (movement as FrameActorMovement).Jump(height);
        }

        public void ContinuousJump(float speed)
        {
            ActorMovementBase movement = _movementController.GetCurrentMovement();
            if(movement == null || movement.GetMovementType() != ActorMovementType.FrameMove)
            {
                DebugUtill.Assert(false, "FrameMove 무브먼트가 아닐때 점프를 시도했습니다.");
                return;
            }

            (movement as FrameActorMovement).SetContinuousJump(speed);
        }

        public bool TryGetSpineRootMotionVelocity(RootMotionMovementInput input, float deltaTime, out Vector2 velocity)
        {
            velocity = Vector2.zero;

            if (_isSpineMode == false || _spineAnimationPlayer == null || input == null || deltaTime <= 0f)
                return false;

            float scaleX = input._scaleX.Resolve(_ownerActor);
            float scaleY = input._scaleY.Resolve(_ownerActor);
            if (_spineAnimationPlayer.TryExtractRootMotionDelta(input._rootBoneName, input._usePositionX, input._usePositionY,
                scaleX, scaleY, out Vector2 delta) == false)
                return false;

            velocity = delta / deltaTime;
            return true;
        }

        private void UpdateSpineRootMotionCompensation(ActionStateData actionStateData)
        {
            if (_spineAnimationPlayer == null)
                return;

            if (_isSpineMode == false || actionStateData == null)
            {
                _spineAnimationPlayer.ClearRootMotionCompensation();
                return;
            }

            if (actionStateData._movementType != ActorMovementType.RootMotion)
            {
                _spineAnimationPlayer.ClearRootMotionCompensation();
                return;
            }

            RootMotionMovementInput input = actionStateData._movementInput as RootMotionMovementInput;
            if (input == null)
            {
                _spineAnimationPlayer.ClearRootMotionCompensation();
                return;
            }

            _spineAnimationPlayer.SetRootMotionCompensation(input._rootBoneName, input._usePositionX, input._usePositionY);
        }

        public void TerminateLogic()
        {
            _ownerActor.GetActorComponent<AIActorComponent>()?.TerminateLogic();
        }

        public void TryDropDeathItems()
        {
            if (_hasDroppedDeathItems || _characterInfo == null || _characterInfo._dropTableKeyHash == 0u)
                return;

            GameMaster.Instance._itemDropTableData.SpawnPickupGimmicks(_ownerActor, _characterInfo._dropTableKeyHash, _ownerActor._transform.position);
            _hasDroppedDeathItems = true;
        }

        public void IgnorePlatform()
        {
            _characterPhysicsController.IgnoreCurrentPlatform();
        }

        public void ExecuteActionEventRegistry(uint registryID)
        {
            ExecuteActionEventRegistry(registryID, null);
        }

        public void ExecuteActionEventRegistry(uint registryID, ActorBase targetActor)
        {
            ActionData actionData = _characterInfo != null ? _characterInfo._actionData : null;
            if (actionData == null || actionData._actionEventRegistries == null)
                return;

            for (int i = 0; i < actionData._actionEventRegistries.Length; i++)
            {
                var registry = actionData._actionEventRegistries[i];
                if (registry._registryID != registryID || registry._gameEventDatas == null)
                    continue;

                for (int j = 0; j < registry._gameEventDatas.Length; j++)
                {
                    EventExecutionDesc executionDesc = new EventExecutionDesc(EventExecutionSource.Action, false);

                    if (targetActor != null)
                        registry._gameEventDatas[j]?.ExecuteEventToTarget(_ownerActor, targetActor, in executionDesc);
                    else
                        registry._gameEventDatas[j]?.ExecuteEvent(_ownerActor, in executionDesc);
                }
            }
        }

        public bool IsActorInRect(Vector3 position, Vector2 aabb)
        {
            if (_characterInfo == null)
                return false;

            if (_characterPhysicsController == null)
                return false;

            _characterPhysicsController.GetBodyAabb(_ownerActor._transform.position, out Vector2 capsuleCenter, out Vector2 capsuleSize);
            
            Vector2 aabbHalfSize = aabb * 0.5f;
            
            Vector2 aabbMin = (Vector2)position - aabbHalfSize;
            Vector2 aabbMax = (Vector2)position + aabbHalfSize;
            
            Vector2 capsuleHalfSize = capsuleSize * 0.5f;
            
            Vector2 capsuleMin = capsuleCenter - capsuleHalfSize;
            Vector2 capsuleMax = capsuleCenter + capsuleHalfSize;
            
            bool overlapX = capsuleMin.x <= aabbMax.x && capsuleMax.x >= aabbMin.x;
            bool overlapY = capsuleMin.y <= aabbMax.y && capsuleMax.y >= aabbMin.y;
            
            return overlapX && overlapY;
        }

        public void ApplyAttack(ActorBase attacker, AttackLevel attackLevel, ActorAttackType attackType, SkillInfo skillInfo)
        {
            if (_isIgnoreCharacterCollision)
                return;

            _defenceResult = ActorDefenceResultType.Hit;
            AttackActorComponent.ApplyAttackProcess(attacker, _ownerActor, skillInfo);
        }

        public void ApplyDefenceResult(ActorBase attacker, SkillInfo skillInfo, ActorDefenceResultType defenceResult = ActorDefenceResultType.Defence)
        {
            _defenceResult = defenceResult;

            if (defenceResult == ActorDefenceResultType.Parry)
            {
                AttackActorComponent.ApplyParryProcess(attacker, _ownerActor, skillInfo);
                return;
            }

            AttackActorComponent.ApplyDefenceProcess(attacker, _ownerActor, skillInfo);
        }

        

        public override void OnRelease()
        {
            ReleaseSequenceAnimationState(false);
            UnregisterFromCurrentGimmick();
            _hasDroppedDeathItems = false;
            ResetContactAttackState();

            if (_spineAnimationPlayer != null)
            {
                _spineAnimationPlayer.ClearRootMotionCompensation();
                _spineAnimationPlayer.Release();
                _spineAnimationPlayer = null;
            }
            _isSpineMode = false;

            RenderActorComponent renderComponent = _ownerActor.GetActorComponent<RenderActorComponent>();
            renderComponent?.DestroyRenderInstance();
        }

        private void ReleaseSequenceAnimationState(bool restoreActionData)
        {
            if (_hasSequenceControlOverride && _ownerActor != null)
            {
                _ownerActor.PopControlOverride(ActorControlOverridePriority.SequencePlayback);
                _hasSequenceControlOverride = false;
            }

            object previousOwner = _sequenceAnimationOwner;
            _sequenceAnimationOwner = null;

            if (restoreActionData && previousOwner != null)
                RestoreActionStateAfterSequence();
            else
                _sequenceRestoreActionNameHash = 0u;
        }

        private void RestoreActionStateAfterSequence()
        {
            uint restoreActionNameHash = _sequenceRestoreActionNameHash;
            _sequenceRestoreActionNameHash = 0u;

            _actionStateMachine.ClearDummyState();

            if (restoreActionNameHash != 0u && _actionStateMachine.HasActionState(restoreActionNameHash))
            {
                _actionStateMachine.RequestActionChange(restoreActionNameHash);
                _actionStateMachine.FinalizeActionChangeRequest(_ownerActor);
            }

            ActionStateData actionStateData = _actionStateMachine.GetCurrentState();
            if (actionStateData != null)
                OnActionChanged(actionStateData);
        }

        public SocketFrameData GetCurrentSocketData(string socketName)
        {
            if(_currentAnimationIndex < 0)
                return null;

            ActionStateData actionStateData = _actionStateMachine.GetCurrentState();
            if(actionStateData == null || actionStateData._animationNames.Length == 0)
                return null;

            string animationName = actionStateData._animationNames[_currentAnimationIndex];
            SpriteSheetAnimationData animationData = _actionStateMachine.FindAnimationData(animationName);
            if(animationData == null)
                return null;

            return animationData.GetSocketFrameData(socketName, _animationPlayer._currentAnimationIndex);
        }

        public int CollectCurrentAnimationFrameTags(float sampleValue, bool useTime, List<ActionAnimationFrameTagData> results)
        {
            ActionStateData actionStateData = _actionStateMachine.GetCurrentState();
            if (actionStateData == null)
                return 0;

            float sampleFrame = useTime ? ConvertAnimationTimeToFrame(sampleValue) : sampleValue;
            float sampleTime = useTime ? sampleValue : ConvertEventTime(sampleValue);
            return actionStateData.CollectAnimationFrameTags(_currentAnimationIndex, sampleFrame, sampleTime, results);
        }

        public int CollectCurrentAnimationFrameTags(List<ActionAnimationFrameTagData> results)
        {
            return CollectCurrentAnimationFrameTags(_animCurrentTime, true, results);
        }

        public bool HasCurrentAnimationFrameTag(uint tagNameHash)
        {
            if (tagNameHash == 0u)
                return false;

            ActionStateData actionStateData = _actionStateMachine.GetCurrentState();
            if (actionStateData == null)
                return false;

            float currentTime = _animCurrentTime;
            float currentFrame = ConvertAnimationTimeToFrame(currentTime);

            if (actionStateData.HasAnimationFrameTag(_currentAnimationIndex, tagNameHash, currentFrame, currentTime))
                return true;

            float totalDuration = _animTotalDuration;
            if (totalDuration <= 0f)
                return false;

            if (_animIsEnd && _animIsEndThisFrame == false)
                return false;

            float prevTime = _animPrevTime;
            int loopCount = _animLoopCount;
            float prevFrame = ConvertAnimationTimeToFrame(prevTime);
            float totalFrame = GetAnimationFrameCount();

            if (loopCount > 1)
            {
                if (actionStateData.HasAnimationFrameTagInRange(_currentAnimationIndex, tagNameHash,
                    prevFrame, totalFrame, prevTime, totalDuration))
                    return true;

                for (int i = 0; i < loopCount - 1; i++)
                {
                    if (actionStateData.HasAnimationFrameTagInRange(_currentAnimationIndex, tagNameHash,
                        0f, totalFrame, 0f, totalDuration))
                        return true;
                }

                return actionStateData.HasAnimationFrameTagInRange(_currentAnimationIndex, tagNameHash,
                    0f, currentFrame, 0f, currentTime);
            }

            if (_animIsEnd == false && loopCount > 0)
            {
                prevTime = 0f;
                prevFrame = 0f;
            }

            return actionStateData.HasAnimationFrameTagInRange(_currentAnimationIndex, tagNameHash,
                prevFrame, currentFrame, prevTime, currentTime);
        }

        private void UpdateCurrentAnimationMoveSpeedRate(ActionStateData actionStateData)
        {
            _animationMoveSpeedRate = ResolveCurrentAnimationMoveSpeedRate(actionStateData);
        }

        private float ResolveCurrentAnimationMoveSpeedRate(ActionStateData actionStateData)
        {
            if (actionStateData == null)
                return 1f;

            ActionAnimationMoveSpeedData[] moveSpeeds = actionStateData.GetAnimationMoveSpeeds(_currentAnimationIndex);
            if (moveSpeeds == null || moveSpeeds.Length == 0)
                return 1f;

            float totalDuration = _animTotalDuration;
            if (totalDuration <= 0f)
            {
                float currentTime = _animCurrentTime;
                float currentFrame = ConvertAnimationTimeToFrame(currentTime);
                return actionStateData.ResolveMoveSpeedRate(_currentAnimationIndex, currentFrame, currentTime);
            }

            float weightedRateSum = 0f;
            float weightedDurationSum = 0f;
            float prevTime = _animPrevTime;
            float currentTimeInCycle = _animCurrentTime;
            int loopCount = _animLoopCount;

            if (_animIsEnd && _animIsEndThisFrame == false)
            {
                float currentFrame = ConvertAnimationTimeToFrame(currentTimeInCycle);
                return actionStateData.ResolveMoveSpeedRate(_currentAnimationIndex, currentFrame, currentTimeInCycle);
            }

            if (loopCount > 1)
            {
                AccumulateAnimationMoveSpeedRateRange(actionStateData, moveSpeeds, prevTime, totalDuration, ref weightedRateSum, ref weightedDurationSum);

                for (int i = 0; i < loopCount - 1; i++)
                {
                    AccumulateAnimationMoveSpeedRateRange(actionStateData, moveSpeeds, 0f, totalDuration, ref weightedRateSum, ref weightedDurationSum);
                }

                AccumulateAnimationMoveSpeedRateRange(actionStateData, moveSpeeds, 0f, currentTimeInCycle, ref weightedRateSum, ref weightedDurationSum);
            }
            else
            {
                if (_animIsEnd == false && loopCount > 0)
                    prevTime = 0f;

                AccumulateAnimationMoveSpeedRateRange(actionStateData, moveSpeeds, prevTime, currentTimeInCycle, ref weightedRateSum, ref weightedDurationSum);
            }

            if (weightedDurationSum <= Mathf.Epsilon)
            {
                float currentFrame = ConvertAnimationTimeToFrame(currentTimeInCycle);
                return actionStateData.ResolveMoveSpeedRate(_currentAnimationIndex, currentFrame, currentTimeInCycle);
            }

            return Mathf.Max(0f, weightedRateSum / weightedDurationSum);
        }

        private void AccumulateAnimationMoveSpeedRateRange(ActionStateData actionStateData, ActionAnimationMoveSpeedData[] moveSpeeds,
            float rangeStart, float rangeEnd, ref float weightedRateSum, ref float weightedDurationSum)
        {
            if (actionStateData == null || moveSpeeds == null || moveSpeeds.Length == 0)
                return;

            if (rangeEnd <= rangeStart)
                return;

            _moveSpeedRangeBreakpoints.Clear();
            _moveSpeedRangeBreakpoints.Add(rangeStart);
            _moveSpeedRangeBreakpoints.Add(rangeEnd);

            for (int i = 0; i < moveSpeeds.Length; i++)
            {
                ActionAnimationMoveSpeedData moveSpeed = moveSpeeds[i];
                if (moveSpeed == null)
                    continue;

                float segmentStart = moveSpeed._useTime ? moveSpeed._startFrame : ConvertEventTime(moveSpeed._startFrame);
                float segmentEnd = moveSpeed._useTime
                    ? Mathf.Max(moveSpeed._startFrame, moveSpeed._endFrame)
                    : ConvertEventTime(Mathf.Max(moveSpeed._startFrame, moveSpeed._endFrame) + 1f);

                if (segmentEnd <= rangeStart || segmentStart >= rangeEnd)
                    continue;

                _moveSpeedRangeBreakpoints.Add(Mathf.Clamp(segmentStart, rangeStart, rangeEnd));
                _moveSpeedRangeBreakpoints.Add(Mathf.Clamp(segmentEnd, rangeStart, rangeEnd));
            }

            _moveSpeedRangeBreakpoints.Sort();

            float previousPoint = _moveSpeedRangeBreakpoints[0];
            for (int i = 1; i < _moveSpeedRangeBreakpoints.Count; i++)
            {
                float nextPoint = _moveSpeedRangeBreakpoints[i];
                if (nextPoint - previousPoint <= Mathf.Epsilon)
                    continue;

                float sampleTime = (previousPoint + nextPoint) * 0.5f;
                float sampleFrame = ConvertAnimationTimeToFrame(sampleTime);
                float segmentRate = actionStateData.ResolveMoveSpeedRate(_currentAnimationIndex, sampleFrame, sampleTime);
                float segmentDuration = nextPoint - previousPoint;

                weightedRateSum += segmentRate * segmentDuration;
                weightedDurationSum += segmentDuration;
                previousPoint = nextPoint;
            }
        }

        public bool TryGetCurrentSocketLocalPose(string socketName, out Vector3 localPosition, out Quaternion localRotation)
        {
            localPosition = Vector3.zero;
            localRotation = Quaternion.identity;

            if (_isSpineMode)
            {
                RenderActorComponent renderActorComponent = _ownerActor.GetActorComponent<RenderActorComponent>();
                if (_spineAnimationPlayer != null && renderActorComponent != null)
                {
                    if (_spineAnimationPlayer.TryGetSocketLocalPose(renderActorComponent._spineAnimationDesc,
                        _ownerActor._transform, socketName, out localPosition, out localRotation))
                    {
                        return true;
                    }
                }
            }

            SocketFrameData socketFrameData = GetCurrentSocketData(socketName);
            if (socketFrameData == null)
                return false;

            localPosition = socketFrameData._position;
            localRotation = Quaternion.Euler(0f, 0f, socketFrameData._rotation);
            return true;
        }

        public float GetWallDistance()
        {
            EnvironmentActorComponent environmentComponent = _ownerActor.GetActorComponent<EnvironmentActorComponent>();
            return environmentComponent != null ? environmentComponent._wallDistance : float.MaxValue;
        }

        public bool CheckGround(ActorDirectionGetType actorDirectionGetType)
        {
            const float kDistanceOffset = 0.5f;
            const float kMaxDistance = 1f;

            Vector3 position = _ownerActor._transform.position;
            Vector3 direction = GetCharacterDirection(actorDirectionGetType);

            Vector3 offset = direction * (kDistanceOffset + _characterInfo._capsuleSize.x);
            return _characterPhysicsController.CheckGround(position + offset, kMaxDistance, out Collider2D collider, out float groundDistance, out Vector3 groundNormal);
        }

        public Vector3 GetCharacterDirection(ActorDirectionGetType actorDirectionGetType)
        {
            Vector3 ownerDirection = _ownerActor._direction;
            if (ownerDirection == Vector3.zero)
            {
                if (TryGetSurfaceAxes(out Vector2 surfaceRight, out Vector2 surfaceUp))
                    ownerDirection = _flipState ? -surfaceRight : surfaceRight;
                else
                    ownerDirection = _flipState ? Vector2.left : Vector2.right;
            }

            switch(actorDirectionGetType)
            {
                case ActorDirectionGetType.Forward:
                    return ownerDirection;
                case ActorDirectionGetType.Backward:
                    return -ownerDirection;
                case ActorDirectionGetType.Up:
                    if (TryGetSurfaceAxes(out _, out Vector2 surfaceUp))
                        return surfaceUp;
                    return Vector2.up;
                case ActorDirectionGetType.Down:
                    if (TryGetSurfaceAxes(out _, out surfaceUp))
                        return -surfaceUp;
                    return Vector2.down;
                case ActorDirectionGetType.TargetHorizontal:
                    {
                        TargetActorComponent targetComponent = _ownerActor.GetActorComponent<TargetActorComponent>();
                        ActorBase targetActor = targetComponent != null ? targetComponent.GetEffectiveTargetActor() : null;
                        if (targetActor == null)
                            return ownerDirection;

                        Vector2 direction = targetActor._transform.position - _ownerActor._transform.position;
                        if (TryGetSurfaceAxes(out Vector2 surfaceRight, out _))
                        {
                            float tangentComponent = Vector2.Dot(direction, surfaceRight);
                            if (Mathf.Abs(tangentComponent) > 0.0001f)
                                return surfaceRight * Mathf.Sign(tangentComponent);

                            direction = ownerDirection;
                        }
                        else
                        {
                            direction.y = 0.0f;
                            direction.Normalize();
                            if (direction == Vector2.zero)
                                direction = ownerDirection;
                        }

                        return direction;
                    }
                case ActorDirectionGetType.CounterTargetHorizontal:
                    {
                        TargetActorComponent targetComponent = _ownerActor.GetActorComponent<TargetActorComponent>();
                        ActorBase targetActor = targetComponent != null ? targetComponent.GetEffectiveTargetActor() : null;
                        if (targetActor == null)
                            return -ownerDirection;

                        Vector2 direction = targetActor._transform.position - _ownerActor._transform.position;
                        if (TryGetSurfaceAxes(out Vector2 surfaceRight, out _))
                        {
                            float tangentComponent = Vector2.Dot(direction, surfaceRight);
                            if (Mathf.Abs(tangentComponent) > 0.0001f)
                                return -surfaceRight * Mathf.Sign(tangentComponent);

                            direction = ownerDirection;
                        }
                        else
                        {
                            direction.y = 0.0f;
                            direction.Normalize();
                            if (direction == Vector2.zero)
                                direction = ownerDirection;
                        }

                        return -direction;
                    }
                case ActorDirectionGetType.Target:
                    {
                        TargetActorComponent targetComponent = _ownerActor.GetActorComponent<TargetActorComponent>();
                        ActorBase targetActor = targetComponent != null ? targetComponent.GetEffectiveTargetActor() : null;
                        if (targetActor == null)
                            return ownerDirection;

                        Vector2 direction = targetActor._transform.position - _ownerActor._transform.position;
                        direction.Normalize();
                        if (direction == Vector2.zero)
                            direction = ownerDirection;

                        return direction;
                    }
                case ActorDirectionGetType.RopeAnchor:
                    {
                        EnvironmentActorComponent environmentComponent = _ownerActor.GetActorComponent<EnvironmentActorComponent>();
                        if(environmentComponent != null && environmentComponent._ropeAnchorValid)
                        {
                            Vector2 direction = environmentComponent._ropeAnchorPosition - _ownerActor._transform.position;
                            direction.Normalize();
                            if (direction == Vector2.zero)
                                direction = ownerDirection;

                            return direction;
                        }
                        else
                        {
                            return ownerDirection;
                        }
                    }
                case ActorDirectionGetType.Summoner:
                    {
                        ActorID actorID = _ownerActor._summonActorId;
                        ActorBase targetActor = GameMaster.Instance._actorManager.GetActorById(actorID);
                        if (targetActor == null)
                            return ownerDirection;

                        Vector2 direction = targetActor._transform.position - _ownerActor._transform.position;
                        direction.Normalize();
                        if (direction == Vector2.zero)
                            direction = ownerDirection;

                        return direction;
                    }
                default:
                    DebugUtill.Assert(false, $"존재하지 않는 방향 가져오기 타입!! [type: {actorDirectionGetType}]");
                    return Vector2.zero;
            }
        }

        private void UpdateActorFlipState(ActorFlipType flipType)
        {
            bool flip = false;
            bool hasSurfaceAxes = TryGetSurfaceAxes(out Vector2 surfaceRight, out Vector2 surfaceUp);
            switch (flipType)
            {
                case ActorFlipType.True:
                    flip = true;
                    break;
                case ActorFlipType.False:
                    flip = false;
                    break;
                case ActorFlipType.Direction:
                    if(_ownerActor._direction.sqrMagnitude == 0f)
                        flip = _flipState;
                    else
                        flip = hasSurfaceAxes ? Vector2.Dot(_ownerActor._direction, surfaceRight) < 0f : _ownerActor._direction.x < 0f;
                    break;
                case ActorFlipType.Keep:
                    flip = _flipState;
                    break;
                case ActorFlipType.Target:
                    {
                        TargetActorComponent targetComponent = _ownerActor.GetActorComponent<TargetActorComponent>();
                        ActorBase targetActor = targetComponent != null ? targetComponent.GetEffectiveTargetActor() : null;
                        if (targetActor == null)
                        {
                            flip = hasSurfaceAxes ? Vector2.Dot(_ownerActor._direction, surfaceRight) < 0f : _ownerActor._direction.x < 0f;
                        }
                        else
                        {
                            Vector2 direction = (targetActor._transform.position - _ownerActor._transform.position).normalized;
                            flip = hasSurfaceAxes ? Vector2.Dot(direction, surfaceRight) < 0f : direction.x < 0f;
                        }
                    }
                    break;
                case ActorFlipType.CounterDirection:
                    {
                        if (_ownerActor._direction.sqrMagnitude == 0f)
                            flip = _flipState;
                        else
                            flip = hasSurfaceAxes ? Vector2.Dot(_ownerActor._direction, surfaceRight) >= 0f : _ownerActor._direction.x >= 0f;
                    }
                    break;
            }

            _flipState = flip;
        }

        private void UpdateCharacterActorDirection(float offsetAngle, ActorDirectionType actorDirectionType)
        {
            if (actorDirectionType == ActorDirectionType.None)
                return;

            Vector2 direction = _characterDirection;
            if (TryUpdateSurfaceAlignedDirection(ref direction, offsetAngle, actorDirectionType))
            {
                _characterDirection = direction;
                return;
            }

            _ownerActor.UpdateActorDirection(ref direction, offsetAngle, actorDirectionType);
            _characterDirection = direction;
        }

        public void SetCharacterDirection(Vector2 direction)
        {
            _characterDirection = direction.normalized;
            _ownerActor.SetDirection(direction);
        }
    }
}