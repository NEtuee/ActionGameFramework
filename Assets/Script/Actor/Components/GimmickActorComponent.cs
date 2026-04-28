using System.Collections.Generic;
using UnityEngine;

namespace GameFramework
{
    public class GimmickActorComponent : ActorComponentBase
    {
        public override ActorComponentType GetActorComponentType() => ActorComponentType.Gimmick;

        public float _stateElapsedTime { get { return _gimmickStateMachine._stateElapsedTime; } }
        public bool _flipState { get; private set; } = false;
        public Vector2 _gimmickDirection { get; private set; } = Vector2.right;
        public ActorMovementType _currentMovementType { get { return _movementController?.GetCurrentMovement()?.GetMovementType() ?? ActorMovementType.None; } }
        public bool _isIgnoreCollision { get; private set; } = false;

        public Vector2 _moveDeltaPosition {get; private set;} = Vector2.zero;
        public ActorMovementController _movementController{get; private set;} = null;

        private GimmickStateMachine _gimmickStateMachine = new GimmickStateMachine();
        private GimmickData _gimmickData = null;
        private AnimationPlayer _animationPlayer = null;
        private SpriteSheetPack _spriteSheetPack = null;
        public SweepContactResult2D _cachedContactResult{get; private set;} = new SweepContactResult2D();

        private const float kDepenetrationSkin = 0.01f;
        private const float kGimmickContactEpsilon = 0.0001f;
        private const int kGimmickOverlapBufferSize = 16;
        private static readonly Collider2D[] _gimmickOverlapHits = new Collider2D[kGimmickOverlapBufferSize];

        private readonly HashSet<ActorID> _ridingActorIds = new HashSet<ActorID>();
        public int _ridingActorCount => _ridingActorIds.Count;
        public bool _hasRider => _ridingActorIds.Count > 0;

        public int _triggerCollidedCount { get; private set; } = 0;
        private bool _hasPendingCollisionRefresh = false;
        private Vector3 _pendingCollisionPreviousPosition = Vector3.zero;
        private bool _pendingCollisionHasTrigger = false;


    #if UNITY_EDITOR
        public bool _showDebugInfo = false;
    #endif

        public void RegisterRider(ActorID actorId)
        {
            if (actorId == ActorID.Invalid)
                return;
            _ridingActorIds.Add(actorId);
        }

        public void UnregisterRider(ActorID actorId)
        {
            if (actorId == ActorID.Invalid)
                return;
            _ridingActorIds.Remove(actorId);
        }

        public bool IsRiding(ActorID actorId)
        {
            if (actorId == ActorID.Invalid)
                return false;
            return _ridingActorIds.Contains(actorId);
        }

        public override void OnActorCreated()
        {
            base.OnActorCreated();

            RenderActorComponent renderComponent = _ownerActor.GetActorComponent<RenderActorComponent>();
            renderComponent?.SetupForGimmick();
        }

        public override void OnComponentAdded()
        {
            base.OnComponentAdded();

            _gimmickStateMachine = new GimmickStateMachine();
            _gimmickStateMachine.Initialize();

            _movementController = new ActorMovementController(_ownerActor);
            _animationPlayer = new AnimationPlayer();
            _animationPlayer.Initialize();

            BindGimmickTriggers();
        }

        public override void OnInitialize()
        {
            base.OnInitialize();

            GimmickActor gimmickActor = _ownerActor as GimmickActor;
            _gimmickData = (gimmickActor != null) ? gimmickActor._gimmickData : null;
            _spriteSheetPack = (gimmickActor != null) ? gimmickActor._spriteSheetPack : null;

            int initialStateIndex = gimmickActor != null ? gimmickActor.InitialStateIndex : -1;
            _gimmickStateMachine.SetGimmickData(_gimmickData, initialStateIndex);

            _gimmickDirection = _ownerActor._direction;
            _flipState = false;
            _moveDeltaPosition = Vector2.zero;
            _triggerCollidedCount = 0;
            _cachedContactResult = SweepContactResult2D.None;
            _ridingActorIds.Clear();
            _isIgnoreCollision = false;
            _hasPendingCollisionRefresh = false;
            _pendingCollisionPreviousPosition = Vector3.zero;
            _pendingCollisionHasTrigger = false;

            if(_gimmickData != null)
                _ownerActor.InitializeCustomValues(EventExecutionSource.Gimmick, _gimmickData._customValues);

            _movementController?.Initialize();
            _animationPlayer?.Initialize();

            ApplyGimmickState(_gimmickStateMachine.GetCurrentState());
            ApplyItemGimmickSprite(gimmickActor);

            ExecuteGimmickEvent(GimmickEventHash.OnEnter);
        }

        public override void OnPreUpdateFrame(float deltaTime)
        {
            base.OnPreUpdateFrame(deltaTime);

            if (_gimmickData == null)
                return;

            GimmickActor gimmickActor = _ownerActor as GimmickActor;

            _gimmickStateMachine.Tick(deltaTime);

            int timerFired = _gimmickStateMachine.ConsumeTimerFiredCount();
            for (int i = 0; i < timerFired; i++)
            {
                ExecuteGimmickEvent(GimmickEventHash.OnTimer);
            }

            ExecuteGimmickEvent(GimmickEventHash.OnFrame);

            GimmickStateData prevState = _gimmickStateMachine.GetCurrentState();
            if (_gimmickStateMachine.UpdateStateChange(_ownerActor))
            {
                ExecuteGimmickEvent(GimmickEventHash.OnExit, 0, prevState, null);
                ApplyGimmickState(_gimmickStateMachine.GetCurrentState());
                ExecuteGimmickEvent(GimmickEventHash.OnEnter);
            }

            GimmickStateData state = _gimmickStateMachine.GetCurrentState();
            if(gimmickActor._isDynamic == false)
            {
                _movementController.OnUpdateMovement(deltaTime);
                _moveDeltaPosition = _movementController._velocity * deltaTime;
                Vector3 previousPosition = _ownerActor._transform.position;
                _ownerActor._transform.position += (Vector3)_moveDeltaPosition;

                _ownerActor.SetVelocity(_movementController._velocity);

                if (state != null)
                {
                    if (state._directionUpdateOnce == false)
                        UpdateGimmickDirection(state._directionOffsetAngle, state._directionType);
                    if (state._flipTypeUpdateOnce == false)
                        UpdateGimmickFlipState(state._flipType);

                    if (TryApplyMovementRotation(state._rotationType) == false)
                        UpdateGimmickRotation(state._rotationType);
                }

                bool hasTrigger = false;
                if (gimmickActor != null && gimmickActor._triggers != null)
                {
                    for (int i = 0; i < gimmickActor._triggers.Count; i++)
                    {
                        if (gimmickActor._triggers[i] != null)
                        {
                            hasTrigger = true;
                            break;
                        }
                    }
                }

                if (_isIgnoreCollision)
                {
                    _triggerCollidedCount = 0;
                    _cachedContactResult = SweepContactResult2D.None;
                    _hasPendingCollisionRefresh = false;
                    if (hasTrigger)
                        gimmickActor.ResetTriggers();

                    _movementController.ApplyPhysicsResult(0f, 0f, false, Vector2.zero);
                }
                else
                {
                    _hasPendingCollisionRefresh = true;
                    _pendingCollisionPreviousPosition = previousPosition;
                    _pendingCollisionHasTrigger = hasTrigger;
                }
            }
            else
            {
                if (state != null)
                {
                    if (state._directionUpdateOnce == false)
                        UpdateGimmickDirection(state._directionOffsetAngle, state._directionType);
                    if (state._flipTypeUpdateOnce == false)
                        UpdateGimmickFlipState(state._flipType);
                }
            }

            if (_animationPlayer != null && _spriteSheetPack != null)
            {
                _animationPlayer.OnUpdateAnimation(deltaTime);
                RenderActorComponent renderActorComponentForAnim = _ownerActor.GetActorComponent<RenderActorComponent>();
                if (renderActorComponentForAnim != null)
                {
                    renderActorComponentForAnim.SetSprite(_animationPlayer.GetCurrentSprite());
                }
            }

            ApplyItemGimmickSprite(gimmickActor);

            RenderActorComponent renderActorComponent = _ownerActor.GetActorComponent<RenderActorComponent>();
            if (renderActorComponent != null && renderActorComponent._spriteRenderer != null)
                renderActorComponent._spriteRenderer.flipX = _flipState;


#if UNITY_EDITOR
            if (_showDebugInfo)
            {
                string stateName = state != null ? state._name : "NULL";
                DebugTextManager.Instance.ShowObjectText(
                    "Gimmick_State",
                    _ownerActor.gameObject,
                    $"GimmickState: {stateName} (Elapsed: {_stateElapsedTime:0.00})",
                    0f,
                    Color.black);
            }
#endif
        }

        public override void OnUpdateFrame(float deltaTime)
        {
            base.OnUpdateFrame(deltaTime);

            if (_hasPendingCollisionRefresh == false)
                return;

            GimmickActor gimmickActor = _ownerActor as GimmickActor;
            _hasPendingCollisionRefresh = false;

            if (gimmickActor == null || _isIgnoreCollision)
            {
                _triggerCollidedCount = 0;
                _cachedContactResult = SweepContactResult2D.None;
                _movementController.ApplyPhysicsResult(0f, 0f, false, Vector2.zero);
                return;
            }

            _cachedContactResult = SweepContactResult2D.None;

            if (_pendingCollisionHasTrigger)
            {
                gimmickActor.ManualUpdateTriggers();
                RefreshGimmickTriggerCollisionState(gimmickActor);
            }
            else
            {
                RefreshGimmickHitColliderCollisionState(gimmickActor);
            }

            ResolveShotMovementDepenetration(gimmickActor, _pendingCollisionPreviousPosition, _pendingCollisionHasTrigger);

            Vector2 collisionNormal = (_triggerCollidedCount > 0 && _cachedContactResult.hit) ? _cachedContactResult.normal : Vector2.zero;
            _movementController.ApplyPhysicsResult(0f, 0f, _triggerCollidedCount > 0, collisionNormal);
        }

        public void ChangeAnimation(string animationName, float actionTime = 0f)
        {
            if (string.IsNullOrEmpty(animationName) || _spriteSheetPack == null || _animationPlayer == null)
                return;

            SpriteSheetAnimationData animationData = _spriteSheetPack.FindAnimationData(animationName);
            if (animationData == null)
            {
                DebugUtill.Assert(false, $"애니메이션 데이터를 찾을 수 없습니다. [Name: {animationName}]");
                return;
            }

            _animationPlayer.ChangeAnimation(animationData, actionTime);
        }

        public SocketFrameData GetCurrentSocketData(string socketName)
        {
            if (string.IsNullOrEmpty(socketName) || _spriteSheetPack == null || _animationPlayer == null)
                return null;

            string animationName = _animationPlayer._currentAnimationName;
            if (string.IsNullOrEmpty(animationName))
                return null;

            SpriteSheetAnimationData animationData = _spriteSheetPack.FindAnimationData(animationName);
            if (animationData == null)
                return null;

            return animationData.GetSocketFrameData(socketName, _animationPlayer._currentAnimationIndex);
        }

        private void ApplyGimmickState(GimmickStateData state)
        {
            if (state == null)
                return;

            _isIgnoreCollision = state._ignoreCollision;
            SetCollision(!_isIgnoreCollision);

            UpdateGimmickDirection(state._directionOffsetAngle, state._directionType);
            UpdateGimmickFlipState(state._flipType);

            if (TryApplyMovementRotation(state._rotationType) == false)
                UpdateGimmickRotation(state._rotationType);

            _movementController?.ChangeMovement(state._movementType, state._movementInput, _ownerActor);
        }

        private void UpdateGimmickFlipState(ActorFlipType flipType)
        {
            bool flip = false;
            switch (flipType)
            {
                case ActorFlipType.True:
                    flip = true;
                    break;
                case ActorFlipType.False:
                    flip = false;
                    break;
                case ActorFlipType.Direction:
                    if (_ownerActor._direction.sqrMagnitude == 0f)
                        flip = _flipState;
                    else
                        flip = _ownerActor._direction.x < 0f;
                    break;
                case ActorFlipType.Keep:
                    flip = _flipState;
                    break;
                case ActorFlipType.Target:
                    {
                        TargetActorComponent targetActorComponent = _ownerActor.GetActorComponent<TargetActorComponent>();
                        ActorBase targetActor = targetActorComponent != null ? targetActorComponent.GetEffectiveTargetActor() : null;
                        if (targetActor == null)
                        {
                            flip = _ownerActor._direction.x < 0f;
                        }
                        else
                        {
                            Vector2 direction = (targetActor._transform.position - _ownerActor._transform.position).normalized;
                            flip = direction.x < 0f;
                        }
                    }
                    break;
                case ActorFlipType.CounterDirection:
                    {
                        if (_ownerActor._direction.sqrMagnitude == 0f)
                            flip = _flipState;
                        else
                            flip = _ownerActor._direction.x >= 0f;
                    }
                    break;
            }

            _flipState = flip;
        }

        private void UpdateGimmickDirection(float offsetAngle, ActorDirectionType actorDirectionType)
        {
            if (actorDirectionType == ActorDirectionType.None)
                return;

            Vector2 direction = _gimmickDirection;
            _ownerActor.UpdateActorDirection(ref direction, offsetAngle, actorDirectionType);
            _gimmickDirection = direction;
        }

        private void UpdateGimmickRotation(ActorRotationType actorRotationType)
        {
            if (actorRotationType == ActorRotationType.None)
                return;

            float rotation = _ownerActor.UpdateActorRotation(_ownerActor._transform.rotation.eulerAngles.z, actorRotationType);
            _ownerActor._transform.rotation = Quaternion.Euler(0f, 0f, rotation);
        }

        private bool TryApplyMovementRotation(ActorRotationType actorRotationType)
        {
            if (actorRotationType != ActorRotationType.None)
                return false;

            if (_movementController == null || _movementController.TryGetRotation(out float rotation) == false)
                return false;

            _ownerActor._transform.rotation = Quaternion.Euler(0f, 0f, rotation);
            return true;
        }

        public void OnAllyInfoSet(AllyInfo allyInfo)
        {
            GimmickActor gimmickActor = _ownerActor as GimmickActor;
            foreach(var item in gimmickActor._triggers)
            {
                item.SetAllyInfo(allyInfo);
            }
        }

        private void BindGimmickTriggers()
        {
            GimmickActor gimmickActor = _ownerActor as GimmickActor;
            foreach(var item in gimmickActor._triggers)
            {
                item.SetOwnerActor(_ownerActor);                
                item.OnEnter += OnTriggerEnter;
                item.OnStay += OnTriggerStay;
                item.OnExit += OnTriggerExit;
            }
        }

        public void SetActiveTrigger(uint keyHash, bool active)
        {
            GimmickActor gimmickActor = _ownerActor as GimmickActor;
            foreach (var item in gimmickActor._triggers)
            {
                if (keyHash == 0 || item._triggerKey == keyHash)
                {
                    item.SetActiveTrigger(active);
                    break;
                }
            }

            RefreshGimmickTriggerCollisionState(gimmickActor);
        }

        private void OnTriggerEnter(ActorBase actor, uint key, SweepContactResult2D contact)
        {
            SweepContactResult2D current = _cachedContactResult;
            if (IsBetterGimmickContact(in contact, in current, current.hit))
                _cachedContactResult = contact;

            ExecuteGimmickEvent(GimmickEventHash.OnTriggerEnter, key, actor);
        }

        private void OnTriggerStay(ActorBase actor, uint key, SweepContactResult2D contact)
        {
            SweepContactResult2D current = _cachedContactResult;
            if (IsBetterGimmickContact(in contact, in current, current.hit))
                _cachedContactResult = contact;
            ExecuteGimmickEvent(GimmickEventHash.OnTriggerStay, key, actor);
        }

        private void OnTriggerExit(ActorBase actor, uint key, SweepContactResult2D contact)
        {
            ExecuteGimmickEvent(GimmickEventHash.OnTriggerExit, key, actor);
        }

        private void RefreshGimmickTriggerCollisionState(GimmickActor gimmickActor)
        {
            if (gimmickActor == null)
            {
                _triggerCollidedCount = 0;
                _cachedContactResult = SweepContactResult2D.None;
                return;
            }

            int overlapCount = 0;
            for (int i = 0; i < gimmickActor._triggers.Count; i++)
            {
                TriggerComponent trigger = gimmickActor._triggers[i];
                if (trigger == null || trigger.enabled == false)
                    continue;

                overlapCount += trigger.CurrentOverlapCount;
            }

            _triggerCollidedCount = overlapCount;
            if (_triggerCollidedCount <= 0)
                _cachedContactResult = SweepContactResult2D.None;
        }

        public void ClearCachedCollisionState()
        {
            _triggerCollidedCount = 0;
            _cachedContactResult = SweepContactResult2D.None;
        }

        private void RefreshGimmickHitColliderCollisionState(GimmickActor gimmickActor)
        {
            if (gimmickActor == null || gimmickActor._hitCollider == null || gimmickActor._hitCollider.enabled == false)
            {
                _triggerCollidedCount = 0;
                _cachedContactResult = SweepContactResult2D.None;
                return;
            }

            OBB2D selfBox = BuildGimmickColliderObb(gimmickActor._transform, gimmickActor._hitCollider);
            ComputeGimmickObbAabb(in selfBox, out Vector2 aabbMin, out Vector2 aabbMax);

            int overlapCount = 0;
            bool hasBestContact = false;
            SweepContactResult2D bestContact = SweepContactResult2D.None;
            Vector2 queryCenter = (aabbMin + aabbMax) * 0.5f;
            Vector2 querySize = aabbMax - aabbMin;

            AllyInfo allyInfo = gimmickActor.GetActorComponent<TargetActorComponent>()?._allyInfo;

            List<ActorBase> candidates = GameMaster.Instance._actorManager.GetActorsInRect(queryCenter, querySize);
            for (int i = 0; i < candidates.Count; i++)
            {
                ActorBase actor = candidates[i];
                if (actor == null)
                    continue;

                if (actor == _ownerActor || actor._actorId == _ownerActor._summonActorId || actor._summonActorId == _ownerActor._summonActorId)
                    continue;

                if (actor._actorType == ActorType.Character)
                {
                    CharacterActorComponent character = actor.GetActorComponent<CharacterActorComponent>();
                    if (character != null && character._isIgnoreCollision)
                        continue;
                }

                if (actor._actorType == ActorType.Gimmick)
                {
                    GimmickActor otherGimmick = actor as GimmickActor;
                    if (otherGimmick == null || otherGimmick._hitCollider == null || otherGimmick._hitCollider.enabled == false)
                        continue;
                }

                OBB2D actorBox = BuildGimmickActorObb(actor);
                SweepContactResult2D contactResult = OBB2D.OverlapContact(in selfBox, in actorBox);
                if (!contactResult.hit)
                    continue;
                
                if(allyInfo != null)
                {
                    TargetActorComponent targetComponent = actor.GetActorComponent<TargetActorComponent>();
                    if (allyInfo.IsAllyTargetType(targetComponent._allyInfoName, TargetType.Ally))
                        continue;
                }

                overlapCount++;
                contactResult.hitActorId = actor._actorId;
                contactResult.localPoint = actor._transform.InverseTransformPoint(contactResult.point);

                if (IsBetterGimmickContact(in contactResult, in bestContact, hasBestContact))
                {
                    bestContact = contactResult;
                    hasBestContact = true;
                }
            }

            ContactFilter2D contactFilter = new ContactFilter2D();
            contactFilter.useTriggers = false;

            int physicsHitCount = gimmickActor._hitCollider.Overlap(contactFilter, _gimmickOverlapHits);
            for (int i = 0; i < physicsHitCount; i++)
            {
                Collider2D collider = _gimmickOverlapHits[i];
                if (collider == null)
                    continue;

                if (collider == gimmickActor._hitCollider || collider.gameObject == gimmickActor.gameObject)
                    continue;

                ActorBase actor = collider.GetComponentInParent<ActorBase>();
                if (actor != null)
                    continue;

                overlapCount++;

                SweepContactResult2D contactResult = BuildGimmickPhysicsContactResult(gimmickActor._hitCollider, selfBox.center, collider);
                if (IsBetterGimmickContact(in contactResult, in bestContact, hasBestContact))
                {
                    bestContact = contactResult;
                    hasBestContact = true;
                }
            }

            _triggerCollidedCount = overlapCount;
            _cachedContactResult = hasBestContact ? bestContact : SweepContactResult2D.None;
        }

        private void ResolveShotMovementDepenetration(GimmickActor gimmickActor, Vector3 previousPosition, bool hasTrigger)
        {
            if (gimmickActor == null)
                return;

            if ((_movementController?.GetEffectiveMovement() is ShotActorMovement) == false)
                return;

            if (_triggerCollidedCount <= 0 || _cachedContactResult.hit == false)
                return;

            if (hasTrigger)
            {
                if (TryGetGimmickDepenetrationOffset(previousPosition, out Vector3 offset) == false)
                    return;

                _ownerActor._transform.position += offset;
                gimmickActor.ResetTriggers();
                return;
            }

            if (TryGetGimmickDepenetrationOffset(previousPosition, out Vector3 resolveOffset) == false)
                return;

            _ownerActor._transform.position += resolveOffset;
            // RefreshGimmickHitColliderCollisionState(gimmickActor);
        }

        private bool TryGetGimmickDepenetrationOffset(Vector3 previousPosition, out Vector3 offset)
        {
            offset = Vector3.zero;

            if (_cachedContactResult.hit == false)
                return false;

            Vector2 currentPosition = _ownerActor._transform.position;
            Vector2 previousPosition2D = previousPosition;
            Vector2 moveDelta = currentPosition - previousPosition2D;
            Vector2 normal = _cachedContactResult.normal;
            if (normal.sqrMagnitude > kGimmickContactEpsilon)
                normal.Normalize();
            else
                normal = Vector2.zero;

            bool hasSweep = _cachedContactResult.toi > kGimmickContactEpsilon && _cachedContactResult.toi < 1f;
            if (hasSweep && moveDelta.sqrMagnitude > kGimmickContactEpsilon)
            {
                float moveDistance = moveDelta.magnitude;
                float safeToi = Mathf.Clamp01(_cachedContactResult.toi - (kDepenetrationSkin / Mathf.Max(moveDistance, kDepenetrationSkin)));
                Vector2 resolvedPosition = previousPosition2D + moveDelta * safeToi;
                Vector2 resolveOffset = resolvedPosition - currentPosition;
                if (normal != Vector2.zero)
                    resolveOffset += normal * kDepenetrationSkin;

                if (resolveOffset.sqrMagnitude <= kGimmickContactEpsilon)
                    return false;

                offset = resolveOffset;
                return true;
            }

            if (_cachedContactResult.penetration > kGimmickContactEpsilon && normal != Vector2.zero)
            {
                offset = normal * (_cachedContactResult.penetration + kDepenetrationSkin);
                return true;
            }

            if (moveDelta.sqrMagnitude > kGimmickContactEpsilon)
            {
                offset = -(Vector3)(moveDelta.normalized * kDepenetrationSkin);
                return true;
            }

            if (normal != Vector2.zero)
            {
                offset = normal * kDepenetrationSkin;
                return true;
            }

            return false;
        }

        private static bool IsBetterGimmickContact(in SweepContactResult2D candidate, in SweepContactResult2D current, bool hasCurrent)
        {
            if (!candidate.hit)
                return false;

            if (!hasCurrent || !current.hit)
                return true;

            bool candidateHasSweep = candidate.toi > kGimmickContactEpsilon && candidate.toi < 1f;
            bool currentHasSweep = current.toi > kGimmickContactEpsilon && current.toi < 1f;
            if (candidateHasSweep != currentHasSweep)
                return candidateHasSweep;

            if (candidateHasSweep && currentHasSweep)
            {
                if (candidate.toi < current.toi - kGimmickContactEpsilon)
                    return true;

                if (candidate.toi > current.toi + kGimmickContactEpsilon)
                    return false;
            }

            if (candidate.penetration > current.penetration + kGimmickContactEpsilon)
                return true;

            if (candidate.penetration < current.penetration - kGimmickContactEpsilon)
                return false;

            bool candidateHasActor = candidate.hitActorId != ActorID.Invalid;
            bool currentHasActor = current.hitActorId != ActorID.Invalid;
            if (candidateHasActor != currentHasActor)
                return candidateHasActor;

            return candidate.point.sqrMagnitude < current.point.sqrMagnitude;
        }

        private static OBB2D BuildGimmickActorObb(ActorBase actor)
        {
            if (actor._actorType == ActorType.Character)
            {
                CharacterActorComponent character = actor.GetActorComponent<CharacterActorComponent>();
                if (character != null && character._characterPhysicsController != null)
                    return character._characterPhysicsController.GetBodyObb(actor._transform.position);
            }
            else if (actor._actorType == ActorType.Gimmick)
            {
                GimmickActor gimmick = actor as GimmickActor;
                if (gimmick != null && gimmick._hitCollider != null)
                        return BuildGimmickColliderObb(gimmick._transform, gimmick._hitCollider);
            }

            return new OBB2D((Vector2)actor._transform.position, Vector2.zero, 0f);
        }

        private static OBB2D BuildGimmickColliderObb(Transform ownerTransform, Collider2D collider)
        {
            Vector3 lossy = ownerTransform.lossyScale;
            Vector2 absScale = new Vector2(Mathf.Abs(lossy.x), Mathf.Abs(lossy.y));
            Vector3 centerWorld = ownerTransform.TransformPoint(collider.offset);
            Vector2 halfSize = Vector2.Scale(collider.bounds.size * 0.5f, absScale);
            float rotation = ownerTransform.eulerAngles.z;
            return new OBB2D(new Vector2(centerWorld.x, centerWorld.y), halfSize, rotation);
        }

        private static SweepContactResult2D BuildGimmickPhysicsContactResult(Collider2D selfCollider, Vector2 origin, Collider2D collider)
        {
            if (selfCollider != null)
            {
                ColliderDistance2D distanceInfo = selfCollider.Distance(collider);
                if (distanceInfo.isValid)
                {
                    Vector2 contactNormal = -distanceInfo.normal;
                    if (contactNormal.sqrMagnitude <= 0.0001f)
                        contactNormal = Vector2.up;
                    else
                        contactNormal.Normalize();

                    Vector2 pointA = distanceInfo.pointA;
                    Vector2 pointB = distanceInfo.pointB;
                    Vector2 contactPoint = (pointA + pointB) * 0.5f;

                    SweepContactResult2D distanceResult;
                    distanceResult.hit = true;
                    distanceResult.toi = 0f;
                    distanceResult.point = contactPoint;
                    distanceResult.normal = contactNormal;
                    distanceResult.penetration = distanceInfo.distance < 0f ? -distanceInfo.distance : 0f;
                    distanceResult.hitActorId = ActorID.Invalid;
                    distanceResult.localPoint = collider.transform.InverseTransformPoint(contactPoint);
                    return distanceResult;
                }
            }

            Vector2 closestPoint = collider.ClosestPoint(origin);
            Vector2 diff = origin - closestPoint;
            float distance = diff.magnitude;
            Vector2 normal = distance > 0.0001f ? diff / distance : Vector2.up;

            SweepContactResult2D result;
            result.hit = true;
            result.toi = 0f;
            result.point = closestPoint;
            result.normal = normal;
            result.penetration = distance;
            result.hitActorId = ActorID.Invalid;
            result.localPoint = collider.transform.InverseTransformPoint(closestPoint);
            return result;
        }

        private static void ComputeGimmickObbAabb(in OBB2D obb, out Vector2 aabbMin, out Vector2 aabbMax)
        {
            float rad = obb.rotationDeg * Mathf.Deg2Rad;
            float absCos = Mathf.Abs(Mathf.Cos(rad));
            float absSin = Mathf.Abs(Mathf.Sin(rad));

            float extentX = obb.halfExtents.x * absCos + obb.halfExtents.y * absSin;
            float extentY = obb.halfExtents.x * absSin + obb.halfExtents.y * absCos;

            aabbMin = new Vector2(obb.center.x - extentX, obb.center.y - extentY);
            aabbMax = new Vector2(obb.center.x + extentX, obb.center.y + extentY);
        }

        private void ApplyItemGimmickSprite(GimmickActor gimmickActor)
        {
            if (!gimmickActor.IsItemGimmick)
                return;

            ItemInfo itemInfo = gimmickActor.ItemInfo;
            if (itemInfo == null || itemInfo._sprite == null)
                return;

            RenderActorComponent renderComponent = _ownerActor.GetActorComponent<RenderActorComponent>();
            if (renderComponent._spriteRenderer.sprite == itemInfo._sprite)
                return;

            renderComponent.SetSprite(itemInfo._sprite);
        }

        public void ExecuteGimmickEvent(uint eventNameHash, uint eventKeyHash = 0, ActorBase targetActor = null)
        {
            if (_gimmickData == null)
                return;

            ExecuteGimmickEvent(eventNameHash, eventKeyHash, _gimmickStateMachine.GetCurrentState(), targetActor);
        }

        private void ExecuteGimmickEvent(uint eventNameHash, uint eventKeyHash, GimmickStateData stateForStateEvents, ActorBase targetActor)
        {
            if (_gimmickData == null)
                return;

            ExecuteEventInfos(_gimmickData._gimmickEvents, eventNameHash, eventKeyHash, targetActor);

            if (stateForStateEvents != null)
                ExecuteEventInfos(stateForStateEvents._gimmickEvents, eventNameHash, eventKeyHash, targetActor);
        }

        public void RequestStateChange(string stateName)
        {
            _gimmickStateMachine.RequestStateChange(stateName);
        }

        public void SetCollision(bool enabled)
        {
            GimmickActor gimmickActor = _ownerActor as GimmickActor;
            if (gimmickActor == null)
                return;

            if(gimmickActor._hitCollider != null)
                gimmickActor._hitCollider.enabled = enabled;

            RefreshGimmickTriggerCollisionState(gimmickActor);
        }

        

        private void ExecuteEventInfos(GimmickEventInfo[] eventInfos, uint eventNameHash, uint eventKeyHash, ActorBase targetActor = null)
        {
            if (eventInfos == null || eventInfos.Length == 0)
                return;

            for (int i = 0; i < eventInfos.Length; i++)
            {
                if (eventInfos[i]._eventNameHash != eventNameHash)
                    continue;

                if (eventInfos[i]._eventKeyHash != 0 && eventInfos[i]._eventKeyHash != eventKeyHash)
                    continue;

                bool branchSuccess = false;
                var conditionalGroups = eventInfos[i]._conditionalGroups;
                if (conditionalGroups != null && conditionalGroups.Length > 0)
                {
                    for (int cg = 0; cg < conditionalGroups.Length; cg++)
                    {
                        var blocks = conditionalGroups[cg]._blocks;
                        if (blocks == null || blocks.Length == 0)
                            continue;

                        for (int cb = 0; cb < blocks.Length; cb++)
                        {
                            bool shouldRun;
                            if (blocks[cb]._isElse)
                            {
                                shouldRun = true;
                            }
                            else
                            {
                                if (ActorConditionProcessor.CheckConditionGroups(blocks[cb]._conditionGroups, _ownerActor, EventExecutionSource.Gimmick) == false)
                                {
                                    shouldRun = false;
                                }
                                else if (blocks[cb]._targetConditionGroups == null || blocks[cb]._targetConditionGroups.Length == 0)
                                {
                                    shouldRun = true;
                                }
                                else if (targetActor == null)
                                {
                                    shouldRun = false;
                                }
                                else
                                {
                                    shouldRun = ActorConditionProcessor.CheckConditionGroups(blocks[cb]._targetConditionGroups, targetActor, EventExecutionSource.Gimmick);
                                }
                            }

                            if (!shouldRun)
                                continue;

                            var blockEvents = blocks[cb]._gameEventData;
                            if (blockEvents != null)
                            {
                                for (int ge = 0; ge < blockEvents.Length; ge++)
                                {
                                    EventExecutionDesc executionDesc = new EventExecutionDesc(EventExecutionSource.Gimmick, false);
                                    blockEvents[ge]?.ExecuteEventToTarget(_ownerActor, targetActor, in executionDesc);
                                }
                            }

                            var blockBranches = blocks[cb]._branches;
                            if (blockBranches != null)
                            {
                                for (int b = 0; b < blockBranches.Length; b++)
                                {
                                    if (ActorConditionProcessor.CheckConditionGroups(blockBranches[b]._conditionGroups, _ownerActor, EventExecutionSource.Gimmick) == false)
                                        continue;

                                    _gimmickStateMachine.RequestStateChange(blockBranches[b]._branchName);
                                    branchSuccess = true;
                                    break;
                                }
                            }
                            break; // first match per group
                        }
                    }
                }

                // GameEvents
                var gameEvents = eventInfos[i]._gameEventData;
                if (gameEvents != null)
                {
                    for (int ge = 0; ge < gameEvents.Length; ge++)
                    {
                        EventExecutionDesc executionDesc = new EventExecutionDesc(EventExecutionSource.Gimmick, false);
                        gameEvents[ge]?.ExecuteEventToTarget(_ownerActor, targetActor, in executionDesc);
                    }
                }

                // Branches inside Event
                if(branchSuccess == false)
                {
                    var branches = eventInfos[i]._branches;
                    if (branches != null)
                    {
                        for (int b = 0; b < branches.Length; b++)
                        {
                            if (ActorConditionProcessor.CheckConditionGroups(branches[b]._conditionGroups, _ownerActor, EventExecutionSource.Gimmick) == false)
                                continue;

                            _gimmickStateMachine.RequestStateChange(branches[b]._branchName);
                            break;
                        }
                    }
                }
            }
        }
    
    }
}
