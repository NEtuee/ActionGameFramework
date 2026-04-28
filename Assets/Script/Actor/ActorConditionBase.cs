using System;
using UnityEngine;

namespace GameFramework
{
    public enum ActorConditionType
    {
        None,
        ActionEnd,
        AnimationEnd,
        FrameTag,
        InputL,
        InputR,
        InputU,
        InputD,
        HasMoveInput,
        TargetExists,
        Button,
        OnGround,
        OnHit,
        MoveInputOtherSide,
        IsMaxSpeed,
        ActionTime,
        OnPlatform,
        HasTarget,
        TargetDistanceHorizontal,
        TargetDistanceVertical,
        WallDistance,
        CheckGround,
        Random,
        LogicTerminated,
        OnAttackSuccess,
        MoveBlocked,
        GroundDistance,
        AnchorValid,
        GimmickTime,
        CheckControlType,
        IsActor,
        CanWallUp,
        CanCoyoteJump,
        HasWallInput,
        VelocityX,
        VelocityY,
        CheckCooltime,
        HasWallVelocity,
        GetValue,
        PathValid,
        AIState,
        AILogicState,
        SummonerDistance,
        AIGoalDistance,
        HasRider,
        TrackArrived,
        PlayerDistanceHorizontal,
        PlayerDistanceVertical,
        InInteractionRange,
        WorldLevelEnd,
        WorldLevelStart,
        MoveCollided,
        IsInRoom,
        IsTargetEnemy,
        IsInteracting,
        LastInteractionResult,
        ArrivePath,
        OnAttackBlocked,
        OnAttackParried,
        OnDefence,
        OnParry,
        AITime,
        AILogicTime,
        IsCatchTarget,
        IsCatcher,
        IsDead,
        TargetDistance,
        OnAttackCritical,

    }

    [Serializable]
    public class ActorConditionInputBase
    {
        public bool _isNot = false;
    }

    public enum ConditionButtonType
    {
        Down,
        Press,
        Release,
    }

    public static class ConditionHelper
    {
        public static bool CompareValue(float one, float two, ValueCompareType type)
        {
            switch (type)
            {
                case ValueCompareType.Equal:
                    return Mathf.Approximately(one, two);

                case ValueCompareType.NotEqual:
                    return !Mathf.Approximately(one, two);

                case ValueCompareType.Grater:
                    return one > two;

                case ValueCompareType.Smaller:
                    return one < two;

                case ValueCompareType.GraterEqual:
                    return one >= two || Mathf.Approximately(one, two);

                case ValueCompareType.SmallerEqual:
                    return one <= two || Mathf.Approximately(one, two);

                default:
                    DebugUtill.Assert(false, $"존재하지 않는 ValueCompareType!! [type: {type}]");
                    return false;
            }
        }

        public static bool CompareValue(Stat one, Stat two, ValueCompareType type)
        {
            switch (type)
            {
                case ValueCompareType.Equal:
                    return one == two;

                case ValueCompareType.NotEqual:
                    return one != two;

                case ValueCompareType.Grater:
                    return one > two;

                case ValueCompareType.Smaller:
                    return one < two;

                case ValueCompareType.GraterEqual:
                    return one >= two;

                case ValueCompareType.SmallerEqual:
                    return one <= two;

                default:
                    DebugUtill.Assert(false, $"존재하지 않는 ValueCompareType!! [type: {type}]");
                    return false;
            }
        }
    }


    [Serializable]
    public class ActorConditionButtonInput : ActorConditionInputBase
    {
        public string _buttonName = "";
        public ConditionButtonType _buttonType = ConditionButtonType.Down;
        public CustomFloat _pressTime;
    }

    [Serializable]
    public class ActorConditionFloatCompareInput : ActorConditionInputBase
    {
        public ValueCompareType _compareType = ValueCompareType.Equal;
        public CustomFloat _compareValue;
    }

    [Serializable]
    public class ActorConditionAIGoalDistanceInput : ActorConditionInputBase
    {
        public ActorPositionType _positionType = ActorPositionType.Target;
        public ValueCompareType _compareType = ValueCompareType.Equal;
        public CustomFloat _compareValue;
    }

    [Serializable]
    public class ActorConditionActionValueInput : ActorConditionInputBase
    {
        public uint _valueNameHash = 0;
        public ValueCompareType _compareType = ValueCompareType.Equal;
        public EventExecutionSource _source = EventExecutionSource.Count;

        public CustomFloat _compareValue;
    }

    [Serializable]
    public class ActorConditionMoveInputInput : ActorConditionInputBase
    {
        public CustomFloat _duration;
        public CustomFloat _threshold = new CustomFloat(0.1f);
    }

    [Serializable]
    public class ActorConditionCooltimeInput : ActorConditionInputBase
    {
        public uint _keyHash = 0;
        public CooltimeSourceType _sourceType = CooltimeSourceType.Action;
    }

    [Serializable]
    public class ActorConditionLastInteractionResultInput : ActorConditionInputBase
    {
        public InteractionSessionResult _result = InteractionSessionResult.None;
    }

    [Serializable]
    public class ActorConditionCheckGroundInput : ActorConditionInputBase
    {
        public ActorDirectionGetType _directionGetType = ActorDirectionGetType.Forward;
    }

    [Serializable]
    public class ActorConditionCheckControlTypeInput : ActorConditionInputBase
    {
        public ActorControlType _controlType = ActorControlType.None;
    }

    [Serializable]
    public class ActorConditionStateNameInput : ActorConditionInputBase
    {
        [LoadStringToHash("StateName")] public uint _stateNameHash = 0u;
    }

    [Serializable]
    public class ActorConditionFrameTagInput : ActorConditionInputBase
    {
        [LoadStringToHash("TagName", "Name")] public uint _tagNameHash = 0u;
    }

    [Serializable]
    public struct ActorConditionInfo
    {
        public ActorConditionType _conditionType;
        [SerializeReference] public ActorConditionInputBase _conditionInput;
    }

    /// <summary>
    /// OR로 연결된 조건들의 그룹.
    /// 그룹 내 조건 중 하나라도 true면 그룹 전체가 true.
    /// </summary>
    [Serializable]
    public struct ActorConditionGroup
    {
        /// <summary>
        /// OR로 연결된 조건들. 하나라도 true면 그룹이 true.
        /// </summary>
        public ActorConditionInfo[] _orConditions;
    }

    [Serializable]
    public struct ActorBranchInfo
    {
#if UNITY_EDITOR
        public string _branchName;
#endif
        public uint _branchNameHash;
        public bool _keepAnimationRate;
        public float _blendTime;
        public float _blendFrame;
        /// <summary>
        /// AND로 연결된 조건 그룹들.
        /// 각 그룹은 OR 조건들을 포함하며, 모든 그룹이 true여야 분기 실행.
        /// </summary>
        public ActorConditionGroup[] _conditionGroups;

        // 하위 호환성을 위한 프로퍼티 (단순 조건 배열 접근)
        [Obsolete("Use _conditionGroups instead")]
        public ActorConditionInfo[] _conditions
        {
            get
            {
                if (_conditionGroups == null || _conditionGroups.Length == 0)
                    return null;

                // 각 그룹의 첫 번째 조건만 반환 (하위 호환)
                var result = new ActorConditionInfo[_conditionGroups.Length];
                for (int i = 0; i < _conditionGroups.Length; i++)
                {
                    if (_conditionGroups[i]._orConditions != null && _conditionGroups[i]._orConditions.Length > 0)
                        result[i] = _conditionGroups[i]._orConditions[0];
                }
                return result;
            }
            set
            {
                if (value == null || value.Length == 0)
                {
                    _conditionGroups = null;
                    return;
                }

                // 각 조건을 단일 조건 그룹으로 변환
                _conditionGroups = new ActorConditionGroup[value.Length];
                for (int i = 0; i < value.Length; i++)
                {
                    _conditionGroups[i] = new ActorConditionGroup
                    {
                        _orConditions = new ActorConditionInfo[] { value[i] }
                    };
                }
            }
        }
    }

    public static class ActorConditionProcessor
    {
        /// <summary>
        /// 조건 그룹 배열을 검사합니다 (AND 연결).
        /// 모든 그룹이 true여야 true 반환.
        /// </summary>
        public static bool CheckConditionGroups(ActorConditionGroup[] groups, ActorBase actor, EventExecutionSource source)
        {
            if (groups == null || groups.Length == 0)
                return true;

            foreach (var group in groups)
            {
                if (CheckConditionGroup(group, actor, source) == false)
                    return false;
            }

            return true;
        }

        /// <summary>
        /// 단일 조건 그룹을 검사합니다 (OR 연결).
        /// 그룹 내 조건 중 하나라도 true면 true 반환.
        /// </summary>
        public static bool CheckConditionGroup(ActorConditionGroup group, ActorBase actor, EventExecutionSource source)
        {
            if (group._orConditions == null || group._orConditions.Length == 0)
                return true;

            foreach (var condition in group._orConditions)
            {
                if (CheckCondition(condition, actor, source) == true)
                    return true;
            }

            return false;
        }

        /// <summary>
        /// 단순 조건 배열을 검사합니다 (AND 연결, 하위 호환).
        /// </summary>
        public static bool CheckConditions(ActorConditionInfo[] conditions, ActorBase actor, EventExecutionSource source)
        {
            if (conditions == null || conditions.Length == 0)
                return true;

            foreach (var condition in conditions)
            {
                if (CheckCondition(condition, actor, source) == false)
                    return false;
            }

            return true;
        }

        public static bool CheckCondition(ActorConditionInfo condition, ActorBase actor, EventExecutionSource source)
        {
            if (ConditionCheckable(condition._conditionType, actor) == false)
                return (condition._conditionInput != null && condition._conditionInput._isNot) ? true : false;

            bool result = false;
            switch (condition._conditionType)
            {
                case ActorConditionType.ActionEnd:
                    {
                        CharacterActorComponent characterActorComponent = actor.GetActorComponent<CharacterActorComponent>();
                        if (characterActorComponent != null)
                            result = source == EventExecutionSource.Action ? characterActorComponent._isActionEndRaw : characterActorComponent._isActionEnd;
                    }
                    break;
                case ActorConditionType.AnimationEnd:
                    {
                        CharacterActorComponent characterActorComponent = actor.GetActorComponent<CharacterActorComponent>();
                        if (characterActorComponent != null)
                            result = characterActorComponent._isAnimationEnd;
                    }
                    break;
                case ActorConditionType.FrameTag:
                    {
                        CharacterActorComponent characterActorComponent = actor.GetActorComponent<CharacterActorComponent>();
                        ActorConditionFrameTagInput conditionInput = condition._conditionInput as ActorConditionFrameTagInput;
                        result = characterActorComponent != null && conditionInput != null
                            && characterActorComponent.HasCurrentAnimationFrameTag(conditionInput._tagNameHash);
                    }
                    break;
                case ActorConditionType.InputL:
                    {
                        InputActorComponent inputActorComponent = actor.GetActorComponent<InputActorComponent>();
                        if(inputActorComponent != null)
                            result = inputActorComponent.GetInputAxis().x < -0.1f;
                    }
                    break;
                case ActorConditionType.InputR:
                    {
                        InputActorComponent inputActorComponent = actor.GetActorComponent<InputActorComponent>();
                        if(inputActorComponent != null)
                            result = inputActorComponent.GetInputAxis().x > 0.1f;
                    }
                    break;
                case ActorConditionType.InputU:
                    {
                        InputActorComponent inputActorComponent = actor.GetActorComponent<InputActorComponent>();
                        if(inputActorComponent != null)
                            result = inputActorComponent.GetInputAxis().y > 0.1f;
                    }
                    break;
                case ActorConditionType.InputD:
                    {
                        InputActorComponent inputActorComponent = actor.GetActorComponent<InputActorComponent>();
                        if(inputActorComponent != null)
                            result = inputActorComponent.GetInputAxis().y < -0.1f;
                    }
                    break;
                case ActorConditionType.HasMoveInput:
                    {
                        InputActorComponent inputActorComponent = actor.GetActorComponent<InputActorComponent>();
                        if(inputActorComponent != null)
                        {
                            ActorConditionMoveInputInput conditionInput = condition._conditionInput as ActorConditionMoveInputInput;
                            float threshold = conditionInput != null ? conditionInput._threshold.Resolve(actor, source) : 0.1f;
                            float duration = conditionInput != null ? conditionInput._duration.Resolve(actor, source) : 0f;

                            if (duration > 0f)
                                result = inputActorComponent.HasMoveInputFor(duration, threshold);
                            else
                                result = Mathf.Abs(inputActorComponent.GetInputAxis().x) > threshold;
                        }
                    }
                    break;
                case ActorConditionType.TargetExists:
                    {
                        TargetActorComponent targetActorComponent = actor.GetActorComponent<TargetActorComponent>();
                        if (targetActorComponent != null)
                            result = targetActorComponent.HasEffectiveTarget();
                    }
                    break;
                case ActorConditionType.Button:
                    {
                        InputActorComponent inputActorComponent = actor.GetActorComponent<InputActorComponent>();
                        if(inputActorComponent != null)
                        {
                            ActorConditionButtonInput conditionInput = condition._conditionInput as ActorConditionButtonInput;
                            switch (conditionInput._buttonType)
                            {
                                case ConditionButtonType.Down:
                                    result = inputActorComponent.HasBufferedButtonTrigger(conditionInput._buttonName);
                                    break;
                                case ConditionButtonType.Press:
                                    float pressTime = conditionInput._pressTime.Resolve(actor, source);
                                    if (pressTime > 0f)
                                        result = inputActorComponent.IsButtonPressedFor(conditionInput._buttonName, pressTime);
                                    else
                                        result = inputActorComponent.IsButtonPressed(conditionInput._buttonName);
                                    break;
                                case ConditionButtonType.Release:
                                    result = inputActorComponent.IsButtonReleased(conditionInput._buttonName);
                                    break;
                            }

                        }
                    }
                    break;
                case ActorConditionType.OnGround:
                    {
                        result = actor.GetActorComponent<CharacterActorComponent>()._onGround;
                    }
                    break;
                case ActorConditionType.OnHit:
                    {
                        result = actor.GetActorComponent<CharacterActorComponent>()._defenceResult == ActorDefenceResultType.Hit;
                    }
                    break;
                case ActorConditionType.OnDefence:
                    {
                        result = actor.GetActorComponent<CharacterActorComponent>()._defenceResult == ActorDefenceResultType.Defence;
                    }
                    break;
                case ActorConditionType.OnParry:
                    {
                        result = actor.GetActorComponent<CharacterActorComponent>()._defenceResult == ActorDefenceResultType.Parry;
                    }
                    break;
                case ActorConditionType.MoveInputOtherSide:
                    {
                        InputActorComponent inputActorComponent = actor.GetActorComponent<InputActorComponent>();
                        if(inputActorComponent != null)
                        {
                            float horizontal = inputActorComponent.GetInputAxis().x;
                            result = Mathf.Abs(horizontal) > 0.1f && (horizontal * actor._direction.x) < 0.0f;
                        }
                    }
                    break;
                case ActorConditionType.IsMaxSpeed:
                    {
                        ActorMovementBase movement = actor.GetActorComponent<CharacterActorComponent>()._movementController.GetCurrentMovement();
                        if (movement.GetMovementType() != ActorMovementType.FrameMove)
                        {
                            result = false;
                        }
                        else
                        {
                            result = (movement as FrameActorMovement)._isMaxSpeed;
                        }
                    }
                    break;
                case ActorConditionType.ActionTime:
                    {
                        ActorConditionFloatCompareInput conditionInput = condition._conditionInput as ActorConditionFloatCompareInput;

                        float actionElapsedTime = actor.GetActorComponent<CharacterActorComponent>()._actionElapsedTime;
                        result = ConditionHelper.CompareValue(actionElapsedTime, conditionInput._compareValue.Resolve(actor, source), conditionInput._compareType);
                    }
                    break;
                case ActorConditionType.GimmickTime:
                    {
                        ActorConditionFloatCompareInput conditionInput = condition._conditionInput as ActorConditionFloatCompareInput;

                        GimmickActorComponent gimmickActorComponent = actor.GetActorComponent<GimmickActorComponent>();
                        if (gimmickActorComponent == null)
                        {
                            result = false;
                            break;
                        }

                        float elapsedTime = gimmickActorComponent._stateElapsedTime;
                        result = ConditionHelper.CompareValue(elapsedTime, conditionInput._compareValue.Resolve(actor, source), conditionInput._compareType);
                    }
                    break;
                case ActorConditionType.AITime:
                    {
                        ActorConditionFloatCompareInput conditionInput = condition._conditionInput as ActorConditionFloatCompareInput;

                        AIActorComponent aiActorComponent = actor.GetActorComponent<AIActorComponent>();
                        if (aiActorComponent == null)
                        {
                            result = false;
                            break;
                        }

                        float elapsedTime = aiActorComponent._aiElapsedTime;
                        result = ConditionHelper.CompareValue(elapsedTime, conditionInput._compareValue.Resolve(actor, source), conditionInput._compareType);
                    }
                    break;
                case ActorConditionType.AILogicTime:
                    {
                        ActorConditionFloatCompareInput conditionInput = condition._conditionInput as ActorConditionFloatCompareInput;

                        AIActorComponent aiActorComponent = actor.GetActorComponent<AIActorComponent>();
                        if (aiActorComponent == null)
                        {
                            result = false;
                            break;
                        }

                        float elapsedTime = aiActorComponent._aiLogicElapsedTime;
                        result = ConditionHelper.CompareValue(elapsedTime, conditionInput._compareValue.Resolve(actor, source), conditionInput._compareType);
                    }
                    break;
                case ActorConditionType.OnPlatform:
                    {
                        result = actor.GetActorComponent<CharacterActorComponent>()._isOnPlatform;
                    }
                    break;
                case ActorConditionType.HasTarget:
                    {
                        TargetActorComponent targetActorComponent = actor.GetActorComponent<TargetActorComponent>();
                        if (targetActorComponent != null)
                            result = targetActorComponent.HasEffectiveTarget();
                    }
                    break;
                case ActorConditionType.TargetDistanceHorizontal:
                    {
                        ActorConditionFloatCompareInput conditionInput = condition._conditionInput as ActorConditionFloatCompareInput;

                        TargetActorComponent targetActorComponent = actor.GetActorComponent<TargetActorComponent>();
                        if (targetActorComponent != null)
                        {
                            ActorBase targetActor = targetActorComponent.GetEffectiveTargetActor();
                            if (targetActor != null)
                            {
                                float distance = Mathf.Abs(targetActor._transform.position.x - actor._transform.position.x);
                                result = ConditionHelper.CompareValue(distance, conditionInput._compareValue.Resolve(actor, source), conditionInput._compareType);
                            }
                        }
                    }
                    break;
                case ActorConditionType.TargetDistanceVertical:
                    {
                        ActorConditionFloatCompareInput conditionInput = condition._conditionInput as ActorConditionFloatCompareInput;

                        TargetActorComponent targetActorComponent = actor.GetActorComponent<TargetActorComponent>();
                        if (targetActorComponent != null)
                        {
                            ActorBase targetActor = targetActorComponent.GetEffectiveTargetActor();
                            if (targetActor != null)
                            {
                                float distance = Mathf.Abs(targetActor._transform.position.y - actor._transform.position.y);
                                result = ConditionHelper.CompareValue(distance, conditionInput._compareValue.Resolve(actor, source), conditionInput._compareType);
                            }
                        }
                    }
                    break;
                case ActorConditionType.TargetDistance:
                    {
                        ActorConditionFloatCompareInput conditionInput = condition._conditionInput as ActorConditionFloatCompareInput;

                        TargetActorComponent targetActorComponent = actor.GetActorComponent<TargetActorComponent>();
                        if (targetActorComponent != null)
                        {
                            ActorBase targetActor = targetActorComponent.GetEffectiveTargetActor();
                            if (targetActor != null)
                            {
                                float distance = Vector3.Distance(targetActor._transform.position, actor._transform.position);
                                result = ConditionHelper.CompareValue(distance, conditionInput._compareValue.Resolve(actor, source), conditionInput._compareType);
                            }
                        }
                    }
                    break;
                case ActorConditionType.PlayerDistanceHorizontal:
                    {
                        ActorConditionFloatCompareInput conditionInput = condition._conditionInput as ActorConditionFloatCompareInput;

                        ActorBase playerActor = GameMaster.Instance._playerActor;
                        if (playerActor != null && conditionInput != null)
                        {
                            float distance = Mathf.Abs(playerActor._transform.position.x - actor._transform.position.x);
                            result = ConditionHelper.CompareValue(distance, conditionInput._compareValue.Resolve(actor, source), conditionInput._compareType);
                        }
                    }
                    break;
                case ActorConditionType.PlayerDistanceVertical:
                    {
                        ActorConditionFloatCompareInput conditionInput = condition._conditionInput as ActorConditionFloatCompareInput;

                        ActorBase playerActor = GameMaster.Instance._playerActor;
                        if (playerActor != null && conditionInput != null)
                        {
                            float distance = playerActor._transform.position.y - actor._transform.position.y;
                            result = ConditionHelper.CompareValue(distance, conditionInput._compareValue.Resolve(actor, source), conditionInput._compareType);
                        }
                    }
                    break;
                case ActorConditionType.WallDistance:
                    {
                        ActorConditionFloatCompareInput conditionInput = condition._conditionInput as ActorConditionFloatCompareInput;

                        EnvironmentActorComponent environmentComponent = actor.GetActorComponent<EnvironmentActorComponent>();
                        if (environmentComponent != null)
                        {
                            float wallDistance = environmentComponent._wallDistance;
                            result = ConditionHelper.CompareValue(wallDistance, conditionInput._compareValue.Resolve(actor, source), conditionInput._compareType);
                            break;
                        }

                        CharacterActorComponent characterActorComponent = actor.GetActorComponent<CharacterActorComponent>();
                        if (characterActorComponent != null)
                        {
                            float wallDistance = characterActorComponent.GetWallDistance();
                            result = ConditionHelper.CompareValue(wallDistance, conditionInput._compareValue.Resolve(actor, source), conditionInput._compareType);
                        }
                    }
                    break;
                case ActorConditionType.CheckGround:
                    {
                        ActorConditionCheckGroundInput conditionInput = condition._conditionInput as ActorConditionCheckGroundInput;
                        CharacterActorComponent characterActorComponent = actor.GetActorComponent<CharacterActorComponent>();

                        result = characterActorComponent.CheckGround(conditionInput._directionGetType);
                    }
                    break;
                case ActorConditionType.Random:
                    {
                        float randomValue = UnityEngine.Random.Range(0.0f, 100.0f);

                        ActorConditionFloatCompareInput conditionInput = condition._conditionInput as ActorConditionFloatCompareInput;
                        result = ConditionHelper.CompareValue(randomValue, conditionInput._compareValue.Resolve(actor, source), conditionInput._compareType);
                    }
                    break;
                case ActorConditionType.LogicTerminated:
                    {
                        AIActorComponent aiActorComponent = actor.GetActorComponent<AIActorComponent>();
                        result = aiActorComponent != null && aiActorComponent._aiLogicTerminated;
                    }
                    break;
                case ActorConditionType.PathValid:
                    {
                        AIActorComponent aiActorComponent = actor.GetActorComponent<AIActorComponent>();
                        result = aiActorComponent != null && aiActorComponent._pathValid;
                    }
                    break;
                case ActorConditionType.AIState:
                    {
                        AIActorComponent aiActorComponent = actor.GetActorComponent<AIActorComponent>();
                        ActorConditionStateNameInput conditionInput = condition._conditionInput as ActorConditionStateNameInput;
                        if (aiActorComponent == null || conditionInput == null || conditionInput._stateNameHash == 0u)
                        {
                            result = false;
                            break;
                        }

                        AIStateData currentState = aiActorComponent.GetCurrentState();
                        if (currentState == null || string.IsNullOrEmpty(currentState._name))
                        {
                            result = false;
                            break;
                        }

                        result = MathEx.ComputeHash(currentState._name) == conditionInput._stateNameHash;
                    }
                    break;
                case ActorConditionType.AILogicState:
                    {
                        AIActorComponent aiActorComponent = actor.GetActorComponent<AIActorComponent>();
                        ActorConditionStateNameInput conditionInput = condition._conditionInput as ActorConditionStateNameInput;
                        if (aiActorComponent == null || conditionInput == null || conditionInput._stateNameHash == 0u)
                        {
                            result = false;
                            break;
                        }

                        AILogicStateData currentState = aiActorComponent.GetCurrentLogicState();
                        if (currentState == null || string.IsNullOrEmpty(currentState._name))
                        {
                            result = false;
                            break;
                        }

                        result = MathEx.ComputeHash(currentState._name) == conditionInput._stateNameHash;
                    }
                    break;
                case ActorConditionType.SummonerDistance:
                    {
                        ActorConditionFloatCompareInput conditionInput = condition._conditionInput as ActorConditionFloatCompareInput;
                        ActorBase summonerActor = GameMaster.Instance._actorManager.GetActorById(actor._summonActorId);
                        if (conditionInput == null || summonerActor == null)
                        {
                            result = false;
                            break;
                        }

                        float distance = Vector2.Distance(summonerActor._transform.position, actor._transform.position);
                        result = ConditionHelper.CompareValue(distance, conditionInput._compareValue.Resolve(actor, source), conditionInput._compareType);
                    }
                    break;
                case ActorConditionType.AIGoalDistance:
                    {
                        ActorConditionAIGoalDistanceInput conditionInput = condition._conditionInput as ActorConditionAIGoalDistanceInput;
                        AIActorComponent aiActorComponent = actor.GetActorComponent<AIActorComponent>();
                        if (conditionInput == null || aiActorComponent == null)
                        {
                            result = false;
                            break;
                        }

                        if (!aiActorComponent.TryGetPathTargetWorld(out Vector3 goalWorld))
                        {
                            result = false;
                            break;
                        }

                        if (!aiActorComponent.TryResolveActorPosition(conditionInput._positionType, out Vector3 targetWorld))
                        {
                            result = false;
                            break;
                        }

                        float distance = Vector2.Distance(goalWorld, targetWorld);
                        result = ConditionHelper.CompareValue(distance, conditionInput._compareValue.Resolve(actor, source), conditionInput._compareType);
                    }
                    break;
                case ActorConditionType.OnAttackSuccess:
                    {
                        AttackActorComponent attackActorComponent = actor.GetActorComponent<AttackActorComponent>();
                        result = attackActorComponent._lastAttackResult == AttackResultType.Success;
                    }
                    break;
                case ActorConditionType.OnAttackBlocked:
                    {
                        AttackActorComponent attackActorComponent = actor.GetActorComponent<AttackActorComponent>();
                        result = attackActorComponent._lastAttackResult == AttackResultType.Blocked;
                    }
                    break;
                case ActorConditionType.OnAttackParried:
                    {
                        AttackActorComponent attackActorComponent = actor.GetActorComponent<AttackActorComponent>();
                        result = attackActorComponent._lastAttackResult == AttackResultType.Parried;
                    }
                    break;
                case ActorConditionType.OnAttackCritical:
                    {
                        AttackActorComponent attackActorComponent = actor.GetActorComponent<AttackActorComponent>();
                        result = attackActorComponent != null && attackActorComponent._lastCriticalHit;
                    }
                    break;
                case ActorConditionType.MoveBlocked:
                    {
                        CharacterActorComponent characterActorComponent = actor.GetActorComponent<CharacterActorComponent>();
                        result = characterActorComponent._lastMoveBlockRate > 0.0f || characterActorComponent._lastYAxisMoveBlockRate > 0.0f;
                    }
                    break;
                case ActorConditionType.MoveCollided:
                    {
                        CharacterActorComponent characterActorComponent = actor.GetActorComponent<CharacterActorComponent>();
                        result = characterActorComponent._lastMoveCollided;
                    }
                    break;
                case ActorConditionType.GroundDistance:
                    {
                        ActorConditionFloatCompareInput conditionInput = condition._conditionInput as ActorConditionFloatCompareInput;

                        CharacterActorComponent characterActorComponent = actor.GetActorComponent<CharacterActorComponent>();
                        float groundDistance = characterActorComponent._groundDistance;
                        result = ConditionHelper.CompareValue(groundDistance, conditionInput._compareValue.Resolve(actor, source), conditionInput._compareType);
                    }
                    break;
                case ActorConditionType.AnchorValid:
                    {
                        EnvironmentActorComponent environmentActorComponent = actor.GetActorComponent<EnvironmentActorComponent>();
                        result = environmentActorComponent._ropeAnchorValid;
                    }
                    break;
                case ActorConditionType.CheckControlType:
                    {
                        ActorConditionCheckControlTypeInput conditionInput = condition._conditionInput as ActorConditionCheckControlTypeInput;
                        if (conditionInput == null)
                        {
                            DebugUtill.Assert(false, "CheckControlType 조건 입력이 없습니다");
                            result = false;
                            break;
                        }

                        result = actor._effectiveControlType == conditionInput._controlType;
                    }
                    break;
                case ActorConditionType.IsActor:
                    {
                        result = actor != null;
                    }
                    break;
                case ActorConditionType.CanWallUp:
                    {
                        EnvironmentActorComponent environmentActorComponent = actor.GetActorComponent<EnvironmentActorComponent>();
                        if (environmentActorComponent == null || environmentActorComponent._wallUpValid == false)
                        {
                            result = false;
                            break;
                        }

                        result = true;
                    }
                    break;
                case ActorConditionType.CanCoyoteJump:
                    {
                        CharacterActorComponent characterActorComponent = actor.GetActorComponent<CharacterActorComponent>();
                        result = characterActorComponent != null && characterActorComponent._canCoyoteJump;
                    }
                    break;
                case ActorConditionType.HasWallInput:
                    {
                        EnvironmentActorComponent environmentActorComponent = actor.GetActorComponent<EnvironmentActorComponent>();
                        if (environmentActorComponent == null || environmentActorComponent._wallValid == false)
                        {
                            result = false;
                            break;
                        }

                        InputActorComponent inputActorComponent = actor.GetActorComponent<InputActorComponent>();
                        if(inputActorComponent == null)
                        {
                            result = false;
                            break;
                        }

                        Vector2 inputAxis = inputActorComponent.GetInputAxis();
                        inputAxis.y = 0f;
                        if (inputAxis.sqrMagnitude <= 0.01f)
                        {
                            result = false;
                            break;
                        }

                        Vector2 wallDir = Vector2.zero;
                        Vector3 wallNormal = environmentActorComponent._wallNormal;
                        if (wallNormal.sqrMagnitude > 0.0001f)
                        {
                            wallDir = new Vector2(-wallNormal.x, 0f);
                        }
                        else
                        {
                            Vector3 toWall = environmentActorComponent._wallPosition - actor._transform.position;
                            wallDir = new Vector2(toWall.x, 0f);
                        }

                        if (wallDir.sqrMagnitude <= 0.0001f)
                        {
                            result = false;
                            break;
                        }

                        float dot = Vector2.Dot(inputAxis.normalized, wallDir.normalized);
                        result = dot > 0.1f;
                    }
                    break;
                case ActorConditionType.HasWallVelocity:
                    {
                        EnvironmentActorComponent environmentActorComponent = actor.GetActorComponent<EnvironmentActorComponent>();
                        if (environmentActorComponent == null || environmentActorComponent._wallValid == false)
                        {
                            result = false;
                            break;
                        }

                        CharacterActorComponent characterActorComponent = actor.GetActorComponent<CharacterActorComponent>();
                        if (characterActorComponent == null)
                        {
                            result = false;
                            break;
                        }

                        Vector2 velocity = characterActorComponent._movementController._velocity;
                        velocity.y = 0f;
                        if (velocity.sqrMagnitude <= 0.01f)
                        {
                            result = false;
                            break;
                        }

                        Vector2 wallDir = Vector2.zero;
                        Vector3 wallNormal = environmentActorComponent._wallNormal;
                        if (wallNormal.sqrMagnitude > 0.0001f)
                        {
                            wallDir = new Vector2(-wallNormal.x, 0f);
                        }
                        else
                        {
                            Vector3 toWall = environmentActorComponent._wallPosition - actor._transform.position;
                            wallDir = new Vector2(toWall.x, 0f);
                        }

                        if (wallDir.sqrMagnitude <= 0.0001f)
                        {
                            result = false;
                            break;
                        }

                        float dot = Vector2.Dot(velocity.normalized, wallDir.normalized);
                        result = dot > 0.1f;
                    }
                    break;
                case ActorConditionType.GetValue:
                    {
                        ActorConditionActionValueInput conditionInput = condition._conditionInput as ActorConditionActionValueInput;
                        if (conditionInput == null)
                        {
                            result = false;
                            break;
                        }

                        EventExecutionSource resultSource = conditionInput._source == EventExecutionSource.Count ? source : conditionInput._source;

                        Stat value = actor.GetCustomValue(resultSource, conditionInput._valueNameHash);
                        result = ConditionHelper.CompareValue(value.ToFloat(), conditionInput._compareValue.Resolve(actor, source), conditionInput._compareType);
                    }
                    break;
                case ActorConditionType.VelocityX:
                    {
                        ActorConditionFloatCompareInput conditionInput = condition._conditionInput as ActorConditionFloatCompareInput;
                        CharacterActorComponent characterActorComponent = actor.GetActorComponent<CharacterActorComponent>();
                        if (conditionInput == null || characterActorComponent == null)
                        {
                            result = false;
                            break;
                        }

                        float velocityX = characterActorComponent._movementController._velocity.x;
                        result = ConditionHelper.CompareValue(velocityX, conditionInput._compareValue.Resolve(actor, source), conditionInput._compareType);
                    }
                    break;
                case ActorConditionType.VelocityY:
                    {
                        ActorConditionFloatCompareInput conditionInput = condition._conditionInput as ActorConditionFloatCompareInput;
                        CharacterActorComponent characterActorComponent = actor.GetActorComponent<CharacterActorComponent>();
                        if (conditionInput == null || characterActorComponent == null)
                        {
                            result = false;
                            break;
                        }

                        float velocityY = characterActorComponent._movementController._velocity.y;
                        result = ConditionHelper.CompareValue(velocityY, conditionInput._compareValue.Resolve(actor, source), conditionInput._compareType);
                    }
                    break;
                case ActorConditionType.CheckCooltime:
                    {
                        ActorConditionCooltimeInput conditionInput = condition._conditionInput as ActorConditionCooltimeInput;
                        CooltimeActorComponent cooltimeComponent = actor.GetActorComponent<CooltimeActorComponent>();
                        if (conditionInput == null || cooltimeComponent == null)
                        {
                            result = false;
                            break;
                        }

                        result = cooltimeComponent.IsCooltimeReady((ulong)conditionInput._keyHash, conditionInput._sourceType);
                    }
                    break;
                case ActorConditionType.HasRider:
                    {
                        GimmickActorComponent gimmickActorComponent = actor.GetActorComponent<GimmickActorComponent>();
                        result = gimmickActorComponent != null && gimmickActorComponent._hasRider;
                    }
                    break;
                case ActorConditionType.TrackArrived:
                    {
                        GimmickActorComponent gimmickActorComponent = actor.GetActorComponent<GimmickActorComponent>();
                        if(gimmickActorComponent._currentMovementType != ActorMovementType.Track)
                        {
                            result = false;
                            break;
                        }

                        TrackActorMovement track = gimmickActorComponent._movementController.GetActorMovement(ActorMovementType.Track) as TrackActorMovement;
                        result = track._stoppedOnPoint;
                    }
                    break;

                case ActorConditionType.InInteractionRange:
                    {
                        InteractionActorComponent interaction = actor.GetActorComponent<InteractionActorComponent>();
                        result = interaction != null && interaction._isInOtherInteractionRange;
                    }
                    break;
                case ActorConditionType.WorldLevelEnd:
                    {
                        result = GameMaster.Instance?._worldMapManager?.IsLevelEnding() ?? false;
                    }
                    break;
                case ActorConditionType.WorldLevelStart:
                    {
                        result = GameMaster.Instance?._worldMapManager?.IsLevelStarting() ?? false;
                    }
                    break;
                case ActorConditionType.IsInRoom:
                    {
                        result = GameMaster.Instance._worldMapManager.IsInRoomBoundary(actor.transform.position);
                    }
                    break;
                case ActorConditionType.IsTargetEnemy:
                    {
                        result = actor.GetActorComponent<TargetActorComponent>().IsCurrentTargetEnemy();
                    }
                    break;
                case ActorConditionType.IsInteracting:
                    {
                        InteractionActorComponent interaction = actor.GetActorComponent<InteractionActorComponent>();
                        result = interaction != null && interaction._isSelectableInteractionRunning;
                    }
                    break;
                case ActorConditionType.LastInteractionResult:
                    {
                        InteractionActorComponent interaction = actor.GetActorComponent<InteractionActorComponent>();
                        ActorConditionLastInteractionResultInput conditionInput = condition._conditionInput as ActorConditionLastInteractionResultInput;
                        if (interaction == null || conditionInput == null)
                        {
                            result = false;
                            break;
                        }

                        result = interaction._lastSessionResult == conditionInput._result;
                    }
                    break;
                case ActorConditionType.ArrivePath:
                    {
                        AIActorComponent aiActorComponent = actor.GetActorComponent<AIActorComponent>();
                        if (aiActorComponent == null)
                        {
                            result = false;
                            break;
                        }

                        result = aiActorComponent._arrivePath;
                    }
                    break;
                case ActorConditionType.IsCatcher:
                    {
                        CatchActorComponent catchActorComponent = actor.GetActorComponent<CatchActorComponent>();
                        result = catchActorComponent._catchTargetActorId.IsValid();
                    }
                    break;
                case ActorConditionType.IsCatchTarget:
                    {
                        CatchActorComponent catchActorComponent = actor.GetActorComponent<CatchActorComponent>();
                        result = catchActorComponent._catcherActorId.IsValid();
                    }
                    break;
                case ActorConditionType.IsDead:
                    {
                        result = actor.IsDead();
                    }
                    break;
                default:
                    DebugUtill.Assert(false, $"존재하지 않는 Condition 타입!! [type: {condition._conditionType}]");
                    return false;
            }

            if (condition._conditionInput != null && condition._conditionInput._isNot)
                result = !result;

            return result;
        }

        public static bool ConditionCheckable(ActorConditionType actorConditionType, ActorBase actor)
        {
            if (IsInputControlOnlyCondition(actorConditionType) && actor._effectiveControlType != ActorControlType.Input)
                return false;

            return true;
        }

        public static bool IsInputControlOnlyCondition(ActorConditionType conditionType)
        {
            switch (conditionType)
            {
                case ActorConditionType.InputL:
                case ActorConditionType.InputR:
                case ActorConditionType.InputU:
                case ActorConditionType.InputD:
                case ActorConditionType.HasMoveInput:
                case ActorConditionType.Button:
                case ActorConditionType.HasWallInput:
                    return true;
                default:
                    return false;
            }
        }
    }
}