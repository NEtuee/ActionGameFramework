using System;
using System.Collections.Generic;
using UnityEngine;

namespace GameFramework
{
public enum SkillApplySourceType
{
    None,
    Direct,
    Spawn,
    EquipSlot,
}

public readonly struct SkillApplySource : IEquatable<SkillApplySource>
{
    public readonly SkillApplySourceType _type;
    public readonly uint _slotHash;
    public readonly uint _itemKeyHash;
    public readonly uint _itemInstanceId;
    public readonly int _skillIndex;

    public SkillApplySource(SkillApplySourceType type, uint slotHash = 0u, uint itemKeyHash = 0u, uint itemInstanceId = 0u, int skillIndex = -1)
    {
        _type = type;
        _slotHash = slotHash;
        _itemKeyHash = itemKeyHash;
        _itemInstanceId = itemInstanceId;
        _skillIndex = skillIndex;
    }

    public bool Equals(SkillApplySource other)
    {
        return _type == other._type
            && _slotHash == other._slotHash
            && _itemKeyHash == other._itemKeyHash
            && _itemInstanceId == other._itemInstanceId
            && _skillIndex == other._skillIndex;
    }

    public override bool Equals(object obj)
    {
        return obj is SkillApplySource other && Equals(other);
    }

    public override int GetHashCode()
    {
        unchecked
        {
            int hash = (int)_type;
            hash = (hash * 397) ^ (int)_slotHash;
            hash = (hash * 397) ^ (int)_itemKeyHash;
            hash = (hash * 397) ^ (int)_itemInstanceId;
            hash = (hash * 397) ^ _skillIndex;
            return hash;
        }
    }
}

public readonly struct AppliedSkillView
{
    public readonly uint _runtimeID;
    public readonly SkillInfo _skillInfo;
    public readonly SkillApplySource _source;
    public readonly int _shortcutSlotIndex;

    public AppliedSkillView(uint runtimeID, SkillInfo skillInfo, SkillApplySource source, int shortcutSlotIndex)
    {
        _runtimeID = runtimeID;
        _skillInfo = skillInfo;
        _source = source;
        _shortcutSlotIndex = shortcutSlotIndex;
    }
}

public readonly struct ShortcutSkillSlotView
{
    public readonly int _slotIndex;
    public readonly string _actionName;
    public readonly uint _runtimeID;
    public readonly SkillInfo _skillInfo;
    public readonly SkillApplySource _source;

    public ShortcutSkillSlotView(int slotIndex, string actionName, uint runtimeID, SkillInfo skillInfo, SkillApplySource source)
    {
        _slotIndex = slotIndex;
        _actionName = actionName;
        _runtimeID = runtimeID;
        _skillInfo = skillInfo;
        _source = source;
    }
}

public readonly struct ShortcutSkillCooltimeView
{
    public readonly SkillInfo _skillInfo;
    public readonly SkillApplySource _source;
    public readonly float _remainingSeconds;
    public readonly float _durationSeconds;

    public ShortcutSkillCooltimeView(SkillInfo skillInfo, SkillApplySource source, float remainingSeconds, float durationSeconds)
    {
        _skillInfo = skillInfo;
        _source = source;
        _remainingSeconds = remainingSeconds;
        _durationSeconds = durationSeconds;
    }
}

public class SkillActorComponent : ActorComponentBase
{
    public override ActorComponentType GetActorComponentType() => ActorComponentType.Skill;

    private static readonly string[] kShortcutActionNames =
    {
        "Skill1",
        "Skill2",
        "Skill3",
        "Skill4",
    };

    private sealed class AppliedSkillRuntime
    {
        public SkillProcessorBase _processor = null;
        public SkillApplySource _source;
        public ActorID _executorActorId = ActorID.Invalid;
        public int _shortcutSlotIndex = -1;

        public SkillInfo SkillInfo => _processor != null ? _processor._skillInfo : null;
        public uint RuntimeID => _processor != null ? _processor._processorID : 0u;
    }

    private static readonly SimplePool<BuffRuntime> _buffRuntimePool = new SimplePool<BuffRuntime>(null, OnReleaseBuffRuntime);

    private readonly List<AppliedSkillRuntime> _appliedSkillList = new List<AppliedSkillRuntime>();
    private readonly List<BuffRuntime> _activeBuffs = new List<BuffRuntime>();
    private readonly AppliedSkillRuntime[] _shortcutSlots = new AppliedSkillRuntime[kShortcutActionNames.Length];
    private GameEventRegistryCore _eventRegistryCore = null;

    public event Action OnSkillLoadoutChanged;

    public int ShortcutSlotCount => _shortcutSlots.Length;

    public override void OnComponentAdded()
    {
        base.OnComponentAdded();
        CreateEventRegistry();
    }

    private void CreateEventRegistry()
    {
        _eventRegistryCore = new GameEventRegistryCore();

        _eventRegistryCore.RegisterEventRegistry(EventRegistryID.kEventRegistryID_OnAttackSuccess);
        _eventRegistryCore.RegisterEventRegistry(EventRegistryID.kEventRegistryID_OnDamage);
        _eventRegistryCore.RegisterEventRegistry(EventRegistryID.kEventRegistryID_OnDead);
        _eventRegistryCore.RegisterEventRegistry(EventRegistryID.kEventRegistryID_OnFrame);
        _eventRegistryCore.RegisterEventRegistry(EventRegistryID.kEventRegistryID_OnAttackBlocked);
        _eventRegistryCore.RegisterEventRegistry(EventRegistryID.kEventRegistryID_OnAttackParried);
        _eventRegistryCore.RegisterEventRegistry(EventRegistryID.kEventRegistryID_OnAttack);
    }

    public override void OnActorCreated()
    {
        base.OnActorCreated();

        if (_eventRegistryCore == null)
            return;

        _eventRegistryCore.Initialize();
    }

    public override void OnUpdateFrame(float deltaTime)
    {
        base.OnUpdateFrame(deltaTime);

        ProcessShortcutInput();

        for (int i = 0; i < _appliedSkillList.Count; i++)
        {
            AppliedSkillRuntime skillRuntime = _appliedSkillList[i];
            skillRuntime._processor.OnUpdateProcessor(deltaTime);
        }

        UpdateBuffs(deltaTime);

        EventExecutionDesc executionDesc = new EventExecutionDesc(_ownerActor.PrimaryEventExecutionSource, false);
        _eventRegistryCore.ExecuteEvents(EventRegistryID.kEventRegistryID_OnFrame, _ownerActor, in executionDesc);
    }

    public override void OnRelease()
    {
        base.OnRelease();

        ClearAllShortcutSlots(false);

        for (int i = _appliedSkillList.Count - 1; i >= 0; i--)
        {
            RemoveSkillAt(i);
        }

        for (int i = _activeBuffs.Count - 1; i >= 0; i--)
        {
            RemoveBuffAt(i);
        }

        _activeBuffs.Clear();
    }

    public void ExecuteEventRegistry(uint registryID)
    {
        if (_eventRegistryCore == null || _ownerActor == null)
            return;

        EventExecutionDesc executionDesc = new EventExecutionDesc(_ownerActor.PrimaryEventExecutionSource, false);
        _eventRegistryCore.ExecuteEvents(registryID, _ownerActor, in executionDesc);
    }

    public bool ApplySkillFromSource(ActorBase executor, SkillInfo skillInfo, SkillApplySource source)
    {
        if (skillInfo == null)
            return false;

        int skillIndex = FindAppliedSkillIndex(skillInfo, source);
        if (skillIndex >= 0)
            return false;

        SkillProcessorBase skillProcessor = SkillProcessorBase.CreateSkillProcessor(skillInfo._skillProcessorType);
        if (skillProcessor == null)
        {
            DebugUtill.Assert(false, "스킬 프로세서 생성에 실패했습니다.");
            return false;
        }

        skillProcessor.OnProcessorCreated(_ownerActor, skillInfo);
        ApplySkillBuffs(executor, skillInfo, source);
        _eventRegistryCore.ApplySkill(skillProcessor._processorID, skillInfo);

        skillProcessor.Initialize();

        AppliedSkillRuntime runtime = new AppliedSkillRuntime
        {
            _processor = skillProcessor,
            _source = source,
            _executorActorId = executor != null ? executor._actorId : ActorID.Invalid,
        };
        _appliedSkillList.Add(runtime);

        if (skillInfo._isEquipSkill)
            OnSkillLoadoutChanged?.Invoke();

        return true;
    }

    public bool HasSkill(SkillInfo skillInfo)
    {
        if (skillInfo == null)
            return false;

        for (int i = 0; i < _appliedSkillList.Count; i++)
        {
            if (_appliedSkillList[i].SkillInfo == skillInfo)
                return true;
        }

        return false;
    }

    public IReadOnlyList<BuffRuntime> GetActiveBuffs()
    {
        return _activeBuffs;
    }

    public bool ReleaseSkillFromSource(SkillInfo skillInfo, SkillApplySource source)
    {
        int skillIndex = FindAppliedSkillIndex(skillInfo, source);
        if (skillIndex < 0)
            return false;

        RemoveSkillAt(skillIndex);
        return true;
    }

    public void CollectEquippableSkillViews(List<AppliedSkillView> results)
    {
        if (results == null)
            return;

        results.Clear();
        for (int i = 0; i < _appliedSkillList.Count; i++)
        {
            AppliedSkillRuntime runtime = _appliedSkillList[i];
            if (!CanBindShortcutRuntime(runtime))
                continue;

            results.Add(new AppliedSkillView(runtime.RuntimeID, runtime.SkillInfo, runtime._source, runtime._shortcutSlotIndex));
        }
    }

    public ShortcutSkillSlotView GetShortcutSlotView(int slotIndex)
    {
        if (slotIndex < 0 || slotIndex >= _shortcutSlots.Length)
            return default;

        AppliedSkillRuntime runtime = _shortcutSlots[slotIndex];
        return new ShortcutSkillSlotView(slotIndex, kShortcutActionNames[slotIndex], runtime != null ? runtime.RuntimeID : 0u, runtime != null ? runtime.SkillInfo : null, runtime != null ? runtime._source : default);
    }

    public void CollectActiveShortcutCooltimeViews(List<ShortcutSkillCooltimeView> results)
    {
        if (results == null)
            return;

        results.Clear();

        CooltimeActorComponent cooltimeComponent = _ownerActor != null ? _ownerActor.GetActorComponent<CooltimeActorComponent>() : null;
        if (cooltimeComponent == null)
            return;

        for (int i = 0; i < _shortcutSlots.Length; i++)
        {
            AppliedSkillRuntime runtime = _shortcutSlots[i];
            if (!CanBindShortcutRuntime(runtime))
                continue;

            SkillInfo skillInfo = runtime.SkillInfo;
            float durationSeconds = skillInfo != null ? Mathf.Max(0f, skillInfo._cooltimeSeconds) : 0f;
            if (durationSeconds <= 0f)
                continue;

            float remainingSeconds = cooltimeComponent.GetCooltimeRemaining(BuildSkillCooltimeKey(runtime), CooltimeSourceType.Skill);
            if (remainingSeconds <= 0f)
                continue;

            results.Add(new ShortcutSkillCooltimeView(skillInfo, runtime._source, remainingSeconds, durationSeconds));
        }
    }

    public bool TryAssignShortcutSlot(uint runtimeID, int slotIndex)
    {
        if (slotIndex < 0 || slotIndex >= _shortcutSlots.Length)
            return false;

        AppliedSkillRuntime runtime = FindAppliedSkillRuntime(runtimeID);
        if (!CanBindShortcutRuntime(runtime))
            return false;

        if (_shortcutSlots[slotIndex] == runtime)
            return true;

        ClearShortcutAssignment(runtime, false);

        AppliedSkillRuntime previous = _shortcutSlots[slotIndex];
        if (previous != null)
            previous._shortcutSlotIndex = -1;

        _shortcutSlots[slotIndex] = runtime;
        runtime._shortcutSlotIndex = slotIndex;
        OnSkillLoadoutChanged?.Invoke();
        return true;
    }

    public bool ClearShortcutSlot(int slotIndex)
    {
        if (slotIndex < 0 || slotIndex >= _shortcutSlots.Length)
            return false;

        AppliedSkillRuntime runtime = _shortcutSlots[slotIndex];
        if (runtime == null)
            return false;

        _shortcutSlots[slotIndex] = null;
        runtime._shortcutSlotIndex = -1;
        OnSkillLoadoutChanged?.Invoke();
        return true;
    }

    public bool TryActivateShortcutSlot(int slotIndex)
    {
        if (slotIndex < 0 || slotIndex >= _shortcutSlots.Length)
            return false;

        AppliedSkillRuntime runtime = _shortcutSlots[slotIndex];
        if (!CanBindShortcutRuntime(runtime))
            return false;

        SkillInfo skillInfo = runtime.SkillInfo;
        float cooltimeSeconds = skillInfo != null ? Mathf.Max(0f, skillInfo._cooltimeSeconds) : 0f;
        CooltimeActorComponent cooltimeComponent = null;
        ulong cooltimeKey = 0u;
        if (cooltimeSeconds > 0f)
        {
            cooltimeComponent = _ownerActor.GetActorComponent<CooltimeActorComponent>();
            if (cooltimeComponent != null)
            {
                cooltimeKey = BuildSkillCooltimeKey(runtime);
                if (!cooltimeComponent.IsCooltimeReady(cooltimeKey, CooltimeSourceType.Skill))
                    return false;
            }
        }

        bool executed = ExecuteSkillEventRegistry(skillInfo, EventRegistryID.kEventRegistryID_OnActive);
        if (executed && cooltimeComponent != null)
            cooltimeComponent.StartCooltime(cooltimeKey, cooltimeSeconds, CooltimeSourceType.Skill);

        return executed;
    }

    private void UpdateBuffs(float deltaTime)
    {
        if (_activeBuffs.Count == 0)
            return;

        for (int i = _activeBuffs.Count - 1; i >= 0; i--)
        {
            BuffRuntime buff = _activeBuffs[i];
            if (buff == null || buff._info == null)
            {
                if (buff != null)
                    ReleaseBuffRuntime(buff);

                _activeBuffs.RemoveAt(i);
                continue;
            }

            buff._elapsedTime += deltaTime;

            buff._info.OnUpdate(_ownerActor, buff, deltaTime);

            float tickInterval = buff._info._tickIntervalSeconds;
            if (tickInterval > 0f)
            {
                buff._tickTimer += deltaTime;
                int tickCount = Mathf.FloorToInt(buff._tickTimer / tickInterval);
                if (tickCount > 0)
                {
                    buff._tickTimer -= tickCount * tickInterval;
                    ExecuteTick(buff, tickCount);
                }
            }

            if (buff._info._durationType == BuffDurationType.Duration)
            {
                buff._remainingTime -= deltaTime;
                if (buff._remainingTime <= 0f)
                {
                    RemoveBuffAt(i);
                }
            }
        }
    }

    private void ApplySkillBuffs(ActorBase executor, SkillInfo skillInfo, SkillApplySource source)
    {
        if (skillInfo == null || skillInfo._buffKeyHashes == null)
            return;

        if (GameMaster.InstanceOrNull == null || GameMaster.InstanceOrNull._buffInfoData == null)
            return;

        BuffInfoData buffInfoData = GameMaster.InstanceOrNull._buffInfoData;
        for (int i = 0; i < skillInfo._buffKeyHashes.Length; i++)
        {
            uint buffKey = skillInfo._buffKeyHashes[i];
            BuffInfo buffInfo = buffInfoData.FindBuffInfo(buffKey);
            if (buffInfo == null)
                continue;

            ApplyBuff(executor, buffInfo, skillInfo, source);
        }
    }

    private void RemoveSkillBuffs(SkillInfo skillInfo, SkillApplySource source)
    {
        if (skillInfo == null)
            return;

        for (int i = _activeBuffs.Count - 1; i >= 0; i--)
        {
            BuffRuntime buffRuntime = _activeBuffs[i];
            if (buffRuntime == null)
                continue;

            if (buffRuntime._sourceSkill == skillInfo && buffRuntime._source.Equals(source))
                RemoveBuffAt(i);
        }
    }

    public void ApplyBuff(ActorBase executor, BuffInfo buffInfo, SkillInfo sourceSkill)
    {
        ApplyBuff(executor, buffInfo, sourceSkill, default);
    }

    public void ApplyBuff(ActorBase executor, BuffInfo buffInfo, SkillInfo sourceSkill, SkillApplySource source)
    {
        if (buffInfo == null)
            return;

        if (TryHandleDuplicate(buffInfo))
            return;

        if (buffInfo._durationType == BuffDurationType.Instant)
        {
            BuffRuntime instantRuntime = AcquireBuffRuntime(buffInfo, sourceSkill, source, 1, 0f);
            buffInfo.FillBuffUserData(executor, _ownerActor, instantRuntime);
            buffInfo.OnApply(_ownerActor, instantRuntime);
            ReleaseBuffRuntime(instantRuntime);
            return;
        }

        float remainingTime = buffInfo._durationType == BuffDurationType.Duration ? buffInfo._durationSeconds : float.MaxValue;
        BuffRuntime runtime = AcquireBuffRuntime(buffInfo, sourceSkill, source, 1, remainingTime);

        _activeBuffs.Add(runtime);

        buffInfo.FillBuffUserData(executor, _ownerActor, runtime);
        buffInfo.OnApply(_ownerActor, runtime);
    }

    private bool TryHandleDuplicate(BuffInfo buffInfo)
    {
        uint buffKey = buffInfo._buffKeyHash;
        for (int i = 0; i < _activeBuffs.Count; i++)
        {
            BuffRuntime existing = _activeBuffs[i];
            if (existing == null || existing._info == null)
                continue;

            if (existing._info._buffKeyHash != buffKey)
                continue;

            switch (buffInfo._duplicatePolicy)
            {
                case BuffDuplicatePolicy.AllowMultiple:
                    return false;
                case BuffDuplicatePolicy.Ignore:
                    return true;
                case BuffDuplicatePolicy.Replace:
                    RemoveBuffAt(i);
                    return false;
                case BuffDuplicatePolicy.Refresh:
                    RefreshExistingBuff(existing, buffInfo);
                    return true;
                case BuffDuplicatePolicy.Stack:
                    StackExistingBuff(existing, buffInfo);
                    return true;
                default:
                    return false;
            }
        }

        return false;
    }

    private void RefreshExistingBuff(BuffRuntime existing, BuffInfo buffInfo)
    {
        HandleDuplicateCommon(existing, buffInfo, false);
    }

    private void StackExistingBuff(BuffRuntime existing, BuffInfo buffInfo)
    {
        HandleDuplicateCommon(existing, buffInfo, true);
    }

    private void HandleDuplicateCommon(BuffRuntime existing, BuffInfo buffInfo, bool forceStack)
    {
        if (forceStack)
        {
            IncreaseStack(existing, buffInfo);
        }
        else if ((buffInfo._duplicateHandleFlags & BuffDuplicateHandleFlags.IncreaseStack) != 0)
        {
            IncreaseStack(existing, buffInfo);
        }

        if ((buffInfo._duplicateHandleFlags & BuffDuplicateHandleFlags.RefreshDuration) != 0)
        {
            if (buffInfo._durationType == BuffDurationType.Duration)
                existing._remainingTime = buffInfo._durationSeconds;
        }

        if ((buffInfo._duplicateHandleFlags & BuffDuplicateHandleFlags.ResetTick) != 0)
        {
            existing._tickTimer = 0f;
        }

        existing._info.OnRefresh(_ownerActor, existing);
    }

    private void IncreaseStack(BuffRuntime existing, BuffInfo buffInfo)
    {
        int maxStack = Mathf.Max(1, buffInfo._maxStack);
        if (existing._stackCount >= maxStack)
            return;

        existing._stackCount++;
        existing._info.OnStackChanged(_ownerActor, existing, 1);
    }

    private void ExecuteTick(BuffRuntime buffRuntime, int tickCount)
    {
        if (buffRuntime == null || buffRuntime._info == null)
            return;

        buffRuntime._info.OnTick(_ownerActor, buffRuntime, tickCount);
    }

    private void RemoveSkillAt(int index)
    {
        if (index < 0 || index >= _appliedSkillList.Count)
            return;

        AppliedSkillRuntime runtime = _appliedSkillList[index];
        if (runtime == null || runtime._processor == null)
        {
            _appliedSkillList.RemoveAt(index);
            return;
        }

        SkillProcessorBase skillProcessor = runtime._processor;
        SkillInfo skillInfo = skillProcessor._skillInfo;
        uint[] affectedBuffKeys = skillInfo != null ? skillInfo._buffKeyHashes : null;

        ClearShortcutAssignment(runtime, false);
        _eventRegistryCore?.UnapplySkill(skillProcessor._processorID, skillInfo);

        skillProcessor.OnProcessorEnd();
        _appliedSkillList.RemoveAt(index);

        RemoveSkillBuffs(skillInfo, runtime._source);
        RebuildSkillBuffsForKeys(affectedBuffKeys);

        if (skillInfo != null && skillInfo._isEquipSkill)
            OnSkillLoadoutChanged?.Invoke();
    }

    private int FindAppliedSkillIndex(SkillInfo skillInfo, SkillApplySource source)
    {
        if (skillInfo == null)
            return -1;

        for (int i = 0; i < _appliedSkillList.Count; i++)
        {
            AppliedSkillRuntime runtime = _appliedSkillList[i];
            if (runtime.SkillInfo == skillInfo && runtime._source.Equals(source))
                return i;
        }

        return -1;
    }

    private AppliedSkillRuntime FindAppliedSkillRuntime(uint runtimeID)
    {
        if (runtimeID == 0u)
            return null;

        for (int i = 0; i < _appliedSkillList.Count; i++)
        {
            AppliedSkillRuntime runtime = _appliedSkillList[i];
            if (runtime.RuntimeID == runtimeID)
                return runtime;
        }

        return null;
    }

    private void RemoveBuffAt(int index)
    {
        if (index < 0 || index >= _activeBuffs.Count)
            return;

        BuffRuntime buffRuntime = _activeBuffs[index];
        buffRuntime?._info?.OnRemove(_ownerActor, buffRuntime);

        _activeBuffs.RemoveAt(index);
        if (buffRuntime != null)
            ReleaseBuffRuntime(buffRuntime);
    }

    private static BuffRuntime AcquireBuffRuntime(BuffInfo info, SkillInfo sourceSkill, SkillApplySource source, int stackCount, float remainingTime)
    {
        BuffRuntime runtime = _buffRuntimePool.Get();
        runtime._info = info;
        runtime._sourceSkill = sourceSkill;
        runtime._source = source;
        runtime._userData.Reset();
        runtime._stackCount = stackCount;
        runtime._elapsedTime = 0f;
        runtime._remainingTime = remainingTime;
        runtime._tickTimer = 0f;
        runtime._progressApplied = Stat.k0;
        return runtime;
    }

    private static void ReleaseBuffRuntime(BuffRuntime runtime)
    {
        _buffRuntimePool.Return(runtime);
    }

    private static void OnReleaseBuffRuntime(BuffRuntime runtime)
    {
        runtime?.Reset();
    }

    private void ProcessShortcutInput()
    {
        if (_ownerActor == null || _ownerActor._effectiveControlType != ActorControlType.Input)
            return;

        InputActorComponent inputComponent = _ownerActor.GetActorComponent<InputActorComponent>();
        if (inputComponent == null || !inputComponent.GameplayInputEnabled)
            return;

        for (int i = 0; i < _shortcutSlots.Length; i++)
        {
            if (inputComponent.IsButtonTriggered(kShortcutActionNames[i]))
                TryActivateShortcutSlot(i);
        }
    }

    private bool ExecuteSkillEventRegistry(SkillInfo skillInfo, uint registryID)
    {
        if (skillInfo == null || skillInfo._skillEvents == null || _ownerActor == null)
            return false;

        bool executed = false;
        for (int i = 0; i < skillInfo._skillEvents.Length; i++)
        {
            SkillInfo.SkillGameEventData eventDataGroup = skillInfo._skillEvents[i];
            if (eventDataGroup._registryID != registryID || eventDataGroup._gameEventDatas == null)
                continue;

            for (int j = 0; j < eventDataGroup._gameEventDatas.Length; j++)
            {
                GameEventDataBase eventData = eventDataGroup._gameEventDatas[j];
                if (eventData == null)
                    continue;

                EventExecutionDesc executionDesc = new EventExecutionDesc(_ownerActor.PrimaryEventExecutionSource, false);
                eventData.ExecuteEventToTarget(_ownerActor, _ownerActor, in executionDesc);
                executed = true;
            }
        }

        return executed;
    }

    private void RebuildSkillBuffsForKeys(uint[] affectedBuffKeys)
    {
        if (affectedBuffKeys == null || affectedBuffKeys.Length == 0)
            return;

        HashSet<uint> keySet = new HashSet<uint>();
        for (int i = 0; i < affectedBuffKeys.Length; i++)
        {
            uint buffKey = affectedBuffKeys[i];
            if (buffKey != 0u)
                keySet.Add(buffKey);
        }

        if (keySet.Count == 0)
            return;

        for (int i = _activeBuffs.Count - 1; i >= 0; i--)
        {
            BuffRuntime buffRuntime = _activeBuffs[i];
            if (buffRuntime == null || buffRuntime._info == null || buffRuntime._sourceSkill == null)
                continue;

            if (keySet.Contains(buffRuntime._info._buffKeyHash))
                RemoveBuffAt(i);
        }

        BuffInfoData buffInfoData = GameMaster.InstanceOrNull != null ? GameMaster.InstanceOrNull._buffInfoData : null;
        if (buffInfoData == null)
            return;

        for (int i = 0; i < _appliedSkillList.Count; i++)
        {
            AppliedSkillRuntime runtime = _appliedSkillList[i];
            SkillInfo skillInfo = runtime.SkillInfo;
            if (skillInfo == null || skillInfo._buffKeyHashes == null)
                continue;

            ActorBase executor = ResolveActor(runtime._executorActorId) ?? _ownerActor;
            for (int j = 0; j < skillInfo._buffKeyHashes.Length; j++)
            {
                uint buffKey = skillInfo._buffKeyHashes[j];
                if (!keySet.Contains(buffKey))
                    continue;

                BuffInfo buffInfo = buffInfoData.FindBuffInfo(buffKey);
                if (buffInfo != null)
                    ApplyBuff(executor, buffInfo, skillInfo, runtime._source);
            }
        }
    }

    private ActorBase ResolveActor(ActorID actorID)
    {
        if (!actorID.IsValid() || GameMaster.InstanceOrNull == null || GameMaster.InstanceOrNull._actorManager == null)
            return null;

        return GameMaster.InstanceOrNull._actorManager.GetActorById(actorID);
    }

    private bool CanBindShortcutRuntime(AppliedSkillRuntime runtime)
    {
        return runtime != null
            && runtime.SkillInfo != null
            && runtime.SkillInfo._isEquipSkill;
    }

    private static bool HasSkillEventRegistry(SkillInfo skillInfo, uint registryID)
    {
        if (skillInfo == null || skillInfo._skillEvents == null)
            return false;

        for (int i = 0; i < skillInfo._skillEvents.Length; i++)
        {
            if (skillInfo._skillEvents[i]._registryID == registryID)
                return true;
        }

        return false;
    }

    private static ulong BuildSkillCooltimeKey(AppliedSkillRuntime runtime)
    {
        if (runtime == null || runtime.SkillInfo == null)
            return 0UL;

        SkillApplySource source = runtime._source;
        if (source._itemInstanceId != 0u && source._skillIndex >= 0)
            return ((ulong)source._itemInstanceId << 32) | (uint)source._skillIndex;

        uint fallbackSkillHash = !string.IsNullOrWhiteSpace(runtime.SkillInfo._name)
            ? MathEx.ComputeHash(runtime.SkillInfo._name)
            : 0u;
        return ((ulong)(uint)source._type << 32) | fallbackSkillHash;
    }

    private void ClearShortcutAssignment(AppliedSkillRuntime runtime, bool notify)
    {
        if (runtime == null)
            return;

        int slotIndex = runtime._shortcutSlotIndex;
        if (slotIndex >= 0 && slotIndex < _shortcutSlots.Length && _shortcutSlots[slotIndex] == runtime)
            _shortcutSlots[slotIndex] = null;

        runtime._shortcutSlotIndex = -1;
        if (notify)
            OnSkillLoadoutChanged?.Invoke();
    }

    private void ClearAllShortcutSlots(bool notify)
    {
        bool changed = false;
        for (int i = 0; i < _shortcutSlots.Length; i++)
        {
            AppliedSkillRuntime runtime = _shortcutSlots[i];
            if (runtime == null)
                continue;

            _shortcutSlots[i] = null;
            runtime._shortcutSlotIndex = -1;
            changed = true;
        }

        if (changed && notify)
            OnSkillLoadoutChanged?.Invoke();
    }
}
}