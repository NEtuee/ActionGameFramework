using System.Collections.Generic;
using UnityEngine;

namespace GameFramework
{
    public enum TargetAcquireMode
    {
        Normal,
        Reserve,
    }

    public enum TargetType
    {
        Neutral,
        Ally,
        Enemy,
        Gimmick,
    }

    public class TargetActorComponent : ActorComponentBase
    {
        public override ActorComponentType GetActorComponentType() => ActorComponentType.Target;

        public AllyInfo _allyInfo{get; private set;} = null;
        public string _allyInfoName{get{return _allyInfo != null ? _allyInfo._name : "";}}

        private ActorID _currentTargetActorId{get; set;} = ActorID.Invalid;
        private ActorID _requestedTargetActorId{get; set;} = ActorID.Invalid;
        private ActorID _interactionTargetActorId{get; set;} = ActorID.Invalid;
        private ActorID _reservedTargetActorId { get; set; } = ActorID.Invalid;
        private uint _reservedInteractionKeyHash { get; set; } = 0u;
        private ActorID _cachedTargetActorId { get; set; } = ActorID.Invalid;
        private Vector3 _cachedTargetPosition = Vector3.zero;
        private bool _hasCachedTargetPosition = false;

    #if UNITY_EDITOR
        public bool _showDebugInfo = false;
    #endif

        public override void OnActorCreated()
        {
            base.OnActorCreated();

            _allyInfo = null;
            ClearTargetState();
        }

        public override void OnInitialize()
        {
            base.OnInitialize();

            ClearTargetState();
        }

        public override void OnUpdateFrame(float deltaTime)
        {
            base.OnUpdateFrame(deltaTime);
            ValidateTargets();

#if UNITY_EDITOR
            if (!_showDebugInfo)
                return;

            DebugTextManager.Instance.ShowObjectText(
                "Target_Current",
                _ownerActor.gameObject,
                $"Current:{_currentTargetActorId} Requested:{_requestedTargetActorId}",
                0f,
                Color.black);

            DebugTextManager.Instance.ShowObjectText(
                "Target_Interaction",
                _ownerActor.gameObject,
                $"Interaction:{_interactionTargetActorId}",
                0f,
                Color.black);

            DebugTextManager.Instance.ShowObjectText(
                "Target_Reserve",
                _ownerActor.gameObject,
                $"Reserve:{_reservedTargetActorId} Key:{_reservedInteractionKeyHash}",
                0f,
                Color.black);
#endif
        }

        public override void OnRelease()
        {
            base.OnRelease();
            ClearTargetState();

#if UNITY_EDITOR
            _showDebugInfo = false;
#endif
        }

        public void SetAllyInfo(AllyInfo allyInfo)
        {
            _allyInfo = allyInfo;

            if(_ownerActor._actorType == ActorType.Gimmick)
                _ownerActor.GetActorComponent<GimmickActorComponent>().OnAllyInfoSet(allyInfo);
        }

        // public override void OnUpdateFrame(float deltaTime)
        // {
        //     base.OnUpdateFrame(deltaTime);
        // }

        public bool IsTargetInArea(Vector3 center, Vector2 range)
        {
            ActorBase targetActor = GetEffectiveTargetActor();
            if(targetActor == null)
                return false;

            CharacterActorComponent characterActorComponent = targetActor.GetActorComponent<CharacterActorComponent>();
            return characterActorComponent != null && characterActorComponent.IsActorInRect(center, range);
        }

        public void TargetSearch(TargetType targetType, Vector3 center, Vector2 range, uint targetTagHash = 0, TargetAcquireMode acquireMode = TargetAcquireMode.Normal, uint interactionKeyHash = 0, float rotationDeg = 0f)
        {
            if (ApplyRequestedTarget())
                return;

            ActorID selectedTargetActorId = ActorID.Invalid;

            float closestDistanceSqr = float.MaxValue;

            List<ActorBase> nearbyActors = GetSearchCandidates(center, range, rotationDeg, out OBB2D searchObb, out bool useRotatedFilter);
            foreach(ActorBase actor in nearbyActors)
            {
                if(actor == null || actor == _ownerActor)
                    continue;

                if (useRotatedFilter && IsActorInsideSearchObb(actor, searchObb) == false)
                    continue;
                
                float distanceSqr = (_ownerActor._transform.position - actor._transform.position).sqrMagnitude;
                if(distanceSqr > closestDistanceSqr)
                    continue;

                if (IsTargetable(actor, targetType, targetTagHash, acquireMode, interactionKeyHash) == false)
                    continue;

                closestDistanceSqr = distanceSqr;
                selectedTargetActorId = actor._actorId;
            }

            if (acquireMode == TargetAcquireMode.Reserve)
            {
                TrySetReservedTarget(selectedTargetActorId, interactionKeyHash);
                return;
            }

            SetCurrentTarget(selectedTargetActorId);
        }

        private List<ActorBase> GetSearchCandidates(Vector3 center, Vector2 range, float rotationDeg, out OBB2D searchObb, out bool useRotatedFilter)
        {
            useRotatedFilter = Mathf.Abs(Mathf.DeltaAngle(rotationDeg, 0f)) > 0.01f;
            searchObb = new OBB2D((Vector2)center, range * 0.5f, rotationDeg);

            if (useRotatedFilter == false)
                return GameMaster.Instance._actorManager.GetActorsInRect(center, range);

            ComputeObbAabb(in searchObb, out Vector2 aabbCenter, out Vector2 aabbSize);
            return GameMaster.Instance._actorManager.GetActorsInRect(aabbCenter, aabbSize);
        }

        private static void ComputeObbAabb(in OBB2D obb, out Vector2 center, out Vector2 size)
        {
            float rad = obb.rotationDeg * Mathf.Deg2Rad;
            float absCos = Mathf.Abs(Mathf.Cos(rad));
            float absSin = Mathf.Abs(Mathf.Sin(rad));

            float extentX = obb.halfExtents.x * absCos + obb.halfExtents.y * absSin;
            float extentY = obb.halfExtents.x * absSin + obb.halfExtents.y * absCos;

            center = obb.center;
            size = new Vector2(extentX * 2f, extentY * 2f);
        }

        private static bool IsActorInsideSearchObb(ActorBase actor, in OBB2D searchObb)
        {
            if (actor == null)
                return false;

            if (actor._actorType == ActorType.Character)
            {
                CharacterActorComponent character = actor.GetActorComponent<CharacterActorComponent>();
                if (character == null || character._characterPhysicsController == null || character._isIgnoreCollision)
                    return false;

                OBB2D actorObb = character._characterPhysicsController.GetBodyObb(actor._transform.position);
                return OBB2D.Overlaps(in searchObb, in actorObb);
            }

            if (actor._actorType == ActorType.Gimmick)
            {
                GimmickActor gimmick = actor as GimmickActor;
                if (gimmick != null && gimmick._hitCollider != null)
                {
                    if (gimmick._hitCollider.enabled == false)
                        return false;

                    OBB2D actorObb = BuildGimmickColliderObb(gimmick._transform, gimmick._hitCollider);
                    return OBB2D.Overlaps(in searchObb, in actorObb);
                }
            }

            return OBB2D.ContainsPoint(in searchObb, actor._transform.position);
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

        private bool IsTargetable(ActorBase actor, TargetType targetType, uint targetTagHash, TargetAcquireMode acquireMode, uint interactionKeyHash)
        {
            if (actor == null || actor == _ownerActor)
                return false;

            bool isTarget = false;

            if (targetType == TargetType.Gimmick)
            {
                isTarget = IsGimmickTarget(actor, targetTagHash);
            }
            else if (actor._actorType == ActorType.Character)
            {
                TargetActorComponent targetComponent = actor.GetActorComponent<TargetActorComponent>();
                isTarget = targetComponent != null && _allyInfo.IsAllyTargetType(targetComponent._allyInfoName, targetType);
            }

            if (isTarget == false)
                return false;

            if (acquireMode == TargetAcquireMode.Reserve)
            {
                InteractionActorComponent interaction = actor.GetActorComponent<InteractionActorComponent>();
                if(interaction == null || interaction.CanReserve(interactionKeyHash, _ownerActor) == false)
                    return false;
            }

            return true;
        }

        private bool IsGimmickTarget(ActorBase actor, uint targetTagHash)
        {
            if(actor._actorType != ActorType.Gimmick)
                return false;

            GimmickActor gimmickActor = actor as GimmickActor;
            if (gimmickActor._gimmickData == null)
                return false;

            if(gimmickActor._isAttached)
                return false;

            if (targetTagHash == 0)
                return true;

            uint[] tags = gimmickActor._gimmickData._tags;
            if (tags == null || tags.Length == 0)
                return false;

            for (int i = 0; i < tags.Length; i++)
            {
                if (tags[i] == targetTagHash)
                    return true;
            }

            

            return false;
        }

        public bool IsCurrentTargetEnemy()
        {
            ActorBase targetActor = GetEffectiveTargetActor();
            if(targetActor == null)
                return false;

            TargetActorComponent targetComponent = targetActor.GetActorComponent<TargetActorComponent>();
            return targetComponent != null && IsEnemy(targetComponent._allyInfo);
        }

        public bool IsEnemy(ActorBase targetActor)
        {
            if (targetActor == null)
                return false;

            TargetActorComponent targetComponent = targetActor.GetActorComponent<TargetActorComponent>();
            return targetComponent != null && IsEnemy(targetComponent._allyInfo);
        }

        public bool IsEnemy(AllyInfo allyInfo)
        {
            return (_allyInfo == null || allyInfo == null) ? true : _allyInfo.IsAllyTargetType(allyInfo._name, TargetType.Enemy);
        }

        public void RequestSetTarget(ActorID targetActorId)
        {
            _requestedTargetActorId = targetActorId;
        }

        public bool ApplyRequestedTarget()
        {
            if (_requestedTargetActorId.IsValid() == false)
                return false;

            ActorID requestedTargetActorId = _requestedTargetActorId;
            _requestedTargetActorId = ActorID.Invalid;
            SetCurrentTarget(requestedTargetActorId);
            return true;
        }

        public void SetCurrentTarget(ActorID targetActorId)
        {
            if (_reservedTargetActorId != targetActorId)
                ReleaseReservedTarget();

            ActorBase targetActor = ResolveValidTargetActor(targetActorId);
            if (_currentTargetActorId != (targetActor != null ? targetActor._actorId : ActorID.Invalid))
                ClearCachedTargetPosition();

            _currentTargetActorId = targetActor != null ? targetActor._actorId : ActorID.Invalid;
        }

        public void ClearCurrentTarget()
        {
            ReleaseReservedTarget();
            ClearCachedTargetPosition();
            _currentTargetActorId = ActorID.Invalid;
            _requestedTargetActorId = ActorID.Invalid;
        }

        public void ReleaseReservedTarget()
        {
            if (!_reservedTargetActorId.IsValid())
            {
                _reservedInteractionKeyHash = 0u;
                return;
            }

            ActorBase reservedTargetActor = ResolveValidTargetActor(_reservedTargetActorId);
            InteractionActorComponent interaction = reservedTargetActor?.GetActorComponent<InteractionActorComponent>();
            interaction?.ReleaseReserve(_ownerActor, _reservedInteractionKeyHash);

            _reservedTargetActorId = ActorID.Invalid;
            _reservedInteractionKeyHash = 0u;
        }

        public bool ExecuteReserveInteraction()
        {
            if (!_reservedTargetActorId.IsValid() || _reservedInteractionKeyHash == 0u)
                return false;

            ActorBase reservedTargetActor = ResolveValidTargetActor(_reservedTargetActorId);
            InteractionActorComponent interaction = reservedTargetActor?.GetActorComponent<InteractionActorComponent>();
            if (interaction == null)
            {
                ReleaseReservedTarget();
                return false;
            }

            bool executed = interaction.TryExecuteReservedInteraction(_reservedInteractionKeyHash, _ownerActor);
            if (!executed)
            {
                ReleaseReservedTarget();
                return false;
            }

            _reservedTargetActorId = ActorID.Invalid;
            _reservedInteractionKeyHash = 0u;
            return true;
        }

        public void SetInteractionTarget(ActorID targetActorId)
        {
            ActorBase targetActor = ResolveValidTargetActor(targetActorId);
            if (_interactionTargetActorId != (targetActor != null ? targetActor._actorId : ActorID.Invalid))
                ClearCachedTargetPosition();

            _interactionTargetActorId = targetActor != null ? targetActor._actorId : ActorID.Invalid;
        }

        public void ClearInteractionTarget()
        {
            ClearCachedTargetPosition();
            _interactionTargetActorId = ActorID.Invalid;
        }

        public bool CacheCurrentTargetPosition()
        {
            ActorBase targetActor = GetEffectiveTargetActor();
            if (targetActor == null)
            {
                ClearCachedTargetPosition();
                return false;
            }

            _cachedTargetActorId = targetActor._actorId;
            _cachedTargetPosition = targetActor._transform.position;
            _hasCachedTargetPosition = true;
            return true;
        }

        public bool TryGetCachedTargetPosition(out Vector3 cachedTargetPosition)
        {
            cachedTargetPosition = Vector3.zero;

            if (_hasCachedTargetPosition == false)
                return false;

            ActorBase targetActor = ResolveValidTargetActor(_cachedTargetActorId);
            if (targetActor == null)
            {
                ClearCachedTargetPosition();
                return false;
            }

            if (GetEffectiveTargetActorId() != _cachedTargetActorId)
            {
                ClearCachedTargetPosition();
                return false;
            }

            cachedTargetPosition = _cachedTargetPosition;
            return true;
        }

        public void ClearCachedTargetPosition()
        {
            _cachedTargetActorId = ActorID.Invalid;
            _cachedTargetPosition = Vector3.zero;
            _hasCachedTargetPosition = false;
        }

        public ActorID GetEffectiveTargetActorId()
        {
            ActorBase targetActor = GetEffectiveTargetActor();
            return targetActor != null ? targetActor._actorId : ActorID.Invalid;
        }

        public ActorBase GetEffectiveTargetActor()
        {
            ActorBase interactionTargetActor = GetInteractionTargetActor();
            if (interactionTargetActor != null)
                return interactionTargetActor;

            return GetCurrentTargetActor();
        }

        public bool HasEffectiveTarget()
        {
            return GetEffectiveTargetActor() != null;
        }

        public ActorBase GetCurrentTargetActor()
        {
            ActorBase targetActor = ResolveValidTargetActor(_currentTargetActorId);
            if (targetActor == null)
                ClearCurrentTarget();

            return targetActor;
        }

        public ActorBase GetInteractionTargetActor()
        {
            ActorBase targetActor = ResolveValidTargetActor(_interactionTargetActorId);
            if (targetActor == null)
                _interactionTargetActorId = ActorID.Invalid;

            return targetActor;
        }

        private void ClearTargetState()
        {
            ReleaseReservedTarget();
            ClearCachedTargetPosition();
            _currentTargetActorId = ActorID.Invalid;
            _requestedTargetActorId = ActorID.Invalid;
            _interactionTargetActorId = ActorID.Invalid;
        }

        private void ValidateTargets()
        {
            if (_currentTargetActorId.IsValid() && ResolveValidTargetActor(_currentTargetActorId) == null)
                ClearCurrentTarget();

            if (_interactionTargetActorId.IsValid() && ResolveValidTargetActor(_interactionTargetActorId) == null)
                _interactionTargetActorId = ActorID.Invalid;

            if (_reservedTargetActorId.IsValid() && ResolveValidTargetActor(_reservedTargetActorId) == null)
                ReleaseReservedTarget();

            if (_hasCachedTargetPosition)
            {
                ActorBase effectiveTargetActor = GetEffectiveTargetActor();
                if (effectiveTargetActor == null || effectiveTargetActor._actorId != _cachedTargetActorId)
                    ClearCachedTargetPosition();
            }
        }

        private bool TrySetReservedTarget(ActorID targetActorId, uint interactionKeyHash)
        {
            if (!targetActorId.IsValid() || interactionKeyHash == 0u)
            {
                ClearCurrentTarget();
                return false;
            }

            if (_reservedTargetActorId == targetActorId && _reservedInteractionKeyHash == interactionKeyHash)
            {
                _currentTargetActorId = targetActorId;
                return true;
            }

            ReleaseReservedTarget();

            ActorBase targetActor = ResolveValidTargetActor(targetActorId);
            InteractionActorComponent interaction = targetActor?.GetActorComponent<InteractionActorComponent>();
            if (interaction == null || !interaction.TryReserve(interactionKeyHash, _ownerActor))
            {
                _currentTargetActorId = ActorID.Invalid;
                return false;
            }

            _reservedTargetActorId = targetActorId;
            _reservedInteractionKeyHash = interactionKeyHash;
            _currentTargetActorId = targetActorId;
            return true;
        }

        private ActorBase ResolveValidTargetActor(ActorID actorId)
        {
            if (actorId.IsValid() == false || GameMaster.Instance == null || GameMaster.Instance._actorManager == null)
                return null;

            ActorBase targetActor = GameMaster.Instance._actorManager.GetActorById(actorId);
            if (targetActor == null || targetActor._released || targetActor.gameObject.activeInHierarchy == false)
                return null;

            if (targetActor.IsDead())
                return null;

            if (_ownerActor != null && _ownerActor._actorRoomId >= 0 && targetActor._actorRoomId >= 0 && _ownerActor._actorRoomId != targetActor._actorRoomId)
                return null;

            return targetActor;
        }

    #if UNITY_EDITOR
        public override void OnDrawGizmos()
        {
            base.OnDrawGizmos();

            ActorBase targetActor = GetEffectiveTargetActor();
            if(targetActor != null)
            {
                Gizmos.color = Color.red;
                Vector3 from = _ownerActor._transform.position;
                Vector3 to = targetActor._transform.position;

                Gizmos.DrawLine(from, to);
                Vector3 direction = (to - from).normalized;
                Vector3 right = Quaternion.LookRotation(Vector3.forward) * Quaternion.Euler(0, 150, 0) * direction;
                Vector3 left = Quaternion.LookRotation(Vector3.forward) * Quaternion.Euler(0, -150, 0) * direction;
                Gizmos.DrawLine(to, to + right * 0.2f);
                Gizmos.DrawLine(to, to + left * 0.2f);
            }
        }
    #endif
    }
}