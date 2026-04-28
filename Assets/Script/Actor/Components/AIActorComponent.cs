using System.Collections.Generic;
using UnityEngine;

namespace GameFramework
{
    public class AIActorComponent : ActorComponentBase
    {
        public override ActorComponentType GetActorComponentType() => ActorComponentType.AI;

        public bool _aiLogicTerminated { get { return _aiStateMachine._aiLogicFinished; } }
        public bool _aiLogicRunning { get { return GetCurrentLogicState() != null && _aiStateMachine.IsLogicFinished() == false; } }
        public float _aiElapsedTime { get { return _aiStateMachine._stateElapsedTime; } }
        public float _aiLogicElapsedTime { get { return _aiStateMachine._logicStateElapsedTime; } }
        public bool _pathValid { get; private set; } = false;
        public bool _arrivePath { get; private set; } = false;
        public bool _pathFollowActive { get { return _pathFollowModule.IsActive; } }
        public IReadOnlyList<NavMotionSegment> _pathSegments => _pathSegmentsInner;
        public Vector2 _pathCurrentWorld { get { return _pathFollowModule.CurrentTargetWorld; } }

        private AIStateMachine _aiStateMachine = null;
        private AIPathFollowModule _pathFollowModule = new AIPathFollowModule();
        private readonly List<NavMotionSegment> _pathSegmentsInner = new List<NavMotionSegment>();
        private readonly List<NavGraphNode> _pathNodes = new List<NavGraphNode>();
        private readonly List<Vector2> _airPathPoints = new List<Vector2>();
        private bool _hasPendingPathBuild = false;
        private bool _hasPathTargetWorld = false;
        private Vector3 _pathTargetWorld = Vector3.zero;
        private bool _hasLogicControlOverride = false;

        private ActorNavigationType NavigationType => GetNavigationType();

        public override void OnComponentAdded()
        {
            base.OnComponentAdded();
            _aiStateMachine = new AIStateMachine();
        }

        public override void OnActorCreated()
        {
            base.OnActorCreated();
            _aiStateMachine.Initialize();
            _pathFollowModule.Initialize(_ownerActor);
        }

        public override void OnInitialize()
        {
            base.OnInitialize();

            _pathSegmentsInner.Clear();
            _pathNodes.Clear();
            _airPathPoints.Clear();
            _pathValid = false;
            _arrivePath = false;
            _hasLogicControlOverride = false;
            ResetPathFollowState();

            CharacterActorComponent characterActorComponent = _ownerActor.GetActorComponent<CharacterActorComponent>();
            if (characterActorComponent == null || characterActorComponent._characterInfo == null)
            {
                DebugUtill.Assert(false, "CharacterInfo가 null입니다.");
                return;
            }

            _aiStateMachine.SetAIData(characterActorComponent._characterInfo._aiData, _ownerActor);

            AIData aiData = characterActorComponent._characterInfo._aiData;
            if (aiData != null)
                _ownerActor.InitializeCustomValues(EventExecutionSource.AI, aiData._aiValues);
        }

        public override void OnUpdateFrame(float deltaTime)
        {
            if (_ownerActor != null && _ownerActor._effectiveControlType == ActorControlType.Sequence)
            {
                ReleaseLogicControlOverride();
                return;
            }

            if (_aiStateMachine.OnUpdate(_ownerActor, deltaTime) == false)
            {
                _aiStateMachine.OnFrame(_ownerActor);
            }

            SyncLogicControlOverride();

            var logicState = GetCurrentLogicState();
            if (logicState == null || logicState._logicType != AILogicType.PathFollow)
            {
                if (_pathValid || _pathSegmentsInner.Count > 0 || _pathNodes.Count > 0 || _airPathPoints.Count > 0)
                    ClearPathData();
            }
        }

        public override void OnRelease()
        {
            base.OnRelease();
            ReleaseLogicControlOverride();
            _pathNodes.Clear();
            _airPathPoints.Clear();
            _pathSegmentsInner.Clear();
            _pathValid = false;
            _arrivePath = false;
            ResetPathFollowState();
        }

        public AIStateData GetCurrentState()
        {
            return _aiStateMachine.GetCurrentState();
        }

        public AILogicStateData GetCurrentLogicState()
        {
            return _aiStateMachine.GetCurrentLogicState();
        }

        public void TerminateLogic()
        {
            _ownerActor.GetActorComponent<TargetActorComponent>()?.ReleaseReservedTarget();
            _aiStateMachine.FinishLogic();
        }

        public bool FindPath(ActorPositionType targetPositionType, float pathMoveSpeed = -1f)
        {
            _pathNodes.Clear();
            _pathSegmentsInner.Clear();
            _pathValid = false;
            ResetPathFollowState();

            Vector2 targetOffset = GetPathFollowTargetOffset();
            if (!TryResolveTargetPosition(targetPositionType, targetOffset, false, out Vector3 targetWorldPosition))
                return false;

            return FindPathToWorldPosition(targetWorldPosition, pathMoveSpeed);
        }

        public bool FindPath(ActorPositionType targetPositionType, Vector2 offset, bool useTargetDirection, float pathMoveSpeed = -1f)
        {
            _pathNodes.Clear();
            _pathSegmentsInner.Clear();
            _pathValid = false;
            ResetPathFollowState();

            if (!TryResolveTargetPosition(targetPositionType, offset, useTargetDirection, out Vector3 targetWorldPosition))
                return false;

            return FindPathToWorldPosition(targetWorldPosition, pathMoveSpeed);
        }

        public bool FindPath(Vector3 targetWorldPosition, float pathMoveSpeed = -1f)
        {
            return FindPathToWorldPosition(targetWorldPosition, pathMoveSpeed);
        }

        public bool FindPathToWorldPosition(Vector3 targetWorldPosition, float pathMoveSpeed = -1f)
        {
            PrepareForNewPath();
            _arrivePath = false;

            WorldMapManager worldMapManager = GameMaster.Instance?._worldMapManager;
            if (worldMapManager == null || worldMapManager._currentRoomData == null)
                return false;

            RoomData roomData = worldMapManager._currentRoomData;
            // if (_ownerActor._actorRoomId != roomData._roomId)
            //     return false;

            Vector3 roomPivot = roomData.GetRoomPosition();
            Vector2 fromLocal = (Vector2)(_ownerActor._transform.position - roomPivot);
            Vector2 toLocal = (Vector2)(targetWorldPosition - roomPivot);

            _pathTargetWorld = targetWorldPosition;
            _hasPathTargetWorld = true;

            _pathValid = TryFindPathInternal(roomData, fromLocal, toLocal);
            if (_pathValid)
                _pathFollowModule.SetRoomPivot(roomPivot);
            return _pathValid;
        }

        public void UpdatePathFollow(AILogicStateData logicState, float deltaTime)
        {
            if (logicState == null || logicState._logicType != AILogicType.PathFollow)
                return;

            if (_pathValid == false)
            {
                ResetPathFollowState();
                return;
            }

            PathFollowInput input = logicState._logicInput as PathFollowInput;
            if (input == null)
                return;

            if (HasValidPathFollowInput(input) == false)
                return;

            EnsurePathMotionBuilt(input);

            // 도달 불가 or 이미 도달함
            if (_pathSegmentsInner.Count == 0)
            {
                ClearPathData();
                return;
            }

            _pathFollowModule.Update(input, _pathSegmentsInner, deltaTime);

            if (!_pathFollowModule.IsActive)
            {
                if (_hasPendingPathBuild && _pathNodes.Count > 0)
                {
                    _pathSegmentsInner.Clear();
                    ResetPathFollowState();
                    BuildPathMotion(input);
                    _hasPendingPathBuild = false;

                    if (_pathSegmentsInner.Count > 0)
                    {
                        _pathFollowModule.Update(input, _pathSegmentsInner, 0f);
                        return;
                    }
                }

                _hasPendingPathBuild = false;
                _arrivePath = _pathFollowModule.PathCompleted;
                ClearPathData();
            }
        }

        private void ClearPathData()
        {
            ClearPathSearchState();
            _pathSegmentsInner.Clear();
            _pathValid = false;
            _hasPendingPathBuild = false;
            _hasPathTargetWorld = false;
            ResetPathFollowState();
        }

        private void PrepareForNewPath()
        {
            if (CanKeepCurrentPathSegmentForRebuild())
            {
                if (_pathFollowModule.TryGetActivePathSegment(out NavMotionSegment segment, out _, out _, out _) &&
                    segment._type == NavPathStepType.Connection)
                {
                    if (_pathFollowModule.KeepOnlyCurrentSegment(_pathSegmentsInner))
                    {
                        _hasPendingPathBuild = true;
                        _pathValid = true;
                        return;
                    }
                }
            }

            _hasPendingPathBuild = false;
            _pathSegmentsInner.Clear();
            _pathValid = false;
            ClearPathSearchState();
            ResetPathFollowState();
        }

        public bool TryGetPathTargetWorld(out Vector3 targetWorld)
        {
            targetWorld = _pathTargetWorld;
            return _hasPathTargetWorld;
        }

        public bool TryResolveActorPosition(ActorPositionType targetPositionType, out Vector3 targetWorldPosition)
        {
            return TryResolveTargetPosition(targetPositionType, Vector2.zero, false, out targetWorldPosition);
        }
        
        private void BuildPathMotion(PathFollowInput input)
        {
            _pathSegmentsInner.Clear();

            WorldMapManager worldMapManager = GameMaster.Instance?._worldMapManager;
            if (worldMapManager == null || worldMapManager._currentRoomData == null)
                return;
            
            RoomData roomData = worldMapManager._currentRoomData;

            switch (NavigationType)
            {
                case ActorNavigationType.Air:
                    BuildAirPathMotion(input, roomData, worldMapManager);
                    return;

                case ActorNavigationType.Ground:
                default:
                    BuildGroundPathMotion(input, roomData, worldMapManager);
                    return;
            }
        }

        private void BuildGroundPathMotion(PathFollowInput input, RoomData roomData, WorldMapManager worldMapManager)
        {
            if (_pathNodes.Count == 0)
                return;

            float gravity = Mathf.Abs(GlobalVariables.Instance.gv_Gravity);
            if (gravity <= 0f)
                gravity = 0.01f;

            float tileSize = worldMapManager._tileSize;
            GetPathMoveSpeeds(-1f, out float walkSpeed, out float jumpSpeed, out float maxJumpHeight);

            NavPathfind.BuildMotionSegmentsFromNodes(in roomData._navBakeData, _pathNodes, walkSpeed, jumpSpeed, maxJumpHeight, gravity, tileSize, _pathSegmentsInner);
        }

        private void BuildAirPathMotion(PathFollowInput input, RoomData roomData, WorldMapManager worldMapManager)
        {
            if (_airPathPoints.Count < 2)
                return;

            GetPathMoveSpeeds(-1f, out float moveSpeed, out _, out _);
            NavPathfind.BuildAirMotionSegments(_airPathPoints, moveSpeed, _pathSegmentsInner);
        }

        public void SendCustomSignal(uint signalHash)
        {
            _aiStateMachine.SendCustomSignal(signalHash, _ownerActor);
        }

        private bool TryResolveTargetPosition(ActorPositionType targetPositionType, Vector2 offset, bool useTargetDirection, out Vector3 targetWorldPosition)
        {
            targetWorldPosition = _ownerActor._transform.position;

            CharacterActorComponent characterActorComponent = _ownerActor.GetActorComponent<CharacterActorComponent>();
            if (characterActorComponent == null)
                return false;

            ActorBase referenceActor = null;

            switch (targetPositionType)
            {
                case ActorPositionType.Self:
                    referenceActor = _ownerActor;
                    targetWorldPosition = _ownerActor._transform.position;
                    break;

                case ActorPositionType.Target:
                {
                    TargetActorComponent targetComponent = _ownerActor.GetActorComponent<TargetActorComponent>();
                    ActorBase targetActor = targetComponent != null ? targetComponent.GetEffectiveTargetActor() : null;

                    if (targetActor == null || targetActor._actorRoomId != _ownerActor._actorRoomId)
                        return false;

                    referenceActor = targetActor;
                    targetWorldPosition = targetActor._transform.position;
                    break;
                }

                case ActorPositionType.CachedTarget:
                {
                    TargetActorComponent targetComponent = _ownerActor.GetActorComponent<TargetActorComponent>();
                    if (targetComponent == null || targetComponent.TryGetCachedTargetPosition(out targetWorldPosition) == false)
                        return false;

                    referenceActor = _ownerActor;
                    break;
                }

                case ActorPositionType.Summoner:
                {
                    ActorBase summonActor = GameMaster.Instance._actorManager.GetActorById(_ownerActor._summonActorId);
                    if (summonActor == null || summonActor._actorRoomId != _ownerActor._actorRoomId)
                        return false;

                    referenceActor = summonActor;
                    targetWorldPosition = summonActor._transform.position;
                    break;
                }

                case ActorPositionType.Waypoint:
                {
                    referenceActor = _ownerActor;
                    if (_ownerActor.TryGetWaypointPosition(out targetWorldPosition) == false)
                        return false;

                    break;
                }

                default:
                    DebugUtill.Assert(false, $"알수없는 앤티티 포지션 타입!! [Type: {targetPositionType}]");
                    return false;
            }

            if (useTargetDirection)
            {
                Vector3 direction = referenceActor != null ? referenceActor._direction : _ownerActor._direction;
                if (direction.sqrMagnitude <= 0.0001f)
                    direction = _ownerActor._direction.sqrMagnitude > 0.0001f ? _ownerActor._direction : Vector3.right;

                float sign = direction.x >= 0f ? 1f : -1f;
                targetWorldPosition += new Vector3(offset.x * sign, offset.y, 0f);
            }
            else if (offset != Vector2.zero)
            {
                targetWorldPosition += new Vector3(offset.x, offset.y, 0f);
            }

            return true;
        }

        private void GetPathMoveSpeeds(float overrideMoveSpeed, out float walkSpeed, out float jumpSpeed, out float maxJumpHeight)
        {
            StatusActorComponent statusActorComponent = _ownerActor.GetActorComponent<StatusActorComponent>();
            float baseMoveSpeed = statusActorComponent != null ? statusActorComponent.GetStat(StatusType.MoveSpeed).ToFloat() : 1f;

            if (overrideMoveSpeed > 0f)
            {
                walkSpeed = overrideMoveSpeed;
                jumpSpeed = overrideMoveSpeed;
                maxJumpHeight = 0f;
                return;
            }

            walkSpeed = baseMoveSpeed;
            jumpSpeed = baseMoveSpeed;
            maxJumpHeight = 0f;

            var logicState = GetCurrentLogicState();
            if (logicState != null && logicState._logicType == AILogicType.PathFollow)
            {
                var input = logicState._logicInput as PathFollowInput;
                if (input != null)
                {
                    walkSpeed = GetActionMoveSpeed(input._moveActionHash, baseMoveSpeed);
                    jumpSpeed = GetActionMoveSpeed(input._jumpStartActionHash, baseMoveSpeed);
                    maxJumpHeight = input._maxJumpHeight;
                }
            }

            walkSpeed = Mathf.Max(0.01f, walkSpeed);
            jumpSpeed = Mathf.Max(0.01f, jumpSpeed);
        }

        private float GetActionMoveSpeed(uint actionNameHash, float baseMoveSpeed)
        {
            if (actionNameHash == 0u)
                return baseMoveSpeed;

            CharacterActorComponent characterActorComponent = _ownerActor.GetActorComponent<CharacterActorComponent>();
            ActionData actionData = characterActorComponent != null ? characterActorComponent._characterInfo?._actionData : null;
            if (actionData == null || actionData._actionStates == null)
                return baseMoveSpeed;

            for (int i = 0; i < actionData._actionStates.Length; i++)
            {
                var state = actionData._actionStates[i];
                if (state == null || state._nameHash != actionNameHash)
                    continue;

                if (state._movementInput is FrameMovementInput frameInput && frameInput._mode == FrameMovementMode.AIPath)
                {
                    float speedRate = frameInput._targetSpeedRate.Resolve(_ownerActor);
                    return Mathf.Max(0f, baseMoveSpeed * speedRate);
                }

                break;
            }

            return baseMoveSpeed;
        }

        private void ResetPathFollowState()
        {
            _pathFollowModule.Reset();
        }

        private ActorNavigationType GetNavigationType()
        {
            CharacterActorComponent characterActorComponent = _ownerActor.GetActorComponent<CharacterActorComponent>();
            CharacterInfo characterInfo = characterActorComponent != null ? characterActorComponent._characterInfo : null;
            if (characterInfo == null)
                return ActorNavigationType.Ground;

            return characterInfo._navigationType;
        }

        private void ClearPathSearchState()
        {
            _pathNodes.Clear();
            _airPathPoints.Clear();
        }

        private bool TryFindPathInternal(RoomData roomData, Vector2 fromLocal, Vector2 toLocal)
        {
            ClearPathSearchState();

            switch (NavigationType)
            {
                case ActorNavigationType.Air:
                    return TryFindAirPath(roomData, fromLocal, toLocal);

                case ActorNavigationType.Ground:
                default:
                    return TryFindGroundPath(roomData, fromLocal, toLocal);
            }
        }

        private bool TryFindGroundPath(RoomData roomData, Vector2 fromLocal, Vector2 toLocal)
        {
            int count = NavPathfind.TryFindPathNodesNonAlloc(in roomData._navBakeData, fromLocal, toLocal, _pathNodes);
            return count > 1;
        }

        private bool TryFindAirPath(RoomData roomData, Vector2 fromLocal, Vector2 toLocal)
        {
            WorldMapManager worldMapManager = GameMaster.Instance?._worldMapManager;
            if (worldMapManager == null)
                return false;

            AirNavRuntimeData runtimeData = worldMapManager.GetAirNavRuntimeData(roomData);
            float preferredGroundDistance = GetPreferredAirGroundDistance();
            int count = NavPathfind.TryFindAirPathNonAlloc(in roomData._navBakeData._airNavBakeData, runtimeData, fromLocal, toLocal, preferredGroundDistance, _airPathPoints);
            return count > 1;
        }

        private PathFollowInput GetCurrentPathFollowInput()
        {
            AILogicStateData logicState = GetCurrentLogicState();
            if (logicState == null || logicState._logicType != AILogicType.PathFollow)
                return null;

            return logicState._logicInput as PathFollowInput;
        }

        private float GetPreferredAirGroundDistance()
        {
            PathFollowInput input = GetCurrentPathFollowInput();
            if (input == null)
                return -1f;

            return input._airDistance;
        }

        private Vector2 GetPathFollowTargetOffset()
        {
            PathFollowInput input = GetCurrentPathFollowInput();
            if (input == null)
                return Vector2.zero;

            return input._offset;
        }

        private bool HasValidPathFollowInput(PathFollowInput input)
        {
            if (input == null)
                return false;

            switch (NavigationType)
            {
                case ActorNavigationType.Air:
                    return input._moveActionHash != 0u;

                case ActorNavigationType.Ground:
                default:
                    return input._moveActionHash != 0u && input._jumpStartActionHash != 0u;
            }
        }

        private void EnsurePathMotionBuilt(PathFollowInput input)
        {
            if (_pathSegmentsInner.Count > 0)
                return;

            switch (NavigationType)
            {
                case ActorNavigationType.Air:
                    if (_airPathPoints.Count < 2)
                        return;

                    BuildPathMotion(input);
                    return;

                case ActorNavigationType.Ground:
                default:
                    if (_pathNodes.Count == 0)
                        return;

                    BuildPathMotion(input);
                    return;
            }
        }

        private bool CanKeepCurrentPathSegmentForRebuild()
        {
            if (_pathValid == false || _pathFollowModule.IsActive == false)
                return false;

            if (NavigationType != ActorNavigationType.Ground)
                return false;

            return true;
        }

        private void SyncLogicControlOverride()
        {
            if (_ownerActor == null)
            {
                _hasLogicControlOverride = false;
                return;
            }

            if (_aiLogicRunning)
            {
                if (_hasLogicControlOverride == false)
                {
                    _ownerActor.PushControlOverride(ActorControlType.AI, ActorControlOverridePriority.AILogic);
                    _hasLogicControlOverride = true;
                }

                return;
            }

            ReleaseLogicControlOverride();
        }

        private void ReleaseLogicControlOverride()
        {
            if (_hasLogicControlOverride == false || _ownerActor == null)
                return;

            _ownerActor.PopControlOverride(ActorControlOverridePriority.AILogic);
            _hasLogicControlOverride = false;
        }

    }
}
