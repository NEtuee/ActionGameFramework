using UnityEngine;
using System;

namespace GameFramework
{
public enum StatusType
{
	HP,
    Attack,
    MoveSpeed,
    Sanity,
    AirJumpCount,
    Critical,
}

[Serializable]
public class StatusDataEntry
{
    public StatusType _statusType;
    public StatusData _statusData;
}

[Serializable]
public class StatusData
{
    public Stat _maxValue;
    public Stat _minValue;
    public Stat _baseValue;
}

public class StatusInfo
{
    public Stat _currentValue{get; private set;} = Stat.k0;
    public Stat _additionalValue{get; private set;} = Stat.k0;
    public Stat _additionalPer{get; private set;} = Stat.k0;
    public float _currentRate{get{return CurrentValue.ToFloat() / (_statusData != null ? _statusData._maxValue.ToFloat() : 1.0f);}}
    public Stat CurrentValue
    {
        get
        {
            return CalculateCurrentValue(_currentValue, _additionalValue, _additionalPer);
        }
    }
    public Stat MaxValue => _statusData != null ? _statusData._maxValue : Stat.k1;
    private StatusData _statusData = null;

    private Stat CalculateCurrentValue(Stat currentValue, Stat additionalValue, Stat additionalPer)
    {
        Stat baseValue = currentValue + additionalValue;
        Stat finalValue = baseValue + (baseValue * additionalPer);

        if (_statusData == null)
            return finalValue;

        return Stat.Clamp(finalValue, _statusData._minValue, _statusData._maxValue);
    }

    public void InitializeStat(StatusData statusData)
    {
        _statusData = statusData;
        _currentValue = _statusData._baseValue;
        _additionalValue = Stat.k0;
        _additionalPer = Stat.k0;
    }

    public void SetStat(Stat value)
    {
        if(_statusData == null)
            return;

        _currentValue = Stat.Clamp(value, _statusData._minValue, _statusData._maxValue);
    }

    public void AddAdditionalValue(Stat value)
    {
        _additionalValue += value;
    }

    public void AddAdditionalPer(Stat value)
    {
        _additionalPer += value;
    }

    public void RestoreCurrentValue(Stat targetValue)
    {
        if (_statusData != null)
            targetValue = Stat.Clamp(targetValue, _statusData._minValue, _statusData._maxValue);

        Stat multiplier = Stat.k1 + _additionalPer;
        if (multiplier > Stat.k0)
            _currentValue = (targetValue / multiplier) - _additionalValue;
        else
            _currentValue = targetValue - _additionalValue;

        if (_statusData != null)
            _currentValue = Stat.Clamp(_currentValue, _statusData._minValue, _statusData._maxValue);
    }
}

public class StatusActorComponent : ActorComponentBase
{
    public override ActorComponentType GetActorComponentType() => ActorComponentType.Status;
    private static readonly int kStatusTypeCount = Enum.GetValues(typeof(StatusType)).Length;
    
    private StatusInfo[] _statusInfos = new StatusInfo[kStatusTypeCount];
    private Action<StatusInfo>[] _onStatusChanged = new Action<StatusInfo>[kStatusTypeCount];
    public bool _isDeadHandled { get; private set; } = false;
    public bool _isInvincible => _invincibleStateCount > 0;

    private int _invincibleStateCount = 0;

    public override void OnComponentAdded()
    {
        base.OnComponentAdded();
        for (int i = 0; i < _statusInfos.Length; i++)
        {
            _statusInfos[i] = new StatusInfo();
        }
    }

    public void InitializeStatusInfos(StatusDataEntry[] statusDatas)
    {
        StatusData[] resolved = BuildStatusDataArray(statusDatas);
        for (int i = 0; i < _statusInfos.Length; i++)
        {
            _statusInfos[i].InitializeStat(resolved[i]);
        }

        for (int i = 0; i < _onStatusChanged.Length; i++)
        {
            _onStatusChanged[i] = null;
        }

        _isDeadHandled = false;
        _invincibleStateCount = 0;
    }

    private static StatusData[] BuildStatusDataArray(StatusDataEntry[] entries)
    {
        StatusData[] result = CreateDefaultStatusDataArray();
        if (entries == null)
            return result;

        for (int i = 0; i < entries.Length; i++)
        {
            StatusDataEntry entry = entries[i];
            if (entry == null)
                continue;

            int index = (int)entry._statusType;
            if (index < 0 || index >= result.Length)
                continue;

            result[index] = entry._statusData ?? new StatusData();
        }

        return result;
    }

    private static StatusData[] CreateDefaultStatusDataArray()
    {
        StatusData[] result = new StatusData[kStatusTypeCount];
        for (int i = 0; i < result.Length; i++)
            result[i] = new StatusData();

        return result;
    }

    public override void OnUpdateFrame(float deltaTime)
    {
        
    }

    public override void OnRelease()
    {
        for (int i = 0; i < _onStatusChanged.Length; i++)
        {
            _onStatusChanged[i] = null;
        }

        _isDeadHandled = false;
    }

    public bool isDead()
    {
        return GetStat(StatusType.HP).ToFloat() <= 0.0f;
    }

    public bool TryMarkDeadHandled()
    {
        if (isDead() == false || _isDeadHandled)
            return false;

        _isDeadHandled = true;
        return true;
    }

    public void ClearDeadHandled()
    {
        _isDeadHandled = false;
    }

    public Stat GetStat(StatusType type)
    {
        return _statusInfos[(int)type].CurrentValue;
    }

    public StatusInfo GetStatusInfo(StatusType type)
    {
        return _statusInfos[(int)type];
    }

    public void ApplyStatModifier(StatusType type, Stat delta, BuffStatApplyType applyType)
    {
        StatusInfo statusInfo = _statusInfos[(int)type];
        if (statusInfo == null)
            return;

        Stat prevValue = statusInfo.CurrentValue;

        if (applyType == BuffStatApplyType.Direct)
        {
            Stat currValue = statusInfo._currentValue;
            Stat newValue = currValue + delta;
            statusInfo.SetStat(newValue);
        }
        else if (applyType == BuffStatApplyType.Additional)
        {
            statusInfo.AddAdditionalValue(delta);
        }
        else
        {
            statusInfo.AddAdditionalPer(delta);
        }

        if (type == StatusType.HP && _isInvincible)
        {
            Stat currentHpValue = statusInfo.CurrentValue;
            if (currentHpValue < prevValue)
                statusInfo.RestoreCurrentValue(prevValue);
        }

        Stat currentValue = statusInfo.CurrentValue;
        if (type == StatusType.HP && currentValue.ToFloat() > 0.0f)
        {
            _isDeadHandled = false;
        }

        if (type == StatusType.HP && currentValue < prevValue)
        {
            _ownerActor?.GetActorComponent<SkillActorComponent>()?.ExecuteEventRegistry(EventRegistryID.kEventRegistryID_OnDamage);
        }

        _onStatusChanged[(int)type]?.Invoke(statusInfo);
    }

    public void AddInvincibleState()
    {
        _invincibleStateCount++;
    }

    public void RemoveInvincibleState()
    {
        if (_invincibleStateCount <= 0)
        {
            DebugUtill.Assert(false, "무적 상태가 이미 해제되어 있습니다.");
            _invincibleStateCount = 0;
            return;
        }

        _invincibleStateCount--;
    }

    public void SubscribeStatusChangeEvent(StatusType type, Action<StatusInfo> onStatusChanged)
    {
        if(onStatusChanged == null)
            return;

        _onStatusChanged[(int)type] += onStatusChanged;
        onStatusChanged.Invoke(_statusInfos[(int)type]);
    }

    public void UnsubscribeStatusChangeEvent(StatusType type, Action<StatusInfo> onStatusChanged)
    {
        _onStatusChanged[(int)type] -= onStatusChanged;
    }

    public void ApplySkillInfo(SkillInfo skillInfo)
    {
        DebugUtill.Assert(false, "버프 적용은 SkillActorComponent를 통해서만 가능합니다.");
    }

    public void UnapplySkillInfo(SkillInfo skillInfo)
    {
        DebugUtill.Assert(false, "버프 해제는 SkillActorComponent를 통해서만 가능합니다.");
    }
}
}