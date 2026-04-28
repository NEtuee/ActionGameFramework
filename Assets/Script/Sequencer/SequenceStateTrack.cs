using System;
using UnityEngine;

namespace GameFramework
{
    public enum SequenceStateTransitionAction
    {
        Continue,
        Hold,
        JumpToState,
        Complete,
    }

    public enum SequenceStateJumpMode
    {
        Rebuild,
        Direct,
    }

    public enum SequenceStateConditionMatchMode
    {
        All,
        Any,
    }

    public enum SequenceStateConditionType
    {
        BindingExists,
        BoolBindingEquals,
    }

    [Serializable]
    public sealed class SequenceStateCondition
    {
        public SequenceStateConditionType _conditionType = SequenceStateConditionType.BindingExists;
        public string _bindingKey = string.Empty;
        public bool _expectedBoolValue = true;
        public bool _invert = false;

        public bool IsSatisfied(SequenceContext context)
        {
            bool isSatisfied = EvaluateInner(context);
            return _invert ? !isSatisfied : isSatisfied;
        }

        private bool EvaluateInner(SequenceContext context)
        {
            if (context == null)
                return false;

            switch (_conditionType)
            {
                case SequenceStateConditionType.BindingExists:
                    return context.TryResolveRawBinding(_bindingKey, out object bindingValue) && IsValidBindingValue(bindingValue);

                case SequenceStateConditionType.BoolBindingEquals:
                    if (context.TryResolveRawBinding(_bindingKey, out object rawBindingValue) == false)
                        return false;
                    if (TryConvertToBool(rawBindingValue, out bool boolValue) == false)
                        return false;

                    return boolValue == _expectedBoolValue;

                default:
                    return false;
            }
        }

        private static bool IsValidBindingValue(object bindingValue)
        {
            if (bindingValue == null)
                return false;

            return bindingValue is not UnityEngine.Object unityObject || unityObject != null;
        }

        private static bool TryConvertToBool(object rawBindingValue, out bool boolValue)
        {
            switch (rawBindingValue)
            {
                case bool bindingBool:
                    boolValue = bindingBool;
                    return true;

                case int bindingInt:
                    boolValue = bindingInt != 0;
                    return true;

                case float bindingFloat:
                    boolValue = Mathf.Abs(bindingFloat) > 0.0001f;
                    return true;

                case double bindingDouble:
                    boolValue = Math.Abs(bindingDouble) > 0.0001d;
                    return true;

                case string bindingString when bool.TryParse(bindingString, out bool parsedBoolValue):
                    boolValue = parsedBoolValue;
                    return true;

                case UnityEngine.Object unityObject:
                    boolValue = unityObject != null;
                    return true;

                default:
                    boolValue = default;
                    return false;
            }
        }
    }

    [Serializable]
    public sealed class SequenceStateTransition
    {
        public string _label = string.Empty;
        public SequenceStateTransitionAction _action = SequenceStateTransitionAction.Continue;
        public int _targetStateRuntimeKey = 0;
        public string _targetStateGuid = string.Empty;
        public string _targetStateId = string.Empty;
        public SequenceStateJumpMode _jumpMode = SequenceStateJumpMode.Rebuild;
        public SequenceStateConditionMatchMode _conditionMatchMode = SequenceStateConditionMatchMode.All;
        [SerializeField]
        private SequenceStateCondition[] _conditions = null;

        public SequenceStateCondition[] Conditions => _conditions;

        public bool AreConditionsSatisfied(SequenceContext context)
        {
            SequenceStateCondition[] conditions = _conditions;
            if (conditions == null || conditions.Length == 0)
                return true;

            switch (_conditionMatchMode)
            {
                case SequenceStateConditionMatchMode.Any:
                    for (int i = 0; i < conditions.Length; i++)
                    {
                        SequenceStateCondition condition = conditions[i];
                        if (condition != null && condition.IsSatisfied(context))
                            return true;
                    }

                    return false;

                default:
                    for (int i = 0; i < conditions.Length; i++)
                    {
                        SequenceStateCondition condition = conditions[i];
                        if (condition == null)
                            continue;
                        if (condition.IsSatisfied(context) == false)
                            return false;
                    }

                    return true;
            }
        }

        public string GetDisplayLabel()
        {
            if (string.IsNullOrWhiteSpace(_label) == false)
                return _label;

            switch (_action)
            {
                case SequenceStateTransitionAction.JumpToState:
                    return string.IsNullOrWhiteSpace(_targetStateId) ? "Jump" : $"Jump -> {_targetStateId}";

                case SequenceStateTransitionAction.Complete:
                    return "Complete";

                case SequenceStateTransitionAction.Hold:
                    return "Hold";

                default:
                    return "Continue";
            }
        }
    }

    [Serializable]
    public sealed class SequenceStateClip : SequenceClipBase
    {
        public int _stateRuntimeKey = 0;
        public string _stateGuid = string.Empty;
        public string _stateId = string.Empty;
        [SerializeField]
        private SequenceStateTransition[] _transitions = null;

        public SequenceStateTransition[] Transitions => _transitions;

        public string GetDisplayLabel()
        {
            return string.IsNullOrWhiteSpace(_stateId) ? "State" : _stateId;
        }
    }

    internal enum SequencePlaybackControlAction
    {
        None,
        Hold,
        Jump,
        Complete,
    }

    internal readonly struct SequencePlaybackControlDirective
    {
        public static SequencePlaybackControlDirective None => new SequencePlaybackControlDirective(SequencePlaybackControlAction.None, 0d, SequenceStateJumpMode.Rebuild);

        public readonly SequencePlaybackControlAction _action;
        public readonly double _jumpTime;
        public readonly SequenceStateJumpMode _jumpMode;

        public SequencePlaybackControlDirective(SequencePlaybackControlAction action, double jumpTime, SequenceStateJumpMode jumpMode)
        {
            _action = action;
            _jumpTime = jumpTime;
            _jumpMode = jumpMode;
        }

        public static SequencePlaybackControlDirective CreateHold()
        {
            return new SequencePlaybackControlDirective(SequencePlaybackControlAction.Hold, 0d, SequenceStateJumpMode.Rebuild);
        }

        public static SequencePlaybackControlDirective CreateComplete()
        {
            return new SequencePlaybackControlDirective(SequencePlaybackControlAction.Complete, 0d, SequenceStateJumpMode.Rebuild);
        }

        public static SequencePlaybackControlDirective CreateJump(double jumpTime, SequenceStateJumpMode jumpMode)
        {
            return new SequencePlaybackControlDirective(SequencePlaybackControlAction.Jump, jumpTime, jumpMode);
        }
    }

    internal interface ISequencePlaybackControlTrack
    {
        bool TryGetForwardEvaluationBoundary(SequenceContext context, double currentTime, double targetTime, out double boundaryTime);
        bool TryResolveBoundaryDirective(SequenceContext context, double boundaryTime, out SequencePlaybackControlDirective directive);
    }

    [Serializable]
    public sealed class SequenceStateTrack : SequenceTrackBase, ISequencePlaybackControlTrack
    {
        private const double kTimeEpsilon = 0.000001d;

        [SerializeField]
        private SequenceStateClip[] _clips = null;

        public SequenceStateClip[] Clips => _clips;

        public SequenceStateTrack()
        {
            _name = "State Track";
        }

        public override float GetTrackEndTime()
        {
            SequenceStateClip[] clips = _clips;
            if (clips == null || clips.Length == 0)
                return 0f;

            double endTime = 0d;
            for (int i = 0; i < clips.Length; i++)
            {
                SequenceStateClip clip = clips[i];
                if (clip == null)
                    continue;

                endTime = Math.Max(endTime, clip.EndTime);
            }

            return (float)endTime;
        }

        public override void Evaluate(SequenceContext context, double previousTime, double currentTime)
        {
        }

        public override void Stop(SequenceContext context, double currentTime)
        {
        }

        bool ISequencePlaybackControlTrack.TryGetForwardEvaluationBoundary(SequenceContext context, double currentTime, double targetTime, out double boundaryTime)
        {
            boundaryTime = 0d;
            if (targetTime <= currentTime + kTimeEpsilon)
                return false;
            if (TryGetClipEndingAt(currentTime, out _))
                return false;
            if (TryGetClipContainingTime(currentTime, out SequenceStateClip clip) == false)
                return false;
            if (targetTime <= clip.EndTime + kTimeEpsilon)
                return false;

            boundaryTime = clip.EndTime;
            return boundaryTime > currentTime + kTimeEpsilon;
        }

        bool ISequencePlaybackControlTrack.TryResolveBoundaryDirective(SequenceContext context, double boundaryTime, out SequencePlaybackControlDirective directive)
        {
            directive = SequencePlaybackControlDirective.None;
            if (TryGetClipEndingAt(boundaryTime, out SequenceStateClip clip) == false)
                return false;

            bool hasMatchedTransition = TryResolveMatchedTransition(context, clip, out SequenceStateTransition matchedTransition);
            if (hasMatchedTransition && TryBuildTransitionDirective(clip, matchedTransition, out directive))
                return true;

            directive = SequencePlaybackControlDirective.CreateHold();
            return true;
        }

        private bool TryResolveMatchedTransition(SequenceContext context, SequenceStateClip clip, out SequenceStateTransition matchedTransition)
        {
            matchedTransition = null;
            if (clip == null)
                return false;

            SequenceStateTransition[] transitions = clip.Transitions;
            if (transitions == null || transitions.Length == 0)
                return false;

            for (int i = 0; i < transitions.Length; i++)
            {
                SequenceStateTransition transition = transitions[i];
                if (transition == null)
                    continue;
                if (transition.AreConditionsSatisfied(context) == false)
                    continue;

                matchedTransition = transition;
                return true;
            }

            return false;
        }

        private bool TryBuildTransitionDirective(SequenceStateClip clip, SequenceStateTransition transition, out SequencePlaybackControlDirective directive)
        {
            directive = SequencePlaybackControlDirective.None;
            if (transition == null)
                return false;

            switch (transition._action)
            {
                case SequenceStateTransitionAction.Continue:
                    return true;

                case SequenceStateTransitionAction.Hold:
                    directive = SequencePlaybackControlDirective.CreateHold();
                    return true;

                case SequenceStateTransitionAction.Complete:
                    directive = SequencePlaybackControlDirective.CreateComplete();
                    return true;

                case SequenceStateTransitionAction.JumpToState:
                    if (TryResolveStateStartTime(transition._targetStateRuntimeKey, transition._targetStateGuid, transition._targetStateId, out double jumpTime) == false)
                    {
                        string targetLabel = string.IsNullOrWhiteSpace(transition._targetStateId) ? transition._targetStateGuid : transition._targetStateId;
                        Debug.LogWarning($"SequenceStateTrack could not resolve target state '{targetLabel}' from '{clip?.GetDisplayLabel()}'.");
                        return false;
                    }

                    directive = SequencePlaybackControlDirective.CreateJump(jumpTime, transition._jumpMode);
                    return true;

                default:
                    return false;
            }
        }

        private bool TryResolveStateStartTime(int stateRuntimeKey, string stateGuid, string stateId, out double stateStartTime)
        {
            stateStartTime = 0d;
            SequenceStateClip[] clips = _clips;
            if (clips == null || clips.Length == 0)
                return false;

            if (stateRuntimeKey > 0)
            {
                for (int i = 0; i < clips.Length; i++)
                {
                    SequenceStateClip clip = clips[i];
                    if (clip == null)
                        continue;
                    if (clip._stateRuntimeKey != stateRuntimeKey)
                        continue;

                    stateStartTime = clip.StartTime;
                    return true;
                }
            }

            if (string.IsNullOrWhiteSpace(stateGuid) == false)
            {
                for (int i = 0; i < clips.Length; i++)
                {
                    SequenceStateClip clip = clips[i];
                    if (clip == null)
                        continue;
                    if (string.Equals(clip._stateGuid, stateGuid, StringComparison.Ordinal) == false)
                        continue;

                    stateStartTime = clip.StartTime;
                    return true;
                }
            }

            if (string.IsNullOrWhiteSpace(stateId))
                return false;

            for (int i = 0; i < clips.Length; i++)
            {
                SequenceStateClip clip = clips[i];
                if (clip == null)
                    continue;
                if (string.Equals(clip._stateId, stateId, StringComparison.Ordinal) == false)
                    continue;

                stateStartTime = clip.StartTime;
                return true;
            }

            return false;
        }

        private bool TryGetClipContainingTime(double sequenceTime, out SequenceStateClip targetClip)
        {
            targetClip = null;
            SequenceStateClip[] clips = _clips;
            if (clips == null || clips.Length == 0)
                return false;

            for (int i = 0; i < clips.Length; i++)
            {
                SequenceStateClip clip = clips[i];
                if (clip == null || clip.IsTimeInRange(sequenceTime) == false)
                    continue;

                targetClip = clip;
                return true;
            }

            return false;
        }

        private bool TryGetClipEndingAt(double sequenceTime, out SequenceStateClip targetClip)
        {
            targetClip = null;
            SequenceStateClip[] clips = _clips;
            if (clips == null || clips.Length == 0)
                return false;

            for (int i = 0; i < clips.Length; i++)
            {
                SequenceStateClip clip = clips[i];
                if (clip == null)
                    continue;
                if (Math.Abs(clip.EndTime - sequenceTime) > kTimeEpsilon)
                    continue;

                targetClip = clip;
                return true;
            }

            return false;
        }
    }
}