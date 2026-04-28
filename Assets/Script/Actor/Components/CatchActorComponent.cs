using UnityEngine;

namespace GameFramework
{
    public sealed class CatchActorComponent : ActorComponentBase
    {
        public override ActorComponentType GetActorComponentType() => ActorComponentType.Catch;

        public ActorID _catcherActorId { get; private set; } = ActorID.Invalid;
        public ActorID _catchTargetActorId { get; private set; } = ActorID.Invalid;

        public bool _isCatchTarget => _catcherActorId.IsValid();
        public bool _isCatching => _catchTargetActorId.IsValid();

        public override void OnActorCreated()
        {
            base.OnActorCreated();
            ClearState();
        }

        public override void OnInitialize()
        {
            base.OnInitialize();
            ClearState();
        }

        public override void OnUpdateFrame(float deltaTime)
        {
            base.OnUpdateFrame(deltaTime);

            ValidateCatchLinks();
        }

        public override void OnRelease()
        {
            ReleaseCatch();
            base.OnRelease();
        }

        public bool TryStartCatch(ActorBase catchTargetActor, Vector3 localOffset)
        {
            if (catchTargetActor == null)
                return false;

            return TryStartCatch(catchTargetActor._actorId, localOffset);
        }

        public bool TryStartCatch(ActorID catchTargetActorId, Vector3 localOffset)
        {
            if (catchTargetActorId.IsValid() == false || catchTargetActorId == _ownerActor._actorId)
                return false;

            ActorManager actorManager = GameMaster.Instance != null ? GameMaster.Instance._actorManager : null;
            if (actorManager == null)
                return false;

            ActorBase catchTargetActor = actorManager.GetActorById(catchTargetActorId);
            if (catchTargetActor == null || catchTargetActor._released)
                return false;

            CatchActorComponent targetCatchComponent = catchTargetActor.GetActorComponent<CatchActorComponent>();
            if (targetCatchComponent == null)
                return false;

            if (_catchTargetActorId == catchTargetActorId)
            {
                if (targetCatchComponent._catcherActorId == _ownerActor._actorId)
                {
                    if (catchTargetActor.AttachToActor(_ownerActor._actorId, localOffset) == false)
                        return false;

                    return true;
                }

                ReleaseCatchTarget();
            }
            else if (_isCatching)
            {
                ReleaseCatchTarget();
            }

            if (targetCatchComponent._isCatchTarget || targetCatchComponent._isCatching)
                targetCatchComponent.ReleaseCatch();

            if (catchTargetActor.AttachToActor(_ownerActor._actorId, localOffset) == false)
                return false;

            _catchTargetActorId = catchTargetActorId;
            targetCatchComponent.SetCatcherActorId(_ownerActor._actorId);
            return true;
        }

        public bool TryStartCatch(ActorBase catchTargetActor)
        {
            if (catchTargetActor == null)
                return false;

            return TryStartCatch(catchTargetActor._actorId);
        }

        public bool TryStartCatch(ActorID catchTargetActorId)
        {
            if (catchTargetActorId.IsValid() == false)
                return false;

            ActorManager actorManager = GameMaster.Instance != null ? GameMaster.Instance._actorManager : null;
            ActorBase catchTargetActor = actorManager != null ? actorManager.GetActorById(catchTargetActorId) : null;
            if (catchTargetActor == null || catchTargetActor._released)
                return false;

            CatchActorComponent targetCatchComponent = catchTargetActor.GetActorComponent<CatchActorComponent>();
            if (targetCatchComponent == null)
                return false;

            if (_catchTargetActorId == catchTargetActorId)
            {
                if (targetCatchComponent._catcherActorId == _ownerActor._actorId)
                    return catchTargetActor.AttachToActor(_ownerActor._actorId);

                ReleaseCatchTarget();
            }
            else if (_isCatching)
            {
                ReleaseCatchTarget();
            }

            if (targetCatchComponent._isCatchTarget || targetCatchComponent._isCatching)
                targetCatchComponent.ReleaseCatch();

            if (catchTargetActor.AttachToActor(_ownerActor._actorId) == false)
                return false;

            _catchTargetActorId = catchTargetActorId;
            targetCatchComponent.SetCatcherActorId(_ownerActor._actorId);

            return true;
        }

        public void ReleaseCatch()
        {
            ReleaseCatchTarget();
            ReleaseFromCatcher();
        }

        public ActorBase GetCatcherActor()
        {
            if (_catcherActorId.IsValid() == false || GameMaster.Instance == null)
                return null;

            return GameMaster.Instance._actorManager.GetActorById(_catcherActorId);
        }

        public ActorBase GetCatchTargetActor()
        {
            if (_catchTargetActorId.IsValid() == false || GameMaster.Instance == null)
                return null;

            return GameMaster.Instance._actorManager.GetActorById(_catchTargetActorId);
        }

        public void ReleaseCatchTarget()
        {
            if (_catchTargetActorId.IsValid() == false)
                return;

            ActorID catchTargetActorId = _catchTargetActorId;
            _catchTargetActorId = ActorID.Invalid;

            ActorManager actorManager = GameMaster.Instance != null ? GameMaster.Instance._actorManager : null;
            ActorBase catchTargetActor = actorManager != null ? actorManager.GetActorById(catchTargetActorId) : null;
            if (catchTargetActor == null)
                return;

            CatchActorComponent targetCatchComponent = catchTargetActor.GetActorComponent<CatchActorComponent>();
            if (targetCatchComponent != null && targetCatchComponent._catcherActorId == _ownerActor._actorId)
            {
                targetCatchComponent.ClearCatcherActorId();
                catchTargetActor.Detach();
            }
        }

        public void ReleaseFromCatcher()
        {
            if (_catcherActorId.IsValid() == false)
                return;

            ActorID catcherActorId = _catcherActorId;
            _catcherActorId = ActorID.Invalid;

            ActorManager actorManager = GameMaster.Instance != null ? GameMaster.Instance._actorManager : null;
            ActorBase catcherActor = actorManager != null ? actorManager.GetActorById(catcherActorId) : null;
            if (catcherActor != null)
            {
                CatchActorComponent catcherCatchComponent = catcherActor.GetActorComponent<CatchActorComponent>();
                if (catcherCatchComponent != null && catcherCatchComponent._catchTargetActorId == _ownerActor._actorId)
                    catcherCatchComponent.ClearCatchTargetActorId();
            }

            if (_ownerActor._isAttached)
                _ownerActor.Detach();
        }

        private void ValidateCatchLinks()
        {
            if (_catchTargetActorId.IsValid())
            {
                ActorBase catchTargetActor = GetCatchTargetActor();
                CatchActorComponent targetCatchComponent = catchTargetActor != null ? catchTargetActor.GetActorComponent<CatchActorComponent>() : null;
                if (catchTargetActor == null || catchTargetActor._released || targetCatchComponent == null || targetCatchComponent._catcherActorId != _ownerActor._actorId)
                    ReleaseCatchTarget();
            }

            if (_catcherActorId.IsValid())
            {
                ActorBase catcherActor = GetCatcherActor();
                CatchActorComponent catcherCatchComponent = catcherActor != null ? catcherActor.GetActorComponent<CatchActorComponent>() : null;
                if (catcherActor == null || catcherActor._released || catcherCatchComponent == null || catcherCatchComponent._catchTargetActorId != _ownerActor._actorId || _ownerActor._isAttached == false)
                    ReleaseFromCatcher();
            }
        }

        private void ClearState()
        {
            _catcherActorId = ActorID.Invalid;
            _catchTargetActorId = ActorID.Invalid;
        }

        private void SetCatcherActorId(ActorID catcherActorId)
        {
            _catcherActorId = catcherActorId;
        }

        private void ClearCatcherActorId()
        {
            _catcherActorId = ActorID.Invalid;
        }

        private void ClearCatchTargetActorId()
        {
            _catchTargetActorId = ActorID.Invalid;
        }
    }
}