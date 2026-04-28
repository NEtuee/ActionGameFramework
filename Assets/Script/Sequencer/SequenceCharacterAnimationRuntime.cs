using System;
using UnityEngine;

namespace GameFramework
{
    [Serializable]
    public sealed class SequenceCharacterAnimationRuntimeSpec
    {
        public string _animationName = string.Empty;
        public float _actionTime = 0f;
        public ActorDirectionType _directionType = ActorDirectionType.Keep;
        public ActorFlipType _flipType = ActorFlipType.False;
        public bool _ignoreCollision = false;

        public bool IsValid()
        {
            return string.IsNullOrWhiteSpace(_animationName) == false;
        }
    }

    public static class SequenceCharacterAnimationRuntimeUtility
    {
        private const string kSequenceStateName = "SequenceAnimation";

        public static void ApplyToActionState(ActionStateData actionStateData, SequenceCharacterAnimationRuntimeSpec runtimeSpec)
        {
            if (actionStateData == null || runtimeSpec == null || runtimeSpec.IsValid() == false)
                return;

#if UNITY_EDITOR
            actionStateData._name = kSequenceStateName;
#endif

            if (actionStateData._animationNames == null || actionStateData._animationNames.Length != 1)
                actionStateData._animationNames = new string[1];

            actionStateData._nameHash = MathEx.ComputeHash(kSequenceStateName);
            actionStateData._animationNames[0] = runtimeSpec._animationName;
            actionStateData._animations = null;
            actionStateData._actionTime = Mathf.Max(0f, runtimeSpec._actionTime);
            actionStateData._animationSpeed = 1f;
            actionStateData._directionOffsetAngle = 0f;
            actionStateData._directionUpdateOnce = true;
            actionStateData._flipTypeUpdateOnce = true;
            actionStateData._isActionSelection = false;
            actionStateData._actionFlow = false;
            actionStateData._ignoreCollision = runtimeSpec._ignoreCollision;
            actionStateData._ignoreCharacterCollision = false;
            actionStateData._ignoreCeil = false;
            actionStateData._freezePosition = false;
            actionStateData._cooltime = 0f;
            actionStateData._movementType = ActorMovementType.None;
            actionStateData._directionType = runtimeSpec._directionType;
            actionStateData._flipType = runtimeSpec._flipType;
            actionStateData._branchIndices = Array.Empty<int>();
            actionStateData._gameEvents = Array.Empty<ActionGameEventData>();
            actionStateData._movementInput = null;
        }
    }
}