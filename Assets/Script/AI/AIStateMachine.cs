using System;
using System.Collections.Generic;
using UnityEngine;

namespace GameFramework
{
    public enum AISignalType
    {
        EnterState,
        ExitState,
        Update,
        Frame,
    }

    public enum AITargetSearchMode
    {
        Always,
        OnUpdate,
        Never,
    }

    public enum AILogicType
    {
        Basic,
        PathFollow,
    }

    [Serializable]
    public abstract class AILogicStateInputBase
    {
        public abstract AILogicType GetLogicType();
    }

    [Serializable]
    public class PathFollowInput : AILogicStateInputBase
    {
        public override AILogicType GetLogicType() => AILogicType.PathFollow;

        [LoadStringToHash("MoveStartAction")] public uint _moveStartActionHash = 0u;
        [LoadStringToHash("MoveAction")] public uint _moveActionHash = 0u;
        [LoadStringToHash("MoveStopAction")] public uint _moveStopActionHash = 0u;
        [LoadStringToHash("JumpStartAction")] public uint _jumpStartActionHash = 0u;
        [LoadStringToHash("JumpFallAction")] public uint _jumpFallActionHash = 0u;
        [LoadStringToHash("LandingAction")] public uint _landingActionHash = 0u;

        public float _maxJumpHeight = 0f;
        public float _airDistance = -1f;
        public Vector2 _offset = Vector2.zero;
        public bool _loop = false;
    }

    [Serializable]
    public class AISignalData
    {
        public AISignalType _signalType = AISignalType.EnterState;

        public ActorBranchInfo[] _branches = null;
        [SerializeReference] public GameEventDataBase[] _gameEvents = null;
    }

    [Serializable]
    public class AICustomSignalData
    {
        [LoadStringToHash("Name")] public uint _nameHash = 0u;
        public bool _consume = false;

        public ActorBranchInfo[] _branches = null;
        [SerializeReference] public GameEventDataBase[] _gameEvents = null;
    }

    [Serializable]
    public class AIStateData
    {
        public string _name;
        public float _updateInterval;
        public AILogicData _aiLogic;

        public CustomValueData[] _logicCustomValueOverrides;

        public AISignalData[] _aiSignalData;
        public AICustomSignalData[] _aiCustomSignalData;
    }

    [Serializable]
    public class AILogicStateData
    {
        public string _name;
        public float _updateInterval;
        public bool _isInteraction = false;

        public AILogicType _logicType = AILogicType.Basic;
        [SerializeReference] public AILogicStateInputBase _logicInput = null;

        public AITargetSearchMode _targetSearchMode = AITargetSearchMode.OnUpdate;
        public TargetAcquireMode _targetAcquireMode = TargetAcquireMode.Normal;
        public TargetType _targetType = TargetType.Enemy;
        [LoadStringToHash("TargetTag")] public uint _targetTagHash = 0;
        [LoadStringToHash("TargetInteraction")] public uint _targetInteractionKeyHash = 0;
        public CustomVector2 _targetSearchRange;
        public CustomVector2 _targetSearchPivot = new CustomVector2(0.5f, 0.5f);
        public CustomVector2 _offset;

        public AISignalData[] _logicSignalData;
        public AICustomSignalData[] _aiCustomSignalData;
    }

    public class AILogicStateMachine
    {
        public bool _isFinished { get; private set; } = false;
        public int _currentStateIndex { get; private set; } = -1;
        public int _prevStateIndex { get; private set; } = -1;
        public float _stateElapsedTime { get; private set; } = 0f;

        private AILogicData _logicData = null;
        private float _updateTimer = 0f;
        private bool _logicStateChanged = false;
        private AILogicType _prevLogicType = AILogicType.Basic;
        private AILogicType _currentLogicType = AILogicType.Basic;

        public void Initialize()
        {
            _logicData = null;
            _currentStateIndex = -1;
            _prevStateIndex = -1;
            _isFinished = false;
            _updateTimer = 0f;
            _stateElapsedTime = 0f;
            _logicStateChanged = false;
            _prevLogicType = AILogicType.Basic;
            _currentLogicType = AILogicType.Basic;
        }

        public void SetLogicData(AILogicData logicData, ActorBase actor, CustomValueData[] overrides = null)
        {
            AILogicStateData previousState = GetCurrentState();
            _logicData = logicData;
            _prevStateIndex = -1;
            _isFinished = false;
            _updateTimer = 0f;
            _stateElapsedTime = 0f;

            if (_logicData != null && _logicData._logicStates != null && _logicData._logicStates.Length > 0)
            {
                actor.InitializeCustomValues(EventExecutionSource.AILogic, _logicData._logicValues);

                if (overrides != null)
                {
                    for (int i = 0; i < overrides.Length; i++)
                    {
                        if (overrides[i]._nameHash == 0u)
                            continue;
						Stat overrideValue = overrides[i].ResolveValue(actor, EventExecutionSource.AILogic);
						actor.SetCustomValue(EventExecutionSource.AILogic, overrides[i]._nameHash, overrideValue);
                    }
                }

                _currentStateIndex = _logicData._defaultStateIndex;
                AILogicStateData currentState = GetCurrentState();

                if(currentState != null)
                {
                    _prevLogicType = _currentLogicType;
                    _currentLogicType = currentState._logicType;
                    _logicStateChanged = true;
                    HandleInteractionTargetState(previousState, currentState, actor);
                    ProcessSignal(AISignalType.EnterState, currentState, actor);
                }
            }
            else
            {
                _currentStateIndex = -1;
                _isFinished = true;
                HandleInteractionTargetState(previousState, null, actor);
            }
        }

        public bool ConsumeLogicStateChanged(out bool prevWasPathFollow, out bool currentIsPathFollow)
        {
            if (_logicStateChanged)
            {
                prevWasPathFollow = _prevLogicType == AILogicType.PathFollow;
                currentIsPathFollow = _currentLogicType == AILogicType.PathFollow;
                _logicStateChanged = false;
                return true;
            }

            prevWasPathFollow = false;
            currentIsPathFollow = false;
            return false;
        }

        public void Finish()
        {
            _isFinished = true;
        }

        public bool IsValidState()
        {
            return _logicData != null && 
                   _logicData._logicStates != null && 
                   _logicData._logicStates.Length > 0 && 
                   _currentStateIndex >= 0 && 
                   _currentStateIndex < _logicData._logicStates.Length;
        }

        public AILogicStateData GetCurrentState()
        {
            if (!IsValidState())
                return null;

            return _logicData._logicStates[_currentStateIndex];
        }

        public void OnFrame(ActorBase actor)
        {
            if (_isFinished || !IsValidState())
                return;

            if (ProcessGlobalSignal(AISignalType.Frame, actor))
                return;

            AILogicStateData currentState = GetCurrentState();
            ProcessSignal(AISignalType.Frame, currentState, actor);
        }

        public bool OnUpdate(ActorBase actor, float deltaTime)
        {
            if (_isFinished || !IsValidState())
            {
                TargetActorComponent target = actor.GetActorComponent<TargetActorComponent>();
                target.ApplyRequestedTarget();
                return false;
            }

            _stateElapsedTime += deltaTime;

            AILogicStateData currentState = GetCurrentState();

            if (currentState != null && currentState._logicType == AILogicType.PathFollow)
            {
                actor.GetActorComponent<AIActorComponent>()?.UpdatePathFollow(currentState, deltaTime);
            }

            Vector2 resolvedOffset = currentState._offset.Resolve(actor, EventExecutionSource.AILogic);
            Vector2 resolvedSearchRange = currentState._targetSearchRange.Resolve(actor, EventExecutionSource.AILogic);
            Vector2 resolvedPivot = currentState._targetSearchPivot.Resolve(actor, EventExecutionSource.AILogic);

            // pivot (0,0.5) = 전방 탐색, (0.5,0.5) = 중심, (1,0.5) = 후방 탐색
            Vector2 pivotOffset = new Vector2(
                resolvedSearchRange.x * (resolvedPivot.x - 0.5f),
                resolvedSearchRange.y * (resolvedPivot.y - 0.5f)
            );
            Vector2 totalOffset = pivotOffset + resolvedOffset;

                CharacterActorComponent characterComponent = actor.GetActorComponent<CharacterActorComponent>();
                float xoffset = characterComponent != null && characterComponent._flipState ? totalOffset.x * -1f : totalOffset.x;
                Vector3 localSearchOffset = new Vector3(xoffset, totalOffset.y, 0f);
                Vector3 targetOffset = actor._transform.rotation * localSearchOffset;
                float searchRotationDeg = actor._transform.eulerAngles.z;

                GizmoHelper.Instance.DrawRectangle(actor._transform.position + targetOffset, resolvedSearchRange, Color.blue, searchRotationDeg, 0.0f);

            if (currentState._targetSearchMode == AITargetSearchMode.Always)
            {
                TargetActorComponent target = actor.GetActorComponent<TargetActorComponent>();
                target.TargetSearch(
                    currentState._targetType,
                    actor._transform.position + targetOffset,
                    resolvedSearchRange,
                    currentState._targetTagHash,
                    currentState._targetAcquireMode,
                    currentState._targetInteractionKeyHash,
                    searchRotationDeg);
            }

            if (currentState._updateInterval > 0f)
            {
                _updateTimer += deltaTime;
                if (_updateTimer < currentState._updateInterval)
                    return false;

                _updateTimer -= currentState._updateInterval;
            }

            if (currentState._targetSearchMode == AITargetSearchMode.OnUpdate)
            {
                TargetActorComponent target = actor.GetActorComponent<TargetActorComponent>();
                target.TargetSearch(
                    currentState._targetType,
                    actor._transform.position + targetOffset,
                    resolvedSearchRange,
                    currentState._targetTagHash,
                    currentState._targetAcquireMode,
                    currentState._targetInteractionKeyHash,
                    searchRotationDeg);
            }

            return ProcessSignal(AISignalType.Update, currentState, actor);
        }

        public bool TryChangeState(string stateName, ActorBase actor)
        {
            if (_logicData == null || _logicData._logicStates == null)
                return false;

            for (int i = 0; i < _logicData._logicStates.Length; i++)
            {
                if (_logicData._logicStates[i]._name != stateName)
                    continue;

                ChangeState(i, actor);
                return true;
            }

            return false;
        }

        private void ChangeState(int newStateIndex, ActorBase actor)
        {
            AILogicStateData previousState = GetCurrentState();
            if (IsValidState())
            {
                AILogicStateData currentState = GetCurrentState();
                ProcessSignal(AISignalType.ExitState, currentState, actor);
            }

            _prevStateIndex = _currentStateIndex;
            _currentStateIndex = newStateIndex;
            _updateTimer = 0f;
            _stateElapsedTime = 0f;

            if (IsValidState())
            {
                AILogicStateData newState = GetCurrentState();
                if (newState != null)
                {
                    _prevLogicType = _currentLogicType;
                    _currentLogicType = newState._logicType;
                    _logicStateChanged = true;
                }
                HandleInteractionTargetState(previousState, newState, actor);
                ProcessSignal(AISignalType.EnterState, newState, actor);
            }
            else
            {
                HandleInteractionTargetState(previousState, null, actor);
            }
        }

        private static void HandleInteractionTargetState(AILogicStateData previousState, AILogicStateData nextState, ActorBase actor)
        {
            bool wasInteraction = previousState != null && previousState._isInteraction;
            bool isInteraction = nextState != null && nextState._isInteraction;
            if (wasInteraction && !isInteraction)
                actor?.GetActorComponent<TargetActorComponent>()?.ClearInteractionTarget();

            bool logicFinished = nextState == null;
            if (logicFinished)
                actor?.GetActorComponent<TargetActorComponent>()?.ReleaseReservedTarget();
        }

        private bool ProcessSignal(AISignalType signalType, AILogicStateData stateData, ActorBase actor)
        {
            if (stateData == null)
                return false;

            return ProcessSignalData(stateData._logicSignalData, signalType, actor);
        }

        private bool ProcessGlobalSignal(AISignalType signalType, ActorBase actor)
        {
            if (_logicData == null)
                return false;

            return ProcessSignalData(_logicData._globalSignalData, signalType, actor);
        }

        private bool ProcessSignalData(AISignalData[] signalDataArray, AISignalType signalType, ActorBase actor)
        {
            if (signalDataArray == null)
                return false;

            bool stateChanged = false;

            foreach (var signalData in signalDataArray)
            {
                if (signalData._signalType != signalType)
                    continue;

                if (signalData._gameEvents != null)
                {
                    foreach (var gameEvent in signalData._gameEvents)
                    {
                        EventExecutionDesc executionDesc = new EventExecutionDesc(EventExecutionSource.AILogic, false);
                        gameEvent?.ExecuteEvent(actor, in executionDesc);
                    }
                }

                if (signalData._branches != null)
                {
                    foreach (var branch in signalData._branches)
                    {
                        if (!ActorConditionProcessor.CheckConditionGroups(branch._conditionGroups, actor, EventExecutionSource.AILogic))
                            continue;

                        if (TryChangeState(branch._branchName, actor))
                        {
                            stateChanged = true;
                            break;
                        }
                    }
                }

                if (stateChanged)
                    break;
            }

            return stateChanged;
        }

        public bool ProcessCustomSignal(uint signalHash, ActorBase actor)
        {
            if (_isFinished || !IsValidState() || signalHash == 0u)
                return false;

            AILogicStateData currentState = GetCurrentState();
            if (currentState._aiCustomSignalData == null)
                return false;

            foreach (var customSignal in currentState._aiCustomSignalData)
            {
                if (customSignal._nameHash != signalHash)
                    continue;

                if (customSignal._gameEvents != null)
                {
                    foreach (var gameEvent in customSignal._gameEvents)
                    {
                        EventExecutionDesc executionDesc = new EventExecutionDesc(EventExecutionSource.AILogic, false);
                        gameEvent?.ExecuteEvent(actor, in executionDesc);
                    }
                }

                if (customSignal._branches != null)
                {
                    foreach (var branch in customSignal._branches)
                    {
                        if (!ActorConditionProcessor.CheckConditionGroups(branch._conditionGroups, actor, EventExecutionSource.AILogic))
                            continue;

                        TryChangeState(branch._branchName, actor);
                        break;
                    }
                }

                return customSignal._consume;
            }

            return false;
        }
    }

    public class AIStateMachine
    {
        public int _currentStateIndex { get; private set; } = -1;
        public int _prevStateIndex { get; private set; } = -1;
        public float _stateElapsedTime { get; private set; } = 0f;

        public bool _aiLogicFinished { get { return _logicStateMachine._isFinished; } }
        public float _logicStateElapsedTime { get { return _logicStateMachine._stateElapsedTime; } }

        private AIData _aiData = null;
        private AILogicStateMachine _logicStateMachine = new AILogicStateMachine();
        
        private float _updateTimer = 0f;

        public void Initialize()
        {
            _aiData = null;
            _currentStateIndex = -1;
            _prevStateIndex = -1;
            _updateTimer = 0f;
            _stateElapsedTime = 0f;
            _logicStateMachine.Initialize();
        }

        public void SetAIData(AIData aiData, ActorBase actor)
        {
            _aiData = aiData;
            _prevStateIndex = -1;
            _updateTimer = 0f;
            _stateElapsedTime = 0f;

            if (_aiData != null && _aiData._aiStates != null && _aiData._aiStates.Length > 0)
            {
                _currentStateIndex = _aiData._defaultStateIndex;
                
                AIStateData currentState = GetCurrentState();
                if (currentState != null)
                {
                    ProcessSignal(AISignalType.EnterState, currentState, actor);
                    _logicStateMachine.SetLogicData(currentState._aiLogic, actor, currentState._logicCustomValueOverrides);
                }
            }
            else
            {
                _currentStateIndex = -1;
                _logicStateMachine.Initialize();
            }
        }

        public bool IsValidState()
        {
            return _aiData != null && 
                   _aiData._aiStates != null && 
                   _aiData._aiStates.Length > 0 && 
                   _currentStateIndex >= 0 && 
                   _currentStateIndex < _aiData._aiStates.Length;
        }

        public AIStateData GetCurrentState()
        {
            if (!IsValidState())
                return null;

            return _aiData._aiStates[_currentStateIndex];
        }

        public AILogicStateData GetCurrentLogicState()
        {
            return _logicStateMachine.GetCurrentState();
        }

        public bool ConsumeLogicStateChanged(out bool prevWasPathFollow, out bool currentIsPathFollow)
        {
            return _logicStateMachine.ConsumeLogicStateChanged(out prevWasPathFollow, out currentIsPathFollow);
        }

        public bool IsLogicFinished()
        {
            return _logicStateMachine._isFinished;
        }

        public void FinishLogic()
        {
            _logicStateMachine.Finish();
        }

        public void OnFrame(ActorBase actor)
        {
            if (ProcessGlobalSignal(AISignalType.Frame, actor))
                return;

            if (!_logicStateMachine._isFinished)
                _logicStateMachine.OnFrame(actor);

            if (!IsValidState())
                return;

            AIStateData currentState = GetCurrentState();

            ProcessSignal(AISignalType.Frame, currentState, actor);
        }

        public bool OnUpdate(ActorBase actor, float deltaTime)
        {
            if (!IsValidState())
                return false;

            if (!_logicStateMachine._isFinished)
                _logicStateMachine.OnUpdate(actor, deltaTime);

            bool stateChanged = false;

            _stateElapsedTime += deltaTime;

            AIStateData currentState = GetCurrentState();

            bool shouldUpdateState = true;
            if (currentState._updateInterval > 0f)
            {
                _updateTimer += deltaTime;
                if (_updateTimer < currentState._updateInterval)
                {
                    shouldUpdateState = false;
                }
                else
                {
                    _updateTimer -= currentState._updateInterval;
                }
            }

            if (shouldUpdateState)
            {
                stateChanged = ProcessSignal(AISignalType.Update, currentState, actor);
            }

            return stateChanged;
        }

        public bool TryChangeState(string stateName, ActorBase actor)
        {
            if (_aiData == null || _aiData._aiStates == null)
                return false;

            for (int i = 0; i < _aiData._aiStates.Length; i++)
            {
                if (_aiData._aiStates[i]._name != stateName)
                    continue;

                ChangeState(i, actor);
                return true;
            }

            return false;
        }

        private void ChangeState(int newStateIndex, ActorBase actor)
        {
            if (IsValidState())
            {
                AIStateData currentState = GetCurrentState();
                ProcessSignal(AISignalType.ExitState, currentState, actor);
            }

            _prevStateIndex = _currentStateIndex;
            _currentStateIndex = newStateIndex;
            _updateTimer = 0f;
            _stateElapsedTime = 0f;

            AIStateData newState = GetCurrentState();
            if (newState != null)
            {
                ProcessSignal(AISignalType.EnterState, newState, actor);
                _logicStateMachine.SetLogicData(newState._aiLogic, actor, newState._logicCustomValueOverrides);
            }
        }

        private bool ProcessSignal(AISignalType signalType, AIStateData stateData, ActorBase actor)
        {
            if (stateData == null)
                return false;

            return ProcessSignalData(stateData._aiSignalData, signalType, actor);
        }

        private bool ProcessGlobalSignal(AISignalType signalType, ActorBase actor)
        {
            if (_aiData == null)
                return false;

            return ProcessSignalData(_aiData._globalSignalData, signalType, actor);
        }

        private bool ProcessSignalData(AISignalData[] signalDataArray, AISignalType signalType, ActorBase actor)
        {
            if (signalDataArray == null)
                return false;

            bool stateChanged = false;

            foreach (var signalData in signalDataArray)
            {
                if (signalData._signalType != signalType)
                    continue;

                if (signalData._gameEvents != null)
                {
                    foreach (var gameEvent in signalData._gameEvents)
                    {
                        EventExecutionDesc executionDesc = new EventExecutionDesc(EventExecutionSource.AI, false);
                        gameEvent?.ExecuteEvent(actor, in executionDesc);
                    }
                }

                if (signalData._branches != null)
                {
                    foreach (var branch in signalData._branches)
                    {
                        if (!ActorConditionProcessor.CheckConditionGroups(branch._conditionGroups, actor, EventExecutionSource.AI))
                            continue;

                        if (TryChangeState(branch._branchName, actor))
                        {
                            stateChanged = true;
                            break;
                        }
                    }
                }

                if (stateChanged)
                    break;
            }

            return stateChanged;
        }

        public void SendCustomSignal(uint signalHash, ActorBase actor)
        {
            if (!IsValidState() || signalHash == 0u)
                return;

            bool consumed = ProcessCustomSignalInState(signalHash, actor);

            if (!consumed && !_logicStateMachine._isFinished)
            {
                _logicStateMachine.ProcessCustomSignal(signalHash, actor);
            }
        }

        private bool ProcessCustomSignalInState(uint signalHash, ActorBase actor)
        {
            AIStateData currentState = GetCurrentState();
            if (currentState?._aiCustomSignalData == null || signalHash == 0u)
                return false;

            foreach (var customSignal in currentState._aiCustomSignalData)
            {
                if (customSignal._nameHash != signalHash)
                    continue;

                if (customSignal._gameEvents != null)
                {
                    foreach (var gameEvent in customSignal._gameEvents)
                    {
                        EventExecutionDesc executionDesc = new EventExecutionDesc(EventExecutionSource.AI, false);
                        gameEvent?.ExecuteEvent(actor, in executionDesc);
                    }
                }

                if (customSignal._branches != null)
                {
                    foreach (var branch in customSignal._branches)
                    {
                        if (!ActorConditionProcessor.CheckConditionGroups(branch._conditionGroups, actor, EventExecutionSource.AI))
                            continue;

                        TryChangeState(branch._branchName, actor);
                        break;
                    }
                }

                return customSignal._consume;
            }

            return false;
        }
    }
}
