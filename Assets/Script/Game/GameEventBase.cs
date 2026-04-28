using UnityEngine;
using System;
using UnityEngine.TextCore.Text;
using System.Collections.Generic;
using Unity.Cinemachine;

namespace GameFramework
{
    public enum GameEventType
    {
        CreateSpriteEffect,
        CreateEffect,
        PlayAudio,
        ApplySkill,
        ApplyBuff,
        Attack,
        AttackCatch,
        AttackTarget,
        CatchTarget,
        ExecuteEvent,
        FlashWhite,
        KnockBack,
        WorldImpulse,
        Jump,
        IgnorePlatform,
        TerminateLogic,
        SetAction,
        Log,
        SetDirection,
        ReverseDirection,
        ContinuousJump,
        HitStop,
        CameraShake,
        SpawnCharacter,
        TimeStop,
        FadeIn,
        FadeOut,
        StartNarrative,
        CameraZoomPunch,
        SetActive,
        ReleaseActor,

        // gimmick only
        SetActiveTrigger,
        Respawn,
        ChangeBodyMotionType,
        SendGimmickEvent,
        SetAttackable,
        ChangeGimmickAnimation,

        ValueSet,
        ValueAdd,
        ValueStatSync,
        CacheTargetPosition,
        FindPath,
        EndShot,
        StartShot,
        SpawnGimmick,
        Attach,
        Detach,
        Guard,
        ForceInteraction,
        ExecuteReserveInteraction,
        MarkInteractionSuccess,
        AddExecutorItemToInventory,
        SetWaypoint,
    }

    public enum GameEventTargetType
    {
        Self,
        Target,
    }

    public enum AttachTargetType
    {
        Summoner,
        ContactPoint,
    }

    [Serializable]
    public abstract class GameEventDataBase
    {
        public abstract GameEventType GetEventType();

        [SerializeField] private GameEventTargetType _targetTypeBacking = GameEventTargetType.Self;
        [SerializeField] private int _eventPriorityBacking = 0;

        public GameEventTargetType _targetType { get => _targetTypeBacking; protected set => _targetTypeBacking = value; }
        public int _eventPriority { get => _eventPriorityBacking; protected set => _eventPriorityBacking = value; }

        public void ExecuteEvent(ActorBase actor, in EventExecutionDesc source)
        {
            ActorBase targetActor = GetTargetActor(actor);
            if (targetActor == null)
                return;

            ExecuteEventInner(actor, targetActor, in source);
        }

        public void ExecuteEvent(float currentTime, float endTime, ActorBase actor, in EventExecutionDesc source)
        {
            ActorBase targetActor = GetTargetActor(actor);
            if (targetActor == null)
                return;

            ExecuteEventProgressInner(currentTime, endTime, actor, targetActor, in source);
        }

        public void ExecuteEventStart(float startTime, float endTime, ActorBase actor, in EventExecutionDesc source)
        {
            ActorBase targetActor = GetTargetActor(actor);
            if (targetActor == null)
                return;

            ExecuteEventProgressStartInner(startTime, endTime, actor, targetActor, in source);
        }

        public void ExecuteEventToTarget(ActorBase executor, ActorBase target, in EventExecutionDesc source)
        {
            if(_targetType == GameEventTargetType.Target)
                ExecuteEventInner(executor, target, in source);
            else
                ExecuteEventInner(executor, executor, in source);
        }

        public void ExecuteEventEnd(float endTime, ActorBase executor, ActorBase target, in EventExecutionDesc source)
        {
            ExecuteEventProgressEndInner(endTime, executor, target, in source);
        }


        private ActorBase GetTargetActor(ActorBase actor)
        {
            switch (_targetType)
            {
                case GameEventTargetType.Self:
                    return actor;
                case GameEventTargetType.Target:
                    {
                        return actor.GetActorComponent<TargetActorComponent>()?.GetEffectiveTargetActor();
                    }
                default:
                    DebugUtill.Assert(false, $"알 수 없는 게임 이벤트 타겟 타입입니다. [GameEventTargetType: {_targetType}]");
                    return null;
            }
        }

        public virtual void ExecuteEventProgressStartInner(float startTime, float endTime, ActorBase executor, ActorBase target, in EventExecutionDesc source){}
        public virtual void ExecuteEventProgressInner(float currentTime, float endTime, ActorBase executor, ActorBase target, in EventExecutionDesc source){}
        public virtual void ExecuteEventProgressEndInner(float endTime, ActorBase executor, ActorBase target, in EventExecutionDesc source){}
        public abstract void ExecuteEventInner(ActorBase executor, ActorBase target, in EventExecutionDesc source);

#if UNITY_EDITOR
        public abstract string GetEditorDescription();

        public void SetEventPriority(int priority)
        {
            _eventPriority = priority;
        }

        public void SetTargetType(GameEventTargetType targetType)
        {
            _targetType = targetType;
        }

        public static GameEventDataBase Clone(GameEventDataBase original)
        {
            if (original == null) return null;

            GameEventDataBase clone = CreateGameEventData(original.GetEventType());

            // Copy fields across the full inheritance chain (private base fields included).
            const System.Reflection.BindingFlags flags =
                System.Reflection.BindingFlags.Public |
                System.Reflection.BindingFlags.NonPublic |
                System.Reflection.BindingFlags.Instance |
                System.Reflection.BindingFlags.DeclaredOnly;

            Type t = original.GetType();
            while (t != null)
            {
                var fields = t.GetFields(flags);
                for (int i = 0; i < fields.Length; i++)
                {
                    var field = fields[i];
                    field.SetValue(clone, field.GetValue(original));
                }

                t = t.BaseType;
            }

            return clone;
        }

        public static GameEventDataBase CreateGameEventData(GameEventType gameEventType)
        {
            string className = $"GameFramework.GameEventData_{gameEventType}";
            Type type = System.Reflection.Assembly.GetExecutingAssembly().GetType(className);

            if (type != null)
            {
                return (GameEventDataBase)Activator.CreateInstance(type);
            }

            DebugUtill.Assert(false, $"알 수 없는 게임 이벤트 타입입니다. [GameEventType: {gameEventType}]");
            return null;
        }
#endif
    }

    [Serializable]
    public class GameEventData_CreateSpriteEffect : GameEventDataBase
    {
        public override GameEventType GetEventType() => GameEventType.CreateSpriteEffect;

        public SpriteSheetPack _animationData = null;
        public string _animationName = "";
        public EffectPositionType _positionType = EffectPositionType.Self;
        public CustomFloat _duration;
        public CustomFloat _rotation;
        public Vector2 _offset = Vector2.zero;
        public bool _flip = false;

        public override void ExecuteEventInner(ActorBase executor, ActorBase target, in EventExecutionDesc source)
        {
            GameMaster.Instance._effectManager.CreateSpriteEffect(target, this);
        }

#if UNITY_EDITOR
        public override string GetEditorDescription()
        {
            return "Sprite Effect를 생성합니다. xml에서는 사용 불가능";
        }
#endif
    }

    [Serializable]
    public class GameEventData_CreateEffect : GameEventDataBase
    {
        public override GameEventType GetEventType() => GameEventType.CreateEffect;

        [LoadStringToHash("EffectKey")] public uint _effectKeyHash = 0;
        public ActorPositionType _positionType = ActorPositionType.Self;
        public Vector2 _offset = Vector2.zero;
        public CustomFloat _rotation;
        public bool _flip = false;

        public override void ExecuteEventInner(ActorBase executor, ActorBase target, in EventExecutionDesc source)
        {
            if (_effectKeyHash == 0)
                return;

            Vector3 position = target.TryGetActorPosition(_positionType, out Vector3 outPosition) ? outPosition : target._transform.position;

            CharacterActorComponent characterComponent = target != null ? target.GetActorComponent<CharacterActorComponent>() : null;
            bool flipX = characterComponent != null && characterComponent._flipState;

            position += _flip && flipX ? new Vector3(-_offset.x, _offset.y, 0f) : (Vector3)_offset;


            float rotationValue = _rotation.Resolve(target, source);
            Quaternion rotation = Quaternion.Euler(0f, 0f, flipX ? -rotationValue : rotationValue);
            GameMaster.Instance?._effectManager?.CreateEffect(_effectKeyHash, position, rotation, _flip && flipX);
        }

#if UNITY_EDITOR
        public override string GetEditorDescription()
        {
            return "EffectInfo에 등록된 이펙트를 생성합니다.";
        }
#endif
    }

    [Serializable]
    public class GameEventData_PlayAudio : GameEventDataBase
    {
        public override GameEventType GetEventType() => GameEventType.PlayAudio;

        public string _resourcePath = "";

        public override void ExecuteEventInner(ActorBase executor, ActorBase target, in EventExecutionDesc source)
        {
            if (string.IsNullOrWhiteSpace(_resourcePath))
                return;

            GameMaster.Instance?._audioManager?.PlayAudio(_resourcePath);
        }

#if UNITY_EDITOR
        public override string GetEditorDescription()
        {
            return "Resources 경로의 AudioClip을 재생합니다";
        }
#endif
    }

    [Serializable]
    public class GameEventData_ApplySkill : GameEventDataBase
    {
        public override GameEventType GetEventType() => GameEventType.ApplySkill;

        public string _skillName = "";

        public override void ExecuteEventInner(ActorBase executor, ActorBase target, in EventExecutionDesc source)
        {
            var skillInfo = GameMaster.Instance._skillInfoData.FindSkillInfo(_skillName);
            if (skillInfo == null)
            {
                DebugUtill.Assert(false, $"스킬 정보를 찾을 수 없습니다. [SkillName: {_skillName}]");
                return;
            }

            target?.GetActorComponent<SkillActorComponent>()?.ApplySkillFromSource(executor, skillInfo, new SkillApplySource(SkillApplySourceType.Direct));
        }

#if UNITY_EDITOR
        public override string GetEditorDescription()
        {
            return "Skill을 적용합니다";
        }
#endif
    }

    [Serializable]
    public class GameEventData_ApplyBuff : GameEventDataBase
    {
        public override GameEventType GetEventType() => GameEventType.ApplyBuff;

        [LoadStringToHash("BuffKey")] public uint _buffNameHash = 0;

        public override void ExecuteEventInner(ActorBase executor, ActorBase target, in EventExecutionDesc source)
        {
            var buffInfo = GameMaster.Instance._buffInfoData.FindBuffInfo(_buffNameHash);
            target?.GetActorComponent<SkillActorComponent>()?.ApplyBuff(executor, buffInfo, null);
        }

#if UNITY_EDITOR
        public override string GetEditorDescription()
        {
            return "Buff를 적용합니다";
        }
#endif
    }

    [Serializable]
    public class GameEventData_Attack : GameEventDataBase
    {
        public override GameEventType GetEventType() => GameEventType.Attack;

        public string _skillName = "";
        public CustomVector2 _range;
        public CustomVector2 _offset;
        public bool _hitTerrain = false;
        public bool _applyBounce = false;

        public override void ExecuteEventProgressStartInner(float startTime, float endTime, ActorBase executor, ActorBase target, in EventExecutionDesc source)
        {
            base.ExecuteEventProgressStartInner(startTime, endTime, executor, target, in source);

            var skillInfo = GameMaster.Instance._skillInfoData.FindSkillInfo(_skillName);
            if (skillInfo == null)
            {
                DebugUtill.Assert(false, $"스킬 정보를 찾을 수 없습니다. [SkillName: {_skillName}]");
                return;
            }

            bool flip = false;
            if(target._actorType == ActorType.Character)
            {
                CharacterActorComponent characterComponent = target.GetActorComponent<CharacterActorComponent>();
                flip = characterComponent != null && characterComponent._flipState;
            }

            float duration = endTime - startTime;
            target?.GetActorComponent<AttackActorComponent>().RequestAttack(skillInfo, _range.Resolve(target,source), _offset.Resolve(target,source), target._direction, duration, flip, _hitTerrain, _applyBounce);
        }

        public override void ExecuteEventInner(ActorBase executor, ActorBase target, in EventExecutionDesc source)
        {
            if(source._isContinuousEvent)
                return;

            var skillInfo = GameMaster.Instance._skillInfoData.FindSkillInfo(_skillName);
            if (skillInfo == null)
            {
                DebugUtill.Assert(false, $"스킬 정보를 찾을 수 없습니다. [SkillName: {_skillName}]");
                return;
            }

            bool flip = false;
            if(target._actorType == ActorType.Character)
            {
                CharacterActorComponent characterComponent = target.GetActorComponent<CharacterActorComponent>();
                flip = characterComponent != null && characterComponent._flipState;
            }

            target?.GetActorComponent<AttackActorComponent>().RequestAttack(skillInfo, _range.Resolve(target,source), _offset.Resolve(target,source), target._direction, 0f, flip, _hitTerrain, _applyBounce);
        }

#if UNITY_EDITOR
        public override string GetEditorDescription()
        {
            return "일정 범위 내에 Attack을 수행합니다. 맞춘 대상을 Target으로 Skill의 OnAttack으로 등록된 이벤트를 실행합니다";
        }
#endif
    }

    [Serializable]
    public class GameEventData_AttackCatch : GameEventDataBase
    {
        public override GameEventType GetEventType() => GameEventType.AttackCatch;

        public string _skillName = "";
        public CustomVector2 _range;
        public CustomVector2 _offset;
        public CustomVector2 _catchOffset;
        public bool _hitTerrain = false;
        public bool _applyBounce = false;
        public bool _applySkillOnCatch = false;

        public override void ExecuteEventProgressStartInner(float startTime, float endTime, ActorBase executor, ActorBase target, in EventExecutionDesc source)
        {
            base.ExecuteEventProgressStartInner(startTime, endTime, executor, target, in source);
            ExecuteAttackCatch(executor, target, in source, endTime - startTime);
        }

        public override void ExecuteEventInner(ActorBase executor, ActorBase target, in EventExecutionDesc source)
        {
            if (source._isContinuousEvent)
                return;

            ExecuteAttackCatch(executor, target, in source, 0f);
        }

        private void ExecuteAttackCatch(ActorBase executor, ActorBase target, in EventExecutionDesc source, float duration)
        {
            SkillInfo skillInfo = null;
            if (_applySkillOnCatch)
            {
                skillInfo = GameMaster.Instance._skillInfoData.FindSkillInfo(_skillName);
                if (skillInfo == null)
                {
                    DebugUtill.Assert(false, $"스킬 정보를 찾을 수 없습니다. [SkillName: {_skillName}]");
                    return;
                }
            }

            bool flip = false;
            if (target._actorType == ActorType.Character)
            {
                CharacterActorComponent characterComponent = target.GetActorComponent<CharacterActorComponent>();
                flip = characterComponent != null && characterComponent._flipState;
            }

            target?.GetActorComponent<AttackActorComponent>()?.RequestAttackCatch(
                skillInfo,
                _range.Resolve(target, source),
                _offset.Resolve(target, source),
                _catchOffset.Resolve(target, source),
                target._direction,
                duration,
                flip,
                _hitTerrain,
                _applyBounce,
                _applySkillOnCatch);
        }

#if UNITY_EDITOR
        public override string GetEditorDescription()
        {
            return "일정 범위 내 최초 대상을 Catch합니다. 필요하면 Catch 성공 시 Skill 적용도 수행합니다";
        }
#endif
    }

    [Serializable]
    public class GameEventData_CatchTarget : GameEventDataBase
    {
        public override GameEventType GetEventType() => GameEventType.CatchTarget;

        public CustomVector2 _catchOffset;

        public override void ExecuteEventInner(ActorBase executor, ActorBase target, in EventExecutionDesc source)
        {
            ActorBase targetActor = target.GetActorComponent<TargetActorComponent>().GetEffectiveTargetActor();
            if(targetActor == null)
                return;
            
            target.GetActorComponent<CatchActorComponent>().TryStartCatch(targetActor, _catchOffset.Resolve(target, source));
        }

#if UNITY_EDITOR
        public override string GetEditorDescription()
        {
            return "일정 범위 내 최초 대상을 Catch합니다. 필요하면 Catch 성공 시 Skill 적용도 수행합니다";
        }
#endif
    }

    [Serializable]
    public class GameEventData_Guard : GameEventDataBase
    {
        public override GameEventType GetEventType() => GameEventType.Guard;

        public AttackLevel _defenceLevel = AttackLevel.Light;
        public CustomVector2 _range;
        public CustomVector2 _offset;
        public CustomFloat _defenceAngle = new CustomFloat(0f);
        public CustomFloat _parryDuration = new CustomFloat(0f);

        public override void ExecuteEventProgressStartInner(float startTime, float endTime, ActorBase executor, ActorBase target, in EventExecutionDesc source)
        {
            base.ExecuteEventProgressStartInner(startTime, endTime, executor, target, in source);

            float duration = endTime - startTime;
            target?.GetActorComponent<AttackActorComponent>().RequestDefence(_defenceLevel, _range.Resolve(target,source), _offset.Resolve(target,source), _defenceAngle.Resolve(target,source), duration, _parryDuration.Resolve(target,source));
        }

        public override void ExecuteEventInner(ActorBase executor, ActorBase target, in EventExecutionDesc source)
        {
            //target?.GetActorComponent<AttackActorComponent>().RequestDefence(_defenceLevel, _range, _offset, 0f);
        }

#if UNITY_EDITOR
        public override string GetEditorDescription()
        {
            return "Defence 영역을 설정합니다. ParryDuration이 남아 있으면 패리, 아니면 일반 방어를 수행합니다";
        }
#endif
    }

    [Serializable]
    public class GameEventData_AttackTarget : GameEventDataBase
    {
        public override GameEventType GetEventType() => GameEventType.AttackTarget;

        public string _skillName = "";
        public Vector2 _range;
        public Vector2 _offset;
        public ActorPositionType _positionType = ActorPositionType.Self;

        public override void ExecuteEventInner(ActorBase executor, ActorBase target, in EventExecutionDesc source)
        {
            var skillInfo = GameMaster.Instance._skillInfoData.FindSkillInfo(_skillName);
            if (skillInfo == null)
            {
                DebugUtill.Assert(false, $"스킬 정보를 찾을 수 없습니다. [SkillName: {_skillName}]");
                return;
            }

            executor.GetActorComponent<AttackActorComponent>().ProcessAttackTarget(skillInfo, _offset, _range, AttackLevel.Light, _positionType, target);
        }

#if UNITY_EDITOR
        public override string GetEditorDescription()
        {
            return "현재 Target을 직접 공격 합니다. Skill의 OnAttack으로 등록된 이벤트를 실행합니다";
        }
#endif
    }

    [Serializable]
    public class GameEventData_ExecuteEvent : GameEventDataBase
    {
        public override GameEventType GetEventType() => GameEventType.ExecuteEvent;

        [LoadStringToHash("Event")] public uint _eventRegistryID = 0;

        public override void ExecuteEventInner(ActorBase executor, ActorBase target, in EventExecutionDesc source)
        {
            if(target._actorType == ActorType.Character)
            {
                target.GetActorComponent<CharacterActorComponent>().ExecuteActionEventRegistry(_eventRegistryID);
            }
            else
            {
                target.GetActorComponent<GimmickActorComponent>().ExecuteGimmickEvent(_eventRegistryID);
            }
        }

#if UNITY_EDITOR
        public override string GetEditorDescription()
        {
            return "Event Registry를 명시적으로 호출합니다";
        }
#endif
    }

    [Serializable]
    public class GameEventData_FlashWhite : GameEventDataBase
    {
        public override GameEventType GetEventType() => GameEventType.FlashWhite;

        public CustomFloat _duration = new CustomFloat(0.3f);

        public override void ExecuteEventInner(ActorBase executor, ActorBase target, in EventExecutionDesc source)
        {
            target?.GetActorComponent<RenderActorComponent>().FlashWhite(_duration.Resolve(executor, source));
        }

#if UNITY_EDITOR
        public override string GetEditorDescription()
        {
            return "일정 시간동안 플래시 효과를 줍니다";
        }
#endif
    }

    [Serializable]
    public class GameEventData_KnockBack : GameEventDataBase
    {
        public override GameEventType GetEventType() => GameEventType.KnockBack;

        public ActorDirectionGetType _directionGetType = ActorDirectionGetType.Forward;
        public CustomFloat _force = new CustomFloat(1.0f);
        public CustomFloat _angle = new CustomFloat(0f);

        public override void ExecuteEventInner(ActorBase executor, ActorBase target, in EventExecutionDesc source)
        {
            Vector3 direction = Vector3.zero;
            float angle = _angle.Resolve(executor, source);

            if(executor._actorType == ActorType.Character)
            {
                CharacterActorComponent characterActorComponent = executor.GetActorComponent<CharacterActorComponent>();
                direction = characterActorComponent.GetCharacterDirection(_directionGetType);
                if(characterActorComponent._flipState)
                    angle = -angle;
            }
            else
            {
                direction = executor._direction;
            }

            direction = Quaternion.Euler(0f, 0f, angle) * direction;
            target?.GetActorComponent<CharacterActorComponent>()._movementController.AddVelocity(direction * _force.Resolve(executor, source));
        }

#if UNITY_EDITOR
        public override string GetEditorDescription()
        {
            return "대상을 정해진 방향으로 밀어냅니다";
        }
#endif
    }

    [Serializable]
    public class GameEventData_WorldImpulse : GameEventDataBase
    {
        public override GameEventType GetEventType() => GameEventType.WorldImpulse;

        public ActorPositionType _positionType = ActorPositionType.Self;
        public CustomVector2 _offset;
        public CustomFloat _radius = new CustomFloat(1f);
        public CustomFloat _force = new CustomFloat(1f);

        public override void ExecuteEventInner(ActorBase executor, ActorBase target, in EventExecutionDesc source)
        {
            if (target == null)
                return;

            if (target.TryGetActorPosition(_positionType, out Vector3 worldPosition) == false)
                return;

            Vector2 centerPosition = (Vector2)worldPosition + _offset.Resolve(executor, source);
            PhysicsExtension.AddWorldImpulse(centerPosition, _radius.Resolve(executor, source), _force.Resolve(executor, source));
        }

#if UNITY_EDITOR
        public override string GetEditorDescription()
        {
            return "지정 위치를 중심으로 반경 내 Dynamic Rigidbody2D에 바깥 방향 impulse를 적용합니다";
        }
#endif
    }

    [Serializable]
    public class GameEventData_Jump : GameEventDataBase
    {
        public override GameEventType GetEventType() => GameEventType.Jump;

        public CustomFloat _jumpHeight = new CustomFloat(1.0f);

        public override void ExecuteEventInner(ActorBase executor, ActorBase target, in EventExecutionDesc source)
        {
            target?.GetActorComponent<CharacterActorComponent>().Jump(_jumpHeight.Resolve(executor, source));
        }

#if UNITY_EDITOR
        public override string GetEditorDescription()
        {
            return "캐릭터를 점프시킵니다";
        }
#endif
    }

    [Serializable]
    public class GameEventData_IgnorePlatform : GameEventDataBase
    {
        public override GameEventType GetEventType() => GameEventType.IgnorePlatform;

        public override void ExecuteEventInner(ActorBase executor, ActorBase target, in EventExecutionDesc source)
        {
            target?.GetActorComponent<CharacterActorComponent>().IgnorePlatform();
        }

#if UNITY_EDITOR
        public override string GetEditorDescription()
        {
            return "현재 딛고있는 플랫폼을 무시하고 떨어지게 합니다";
        }
#endif
    }

    [Serializable]
    public class GameEventData_TerminateLogic : GameEventDataBase
    {
        public override GameEventType GetEventType() => GameEventType.TerminateLogic;

        public override void ExecuteEventInner(ActorBase executor, ActorBase target, in EventExecutionDesc source)
        {
            target?.GetActorComponent<AIActorComponent>()?.TerminateLogic();
        }

#if UNITY_EDITOR
        public override string GetEditorDescription()
        {
            return "캐릭터의 AI 로직을 강제 종료합니다";
        }
#endif
    }

    [Serializable]
    public class GameEventData_CacheTargetPosition : GameEventDataBase
    {
        public override GameEventType GetEventType() => GameEventType.CacheTargetPosition;

        public override void ExecuteEventInner(ActorBase executor, ActorBase target, in EventExecutionDesc source)
        {
            target?.GetActorComponent<TargetActorComponent>()?.CacheCurrentTargetPosition();
        }

#if UNITY_EDITOR
        public override string GetEditorDescription()
        {
            return "현재 Target 위치를 1회 캐시합니다. CachedTarget PositionType으로만 조회할 수 있습니다";
        }
#endif
    }

    [Serializable]
    public class GameEventData_SetWaypoint : GameEventDataBase
    {
        public override GameEventType GetEventType() => GameEventType.SetWaypoint;

        public Vector2 _offset = Vector2.zero;

        public override void ExecuteEventInner(ActorBase executor, ActorBase target, in EventExecutionDesc source)
        {
            if (target == null)
                return;

            target.SetWaypointPosition(target._transform.position + (Vector3)_offset);
        }

#if UNITY_EDITOR
        public override string GetEditorDescription()
        {
            return "현재 위치를 Waypoint로 저장합니다. Offset을 더한 위치를 PositionType Waypoint로 조회할 수 있습니다";
        }
#endif
    }

    [Serializable]
    public class GameEventData_FindPath : GameEventDataBase
    {
        public override GameEventType GetEventType() => GameEventType.FindPath;

        public ActorPositionType _targetPositionType = ActorPositionType.Target;
        public CustomFloat _pathMoveSpeed = new CustomFloat(-1f);
        public Vector2 _offset = Vector2.zero;
        public bool _useTargetDirection = false;

        public override void ExecuteEventInner(ActorBase executor, ActorBase target, in EventExecutionDesc source)
        {
            AIActorComponent aiActorComponent = target?.GetActorComponent<AIActorComponent>();
            if (aiActorComponent == null)
                return;

            float pathMoveSpeed = _pathMoveSpeed.Resolve(executor, source);
            if (_offset != Vector2.zero || _useTargetDirection)
                aiActorComponent.FindPath(_targetPositionType, _offset, _useTargetDirection, pathMoveSpeed);
            else
                aiActorComponent.FindPath(_targetPositionType, pathMoveSpeed);
        }

#if UNITY_EDITOR
        public override string GetEditorDescription()
        {
            return "대상 위치로 길찾기를 수행합니다";
        }
#endif
    }

    [Serializable]
    public class GameEventData_SetAction : GameEventDataBase
    {
        public override GameEventType GetEventType() => GameEventType.SetAction;

        [LoadStringToHash("ActionName")] public uint _actionNameHash = 0u;

        public override void ExecuteEventInner(ActorBase executor, ActorBase target, in EventExecutionDesc source)
        {
            target?.GetActorComponent<CharacterActorComponent>().SetAction(_actionNameHash);
        }

#if UNITY_EDITOR
        public override string GetEditorDescription()
        {
            return "캐릭터의 액션을 변경합니다";
        }
#endif
    }

    [Serializable]
    public class GameEventData_Log : GameEventDataBase
    {
        public override GameEventType GetEventType() => GameEventType.Log;

        public string _log = "";

        public override void ExecuteEventInner(ActorBase executor, ActorBase target, in EventExecutionDesc source)
        {
            Debug.Log(_log);
        }

#if UNITY_EDITOR
        public override string GetEditorDescription()
        {
            return "콘솔에 로그를 출력합니다";
        }
#endif
    }

    [Serializable]
    public class GameEventData_SetDirection : GameEventDataBase
    {
        public override GameEventType GetEventType() => GameEventType.SetDirection;

        public ActorDirectionGetType _directionGetType;

        public override void ExecuteEventInner(ActorBase executor, ActorBase target, in EventExecutionDesc source)
        {
            if(target == null)
                return;

            CharacterActorComponent characterComponent = target.GetActorComponent<CharacterActorComponent>();
            characterComponent._characterDirection = characterComponent.GetCharacterDirection(_directionGetType);
        }

#if UNITY_EDITOR
        public override string GetEditorDescription()
        {
            return "캐릭터의 방향을 설정합니다";
        }
#endif
    }

    [Serializable]
    public class GameEventData_ReverseDirection : GameEventDataBase
    {
        public override GameEventType GetEventType() => GameEventType.ReverseDirection;

        public override void ExecuteEventInner(ActorBase executor, ActorBase target, in EventExecutionDesc source)
        {
            if(target == null)
                return;

            CharacterActorComponent characterComponent = target.GetActorComponent<CharacterActorComponent>();
            characterComponent._characterDirection = -characterComponent._characterDirection;
        }

#if UNITY_EDITOR
        public override string GetEditorDescription()
        {
            return "캐릭터의 방향을 반전시킵니다";
        }
#endif
    }

    [Serializable]
    public class GameEventData_ContinuousJump : GameEventDataBase
    {
        public override GameEventType GetEventType() => GameEventType.ContinuousJump;

        public CustomFloat _jumpHeight = new CustomFloat(1.0f);
        public CustomFloat _jumpEndHeight = new CustomFloat(-1f);

        public override void ExecuteEventInner(ActorBase executor, ActorBase target, in EventExecutionDesc source)
        {
            DebugUtill.Assert(false, "ContinuousJump는 시작과 끝이 있어야 합니다");
        }

        public override void ExecuteEventProgressInner(float currentTime, float endTime, ActorBase executor, ActorBase target, in EventExecutionDesc source)
        {
            base.ExecuteEventProgressInner(currentTime, endTime, executor, target, in source);

            float jumpHeight = _jumpHeight.Resolve(executor, source);
            float jumpEndHeight = _jumpEndHeight.Resolve(executor, source);

            if(jumpHeight <= 0f)
                return;

            float speed = 0f;
            if(jumpEndHeight <= 0f)
            {
                float gravity = GlobalVariables.Instance.gv_Gravity;
                float gravityTime = gravity * endTime;
                float discriminant = (gravityTime * gravityTime) - (2f * gravity * jumpHeight);

                if (discriminant < 0f)
                    discriminant = 0f;

                speed = gravityTime + Mathf.Sqrt(discriminant);
            }
            else
            {
                speed = jumpHeight / endTime;
            }
            
            target?.GetActorComponent<CharacterActorComponent>().ContinuousJump(speed);
        }

        public override void ExecuteEventProgressEndInner(float endTime, ActorBase executor, ActorBase target, in EventExecutionDesc source)
        {
            float jumpEndHeight = _jumpEndHeight.Resolve(executor, source);
            if(jumpEndHeight <= 0f)
                return;

            float gravity = GlobalVariables.Instance.gv_Gravity;
            float speed = Mathf.Sqrt(-2f * gravity * jumpEndHeight);

            target?.GetActorComponent<CharacterActorComponent>().ContinuousJump(speed);
        }

#if UNITY_EDITOR
        public override string GetEditorDescription()
        {
            return "이벤트를 실행하는 동안 지속적으로 점프를 수행합니다. 이벤트가 종료되면 지정된 높이만큼 다시 점프합니다.";
        }
#endif
    }

    [Serializable]
    public class GameEventData_HitStop : GameEventDataBase
    {
        public override GameEventType GetEventType() => GameEventType.HitStop;

        public CustomFloat _timeScale;
        public CustomFloat _duration = new CustomFloat(0.1f);
        public bool _continuous = false;

        public override void ExecuteEventInner(ActorBase executor, ActorBase target, in EventExecutionDesc source)
        {
            float timeScale = _timeScale.Resolve(executor, source);
            float duration = _duration.Resolve(executor, source);
            executor.SetTimeScale(timeScale, duration, _continuous);
            target?.SetTimeScale(timeScale, duration, _continuous);
        }

#if UNITY_EDITOR
        public override string GetEditorDescription()
        {
            return "대상과 자신의 시간을 일시정지 시킵니다";
        }
#endif
    }

    [Serializable]
    public class GameEventData_CameraShake : GameEventDataBase
    {
        public override GameEventType GetEventType() => GameEventType.CameraShake;

        public string _impulseName = "";
        public ActorDirectionGetType _directionGetType = ActorDirectionGetType.Forward;

        public override void ExecuteEventInner(ActorBase executor, ActorBase target, in EventExecutionDesc source)
        {
            CinemachineImpulseDefinition impulseDefinition = GameMaster.Instance._cameraImpulseData.FindImpulseDefinition(_impulseName);
            if(impulseDefinition == null)
            {
                DebugUtill.Assert(false, $"카메라 임펄스 정의를 찾을 수 없습니다. [ImpulseName: {_impulseName}]");
                return;
            }

            Vector3 direction = target._direction;
            impulseDefinition.CreateEvent(target._transform.position, direction);
        }

#if UNITY_EDITOR
        public override string GetEditorDescription()
        {
            return "CameraImpulseData에 등록된 카메라 쉐이크를 실행합니다";
        }
#endif
    }

    [Serializable]
    public class GameEventData_SpawnCharacter : GameEventDataBase
    {
        public override GameEventType GetEventType() => GameEventType.SpawnCharacter;

        public string _characterKey = "";

        public override void ExecuteEventInner(ActorBase executor, ActorBase target, in EventExecutionDesc source)
        {
            GameMaster.Instance._actorManager.CreateCharacterActor(_characterKey, GameMaster.Instance._worldMapManager._currentRoomId, executor._transform.position, executor._actorId);
        }

#if UNITY_EDITOR
        public override string GetEditorDescription()
        {
            return "캐릭터를 스폰합니다";
        }
#endif
    }

    [Serializable]
    public class GameEventData_SetActive : GameEventDataBase
    {
        public override GameEventType GetEventType() => GameEventType.SetActive;

        public bool _active = false;

        public override void ExecuteEventInner(ActorBase executor, ActorBase target, in EventExecutionDesc source)
        {
            target?.gameObject.SetActive(_active);
        }

#if UNITY_EDITOR
        public override string GetEditorDescription()
        {
            return "대상 GameObject의 활성 상태를 설정합니다";
        }
#endif
    }

    [Serializable]
    public class GameEventData_ValueSet : GameEventDataBase
    {
        public override GameEventType GetEventType() => GameEventType.ValueSet;

        public EventExecutionSource _source = EventExecutionSource.Count;
        [LoadStringToHash("Name")] public uint _valueNameHash = 0;
        public Stat _value = Stat.k0;

        public override void ExecuteEventInner(ActorBase executor, ActorBase target, in EventExecutionDesc source)
        {
            target.SetCustomValue(_source == EventExecutionSource.Count ? source._source : _source, _valueNameHash, _value);
        }

#if UNITY_EDITOR
        public override string GetEditorDescription()
        {
            return "CustomValue 값을 설정합니다";
        }
#endif
    }

    [Serializable]
    public class GameEventData_ValueAdd : GameEventDataBase
    {
        public override GameEventType GetEventType() => GameEventType.ValueAdd;

        public EventExecutionSource _source = EventExecutionSource.Count;
        [LoadStringToHash("Name")] public uint _valueNameHash = 0;
        public Stat _value = Stat.k0;

        public override void ExecuteEventInner(ActorBase executor, ActorBase target, in EventExecutionDesc source)
        {
            target?.AddCustomValue(_source == EventExecutionSource.Count ? source._source : _source, _valueNameHash, _value);
        }

#if UNITY_EDITOR
        public override string GetEditorDescription()
        {
            return "CustomValue 값을 증감합니다";
        }
#endif
    }

    [Serializable]
    public class GameEventData_ValueStatSync : GameEventDataBase
    {
        public override GameEventType GetEventType() => GameEventType.ValueStatSync;

        public EventExecutionSource _source = EventExecutionSource.Count;
        [LoadStringToHash("Name")] public uint _valueNameHash = 0;
        public StatusType _status = StatusType.HP;

        public override void ExecuteEventInner(ActorBase executor, ActorBase target, in EventExecutionDesc source)
        {
            StatusActorComponent statusComponent = target?.GetActorComponent<StatusActorComponent>();
            if (statusComponent == null)
                return;

            Stat statValue = statusComponent.GetStat(_status);
            target?.SetCustomValue(_source == EventExecutionSource.Count ? source._source : _source, _valueNameHash, statValue);
        }

#if UNITY_EDITOR
        public override string GetEditorDescription()
        {
            return "Status 값을 CustomValue에 동기화합니다";
        }
#endif
    }

    [Serializable]
    public class GameEventData_SetActiveTrigger : GameEventDataBase
    {
        public override GameEventType GetEventType() => GameEventType.SetActiveTrigger;

        [LoadStringToHash("Key")] public uint _triggerKeyHash = 0;
        public bool _active = false;

        public override void ExecuteEventInner(ActorBase executor, ActorBase target, in EventExecutionDesc source)
        {
            target?.GetActorComponent<GimmickActorComponent>().SetActiveTrigger(_triggerKeyHash, _active);
        }

#if UNITY_EDITOR
        public override string GetEditorDescription()
        {
            return "기믹의 트리거를 활성/비활성화 합니다";
        }
#endif
    }

    [Serializable]
    public class GameEventData_ChangeGimmickAnimation : GameEventDataBase
    {
        public override GameEventType GetEventType() => GameEventType.ChangeGimmickAnimation;

        public string _animationName = "";
        public CustomFloat _actionTime;

        public override void ExecuteEventInner(ActorBase executor, ActorBase target, in EventExecutionDesc source)
        {
            target?.GetActorComponent<GimmickActorComponent>()?.ChangeAnimation(_animationName, _actionTime.Resolve(executor, source));
        }
#if UNITY_EDITOR
        public override string GetEditorDescription()
        {
            return "기믹의 애니메이션을 변경합니다";
        }
#endif
    }

    [Serializable]
    public class GameEventData_Respawn : GameEventDataBase
    {
        public override GameEventType GetEventType() => GameEventType.Respawn;

        public override void ExecuteEventInner(ActorBase executor, ActorBase target, in EventExecutionDesc source)
        {
            if(target._controlType != ActorControlType.Input)
                return;

            if (GameMaster.Instance?._worldMapManager == null)
                return;

            GameMaster.Instance._worldMapManager.RequestRespawnActor(target, target._transform.position, 0.5f, 0.2f, 0.5f);
        }

#if UNITY_EDITOR
        public override string GetEditorDescription()
        {
            return "플레이어를 리스폰합니다";
        }
#endif
    }

    [Serializable]
    public class GameEventData_TimeStop : GameEventDataBase
    {
        public override GameEventType GetEventType() => GameEventType.TimeStop;

        public CustomFloat _timeScale;
        public CustomFloat _duration = new CustomFloat(0.1f);
        public CustomFloat _resumeDuration = new CustomFloat(0.1f);

        public override void ExecuteEventInner(ActorBase executor, ActorBase target, in EventExecutionDesc source)
        {
            GameMaster.Instance?._globalTimer?.RequestTimeStop(_timeScale.Resolve(executor, source), _duration.Resolve(executor, source), _resumeDuration.Resolve(executor, source));
        }

#if UNITY_EDITOR
        public override string GetEditorDescription()
        {
            return "전체 시간을 일시정지 시킵니다";
        }
#endif
    }

    [Serializable]
    public class GameEventData_FadeIn : GameEventDataBase
    {
        public override GameEventType GetEventType() => GameEventType.FadeIn;

        public CustomFloat _duration = new CustomFloat(0.2f);
        public EasingType _easingType = EasingType.Linear;

        public override void ExecuteEventInner(ActorBase executor, ActorBase target, in EventExecutionDesc source)
        {
            GameMaster.Instance._uiManager.FadeIn(_duration.Resolve(executor, source), _easingType);
        }

#if UNITY_EDITOR
        public override string GetEditorDescription()
        {
            return "화면을 페이드 인 시킵니다";
        }
#endif
    }

    [Serializable]
    public class GameEventData_FadeOut : GameEventDataBase
    {
        public override GameEventType GetEventType() => GameEventType.FadeOut;

        public CustomFloat _duration = new CustomFloat(0.2f);
        public EasingType _easingType = EasingType.Linear;

        public override void ExecuteEventInner(ActorBase executor, ActorBase target, in EventExecutionDesc source)
        {
            GameMaster.Instance._uiManager.FadeOut(_duration.Resolve(executor, source), _easingType);
        }

#if UNITY_EDITOR
        public override string GetEditorDescription()
        {
            return "화면을 페이드 아웃 시킵니다";
        }
#endif
    }

    [Serializable]
    public class GameEventData_StartNarrative : GameEventDataBase
    {
        public override GameEventType GetEventType() => GameEventType.StartNarrative;

        public string _resourcePath = string.Empty;

        public override void ExecuteEventInner(ActorBase executor, ActorBase target, in EventExecutionDesc source)
        {
            if (string.IsNullOrWhiteSpace(_resourcePath))
                return;

            NarrativeAsset narrativeAsset = Resources.Load<NarrativeAsset>(_resourcePath);
            if (narrativeAsset == null)
            {
                DebugUtill.Assert(false, $"네러티브 리소스를 찾을 수 없습니다. [ResourcePath: {_resourcePath}]");
                return;
            }

            GameMaster.Instance?._uiManager?.StartNarrative(narrativeAsset, target);
        }

#if UNITY_EDITOR
        public override string GetEditorDescription()
        {
            return "Resources 경로의 NarrativeAsset을 로드해서 실행합니다";
        }
#endif
    }

    [Serializable]
    public class GameEventData_CameraZoomPunch : GameEventDataBase
    {
        public override GameEventType GetEventType() => GameEventType.CameraZoomPunch;

        public CustomFloat _strength = new CustomFloat(0.2f);
        public CustomFloat _inDuration = new CustomFloat(0.05f);
        public CustomFloat _outDuration = new CustomFloat(0.12f);
        public EasingType _inEasing = EasingType.OutQuad;
        public EasingType _outEasing = EasingType.OutQuad;
        public bool _useUnscaledTime = true;

        public override void ExecuteEventInner(ActorBase executor, ActorBase target, in EventExecutionDesc source)
        {
            GameMaster.Instance._cameraManager?.ZoomPunch(
                _strength.Resolve(executor, source),
                _inDuration.Resolve(executor, source),
                _outDuration.Resolve(executor, source),
                _inEasing,
                _outEasing,
                _useUnscaledTime);
        }

#if UNITY_EDITOR
        public override string GetEditorDescription()
        {
            return "카메라 줌 펀치를 실행합니다";
        }
#endif
    }

    [Serializable]
    public class GameEventData_ChangeBodyMotionType : GameEventDataBase
    {
        public override GameEventType GetEventType() => GameEventType.ChangeBodyMotionType;

        public RigidbodyType2D _bodyType = RigidbodyType2D.Dynamic;
        public override void ExecuteEventInner(ActorBase executor, ActorBase target, in EventExecutionDesc source)
        {
            (target as GimmickActor)?.ChangeBodyMotionType(_bodyType);
        }

#if UNITY_EDITOR
        public override string GetEditorDescription()
        {
            return "기믹의 Rigidbody2D BodyType을 변경합니다";
        }
#endif
    }

    [Serializable]
    public class GameEventData_SendGimmickEvent : GameEventDataBase
    {
        public override GameEventType GetEventType() => GameEventType.SendGimmickEvent;

        [LoadStringToHash("Event")] public uint _gimmickEventHash = 0;
        [LoadStringToHash("EventKey")] public uint _gimmickEventKeyHash = 0;
        [LoadStringToHash("Key")] public uint _gimmickKeyHash = 0;
        public override void ExecuteEventInner(ActorBase executor, ActorBase target, in EventExecutionDesc source)
        {
            GimmickActor targetGimmickActor = target as GimmickActor;
            List<GimmickActor> linkedGimmickActors = targetGimmickActor?._linkedGimmickActors;
            if(linkedGimmickActors == null)
                return;

            uint gimmickEventKeyHash = _gimmickEventKeyHash;
            if(gimmickEventKeyHash == 0)
                gimmickEventKeyHash = targetGimmickActor._gimmickActorKeyHash;

            foreach(var item in linkedGimmickActors)
            {
                if(item._actorType != ActorType.Gimmick)
                    continue;

                if(_gimmickKeyHash != 0 && (item as GimmickActor)._gimmickActorKeyHash != _gimmickKeyHash)
                    continue;

                item.GetActorComponent<GimmickActorComponent>().ExecuteGimmickEvent(_gimmickEventHash, gimmickEventKeyHash, target);
            }
        }

#if UNITY_EDITOR
        public override string GetEditorDescription()
        {
            return "연결된 기믹에게 이벤트를 전송합니다";
        }
#endif
    }

    [Serializable]
    public class GameEventData_SetAttackable : GameEventDataBase
    {
        public override GameEventType GetEventType() => GameEventType.SetAttackable;

        bool _attackable = false;
        public override void ExecuteEventInner(ActorBase executor, ActorBase target, in EventExecutionDesc source)
        {
            if(target._actorType != ActorType.Gimmick)
                return;

            (target as GimmickActor)._isAttackable = _attackable;
        }


#if UNITY_EDITOR
        public override string GetEditorDescription()
        {
            return "기믹의 공격 가능 여부를 설정합니다";
        }
#endif
    }

    [Serializable]
    public class GameEventData_EndShot : GameEventDataBase
    {
        public override GameEventType GetEventType() => GameEventType.EndShot;

        public override void ExecuteEventInner(ActorBase executor, ActorBase target, in EventExecutionDesc source)
        {
            GameEventHelper.GetMovementController(target)?.ClearMovementOverride();
        }

#if UNITY_EDITOR
        public override string GetEditorDescription()
        {
            return "Shot(Movement Override)을 종료합니다";
        }
#endif
    }

    [Serializable]
    public class GameEventData_StartShot : GameEventDataBase
    {
        public override GameEventType GetEventType() => GameEventType.StartShot;

        public ShotTargetType _shotTargetType = ShotTargetType.Self;
        [LoadStringToHash("GimmickKey")] public uint _gimmickKeyHash = 0;
        public Vector2 _offset = Vector2.zero;
        public Vector2 _endOffset = Vector2.zero;
        public ShotType _shotType = ShotType.DirectionSpeed;

        public CustomFloat _speed = new CustomFloat(10f);
        public CustomFloat _angle = new CustomFloat(45f);
        public CustomFloat _height = new CustomFloat(5f);
        public ActorPositionType _positionType = ActorPositionType.Target;
        public bool _useHighArc = false;

        public int _maxBoundCount = 0;

        public override void ExecuteEventInner(ActorBase executor, ActorBase target, in EventExecutionDesc source)
        {
            ActorBase shotActor = ResolveShotActor(executor, target);
            if (shotActor == null)
                return;

            bool flipState = false;
            CharacterActorComponent characterComponent = target.GetActorComponent<CharacterActorComponent>();
            if (characterComponent != null)
                flipState = characterComponent._flipState;
            else
            {
                GimmickActorComponent gimmickComponent = target.GetActorComponent<GimmickActorComponent>();
                if (gimmickComponent != null)
                    flipState = gimmickComponent._flipState;
            }

            ShotParams shotParams = ComputeShotParams(executor, flipState, in source);

            ActorMovementController controller = GameEventHelper.GetMovementController(shotActor);
            controller?.StartShot(in shotParams, _maxBoundCount);

            if(shotActor._actorType == ActorType.Gimmick)
            {
                shotActor.GetActorComponent<TargetActorComponent>().SetAllyInfo(executor.GetActorComponent<TargetActorComponent>()._allyInfo);
            }
        }

        private ActorBase ResolveShotActor(ActorBase executor, ActorBase target)
        {
            switch (_shotTargetType)
            {
                case ShotTargetType.SpawnGimmick:
                    return SpawnShotGimmick(executor, target);
                case ShotTargetType.Target:
                    return target.GetActorComponent<TargetActorComponent>()?.GetEffectiveTargetActor();
                case ShotTargetType.CatchTarget:
                    return target.GetActorComponent<CatchActorComponent>()?.GetCatchTargetActor();
                case ShotTargetType.Self:
                default:
                    return target;
            }
        }

        private ActorBase SpawnShotGimmick(ActorBase executor, ActorBase target)
        {
            if (_gimmickKeyHash == 0)
                return null;

            int roomId = target._actorRoomId;
            if (roomId < 0)
                roomId = GameMaster.Instance._worldMapManager._currentRoomId;

            Vector2 spawnOffset = _offset;
            CharacterActorComponent characterComponent = target.GetActorComponent<CharacterActorComponent>();
            if (characterComponent != null && characterComponent._flipState)
                spawnOffset.x = -spawnOffset.x;

            Vector3 spawnPosition = target._transform.position + (Vector3)spawnOffset;
            ActorBase gimmickActor = GameMaster.Instance._actorManager.SpawnGimmickActor(_gimmickKeyHash, spawnPosition, roomId, target);

            return gimmickActor;
        }

        private ShotParams ComputeShotParams(ActorBase actor, bool flipState, in EventExecutionDesc source)
        {
            float speed = _speed.Resolve(actor, source);
            float angle = _angle.Resolve(actor, source);
            float height = _height.Resolve(actor, source);

            switch (_shotType)
            {
                case ShotType.DirectionSpeed:
                    return ShotParams.FromDirection(actor._direction, speed);

                case ShotType.AngleSpeed:
                {
                    return ShotParams.FromAngle(angle, speed, flipState);
                }

                case ShotType.SpeedHeight:
                {
                    Vector2 start = (Vector2)actor._transform.position;
                    Vector2 end = GetTargetPosition(actor, start);
                    return ShotParams.FromSpeedHeight(start, end, speed, height);
                }

                case ShotType.TargetSpeed:
                {
                    Vector2 start = (Vector2)actor._transform.position;
                    Vector2 end = GetActorPosition(actor, start);
                    end += _endOffset * ((end - start).x < 0f ? 1f : -1f);
                    return ShotParams.FromTargetSpeed(start, end, speed, _useHighArc);
                }

                default:
                    return ShotParams.FromDirection(actor._direction, speed);
            }
        }

        private Vector2 GetTargetPosition(ActorBase actor, Vector2 fallback)
        {
            TargetActorComponent targetComp = actor.GetActorComponent<TargetActorComponent>();
            if (targetComp == null)
                return fallback + (Vector2)actor._direction * 10f;

            ActorBase targetActor = targetComp.GetEffectiveTargetActor();
            if (targetActor == null)
                return fallback + (Vector2)actor._direction * 10f;

            return (Vector2)targetActor._transform.position;
        }

        private Vector2 GetActorPosition(ActorBase actor, Vector2 fallback)
        {
            if (actor.TryGetActorPosition(_positionType, out Vector3 position))
                return (Vector2)position;

            return fallback + (Vector2)actor._direction * 10f;
        }

#if UNITY_EDITOR
        public override string GetEditorDescription()
        {
            if (_maxBoundCount > 0)
                return $"Shot(포물선 이동)을 시작합니다 (Bound: {_maxBoundCount}회)";
            return "Shot(포물선 이동)을 시작합니다";
        }
#endif
    }

    [Serializable]
    public class GameEventData_ForceInteraction : GameEventDataBase
    {
        public override GameEventType GetEventType() => GameEventType.ForceInteraction;

        [LoadStringToHash("Name")] public uint _interactionNameHash = 0;

        public override void ExecuteEventInner(ActorBase executor, ActorBase target, in EventExecutionDesc source)
        {
            InteractionActorComponent interaction = target?.GetActorComponent<InteractionActorComponent>();
            if (interaction == null)
                return;
            if (!interaction.CanExecuteInteraction(_interactionNameHash, executor))
                return;

            interaction.ExecuteInteraction(_interactionNameHash, executor);
        }

#if UNITY_EDITOR
        public override string GetEditorDescription()
        {
            return "강제 상호작용을 실행합니다.";
        }
#endif
    }

    [Serializable]
    public class GameEventData_ExecuteReserveInteraction : GameEventDataBase
    {
        public override GameEventType GetEventType() => GameEventType.ExecuteReserveInteraction;

        public override void ExecuteEventInner(ActorBase executor, ActorBase target, in EventExecutionDesc source)
        {
            target?.GetActorComponent<TargetActorComponent>()?.ExecuteReserveInteraction();
        }

#if UNITY_EDITOR
        public override string GetEditorDescription()
        {
            return "현재 reserve된 interaction을 실행합니다.";
        }
#endif
    }

    [Serializable]
    public class GameEventData_MarkInteractionSuccess : GameEventDataBase
    {
        public override GameEventType GetEventType() => GameEventType.MarkInteractionSuccess;

        public override void ExecuteEventInner(ActorBase executor, ActorBase target, in EventExecutionDesc source)
        {
            target?.GetActorComponent<InteractionActorComponent>()?.MarkCurrentInteractionSucceeded();
        }

#if UNITY_EDITOR
        public override string GetEditorDescription()
        {
            return "현재 interaction session을 성공 처리합니다.";
        }
#endif
    }

    [Serializable]
    public class GameEventData_AddExecutorItemToInventory : GameEventDataBase
    {
        public override GameEventType GetEventType() => GameEventType.AddExecutorItemToInventory;

        [Min(1)] public int _count = 1;

        public override void ExecuteEventInner(ActorBase executor, ActorBase target, in EventExecutionDesc source)
        {
            GimmickActor gimmickActor = executor as GimmickActor;
            if (gimmickActor == null || gimmickActor.IsItemGimmick == false)
                return;

            ItemInfo itemInfo = gimmickActor.ItemInfo;
            if (itemInfo == null)
                return;

            InventoryActorComponent inventoryComponent = target?.GetActorComponent<InventoryActorComponent>();
            if (inventoryComponent == null)
                return;

            InventoryItemInstance itemInstance = gimmickActor.ItemInstance;
            if (itemInstance != null && itemInstance.IsValid)
            {
                if (!inventoryComponent.CanAddItemInstance(itemInstance))
                    return;

                inventoryComponent.AddItemInstance(itemInstance);
                return;
            }

            int count = Mathf.Max(1, _count);
            if (!inventoryComponent.CanAddItem(itemInfo, count))
                return;

            inventoryComponent.AddItem(itemInfo, count);
        }

#if UNITY_EDITOR
        public override string GetEditorDescription()
        {
            return "executor gimmick의 ItemInfo를 대상 inventory에 추가합니다";
        }
#endif
    }

    public static class GameEventHelper
    {
        public static ActorMovementController GetMovementController(ActorBase actor)
        {
            if (actor == null) 
                return null;

            if (actor._actorType == ActorType.Gimmick)
                return actor.GetActorComponent<GimmickActorComponent>()?._movementController;
            else
                return actor.GetActorComponent<CharacterActorComponent>()?._movementController;
        }
    }

    [Serializable]
    public class GameEventData_SpawnGimmick : GameEventDataBase
    {
        public override GameEventType GetEventType() => GameEventType.SpawnGimmick;

        [LoadStringToHash("Key")] public uint _gimmickKeyHash = 0;
        public Vector2 _offset = Vector2.zero;

        public override void ExecuteEventInner(ActorBase executor, ActorBase target, in EventExecutionDesc source)
        {
            if (_gimmickKeyHash == 0)
                return;

            Vector3 spawnPosition = target._transform.position + (Vector3)_offset;
            int roomId = GameMaster.Instance._worldMapManager._currentRoomId;

            GameMaster.Instance._actorManager.SpawnGimmickActor(_gimmickKeyHash, spawnPosition, roomId, target);
        }

#if UNITY_EDITOR
        public override string GetEditorDescription()
        {
            return "GimmickPrefabData에 등록된 기믹 프리팹을 스폰합니다";
        }
#endif
    }

    [Serializable]
    public class GameEventData_Attach : GameEventDataBase
    {
        public override GameEventType GetEventType() => GameEventType.Attach;

        public AttachTargetType _attachTargetType = AttachTargetType.Summoner;
        public Vector2 _localOffset = Vector2.zero;
        public string _ownerSocketName = string.Empty;
        public string _targetSocketName = string.Empty;

        public override void ExecuteEventInner(ActorBase executor, ActorBase target, in EventExecutionDesc source)
        {
            if (target == null)
                return;

            switch (_attachTargetType)
            {
                case AttachTargetType.Summoner:
                    {
                        ActorID summonerActorId = target._summonActorId;
                        ActorBase summonerActor = GameMaster.Instance._actorManager.GetActorById(summonerActorId);
                        if (summonerActor == null || summonerActor._released)
                            return;

                        target.AttachToActor(summonerActor._actorId, _localOffset, _ownerSocketName, _targetSocketName);
                    }
                    break;

                case AttachTargetType.ContactPoint:
                    {
                        if (target._actorType != ActorType.Gimmick)
                            return;

                        GimmickActorComponent gimmickComponent = target.GetActorComponent<GimmickActorComponent>();
                        if (gimmickComponent == null)
                            return;

                        if (gimmickComponent._cachedContactResult.hit == false)
                            return;

                        ActorID hitActorId = gimmickComponent._cachedContactResult.hitActorId;
                        if (hitActorId.IsValid())
                        {
                            ActorBase hitActor = GameMaster.Instance._actorManager.GetActorById(hitActorId);
                            if (hitActor != null && hitActor._released == false)
                            {
                                target.AttachToActor(hitActorId, gimmickComponent._cachedContactResult.localPoint + _localOffset, _ownerSocketName, _targetSocketName);
                                return;
                            }
                        }

                        target.AttachToWorldPoint(gimmickComponent._cachedContactResult.point, _localOffset, _ownerSocketName);
                    }
                    break;
            }
        }

#if UNITY_EDITOR
        public override string GetEditorDescription()
        {
            return "대상을 Summoner 또는 ContactPoint 기준으로 Attach합니다";
        }
#endif
    }

    [Serializable]
    public class GameEventData_ReleaseActor : GameEventDataBase
    {
        public override GameEventType GetEventType() => GameEventType.ReleaseActor;
        public override void ExecuteEventInner(ActorBase executor, ActorBase target, in EventExecutionDesc source)
        {
            target?.RequestRelease();
        }

#if UNITY_EDITOR
        public override string GetEditorDescription()
        {
            return "대상을 해제합니다";
        }
#endif
    }

    [Serializable]
    public class GameEventData_Detach : GameEventDataBase
    {
        public override GameEventType GetEventType() => GameEventType.Detach;

        public override void ExecuteEventInner(ActorBase executor, ActorBase target, in EventExecutionDesc source)
        {
            target?.Detach();
        }

#if UNITY_EDITOR
        public override string GetEditorDescription()
        {
            return "대상의 Attach를 해제합니다";
        }
#endif
    }
}