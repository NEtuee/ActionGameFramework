using System.Collections.Generic;
using UnityEngine;

namespace GameFramework
{
    public sealed class InteractionActorComponent : ActorComponentBase
    {
        // TODO: Let the player cycle through sorted interaction candidates instead of always using the top candidate.
        // TODO: Split non-success session endings into clearer failure/interruption reasons when needed by gameplay.
        // TODO: Implement persistent interactions instead of asserting when that path is reached.
        private struct InteractionCandidate
        {
            public InteractionActorComponent _target;
            public ActorBase _actor;
            public float _score;
        }

        private const float kFrontPriorityScore = 10f;
        private const float kDistancePenaltyWeight = 10f;

        public override ActorComponentType GetActorComponentType() => ActorComponentType.Interaction;

        private readonly List<InteractionInfo> _resolvedInteractionInfos = new List<InteractionInfo>(4);
        private readonly List<InteractionInfo> _searchableInfos = new List<InteractionInfo>(4);
        private readonly List<InteractionCandidate> _candidates = new List<InteractionCandidate>(8);
        private ActorID _reservedPartnerActorId = ActorID.Invalid;
        private uint _reservedInteractionKeyHash = 0u;
        private ActorID _sessionPartnerActorId = ActorID.Invalid;
        private uint _sessionInteractionKeyHash = 0u;
        private InteractionSessionResult _sessionResult = InteractionSessionResult.None;

        public bool _isSelectableInteractionRunning => HasSession();
        public InteractionSessionResult _lastSessionResult { get; private set; } = InteractionSessionResult.None;
        public uint _lastSessionInteractionKeyHash { get; private set; } = 0u;

        public int _interactableActorsInRangeCount { get; private set; } = 0;
        public bool _hasInteractableActorInRange => _interactableActorsInRangeCount > 0;

        public int _inOtherInteractionRangeCount { get; private set; } = 0;

        public bool _isInOtherInteractionRange => _inOtherInteractionRangeCount > 0;

    #if UNITY_EDITOR
        public bool _showDebugInfo = false;
    #endif

        public void NotifyInOtherInteractionRange(ActorID providerActorId)
        {
            if (providerActorId == ActorID.Invalid)
                return;

            _inOtherInteractionRangeCount++;
        }

        public void ClearInteractionKeys()
        {
            _resolvedInteractionInfos.Clear();
        }

        public bool MarkCurrentInteractionSucceeded()
        {
            if (!HasSession())
                return false;

            SetSessionResult(InteractionSessionResult.Succeeded);

            ActorBase partnerActor = FindActor(_sessionPartnerActorId);
            InteractionActorComponent partnerInteraction = partnerActor?.GetActorComponent<InteractionActorComponent>();
            if (partnerInteraction != null && partnerInteraction.HasSessionWith(_ownerActor._actorId, _sessionInteractionKeyHash))
            {
                partnerInteraction.SetSessionResult(InteractionSessionResult.Succeeded);
            }

            return true;
        }

        public override void OnRelease()
        {
            base.OnRelease();
            ClearInteractionKeys();
            ClearReserve();
            ClearSession();

            _inOtherInteractionRangeCount = 0;
            _interactableActorsInRangeCount = 0;
            _lastSessionResult = InteractionSessionResult.None;
            _lastSessionInteractionKeyHash = 0u;
        }

        public override void OnAfterUpdateFrame(float deltaTime)
        {
            base.OnAfterUpdateFrame(deltaTime);

            if (HasSession() && !IsInteractionLogicRunning())
            {
                EndSession(_sessionResult == InteractionSessionResult.Pending
                    ? InteractionSessionResult.Interrupted
                    : _sessionResult);
            }

            _inOtherInteractionRangeCount = 0;
        }

        public override void OnUpdateFrame(float deltaTime)
        {
            base.OnUpdateFrame(deltaTime);

#if UNITY_EDITOR
            if (!_showDebugInfo)
                return;

            DebugTextManager.Instance.ShowObjectText(
                "Interaction_InRange",
                _ownerActor.gameObject,
                $"InOtherInteractionRange: {_isInOtherInteractionRange} (Count: {_inOtherInteractionRangeCount})",
                0f,
                Color.black);

            DebugTextManager.Instance.ShowObjectText(
                "Interaction_Interactable",
                _ownerActor.gameObject,
                $"InteractableInRange: {_hasInteractableActorInRange} (Count: {_interactableActorsInRangeCount})",
                0f,
                Color.black);

            DebugTextManager.Instance.ShowObjectText(
                "Interaction_Count",
                _ownerActor.gameObject,
                $"InteractionInfos: {_resolvedInteractionInfos.Count} Session:{_sessionResult} Partner:{_sessionPartnerActorId}",
                0f,
                Color.black);

            Vector2 ownerPos = _ownerActor._transform.position;
            for (int i = 0; i < _resolvedInteractionInfos.Count; i++)
            {
                InteractionInfo info = _resolvedInteractionInfos[i];
                if (info == null)
                    continue;

                string key = $"Interaction_Info_{i}";
                DebugTextManager.Instance.ShowObjectText(
                    key,
                    _ownerActor.gameObject,
                    $"[{i}] Type:{info._interactionType} Range:{info._interactionRange} Button:{info._buttonString} Key:{info._nameString} Event:{info._eventKeyString}",
                    0f,
                    Color.black,
                    14f);

                if (info._interactionRange > 0f)
                    GizmoHelper.Instance.DrawCircle(ownerPos, info._interactionRange, Color.green, 0f);
            }
#endif
        }

        public override void OnPreUpdateFrame(float deltaTime)
        {
            base.OnPreUpdateFrame(deltaTime);

            _interactableActorsInRangeCount = 0;

            if (HasSession())
                return;

            if (GameMaster.Instance == null || GameMaster.Instance._actorManager == null)
                return;

            InteractionData interactionData = GameMaster.Instance._interactionData;
            if (interactionData == null)
                return;

            float selectableSearchRange = interactionData.GetMaxSelectableSearchRange();
            if (selectableSearchRange <= 0f)
                return;

            Vector3 ownerPos = _ownerActor._transform.position;
            List<ActorBase> candidates = GameMaster.Instance._actorManager.GetNearActors(ownerPos, selectableSearchRange);
            if (candidates == null || candidates.Count == 0)
                return;

            _candidates.Clear();

            for (int c = 0; c < candidates.Count; c++)
            {
                ActorBase otherActor = candidates[c];
                if (otherActor == null || otherActor == _ownerActor)
                    continue;

                InteractionActorComponent otherInteraction = otherActor.GetActorComponent<InteractionActorComponent>();
                if (otherInteraction == null)
                    continue;

                if (!otherInteraction.CollectSearchableInteractions(_ownerActor, _searchableInfos))
                    continue;

                _interactableActorsInRangeCount++;
                otherInteraction.NotifyInOtherInteractionRange(_ownerActor._actorId);

                _candidates.Add(new InteractionCandidate
                {
                    _target = otherInteraction,
                    _actor = otherActor,
                    _score = CalculateCandidateScore(_ownerActor, otherActor),
                });
            }

            if (_candidates.Count > 0)
            {
                _candidates.Sort(CompareCandidates);
                InteractionCandidate selectedCandidate = _candidates[0];
                selectedCandidate._target.TryExecuteInteractions(_ownerActor);
            }

            _searchableInfos.Clear();
            _candidates.Clear();
        }

        public void ExecuteInteraction(uint interactionKeyHash, ActorBase interactor)
        {
            if (interactionKeyHash == 0u || interactor == null)
                return;

            InteractionInfo info = _resolvedInteractionInfos.Find(x => x._nameHash == interactionKeyHash);
            if (info == null)
                return;

            if (info._matchingType == InteractionMatchingType.Persistent)
            {
                DebugUtill.Assert(false, $"Persistent interaction은 아직 구현되지 않았습니다. [keyHash: {interactionKeyHash}]");
                return;
            }

            if (info._matchingType != InteractionMatchingType.Selectable)
                return;

            TryStartInteraction(info, interactor);
        }

        public bool CanExecuteInteraction(uint interactionKeyHash, ActorBase interactor)
        {
            if (interactionKeyHash == 0u || interactor == null)
                return false;

            InteractionInfo info = _resolvedInteractionInfos.Find(x => x._nameHash == interactionKeyHash);
            if (info == null)
                return false;
            if (info._matchingType != InteractionMatchingType.Selectable)
                return false;

            InteractionActorComponent interactorInteraction = interactor.GetActorComponent<InteractionActorComponent>();
            if (interactorInteraction == null)
                return false;

            return IsInteractable(interactor, InteractionMatchingType.Selectable, interactor._actorId)
                && interactorInteraction.IsInteractable(_ownerActor, InteractionMatchingType.Selectable);
        }

        public bool CanReserve(uint interactionKeyHash, ActorBase interactor)
        {
            if (interactionKeyHash == 0u || interactor == null)
                return false;

            InteractionInfo info = _resolvedInteractionInfos.Find(x => x._nameHash == interactionKeyHash);
            if (info == null)
                return false;
            if (info._matchingType != InteractionMatchingType.Selectable)
                return false;

            InteractionActorComponent interactorInteraction = interactor.GetActorComponent<InteractionActorComponent>();
            if (interactorInteraction == null)
                return false;

            return IsInteractable(interactor, InteractionMatchingType.Selectable, interactor._actorId)
                && interactorInteraction.IsInteractable(_ownerActor, InteractionMatchingType.Selectable);
        }

        public bool TryReserve(uint interactionKeyHash, ActorBase interactor)
        {
            if (!CanReserve(interactionKeyHash, interactor))
                return false;

            if (HasReserve())
            {
                return _reservedPartnerActorId == interactor._actorId
                    && _reservedInteractionKeyHash == interactionKeyHash;
            }

            _reservedPartnerActorId = interactor._actorId;
            _reservedInteractionKeyHash = interactionKeyHash;
            return true;
        }

        public bool TryExecuteReservedInteraction(uint interactionKeyHash, ActorBase interactor)
        {
            if (interactionKeyHash == 0u || interactor == null)
                return false;
            if (!HasReserveWith(interactor._actorId, interactionKeyHash))
                return false;

            ExecuteInteraction(interactionKeyHash, interactor);
            return HasSessionWith(interactor._actorId, interactionKeyHash);
        }

        public void ReleaseReserve(ActorBase interactor, uint interactionKeyHash = 0u)
        {
            if (!HasReserve())
                return;
            if (interactor != null && _reservedPartnerActorId != interactor._actorId)
                return;
            if (interactionKeyHash != 0u && _reservedInteractionKeyHash != interactionKeyHash)
                return;

            ClearReserve();
        }

        private void ExecuteInteractionEvent(InteractionInfo info, ActorBase interactor)
        {
            uint eventKeyHash = info._eventKeyHash;
            if (eventKeyHash == 0u)
                return;

            uint interactionKeyHash = info._nameHash;
            if (interactionKeyHash == 0u)
                return;

            if (interactor != null && interactor != _ownerActor)
            {
                _ownerActor.GetActorComponent<TargetActorComponent>()?.SetInteractionTarget(interactor._actorId);
                interactor.GetActorComponent<TargetActorComponent>()?.SetInteractionTarget(_ownerActor._actorId);
            }

            if (interactor._actorType == ActorType.Gimmick)
                interactor.GetActorComponent<GimmickActorComponent>()?.ExecuteGimmickEvent(eventKeyHash, interactionKeyHash, _ownerActor);
            if (interactor._actorType == ActorType.Character)
                interactor.GetActorComponent<AIActorComponent>()?.SendCustomSignal(eventKeyHash);

            if (_ownerActor._actorType == ActorType.Gimmick)
                _ownerActor.GetActorComponent<GimmickActorComponent>()?.ExecuteGimmickEvent(eventKeyHash, interactionKeyHash, interactor);
            if (_ownerActor._actorType == ActorType.Character)
                _ownerActor.GetActorComponent<AIActorComponent>()?.SendCustomSignal(eventKeyHash);
        }

        private bool CollectSearchableInteractions(ActorBase interactor, List<InteractionInfo> results)
        {
            if (results == null)
                return false;

            results.Clear();

            if (interactor == null)
                return false;
            if (!IsInteractable(interactor, InteractionMatchingType.Selectable))
                return false;

            for (int i = 0; i < _resolvedInteractionInfos.Count; i++)
            {
                InteractionInfo info = _resolvedInteractionInfos[i];
                if (info != null && info._matchingType == InteractionMatchingType.Persistent)
                {
                    DebugUtill.Assert(false, $"Persistent interaction은 아직 구현되지 않았습니다. [keyHash: {info._nameHash}]");
                    continue;
                }

                if (!IsSearchableSelectableInteraction(info))
                    continue;

                results.Add(info);
            }

            return results.Count > 0;
        }

        private bool TryExecuteInteractions(ActorBase interactor)
        {
            if (interactor == null)
                return false;
            if (!CollectSearchableInteractions(interactor, _searchableInfos))
                return false;

            for (int i = 0; i < _searchableInfos.Count; i++)
            {
                InteractionInfo info = _searchableInfos[i];
                switch (info._interactionType)
                {
                    case InteractionType.Button:
                    {
                        if (string.IsNullOrEmpty(info._buttonString))
                            continue;

                        InputActorComponent input = interactor.GetActorComponent<InputActorComponent>();
                        if (input == null)
                            continue;

                        if (!input.IsButtonTriggered(info._buttonString))
                            continue;

                        if (TryStartInteraction(info, interactor))
                        {
                            _searchableInfos.Clear();
                            return true;
                        }
                    }
                        break;
                    case InteractionType.Manual:
                        break;
                    default:
                        break;
                }
            }

            _searchableInfos.Clear();
            return false;
        }

        private bool TryStartInteraction(InteractionInfo info, ActorBase interactor)
        {
            if (info == null || interactor == null)
                return false;
            if (info._matchingType == InteractionMatchingType.Persistent)
            {
                DebugUtill.Assert(false, $"Persistent interaction은 아직 구현되지 않았습니다. [keyHash: {info._nameHash}]");
                return false;
            }
            if (info._matchingType != InteractionMatchingType.Selectable)
                return false;

            InteractionActorComponent interactorInteraction = interactor.GetActorComponent<InteractionActorComponent>();
            if (interactorInteraction == null)
                return false;

            if (!IsInteractable(interactor, InteractionMatchingType.Selectable, interactor._actorId))
                return false;
            if (!interactorInteraction.IsInteractable(_ownerActor, InteractionMatchingType.Selectable))
                return false;
            MessageSymbol conditionResult = InteractionConditionProcessor.CheckConditions(info._conditions, interactor, _ownerActor);
            if (conditionResult.IsFail)
            {
                GameMaster.Instance?._uiManager?.ShowPopupMessage(conditionResult);
                RecordInteractionFailure(info._nameHash);
                interactorInteraction.RecordInteractionFailure(info._nameHash);
                return false;
            }

            interactor.GetActorComponent<TargetActorComponent>()?.ReleaseReservedTarget();
            BeginSession(interactorInteraction, info._nameHash);
            interactorInteraction.BeginSession(this, info._nameHash);
            ExecuteInteractionEvent(info, interactor);
            return true;
        }

        public void BuildResolvedInteractions(uint[] interactionKeyHashes)
        {
            _resolvedInteractionInfos.Clear();

            if (interactionKeyHashes == null || interactionKeyHashes.Length == 0)
                return;

            InteractionData interactionData = GameMaster.Instance._interactionData;
            if (interactionData == null)
                return;

            HashSet<uint> visitedKeys = null;

            for (int i = 0; i < interactionKeyHashes.Length; i++)
            {
                uint key = interactionKeyHashes[i];
                if (key == 0u)
                    continue;

                if (visitedKeys == null)
                    visitedKeys = new HashSet<uint>();
                if (!visitedKeys.Add(key))
                    continue;

                InteractionInfo info = interactionData.FindInteractionInfo(key);
                if (info == null)
                    continue;

                _resolvedInteractionInfos.Add(info);
            }
        }

        private void BeginSession(InteractionActorComponent partnerInteraction, uint interactionKeyHash)
        {
            ClearReserve();
            _sessionPartnerActorId = partnerInteraction != null ? partnerInteraction._ownerActor._actorId : ActorID.Invalid;
            _sessionInteractionKeyHash = interactionKeyHash;
            _sessionResult = interactionKeyHash != 0u ? InteractionSessionResult.Pending : InteractionSessionResult.None;
        }

        private void EndSession(InteractionSessionResult finalResult)
        {
            if (!HasSession())
                return;

            uint interactionKeyHash = _sessionInteractionKeyHash;
            ActorBase partnerActor = FindActor(_sessionPartnerActorId);
            InteractionActorComponent partnerInteraction = partnerActor?.GetActorComponent<InteractionActorComponent>();

            ApplySessionEnd(interactionKeyHash, finalResult);

            if (partnerInteraction != null && partnerInteraction.HasSessionWith(_ownerActor._actorId, interactionKeyHash))
                partnerInteraction.ApplySessionEnd(interactionKeyHash, finalResult);
        }

        private void ApplySessionEnd(uint interactionKeyHash, InteractionSessionResult finalResult)
        {
            _lastSessionInteractionKeyHash = interactionKeyHash;
            _lastSessionResult = finalResult;
            _ownerActor.GetActorComponent<TargetActorComponent>()?.ClearInteractionTarget();
            ClearSession();
        }

        private void RecordInteractionFailure(uint interactionKeyHash)
        {
            if (interactionKeyHash == 0u)
                return;

            _lastSessionInteractionKeyHash = interactionKeyHash;
            _lastSessionResult = InteractionSessionResult.Failed;
        }

        private void ClearSession()
        {
            _sessionPartnerActorId = ActorID.Invalid;
            _sessionInteractionKeyHash = 0u;
            _sessionResult = InteractionSessionResult.None;
        }

        private void ClearReserve()
        {
            _reservedPartnerActorId = ActorID.Invalid;
            _reservedInteractionKeyHash = 0u;
        }

        private bool HasReserve()
        {
            return _reservedPartnerActorId != ActorID.Invalid && _reservedInteractionKeyHash != 0u;
        }

        private bool HasSession()
        {
            return _sessionPartnerActorId != ActorID.Invalid && _sessionInteractionKeyHash != 0u;
        }

        private bool IsInteractable(ActorBase otherActor, InteractionMatchingType matchingType, ActorID allowedReservedActorId = default)
        {
            if (_ownerActor == null)
                return false;
            if (otherActor == null)
                return false;
            if (_ownerActor == otherActor)
                return false;

            CatchActorComponent catchComponent = otherActor.GetActorComponent<CatchActorComponent>();
            if (catchComponent != null)
            {
                if (catchComponent._catchTargetActorId.IsValid())
                    return false;
                if (catchComponent._catcherActorId.IsValid())
                    return false;
            }

            switch (matchingType)
            {
                case InteractionMatchingType.Selectable:
                    if (HasSession())
                        return false;

                    if (HasReserve() && _reservedPartnerActorId != allowedReservedActorId)
                        return false;

                    return true;
                case InteractionMatchingType.Persistent:
                    DebugUtill.Assert(false, $"Persistent interaction은 아직 구현되지 않았습니다. [actor: {_ownerActor.name}]");
                    return false;
                default:
                    return false;
            }
        }

        private bool HasSessionWith(ActorID partnerActorId, uint interactionKeyHash)
        {
            if (!HasSession())
                return false;

            return _sessionPartnerActorId == partnerActorId && _sessionInteractionKeyHash == interactionKeyHash;
        }

        private bool HasReserveWith(ActorID partnerActorId, uint interactionKeyHash)
        {
            if (!HasReserve())
                return false;

            return _reservedPartnerActorId == partnerActorId && _reservedInteractionKeyHash == interactionKeyHash;
        }

        private void SetSessionResult(InteractionSessionResult result)
        {
            if (!HasSession())
                return;
            if (_sessionResult == InteractionSessionResult.Succeeded)
                return;

            _sessionResult = result;
        }

        private bool IsInteractionLogicRunning()
        {
            if (IsActorInteractionRunning(_ownerActor))
                return true;

            ActorBase partnerActor = FindActor(_sessionPartnerActorId);
            return IsActorInteractionRunning(partnerActor);
        }

        private static bool IsActorInteractionRunning(ActorBase actor)
        {
            AIActorComponent aiComponent = actor?.GetActorComponent<AIActorComponent>();
            if (aiComponent == null || aiComponent._aiLogicTerminated)
                return false;

            AILogicStateData logicState = aiComponent.GetCurrentLogicState();
            return logicState != null && logicState._isInteraction;
        }

        private ActorBase FindActor(ActorID actorId)
        {
            if (actorId == ActorID.Invalid)
                return null;

            return GameMaster.Instance?._actorManager?.GetActorById(actorId);
        }

        private static bool IsSearchableSelectableInteraction(InteractionInfo info)
        {
            if (info == null)
                return false;
            if (info._matchingType != InteractionMatchingType.Selectable)
                return false;
            if (info._interactionType == InteractionType.Manual)
                return false;

            return info._nameHash != 0u;
        }

        private static int CompareCandidates(InteractionCandidate left, InteractionCandidate right)
        {
            return right._score.CompareTo(left._score);
        }

        private static float CalculateCandidateScore(ActorBase interactor, ActorBase targetActor)
        {
            if (interactor == null || targetActor == null)
                return float.MinValue;

            Vector2 interactorPosition = interactor._transform.position;
            Vector2 targetPosition = targetActor._transform.position;
            Vector2 toTarget = targetPosition - interactorPosition;
            float distanceSq = toTarget.sqrMagnitude;

            Vector2 facing = GetActorFacingDirection(interactor);
            if (facing.sqrMagnitude <= 0.0001f)
                facing = Vector2.right;

            Vector2 toTargetNormalized = distanceSq > 0.0001f ? toTarget.normalized : Vector2.zero;
            float alignment = Vector2.Dot(facing, toTargetNormalized);
            bool isFront = alignment >= 0f;

            float score = 0f;
            if (isFront)
                score += kFrontPriorityScore;

            score -= distanceSq * kDistancePenaltyWeight;
            return score;
        }

        private static Vector2 GetActorFacingDirection(ActorBase actor)
        {
            if (actor == null)
                return Vector2.right;

            CharacterActorComponent characterComponent = actor.GetActorComponent<CharacterActorComponent>();
            if (characterComponent != null)
                return characterComponent._flipState ? Vector2.left : Vector2.right;

            Vector2 direction = actor._direction;
            if (direction.sqrMagnitude > 0.0001f)
                return direction.normalized;

            return Vector2.right;
        }
    }
}
