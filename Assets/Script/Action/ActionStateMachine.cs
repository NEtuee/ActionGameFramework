using UnityEngine;
using System;
using System.Collections.Generic;

namespace GameFramework
{

    [Serializable]
    public class ActionGameEventData
    {
        [SerializeReference] public GameEventDataBase _gameEventData;
        public float _eventTriggerFrame = 0f;
        public float _eventEndFrame = 0f;

        public bool _useTriggerTime = false;
    }

    [Serializable]
    public abstract class ActionAnimationFrameRangeData
    {
        public float _startFrame = 0f;
        public float _endFrame = 0f;
        public bool _useTime = false;

        public bool ContainsSample(float sampleValue)
        {
            if (_useTime == false)
                return sampleValue >= _startFrame && sampleValue < GetFrameEndExclusive();

            return sampleValue >= _startFrame && sampleValue <= GetTimeEndInclusive();
        }

        public bool OverlapsRange(float rangeStart, float rangeEnd)
        {
            if (rangeEnd < rangeStart)
            {
                float temp = rangeStart;
                rangeStart = rangeEnd;
                rangeEnd = temp;
            }

            if (_useTime == false)
                return rangeStart < GetFrameEndExclusive() && rangeEnd >= _startFrame;

            return rangeStart <= GetTimeEndInclusive() && rangeEnd >= _startFrame;
        }

        private float GetFrameEndExclusive()
        {
            float endFrame = _endFrame < _startFrame ? _startFrame : _endFrame;
            return endFrame + 1f;
        }

        private float GetTimeEndInclusive()
        {
            return _endFrame < _startFrame ? _startFrame : _endFrame;
        }
    }

    [Serializable]
    public class ActionAnimationFrameTagData : ActionAnimationFrameRangeData
    {
        public uint _nameHash = 0u;
    }

    [Serializable]
    public class ActionAnimationSpeedData : ActionAnimationFrameRangeData
    {
        public float _speed = 1f;
    }

    [Serializable]
    public class ActionAnimationMoveSpeedData : ActionAnimationFrameRangeData
    {
        public float _speedRate = 1f;
    }

    [Serializable]
    public class ActionAnimationInfo
    {
        public ActionAnimationFrameTagData[] _frameTags = null;
        public ActionAnimationSpeedData[] _animationSpeeds = null;
        public ActionAnimationMoveSpeedData[] _moveSpeeds = null;
    }

    [Serializable]
    public class ActionStateData
    {
#if UNITY_EDITOR
        public string _name = "New State";
#endif
        public uint _nameHash = 0u;
        public string[] _animationNames = new string[1] { "" };
        public ActionAnimationInfo[] _animations = null;

        public float _actionTime = 0f;
        public float _animationSpeed = 1f;
        public float _directionOffsetAngle = 0f;
        public bool _directionUpdateOnce = false;
        public bool _flipTypeUpdateOnce = false;
        public bool _isActionSelection = false;
        public bool _actionFlow = false;
        public bool _ignoreCollision = false;
        public bool _ignoreCharacterCollision = false;
        public bool _ignoreCeil = false;
        public bool _freezePosition = false;
        public float _cooltime = 0f;

        public ActorMovementType _movementType = ActorMovementType.None;
        public ActorDirectionType _directionType = ActorDirectionType.None;
        public ActorFlipType _flipType = ActorFlipType.False;

        public int[] _branchIndices = null;
        public ActionGameEventData[] _gameEvents = null;
        [SerializeReference] public MovementInputBase _movementInput = null;

        public int CollectAnimationFrameTags(int animationIndex, float sampleFrame, float sampleTime,
            List<ActionAnimationFrameTagData> results)
        {
            if (results == null || _animations == null)
                return 0;

            ActionAnimationFrameTagData[] frameTags = GetAnimationFrameTags(animationIndex);
            if (frameTags == null)
                return 0;

            int addedCount = 0;
            foreach (ActionAnimationFrameTagData frameTag in frameTags)
            {
                if (frameTag == null)
                    continue;

                float sampleValue = frameTag._useTime ? sampleTime : sampleFrame;
                if (frameTag.ContainsSample(sampleValue) == false)
                    continue;

                results.Add(frameTag);
                addedCount++;
            }

            return addedCount;
        }

        public bool HasAnimationFrameTag(int animationIndex, uint tagNameHash, float sampleFrame, float sampleTime)
        {
            if (tagNameHash == 0u)
                return false;

            ActionAnimationFrameTagData[] frameTags = GetAnimationFrameTags(animationIndex);
            if (frameTags == null)
                return false;

            foreach (ActionAnimationFrameTagData frameTag in frameTags)
            {
                if (frameTag == null || frameTag._nameHash != tagNameHash)
                    continue;

                float sampleValue = frameTag._useTime ? sampleTime : sampleFrame;
                if (frameTag.ContainsSample(sampleValue))
                    return true;
            }

            return false;
        }

        public bool HasAnimationFrameTagInRange(int animationIndex, uint tagNameHash,
            float frameRangeStart, float frameRangeEnd, float timeRangeStart, float timeRangeEnd)
        {
            if (tagNameHash == 0u)
                return false;

            ActionAnimationFrameTagData[] frameTags = GetAnimationFrameTags(animationIndex);
            if (frameTags == null)
                return false;

            foreach (ActionAnimationFrameTagData frameTag in frameTags)
            {
                if (frameTag == null || frameTag._nameHash != tagNameHash)
                    continue;

                float rangeStart = frameTag._useTime ? timeRangeStart : frameRangeStart;
                float rangeEnd = frameTag._useTime ? timeRangeEnd : frameRangeEnd;
                if (frameTag.OverlapsRange(rangeStart, rangeEnd))
                    return true;
            }

            return false;
        }

        public float ResolveAnimationSpeed(int animationIndex, float sampleFrame, float sampleTime)
        {
            float resolvedSpeed = Mathf.Max(0.01f, _animationSpeed);

            ActionAnimationSpeedData[] animationSpeeds = GetAnimationSpeeds(animationIndex);
            if (animationSpeeds == null)
                return resolvedSpeed;

            foreach (ActionAnimationSpeedData animationSpeed in animationSpeeds)
            {
                if (animationSpeed == null)
                    continue;

                float sampleValue = animationSpeed._useTime ? sampleTime : sampleFrame;
                if (animationSpeed.ContainsSample(sampleValue) == false)
                    continue;

                resolvedSpeed = Mathf.Max(0.01f, animationSpeed._speed);
            }

            return resolvedSpeed;
        }

        public float ResolveMoveSpeedRate(int animationIndex, float sampleFrame, float sampleTime)
        {
            float resolvedSpeedRate = 1f;

            ActionAnimationMoveSpeedData[] moveSpeeds = GetAnimationMoveSpeeds(animationIndex);
            if (moveSpeeds == null)
                return resolvedSpeedRate;

            foreach (ActionAnimationMoveSpeedData moveSpeed in moveSpeeds)
            {
                if (moveSpeed == null)
                    continue;

                float sampleValue = moveSpeed._useTime ? sampleTime : sampleFrame;
                if (moveSpeed.ContainsSample(sampleValue) == false)
                    continue;

                resolvedSpeedRate = Mathf.Max(0f, moveSpeed._speedRate);
            }

            return resolvedSpeedRate;
        }

        private ActionAnimationFrameTagData[] GetAnimationFrameTags(int animationIndex)
        {
            ActionAnimationInfo animationInfo = GetAnimationInfo(animationIndex);
            if (animationInfo == null || animationInfo._frameTags == null || animationInfo._frameTags.Length == 0)
                return null;

            return animationInfo._frameTags;
        }

        private ActionAnimationSpeedData[] GetAnimationSpeeds(int animationIndex)
        {
            ActionAnimationInfo animationInfo = GetAnimationInfo(animationIndex);
            if (animationInfo == null || animationInfo._animationSpeeds == null || animationInfo._animationSpeeds.Length == 0)
                return null;

            return animationInfo._animationSpeeds;
        }

        public ActionAnimationMoveSpeedData[] GetAnimationMoveSpeeds(int animationIndex)
        {
            ActionAnimationInfo animationInfo = GetAnimationInfo(animationIndex);
            if (animationInfo == null || animationInfo._moveSpeeds == null || animationInfo._moveSpeeds.Length == 0)
                return null;

            return animationInfo._moveSpeeds;
        }

        private ActionAnimationInfo GetAnimationInfo(int animationIndex)
        {
            if (_animations == null)
                return null;

            if (animationIndex < 0 || animationIndex >= _animations.Length)
                return null;

            return _animations[animationIndex];
        }
    }

    public class ActionStateMachine
    {
        public bool _isSameActionPrev
        {
            get
            {
                ActionStateData currentState = GetCurrentState();
                ActionStateData prevState = GetPrevState();
                return currentState != null && ReferenceEquals(currentState, prevState);
            }
        }
        public float _actionElapsedTime { get; private set; } = 0f;
        public bool _keepAnimationRateOnStateEnter { get; private set; } = false;
        public float _animationBlendTimeOnStateEnter { get; private set; } = 0f;
        public float _animationBlendFrameOnStateEnter { get; private set; } = 0f;
        public ActionData _currentActionData => _actionData;
        public bool IsDummyStateActive => _isDummyStateActive;

        private ActionData _actionData = null;
        private readonly ActionStateData _dummyStateInner = new ActionStateData();
        private ActionStateData _dummyPrevStateInner = null;
        private bool _isDummyStateActive = false;
        private int _currentStateIndex = -1;
        private int _prevStateIndex = -1;

        public int _nextStateIndex{get; private set;} = -1;


        public ActionStateMachine()
        {
        }

        public void Initialize()
        {
            _actionData = null;
            _dummyPrevStateInner = null;
            _isDummyStateActive = false;
            _currentStateIndex = -1;
            _prevStateIndex = -1;
            _actionElapsedTime = 0f;
            _keepAnimationRateOnStateEnter = false;
            _animationBlendTimeOnStateEnter = 0f;
            _animationBlendFrameOnStateEnter = 0f;
        }

        public void SetActionData(ActionData actionData)
        {
            _actionData = actionData;
            _dummyPrevStateInner = null;
            _isDummyStateActive = false;
            _prevStateIndex = -1;
            _currentStateIndex = _actionData._defaultStateIndex;
            _nextStateIndex = -1;
            _actionElapsedTime = 0f;
            _keepAnimationRateOnStateEnter = false;
            _animationBlendTimeOnStateEnter = 0f;
            _animationBlendFrameOnStateEnter = 0f;
        }

        public ActionStateData PrepareDummyState()
        {
            return _dummyStateInner;
        }

        public void ActivateDummyState()
        {
            _dummyPrevStateInner = GetCurrentState();
            _isDummyStateActive = true;
            _nextStateIndex = -1;
            _actionElapsedTime = 0f;
            _keepAnimationRateOnStateEnter = false;
            _animationBlendTimeOnStateEnter = 0f;
            _animationBlendFrameOnStateEnter = 0f;
        }

        public void ClearDummyState()
        {
            _dummyPrevStateInner = null;
            _isDummyStateActive = false;
            _prevStateIndex = -1;
            _nextStateIndex = -1;
            _keepAnimationRateOnStateEnter = false;
            _animationBlendTimeOnStateEnter = 0f;
            _animationBlendFrameOnStateEnter = 0f;
        }

        public bool UpdateStateChange(float deltaTime, ActorBase actor)
        {
            _actionElapsedTime += deltaTime;

            if (_isDummyStateActive)
                return false;

            if(_nextStateIndex >= 0)
            {
                ChangeActionState(_nextStateIndex, false, 0f, 0f);
                ClearBufferedButtonTriggers(actor);
                if (ResolveActionSelection(actor))
                    return true;
                return true;
            }

            ActionStateData currentState = GetCurrentState();
            if (TryEvaluateBranches(currentState, actor, out int targetIndex, out bool keepAnimRate, out float blendTime, out float blendFrame))
            {
                ChangeActionState(targetIndex, keepAnimRate, blendTime, blendFrame);
                ClearBufferedButtonTriggers(actor);
                ResolveActionSelection(actor);
                return true;
            }

            return false;
        }

        public void RequestActionChange(uint actionNameHash)
        {
            if (_isDummyStateActive)
                return;

            if (_actionData == null || _actionData._actionStates == null || _actionData._actionStates.Length == 0)
                return;
            if (actionNameHash == 0u)
                return;

            for (int i = 0; i < _actionData._actionStates.Length; i++)
            {
                if (_actionData._actionStates[i]._nameHash != actionNameHash)
                    continue;

                _nextStateIndex = i;
                return;
            }

            DebugUtill.Assert(false, "요청한 Action 상태를 찾을 수 없습니다. [ActionData: {0}] [Hash: {1}]",
                _actionData._name, MathEx.HashToString(actionNameHash));
        }

        public bool FinalizeActionChangeRequest(ActorBase actor = null)
        {
            if (_isDummyStateActive)
                return false;

            if (_nextStateIndex >= 0)
            {
                ChangeActionState(_nextStateIndex, false, 0f, 0f);
                ClearBufferedButtonTriggers(actor);
                if (actor != null)
                    ResolveActionSelection(actor);
                return true;
            }

            return false;
        }

        private void ChangeActionState(int stateIndex, bool keepAnimationRateOnStateEnter, float blendTimeOnStateEnter, float blendFrameOnStateEnter)
        {
            _prevStateIndex = _currentStateIndex;
            _currentStateIndex = stateIndex;
            _nextStateIndex = -1;
            _keepAnimationRateOnStateEnter = keepAnimationRateOnStateEnter;
            _animationBlendTimeOnStateEnter = Mathf.Max(0f, blendTimeOnStateEnter);
            _animationBlendFrameOnStateEnter = Mathf.Max(0f, blendFrameOnStateEnter);

            if(_isSameActionPrev == false)
                _actionElapsedTime = 0f;
        }

        private void ClearBufferedButtonTriggers(ActorBase actor)
        {
            InputActorComponent inputActorComponent = actor?.GetActorComponent<InputActorComponent>();
            inputActorComponent?.ClearBufferedButtonTriggers();
        }

        private bool TryEvaluateBranches(ActionStateData state, ActorBase actor, out int targetIndex, out bool keepAnimRate, out float blendTime, out float blendFrame)
        {
            targetIndex = -1;
            keepAnimRate = false;
            blendTime = 0f;
            blendFrame = 0f;

            ActorBranchInfo[] branches = _actionData?._branches;
            if (state == null || branches == null || branches.Length == 0 || state._branchIndices == null || state._branchIndices.Length == 0)
                return false;

            foreach (int branchIndex in state._branchIndices)
            {
                if (branchIndex < 0 || branchIndex >= branches.Length)
                    continue;

                ActorBranchInfo branch = branches[branchIndex];
                if (ActorConditionProcessor.CheckConditionGroups(branch._conditionGroups, actor, EventExecutionSource.Action) == false)
                    continue;

                if (branch._branchNameHash == 0u)
                    continue;

                for (int i = 0; i < _actionData._actionStates.Length; i++)
                {
                    if (_actionData._actionStates[i]._nameHash != branch._branchNameHash)
                        continue;

                    targetIndex = i;
                    keepAnimRate = branch._keepAnimationRate;
                    blendTime = branch._blendTime;
                    blendFrame = branch._blendFrame;
                    return true;
                }
            }

            return false;
        }

        public bool IsActionFlowContinuing(ActorBase actor)
        {
            if (IsValidAction() == false)
                return false;

            ActionStateData currentState = GetCurrentState();
            return currentState != null && currentState._actionFlow;
        }

        private bool ResolveActionSelection(ActorBase actor)
        {
            const int kMaxResolutionDepth = 8;
            for (int depth = 0; depth < kMaxResolutionDepth; depth++)
            {
                ActionStateData currentState = GetCurrentState();
                if (currentState == null || currentState._isActionSelection == false)
                    return true;

                if (TryEvaluateBranches(currentState, actor, out int targetIndex, out bool keepAnimRate, out float blendTime, out float blendFrame))
                {
                    ChangeActionState(targetIndex, keepAnimRate, blendTime, blendFrame);
                }
                else
                {
                    DebugUtill.Assert(false, "ActionSelection 상태에서 분기할 대상을 찾을 수 없습니다. [Hash: {0}]", currentState._nameHash);
                    return false;
                }
            }

            DebugUtill.Assert(false, "ActionSelection 해석 깊이 초과 (순환 참조 가능성). [MaxDepth: {0}]", kMaxResolutionDepth);
            return false;
        }

        public SpriteSheetAnimationData FindAnimationData(string animationName)
        {
            if (_actionData == null || _actionData._spriteSheetPack == null)
            {
                DebugUtill.Assert(false, $"애니메이션 데이터를 찾을 수 없습니다. [Name: {animationName}]");
                return null;
            }

            return _actionData._spriteSheetPack.FindAnimationData(animationName);
        }

        public ActionStateData GetCurrentState()
        {
            if (_isDummyStateActive)
                return _dummyStateInner;

            if (IsValidAction() == false)
                return null;

            return _actionData._actionStates[_currentStateIndex];
        }

        public ActionStateData GetPrevState()
        {
            if (_isDummyStateActive)
                return _dummyPrevStateInner;

            if (_actionData == null || _actionData._actionStates == null || _prevStateIndex < 0 || _prevStateIndex >= _actionData._actionStates.Length)
                return null;

            return _actionData._actionStates[_prevStateIndex];
        }

        public bool HasActionState(uint actionNameHash)
        {
            if (_actionData == null || _actionData._actionStates == null || actionNameHash == 0u)
                return false;

            for (int i = 0; i < _actionData._actionStates.Length; i++)
            {
                ActionStateData actionState = _actionData._actionStates[i];
                if (actionState != null && actionState._nameHash == actionNameHash)
                    return true;
            }

            return false;
        }

        public bool IsValidAction()
        {
            if (_isDummyStateActive)
                return true;

            return _actionData != null && _actionData._actionStates != null && _actionData._actionStates.Length > 0 && _currentStateIndex >= 0 && _currentStateIndex < _actionData._actionStates.Length;
        }

    }
}