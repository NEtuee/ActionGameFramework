using System;
using UnityEngine;

namespace GameFramework
{
    public enum BuffDurationType
    {
        Instant,
        Duration,
        Infinite,
    }

    public enum BuffDuplicatePolicy
    {
        AllowMultiple,
        Ignore,
        Refresh,
        Replace,
        Stack,
    }

    [Flags]
    public enum BuffDuplicateHandleFlags
    {
        None = 0,
        RefreshDuration = 1 << 0,
        ResetTick = 1 << 1,
        IncreaseStack = 1 << 2,
    }

    public enum BuffStatApplyType
    {
        Direct,
        Additional,
        AdditionalPer,
    }

    [Serializable]
    public abstract class BuffInfo
    {
#if UNITY_EDITOR
        public string _buffKey = "";
#endif

        public uint _buffKeyHash;
        public BuffDurationType _durationType = BuffDurationType.Instant;
        public float _durationSeconds = 0f;
        public float _tickIntervalSeconds = 0f;
        public int _maxStack = 1;
        public BuffDuplicatePolicy _duplicatePolicy = BuffDuplicatePolicy.Ignore;
        public BuffDuplicateHandleFlags _duplicateHandleFlags = BuffDuplicateHandleFlags.None;

        public virtual void FillBuffUserData(ActorBase executor, ActorBase target, BuffRuntime buffRuntime) { }

        public abstract void OnApply(ActorBase target, BuffRuntime buffRuntime);
        public virtual void OnUpdate(ActorBase target, BuffRuntime buffRuntime, float deltaTime) { }
        public virtual void OnTick(ActorBase target, BuffRuntime buffRuntime, int tickCount) { }
        public abstract void OnRemove(ActorBase target, BuffRuntime buffRuntime);
        public virtual void OnRefresh(ActorBase target, BuffRuntime buffRuntime) { }
        public virtual void OnStackChanged(ActorBase target, BuffRuntime buffRuntime, int deltaStack) { }
    }

    [Serializable]
    public class BuffUserData
    {
        public Stat _attack = Stat.k0;
        public Stat _critical = Stat.k0;
        public ActorID _executorActorId = ActorID.Invalid;

        public void Reset()
        {
            _attack = Stat.k0;
            _critical = Stat.k0;
            _executorActorId = ActorID.Invalid;
        }
    }

    [Serializable]
    public class BuffRuntime
    {
        public BuffInfo _info { get; internal set; }
        public SkillInfo _sourceSkill { get; internal set; }
        public SkillApplySource _source { get; internal set; }
        public BuffUserData _userData { get; internal set; } = new BuffUserData();
        public int _stackCount { get; internal set; } = 1;
        public float _elapsedTime { get; internal set; } = 0f;
        public float _remainingTime { get; internal set; } = 0f;
        public float _tickTimer { get; internal set; } = 0f;
        public Stat _progressApplied { get; internal set; } = Stat.k0;

        public bool IsInfinite => _info != null && _info._durationType == BuffDurationType.Infinite;

        public void Reset()
        {
            _info = null;
            _sourceSkill = null;
            _source = default;
            _userData.Reset();
            _stackCount = 1;
            _elapsedTime = 0f;
            _remainingTime = 0f;
            _tickTimer = 0f;
            _progressApplied = Stat.k0;
        }
    }

    [Serializable]
    public class BuffInfo_StatChange : BuffInfo
    {
        public StatusType _statusType;
        public BuffStatApplyType _applyType = BuffStatApplyType.Direct;
        public Stat _value;

        public override void OnApply(ActorBase target, BuffRuntime buffRuntime)
        {
            ApplyStatDelta(target, buffRuntime, _value * buffRuntime._stackCount);
        }

        public override void OnRemove(ActorBase target, BuffRuntime buffRuntime)
        {
            if (_applyType != BuffStatApplyType.Additional && _applyType != BuffStatApplyType.AdditionalPer)
                return;

            ApplyStatDelta(target, buffRuntime, -_value * buffRuntime._stackCount);
        }

        public override void OnStackChanged(ActorBase target, BuffRuntime buffRuntime, int deltaStack)
        {
            if (deltaStack == 0)
                return;

            ApplyStatDelta(target, buffRuntime, _value * deltaStack);
        }

        private void ApplyStatDelta(ActorBase target, BuffRuntime buffRuntime, Stat delta)
        {
            if (target == null)
                return;

            StatusActorComponent statusComponent = target.GetActorComponent<StatusActorComponent>();
            if (statusComponent == null)
                return;

            statusComponent.ApplyStatModifier(_statusType, delta, _applyType);
        }
    }

    [Serializable]
    public class BuffInfo_StatOverTime : BuffInfo
    {
        public StatusType _statusType;
        public Stat _valuePerTick;

        public override void OnApply(ActorBase target, BuffRuntime buffRuntime)
        {
        }

        public override void OnTick(ActorBase target, BuffRuntime buffRuntime, int tickCount)
        {
            if (target == null || tickCount <= 0)
                return;

            StatusActorComponent statusComponent = target.GetActorComponent<StatusActorComponent>();
            if (statusComponent == null)
                return;

            Stat total = _valuePerTick * tickCount * buffRuntime._stackCount;
            statusComponent.ApplyStatModifier(_statusType, total, BuffStatApplyType.Direct);
        }

        public override void OnRemove(ActorBase target, BuffRuntime buffRuntime)
        {
        }
    }

    [Serializable]
    public class BuffInfo_Damage : BuffInfo
    {
        public Stat _value;

        public override void FillBuffUserData(ActorBase executor, ActorBase target, BuffRuntime buffRuntime)
        {
            if (executor == null || buffRuntime == null)
                return;

            StatusActorComponent statusComponent = executor.GetActorComponent<StatusActorComponent>();
            if (statusComponent == null)
                return;

            buffRuntime._userData._attack = statusComponent.GetStat(StatusType.Attack);
            buffRuntime._userData._critical = statusComponent.GetStat(StatusType.Critical);
            buffRuntime._userData._executorActorId = executor._actorId;
        }

        public override void OnApply(ActorBase target, BuffRuntime buffRuntime)
        {
            Stat finalDamage = _value * buffRuntime._stackCount + buffRuntime._userData._attack;
            
            if (IsCriticalHit(buffRuntime))
            {
                float criticalDamageMultiplier = GlobalVariables.Instance != null
                    ? Mathf.Max(0f, GlobalVariables.Instance.gv_CriticalDamageMultiplier)
                    : 1.5f;
                finalDamage *= (Stat)criticalDamageMultiplier;
                
                ActorID executorActorId = buffRuntime._userData._executorActorId;
                ActorBase executor = GameMaster.InstanceOrNull._actorManager.GetActorById(executorActorId);
                executor?.GetActorComponent<AttackActorComponent>()?.MarkCriticalHit();
            }

            target?.GetActorComponent<StatusActorComponent>()?.ApplyStatModifier(StatusType.HP, -finalDamage, BuffStatApplyType.Direct);
        }

        public override void OnRemove(ActorBase target, BuffRuntime buffRuntime)
        {
        }

        private static bool IsCriticalHit(BuffRuntime buffRuntime)
        {
            if (buffRuntime == null)
                return false;

            Stat criticalChance = buffRuntime._userData._critical;
            if (criticalChance <= Stat.k0)
                return false;

            if (criticalChance >= Stat.k100)
                return true;

            return Stat.Random100() <= criticalChance;
        }

    }

    [Serializable]
    public class BuffInfo_StatProgressive : BuffInfo
    {
        public StatusType _statusType;
        public BuffStatApplyType _applyType = BuffStatApplyType.Direct;
        public Stat _value;

        public override void OnApply(ActorBase target, BuffRuntime buffRuntime)
        {
            if (buffRuntime == null)
                return;

            buffRuntime._progressApplied = Stat.k0;
            ApplyProgress(target, buffRuntime);
        }

        public override void OnUpdate(ActorBase target, BuffRuntime buffRuntime, float deltaTime)
        {
            ApplyProgress(target, buffRuntime);
        }

        public override void OnRefresh(ActorBase target, BuffRuntime buffRuntime)
        {
            if (buffRuntime == null)
                return;

            if (_applyType == BuffStatApplyType.Additional || _applyType == BuffStatApplyType.AdditionalPer)
                ApplyStatDelta(target, buffRuntime, -buffRuntime._progressApplied);

            buffRuntime._elapsedTime = 0f;
            buffRuntime._progressApplied = Stat.k0;
            ApplyProgress(target, buffRuntime);
        }

        public override void OnStackChanged(ActorBase target, BuffRuntime buffRuntime, int deltaStack)
        {
            if (deltaStack == 0)
                return;

            ApplyProgress(target, buffRuntime);
        }

        public override void OnRemove(ActorBase target, BuffRuntime buffRuntime)
        {
            if (_applyType != BuffStatApplyType.Additional && _applyType != BuffStatApplyType.AdditionalPer)
                return;

            ApplyStatDelta(target, buffRuntime, -buffRuntime._progressApplied);
        }

        private void ApplyProgress(ActorBase target, BuffRuntime buffRuntime)
        {
            if (target == null || buffRuntime == null)
                return;

            Stat total = _value * buffRuntime._stackCount;

            Stat desired;
            if (_durationType == BuffDurationType.Infinite)
            {
                float period = _durationSeconds;
                if (period <= 0f)
                    period = 0.0001f;

                double elapsed = Math.Max(0.0, buffRuntime._elapsedTime);
                double cycleCount = Math.Floor(elapsed / period);
                double cycleProgress = (elapsed - (cycleCount * period)) / period;

                Stat cyclesStat = (Stat)cycleCount;
                Stat progressStat = (Stat)cycleProgress;

                desired = (total * cyclesStat) + (total * progressStat);
            }
            else
            {
                float duration = _durationType == BuffDurationType.Duration ? _durationSeconds : 0f;
                double ratio = duration > 0f ? Math.Min(1.0, buffRuntime._elapsedTime / duration) : 1.0;

                Stat ratioStat = (Stat)ratio;
                desired = total * ratioStat;
            }

            Stat delta = desired - buffRuntime._progressApplied;

            if (delta != Stat.k0)
            {
                ApplyStatDelta(target, buffRuntime, delta);
                buffRuntime._progressApplied = desired;
            }
        }

        private void ApplyStatDelta(ActorBase target, BuffRuntime buffRuntime, Stat delta)
        {
            if (target == null)
                return;

            StatusActorComponent statusComponent = target.GetActorComponent<StatusActorComponent>();
            if (statusComponent == null)
                return;

            statusComponent.ApplyStatModifier(_statusType, delta, _applyType);
        }
    }

    [Serializable]
    public class BuffInfo_InversInput : BuffInfo
    {
        public override void OnApply(ActorBase target, BuffRuntime buffRuntime)
        {
            InputActorComponent inputActorComponent = target?.GetActorComponent<InputActorComponent>();
            if (inputActorComponent != null)
                inputActorComponent._inversInput = true;
        }

        public override void OnRemove(ActorBase target, BuffRuntime buffRuntime)
        {
            InputActorComponent inputActorComponent = target?.GetActorComponent<InputActorComponent>();
            if (inputActorComponent != null)
                inputActorComponent._inversInput = false;
        }
    }

    [Serializable]
    public class BuffInfo_Invincible : BuffInfo
    {
        public override void OnApply(ActorBase target, BuffRuntime buffRuntime)
        {
            if (target == null)
                return;

            target.GetActorComponent<StatusActorComponent>()?.AddInvincibleState();
            target.GetActorComponent<RenderActorComponent>()?.AddInvincibleBlinkState();
        }

        public override void OnRemove(ActorBase target, BuffRuntime buffRuntime)
        {
            if (target == null)
                return;

            target.GetActorComponent<StatusActorComponent>()?.RemoveInvincibleState();
            target.GetActorComponent<RenderActorComponent>()?.RemoveInvincibleBlinkState();
        }
    }

}