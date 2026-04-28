using System;
using UnityEngine;

namespace GameFramework
{
    [Serializable]
    public struct GimmickEventConditionalBlock
    {
        public bool _isElse;
        public ActorConditionGroup[] _conditionGroups;
        public ActorConditionGroup[] _targetConditionGroups;
        
        [SerializeReference] public GameEventDataBase[] _gameEventData;
        public ActorBranchInfo[] _branches;
    }

    [Serializable]
    public struct GimmickEventConditionalGroup
    {
        public GimmickEventConditionalBlock[] _blocks;
    }

    [Serializable]
    public struct GimmickEventInfo
    {
        public uint _eventNameHash;
        public uint _eventKeyHash;

        public GimmickEventConditionalGroup[] _conditionalGroups;

        [SerializeReference] public GameEventDataBase[] _gameEventData;
        public ActorBranchInfo[] _branches;
    }

    [Serializable]
    public class GimmickStateData
    {
        public string _name = "New State";

        public float _timer = 0f;

        public float _directionOffsetAngle = 0f;
        public bool _directionUpdateOnce = false;
        public bool _flipTypeUpdateOnce = false;

        public ActorMovementType _movementType = ActorMovementType.None;
        public ActorDirectionType _directionType = ActorDirectionType.None;
        public ActorFlipType _flipType = ActorFlipType.False;
        public ActorRotationType _rotationType = ActorRotationType.None;
        public bool _ignoreCollision = false;

        public ActorBranchInfo[] _branches = null;
        public GimmickEventInfo[] _gimmickEvents = null;
        [SerializeReference] public MovementInputBase _movementInput = null;
    }

    public static class GimmickEventHash
    {
        public static readonly uint OnEnter = MathEx.ComputeHash("OnEnter");
        public static readonly uint OnExit = MathEx.ComputeHash("OnExit");
        public static readonly uint OnFrame = MathEx.ComputeHash("OnFrame");
        public static readonly uint OnTimer = MathEx.ComputeHash("OnTimer");
        public static readonly uint OnTriggerEnter = MathEx.ComputeHash("OnTriggerEnter");
        public static readonly uint OnTriggerStay = MathEx.ComputeHash("OnTriggerStay");
        public static readonly uint OnTriggerExit = MathEx.ComputeHash("OnTriggerExit");
        public static readonly uint OnCollisionEnter = MathEx.ComputeHash("OnCollisionEnter");
        public static readonly uint OnCollisionStay = MathEx.ComputeHash("OnCollisionStay");
        public static readonly uint OnCollisionExit = MathEx.ComputeHash("OnCollisionExit");

        public static readonly uint OnHit = MathEx.ComputeHash("OnHit");
        public static readonly uint OnBound = MathEx.ComputeHash("OnBound");
        public static readonly uint OnBoundEnd = MathEx.ComputeHash("OnBoundEnd");
    }

    public static class GimmickEventKeyHash
    {
        public static readonly uint Rigidbody = MathEx.ComputeHash("Rigidbody");
    }

    public class GimmickStateMachine
    {
        public float _stateElapsedTime { get; private set; } = 0f;
        public bool _isSameStatePrev { get { return _currentStateIndex == _prevStateIndex; } }

        private readonly SimpleTimer _timer = new SimpleTimer();
        private int _timerFiredCount = 0;

        private GimmickData _gimmickData = null;
        private int _currentStateIndex = -1;
        private int _prevStateIndex = -1;

        private int _nextStateIndex = -1;

        public void Initialize()
        {
            _gimmickData = null;
            _currentStateIndex = -1;
            _prevStateIndex = -1;
            _nextStateIndex = -1;
            _stateElapsedTime = 0f;
            _timer.Stop();
            _timerFiredCount = 0;
        }

        public void SetGimmickData(GimmickData gimmickData, int initialStateIndex = -1)
        {
            _gimmickData = gimmickData;
            _prevStateIndex = -1;
            if (_gimmickData == null || _gimmickData._states == null || _gimmickData._states.Length == 0)
            {
                _currentStateIndex = -1;
            }
            else
            {
                int resolvedIndex = initialStateIndex;
                if (resolvedIndex < 0 || resolvedIndex >= _gimmickData._states.Length)
                    resolvedIndex = _gimmickData._defaultStateIndex;

                if (resolvedIndex < 0 || resolvedIndex >= _gimmickData._states.Length)
                    resolvedIndex = 0;

                _currentStateIndex = resolvedIndex;
            }
            _nextStateIndex = -1;
            _stateElapsedTime = 0f;

            ResetTimerForCurrentState();
            _timerFiredCount = 0;
        }

        public void Tick(float deltaTime)
        {
            _stateElapsedTime += deltaTime;

            var currentState = GetCurrentState();
            float interval = currentState != null ? currentState._timer : 0f;

            if (interval <= 0f)
            {
                _timer.Stop();
                return;
            }

            if (_timer._duration <= 0f)
                _timer.Start(interval);

            float total = _timer._elapsedTime + deltaTime;
            int fired = (interval > 0f) ? Mathf.FloorToInt(total / interval) : 0;
            if (fired > 0)
            {
                if (fired > 64)
                    fired = 64;

                _timerFiredCount += fired;
                float remainder = total - (fired * interval);

                _timer.Start(interval);
                _timer.Update(remainder);
            }
            else
            {
                _timer.Update(deltaTime);
            }
        }

        public int ConsumeTimerFiredCount()
        {
            int count = _timerFiredCount;
            _timerFiredCount = 0;
            return count;
        }

        public void RequestStateChange(string stateName)
        {
            int stateIndex = FindStateIndex(stateName);
            if (stateIndex < 0)
                return;

            _nextStateIndex = stateIndex;
        }

        public void RequestStateChange(int stateIndex)
        {
            if (_gimmickData == null || _gimmickData._states == null)
                return;

            if (stateIndex < 0 || stateIndex >= _gimmickData._states.Length)
                return;

            _nextStateIndex = stateIndex;
        }

        public bool FinalizeStateChangeRequest()
        {
            if (_nextStateIndex >= 0)
            {
                ChangeState(_nextStateIndex);
                _nextStateIndex = -1;
                return true;
            }

            return false;
        }

        public bool UpdateStateChange(ActorBase actor)
        {
            if (_nextStateIndex >= 0)
            {
                ChangeState(_nextStateIndex);
                _nextStateIndex = -1;
                return true;
            }

            // Global branches (state와 무관하게 항상 검사)
            if (_gimmickData != null && _gimmickData._branches != null && _gimmickData._branches.Length > 0)
            {
                foreach (var branch in _gimmickData._branches)
                {
                    if (ActorConditionProcessor.CheckConditionGroups(branch._conditionGroups, actor, EventExecutionSource.Gimmick) == false)
                        continue;

                    int nextIndex = FindStateIndex(branch._branchName);
                    if (nextIndex < 0)
                        continue;

                    ChangeState(nextIndex);
                    return true;
                }
            }

            GimmickStateData currentState = GetCurrentState();
            if (currentState == null || currentState._branches == null || currentState._branches.Length == 0)
                return false;

            foreach (var branch in currentState._branches)
            {
                if (ActorConditionProcessor.CheckConditionGroups(branch._conditionGroups, actor, EventExecutionSource.Gimmick) == false)
                    continue;

                int nextIndex = FindStateIndex(branch._branchName);
                if (nextIndex < 0)
                    continue;

                ChangeState(nextIndex);
                return true;
            }

            return false;
        }

        public GimmickStateData GetCurrentState()
        {
            if (IsValidStateMachine() == false)
                return null;

            return _gimmickData._states[_currentStateIndex];
        }

        public GimmickStateData GetPrevState()
        {
            if (_gimmickData == null || _gimmickData._states == null || _prevStateIndex < 0 || _prevStateIndex >= _gimmickData._states.Length)
                return null;

            return _gimmickData._states[_prevStateIndex];
        }

        public bool IsValidStateMachine()
        {
            return _gimmickData != null && _gimmickData._states != null && _gimmickData._states.Length > 0 && _currentStateIndex >= 0 && _currentStateIndex < _gimmickData._states.Length;
        }

        private int FindStateIndex(string stateName)
        {
            if (_gimmickData == null || _gimmickData._states == null || _gimmickData._states.Length == 0)
                return -1;

            for (int i = 0; i < _gimmickData._states.Length; i++)
            {
                if (_gimmickData._states[i]._name == stateName)
                    return i;
            }

            return -1;
        }

        private void ChangeState(int stateIndex)
        {
            _prevStateIndex = _currentStateIndex;
            _currentStateIndex = stateIndex;

            if (_isSameStatePrev == false)
            {
                _stateElapsedTime = 0f;
                ResetTimerForCurrentState();
                _timerFiredCount = 0;
            }
        }

        private void ResetTimerForCurrentState()
        {
            var state = GetCurrentState();
            if (state == null || state._timer <= 0f)
            {
                _timer.Stop();
                return;
            }

            _timer.Start(state._timer);
        }
    }
}
