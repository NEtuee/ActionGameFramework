using System;
using UnityEngine;
using System.Collections.Generic;

namespace GameFramework
{
    [Serializable]
    public sealed class InventoryItemInstance
    {
        public uint _instanceId = 0u;
        public uint _itemKeyHash = 0u;
        public uint _sourceRecipeKeyHash = 0u;
        public uint[] _ingredientItemKeyHashes = Array.Empty<uint>();
        public int _enhanceLevel = 0;
        [NonSerialized]
        public ItemInfo _itemInfo = null;
        public string[] _grantedSkillNames = Array.Empty<string>();

        public uint ItemKeyHash => _itemKeyHash;
        public ItemInfo ItemInfo
        {
            get
            {
                if (_itemInfo != null && _itemInfo._keyHash == _itemKeyHash)
                    return _itemInfo;

                if (_itemKeyHash == 0u)
                {
                    _itemInfo = null;
                    return null;
                }

                GameMaster master = GameMaster.InstanceOrNull;
                _itemInfo = master != null && master._itemInfoData != null ? master._itemInfoData.FindItemInfo(_itemKeyHash) : null;
                return _itemInfo;
            }
        }

        public IReadOnlyList<string> SkillNames => _grantedSkillNames;
        public IReadOnlyList<string> GrantedSkillNames => _grantedSkillNames;
        public bool IsValid => ItemInfo != null && ItemKeyHash != 0u;

        public void SetItemInfo(ItemInfo itemInfo)
        {
            _itemInfo = itemInfo;
            _itemKeyHash = itemInfo != null ? itemInfo._keyHash : 0u;
        }

        public bool HasSameStackSignature(InventoryItemInstance other)
        {
            if (other == null || !IsValid || !other.IsValid)
                return false;

            if (ItemKeyHash != other.ItemKeyHash)
                return false;

            if (_sourceRecipeKeyHash != other._sourceRecipeKeyHash)
                return false;

            if (_enhanceLevel != other._enhanceLevel)
                return false;

            if (!AreEqualArrays(_ingredientItemKeyHashes, other._ingredientItemKeyHashes))
                return false;

            int skillCount = _grantedSkillNames != null ? _grantedSkillNames.Length : 0;
            int otherSkillCount = other._grantedSkillNames != null ? other._grantedSkillNames.Length : 0;
            if (skillCount != otherSkillCount)
                return false;

            for (int i = 0; i < skillCount; i++)
            {
                if (!string.Equals(_grantedSkillNames[i], other._grantedSkillNames[i], StringComparison.Ordinal))
                    return false;
            }

            return true;
        }

        private static bool AreEqualArrays(uint[] left, uint[] right)
        {
            int leftLength = left != null ? left.Length : 0;
            int rightLength = right != null ? right.Length : 0;
            if (leftLength != rightLength)
                return false;

            for (int i = 0; i < leftLength; i++)
            {
                if (left[i] != right[i])
                    return false;
            }

            return true;
        }
    }

    [Serializable]
    public sealed class InventoryItemStack
    {
        [NonSerialized]
        public ItemInfo _cachedItemInfo = null;
        public int _count = 0;
        public int _slotIndex = -1;
        public readonly List<InventoryItemInstance> _instances = new List<InventoryItemInstance>();

        public uint ItemKeyHash => PrimaryItemInstance != null ? PrimaryItemInstance.ItemKeyHash : 0u;
        public InventoryItemInstance PrimaryItemInstance => _instances.Count > 0 ? _instances[0] : null;
        public IReadOnlyList<InventoryItemInstance> ItemInstances => _instances;
        public ItemInfo ItemInfo => PrimaryItemInstance != null ? PrimaryItemInstance.ItemInfo : _cachedItemInfo;

        public void SyncPresentationState()
        {
            InventoryItemInstance primaryItemInstance = PrimaryItemInstance;
            _cachedItemInfo = primaryItemInstance != null ? primaryItemInstance.ItemInfo : null;
            _count = _instances.Count;
        }

        public bool CanMergeInstance(InventoryItemInstance itemInstance)
        {
            if (itemInstance == null || !itemInstance.IsValid)
                return false;

            if (_instances.Count == 0)
                return true;

            ItemInfo stackItemInfo = ItemInfo;
            if (ItemKeyHash == 0u || stackItemInfo == null || !stackItemInfo.Stackable)
                return false;

            if (_count >= stackItemInfo.MaxStackCount)
                return false;

            InventoryItemInstance primaryItemInstance = PrimaryItemInstance;
            return primaryItemInstance != null && primaryItemInstance.HasSameStackSignature(itemInstance);
        }

        public bool AddInstance(InventoryItemInstance itemInstance)
        {
            if (!CanMergeInstance(itemInstance))
                return false;

            _instances.Add(itemInstance);
            SyncPresentationState();
            return true;
        }

        public bool RemoveInstance(uint instanceId, out InventoryItemInstance removedInstance)
        {
            removedInstance = null;
            if (instanceId == 0u)
                return false;

            for (int i = 0; i < _instances.Count; i++)
            {
                InventoryItemInstance itemInstance = _instances[i];
                if (itemInstance == null || itemInstance._instanceId != instanceId)
                    continue;

                removedInstance = itemInstance;
                _instances.RemoveAt(i);
                SyncPresentationState();
                return true;
            }

            return false;
        }

        public InventoryItemInstance RemoveLastInstance()
        {
            if (_instances.Count == 0)
                return null;

            int lastIndex = _instances.Count - 1;
            InventoryItemInstance removedInstance = _instances[lastIndex];
            _instances.RemoveAt(lastIndex);
            SyncPresentationState();
            return removedInstance;
        }
    }

    [Serializable]
    public sealed class InventoryItemContainer
    {
        public ItemTagFlags _containerTag = ItemTagFlags.None;
        public string _displayName = string.Empty;
        public int _maxSlotCount = 0;
        public readonly List<InventoryItemStack> _itemStacks = new List<InventoryItemStack>();
    }

    public readonly struct InventoryItemDisplayEntry
    {
        public readonly ItemTagFlags _containerTag;
        public readonly int _slotIndex;
        public readonly InventoryItemStack _stack;

        public InventoryItemDisplayEntry(ItemTagFlags containerTag, int slotIndex, InventoryItemStack stack)
        {
            _containerTag = containerTag;
            _slotIndex = slotIndex;
            _stack = stack;
        }
    }

    [Serializable]
    public sealed class InventoryEquipSlot
    {
        public uint _slotHash = 0u;
        public InventoryItemInstance _equippedItemInstance = null;
        public ItemInfo _equippedItem = null;
        public ActorID _equippedGimmickActorId = ActorID.Invalid;

        public void SyncEquippedItem()
        {
            _equippedItem = _equippedItemInstance != null ? _equippedItemInstance.ItemInfo : null;
        }
    }

    public class InventoryActorComponent : ActorComponentBase
    {
        private const float kDroppedItemScatterRadius = 0.35f;
        private const int kDefaultMaxSlotCountPerContainer = 20;
        private static uint sNextItemInstanceId = 1u;

        private static readonly ItemTagFlags[] kDefaultContainerOrder =
        {
            ItemTagFlags.Misc,
            ItemTagFlags.Consumable,
            ItemTagFlags.Equipment,
            ItemTagFlags.Material,
            ItemTagFlags.Quest,
        };

        public override ActorComponentType GetActorComponentType() => ActorComponentType.Inventory;

        private readonly List<InventoryItemContainer> _itemContainers = new List<InventoryItemContainer>();
        private readonly List<InventoryEquipSlot> _equipSlots = new List<InventoryEquipSlot>();
        private readonly List<InventoryItemStack> _itemStackCache = new List<InventoryItemStack>();
        private readonly List<SkillInfo> _resolvedItemSkills = new List<SkillInfo>();

        public IReadOnlyList<InventoryItemContainer> _containers => _itemContainers;
        public IReadOnlyList<InventoryItemStack> _items
        {
            get
            {
                RefreshItemStackCache();
                return _itemStackCache;
            }
        }

        public IReadOnlyList<InventoryEquipSlot> _slots => _equipSlots;

        public override void OnInitialize()
        {
            base.OnInitialize();

            EnsureDefaultContainers();

            if (_equipSlots.Count == 0)
                InitializeDefaultSlots();
        }

        public override void OnRelease()
        {
            ClearEquippedItems(false);
            _equipSlots.Clear();

            for (int i = 0; i < _itemContainers.Count; i++)
                _itemContainers[i]?._itemStacks.Clear();

            _itemContainers.Clear();
            _itemStackCache.Clear();
        }

        public void SetEquipSlots(uint[] slotHashes)
        {
            ClearEquippedItems(true);
            _equipSlots.Clear();

            if (slotHashes == null)
                return;

            for (int i = 0; i < slotHashes.Length; i++)
                AddEquipSlot(slotHashes[i]);
        }

        public void InitializeSlots(ItemSlotData slotData)
        {
            if (slotData == null || slotData._slotInfos == null)
                return;

            uint[] slotHashes = new uint[slotData._slotInfos.Length];
            for (int i = 0; i < slotData._slotInfos.Length; i++)
            {
                ItemSlotInfo slotInfo = slotData._slotInfos[i];
                slotHashes[i] = slotInfo != null ? slotInfo._nameHash : 0u;
            }

            SetEquipSlots(slotHashes);
        }

        public bool AddEquipSlot(uint slotHash)
        {
            if (slotHash == 0 || FindEquipSlot(slotHash) != null)
                return false;

            _equipSlots.Add(new InventoryEquipSlot { _slotHash = slotHash });
            return true;
        }

        public bool HasEquipSlot(uint slotHash)
        {
            return FindEquipSlot(slotHash) != null;
        }

        public int GetDisplaySlotCapacity(ItemTagFlags containerTag)
        {
            if (containerTag == ItemTagFlags.None)
                return kDefaultMaxSlotCountPerContainer;

            InventoryItemContainer container = FindItemContainer(containerTag);
            return GetMaxSlotCount(container);
        }

        public bool CanAddItem(ItemInfo itemInfo, int count = 1)
        {
            if (itemInfo == null || itemInfo._keyHash == 0 || count <= 0)
                return false;

            EnsureDefaultContainers();

            InventoryItemContainer container = ResolveTargetContainer(itemInfo);
            if (container == null)
                return false;

            InventoryItemInstance previewInstance = CreatePreviewItemInstance(itemInfo);
            return CanAddItemInstances(container, previewInstance, count);
        }

        public bool CanAddItem(uint itemKeyHash, int count = 1)
        {
            return CanAddItem(ResolveItemInfo(itemKeyHash), count);
        }

        public bool AddItem(ItemInfo itemInfo, int count = 1)
        {
            if (!CanAddItem(itemInfo, count))
                return false;

            InventoryItemContainer container = ResolveTargetContainer(itemInfo);
            if (container == null)
                return false;

            for (int i = 0; i < count; i++)
            {
                InventoryItemInstance itemInstance = CreateItemInstance(itemInfo);
                if (itemInstance == null || !AddItemInstanceInternal(container, itemInstance))
                    return false;
            }

            return true;
        }

        public bool CanAddItemInstance(InventoryItemInstance itemInstance)
        {
            if (itemInstance == null || !itemInstance.IsValid)
                return false;

            EnsureDefaultContainers();

            InventoryItemContainer container = ResolveTargetContainer(itemInstance.ItemInfo);
            if (container == null)
                return false;

            return CanAddItemInstances(container, itemInstance, 1);
        }

        public bool AddItemInstance(InventoryItemInstance itemInstance)
        {
            if (!CanAddItemInstance(itemInstance))
                return false;

            InventoryItemContainer container = ResolveTargetContainer(itemInstance.ItemInfo);
            return AddItemInstanceInternal(container, itemInstance);
        }

        public bool AddItem(uint itemKeyHash, int count = 1)
        {
            ItemInfo itemInfo = ResolveItemInfo(itemKeyHash);
            return AddItem(itemInfo, count);
        }

        public int GetItemCount(uint itemKeyHash)
        {
            if (itemKeyHash == 0)
                return 0;

            int totalCount = 0;
            for (int c = 0; c < _itemContainers.Count; c++)
            {
                List<InventoryItemStack> itemStacks = _itemContainers[c]._itemStacks;
                for (int i = 0; i < itemStacks.Count; i++)
                {
                    InventoryItemStack stack = itemStacks[i];
                    if (stack == null || stack.ItemKeyHash != itemKeyHash)
                        continue;

                    totalCount += Mathf.Max(0, stack._count);
                }
            }

            return totalCount;
        }

        public bool HasItem(uint itemKeyHash, int count = 1)
        {
            return GetItemCount(itemKeyHash) >= Mathf.Max(1, count);
        }

        public bool RemoveItem(uint itemKeyHash, int count = 1)
        {
            count = Mathf.Max(1, count);
            if (!HasItem(itemKeyHash, count))
                return false;

            for (int c = _itemContainers.Count - 1; c >= 0 && count > 0; c--)
            {
                InventoryItemContainer container = _itemContainers[c];
                List<InventoryItemStack> itemStacks = container._itemStacks;

                for (int i = itemStacks.Count - 1; i >= 0 && count > 0; i--)
                {
                    InventoryItemStack stack = itemStacks[i];
                    if (stack == null || stack.ItemKeyHash != itemKeyHash)
                        continue;

                    while (count > 0 && stack._count > 0)
                    {
                        if (stack.RemoveLastInstance() == null)
                            break;

                        count--;
                    }

                    if (stack._count <= 0)
                        itemStacks.RemoveAt(i);
                }
            }

            return count == 0;
        }

        public bool RemoveItemInstance(uint instanceId)
        {
            return TryRemoveItemInstance(instanceId, out _);
        }

        public bool TryRemoveItemInstance(uint instanceId, out InventoryItemInstance removedItemInstance)
        {
            removedItemInstance = null;
            if (instanceId == 0u)
                return false;

            for (int c = 0; c < _itemContainers.Count; c++)
            {
                InventoryItemContainer container = _itemContainers[c];
                List<InventoryItemStack> itemStacks = container._itemStacks;
                for (int i = itemStacks.Count - 1; i >= 0; i--)
                {
                    InventoryItemStack stack = itemStacks[i];
                    if (stack == null)
                        continue;

                    if (!stack.RemoveInstance(instanceId, out removedItemInstance))
                        continue;

                    if (stack._count <= 0)
                        itemStacks.RemoveAt(i);

                    return true;
                }
            }

            return false;
        }

        public bool HasItemInstance(uint instanceId)
        {
            return FindItemInstance(instanceId) != null;
        }

        public void CollectItemInstances(List<InventoryItemInstance> results, ItemTagFlags containerTag = ItemTagFlags.None)
        {
            if (results == null)
                return;

            results.Clear();

            if (containerTag != ItemTagFlags.None)
            {
                CollectItemInstancesFromContainer(results, FindItemContainer(containerTag));
                return;
            }

            for (int i = 0; i < _itemContainers.Count; i++)
                CollectItemInstancesFromContainer(results, _itemContainers[i]);
        }

        public bool TryConsumeItemInstances(List<InventoryItemInstance> itemInstances, List<InventoryItemInstance> removedInstances = null)
        {
            if (itemInstances == null || itemInstances.Count == 0)
                return false;

            HashSet<uint> uniqueInstanceIds = new HashSet<uint>();
            for (int i = 0; i < itemInstances.Count; i++)
            {
                InventoryItemInstance itemInstance = itemInstances[i];
                if (itemInstance == null || !itemInstance.IsValid)
                    return false;

                if (!uniqueInstanceIds.Add(itemInstance._instanceId) || !HasItemInstance(itemInstance._instanceId))
                    return false;
            }

            List<InventoryItemInstance> rollbackBuffer = removedInstances ?? new List<InventoryItemInstance>(itemInstances.Count);
            rollbackBuffer.Clear();

            for (int i = 0; i < itemInstances.Count; i++)
            {
                InventoryItemInstance itemInstance = itemInstances[i];
                if (TryRemoveItemInstance(itemInstance._instanceId, out InventoryItemInstance removedItemInstance))
                {
                    rollbackBuffer.Add(removedItemInstance);
                    continue;
                }

                for (int rollbackIndex = rollbackBuffer.Count - 1; rollbackIndex >= 0; rollbackIndex--)
                    AddItemInstance(rollbackBuffer[rollbackIndex]);

                if (removedInstances == null)
                    rollbackBuffer.Clear();

                return false;
            }

            return true;
        }

        public InventoryItemStack GetItemStackAtSlotIndex(int slotIndex, ItemTagFlags containerTag)
        {
            if (slotIndex < 0)
                return null;

            InventoryItemContainer container = FindItemContainer(containerTag);
            if (container == null || !IsValidSlotIndex(container, slotIndex))
                return null;

            EnsureItemSlotIndices(container);
            for (int i = 0; i < container._itemStacks.Count; i++)
            {
                InventoryItemStack stack = container._itemStacks[i];
                if (stack != null && IsValidSlotIndex(container, stack._slotIndex) && stack._slotIndex == slotIndex)
                    return stack;
            }

            return null;
        }

        public void CollectItemSlotIndices(List<int> results, ItemTagFlags containerTag)
        {
            if (results == null)
                return;

            results.Clear();

            InventoryItemContainer container = FindItemContainer(containerTag);
            if (container == null)
                return;

            EnsureItemSlotIndices(container);
            for (int i = 0; i < container._itemStacks.Count; i++)
            {
                InventoryItemStack stack = container._itemStacks[i];
                if (stack == null || stack.ItemKeyHash == 0u || !IsValidSlotIndex(container, stack._slotIndex))
                    continue;

                results.Add(stack._slotIndex);
            }

            results.Sort();
        }

        public void CollectItemDisplayEntries(List<InventoryItemDisplayEntry> results, ItemTagFlags containerTag = ItemTagFlags.None)
        {
            if (results == null)
                return;

            results.Clear();

            if (containerTag == ItemTagFlags.None)
            {
                for (int i = 0; i < kDefaultContainerOrder.Length; i++)
                    AppendContainerEntries(results, kDefaultContainerOrder[i]);

                return;
            }

            AppendContainerEntries(results, containerTag);
        }

        public bool MoveItemStackToSlot(ItemTagFlags containerTag, int fromSlotIndex, int toSlotIndex)
        {
            return MoveItemStackToContainer(containerTag, fromSlotIndex, containerTag, toSlotIndex);
        }

        public bool MoveItemStackToContainer(ItemTagFlags sourceContainerTag, int sourceSlotIndex, ItemTagFlags targetContainerTag, int targetSlotIndex)
        {
            if (sourceSlotIndex < 0 || targetSlotIndex < 0)
                return false;

            InventoryItemContainer sourceContainer = FindItemContainer(sourceContainerTag);
            InventoryItemContainer targetContainer = FindItemContainer(targetContainerTag);
            if (sourceContainer == null || targetContainer == null)
                return false;

            if (!IsValidSlotIndex(sourceContainer, sourceSlotIndex) || !IsValidSlotIndex(targetContainer, targetSlotIndex))
                return false;

            EnsureItemSlotIndices(sourceContainer);
            EnsureItemSlotIndices(targetContainer);

            InventoryItemStack sourceStack = GetItemStackAtSlotIndex(sourceSlotIndex, sourceContainerTag);
            if (sourceStack == null)
                return false;

            if (!CanStoreItemInContainer(targetContainerTag, sourceStack.ItemInfo))
                return false;

            InventoryItemStack targetStack = GetItemStackAtSlotIndex(targetSlotIndex, targetContainerTag);
            if (sourceContainerTag == targetContainerTag)
            {
                if (sourceSlotIndex == targetSlotIndex)
                    return true;

                if (targetStack == null)
                {
                    sourceStack._slotIndex = targetSlotIndex;
                    return true;
                }

                if (TryMergeItemStacks(sourceContainer, sourceStack, targetStack))
                    return true;

                targetStack._slotIndex = sourceSlotIndex;
                sourceStack._slotIndex = targetSlotIndex;
                return true;
            }

            if (targetStack != null)
            {
                if (TryMergeItemStacks(sourceContainer, sourceStack, targetStack))
                    return true;

                return false;
            }

            sourceContainer._itemStacks.Remove(sourceStack);
            sourceStack._slotIndex = targetSlotIndex;
            targetContainer._itemStacks.Add(sourceStack);
            return true;
        }

        public bool DropItemStackAtSlotIndex(ItemTagFlags containerTag, int slotIndex)
        {
            if (slotIndex < 0 || _ownerActor == null)
                return false;

            InventoryItemContainer container = FindItemContainer(containerTag);
            if (container == null)
                return false;

            EnsureItemSlotIndices(container);

            InventoryItemStack stack = GetItemStackAtSlotIndex(slotIndex, containerTag);
            if (stack == null || stack.ItemKeyHash == 0u)
                return false;

            if (stack.ItemInstances == null || stack.ItemInstances.Count == 0)
                return false;

            Vector3 spawnPosition = _ownerActor.GetCenterPosition();
            List<InventoryItemInstance> droppedInstances = new List<InventoryItemInstance>(stack.ItemInstances.Count);
            for (int i = 0; i < stack.ItemInstances.Count; i++)
            {
                InventoryItemInstance itemInstance = stack.ItemInstances[i];
                if (itemInstance != null && itemInstance.IsValid)
                    droppedInstances.Add(itemInstance);
            }

            if (droppedInstances.Count == 0)
                return false;

            int spawnCount = ItemSpawnUtility.SpawnDroppedPickupGimmicks(_ownerActor, droppedInstances, spawnPosition, kDroppedItemScatterRadius);
            if (spawnCount != droppedInstances.Count)
                return false;

            container._itemStacks.Remove(stack);
            return true;
        }

        public bool CanStoreItemInContainer(ItemTagFlags containerTag, ItemInfo itemInfo)
        {
            if (itemInfo == null || containerTag == ItemTagFlags.None)
                return false;

            return itemInfo.MatchesTagFilter(containerTag);
        }

        public bool CanEquipItemToSlot(uint slotHash, ItemInfo itemInfo)
        {
            if (itemInfo == null)
                return false;

            if (!HasEquipSlot(slotHash))
                return false;

            return itemInfo.CanEquipToSlot(slotHash);
        }

        public bool TryEquipItemFromSlot(uint slotHash, ItemTagFlags containerTag, int sourceSlotIndex)
        {
            InventoryItemStack stack = GetItemStackAtSlotIndex(sourceSlotIndex, containerTag);
            return TryEquipItem(slotHash, stack != null ? stack.PrimaryItemInstance : null);
        }

        public bool TryEquipItem(uint slotHash, uint itemKeyHash)
        {
            return TryEquipItem(slotHash, PeekStoredItemInstance(itemKeyHash));
        }

        public bool TryUnequipItem(uint slotHash)
        {
            InventoryEquipSlot equipSlot = FindEquipSlot(slotHash);
            if (equipSlot == null || equipSlot._equippedItemInstance == null)
                return false;

            InventoryItemInstance itemInstance = equipSlot._equippedItemInstance;
            if (!CanAddItemInstance(itemInstance))
                return false;

            equipSlot._equippedItemInstance = null;
            equipSlot.SyncEquippedItem();

            UnapplyEquippedItemSkill(equipSlot._slotHash, itemInstance);
            ReleaseEquippedGimmick(equipSlot);
            AddItemInstance(itemInstance);
            return true;
        }

        public bool TryUnequipItemToSlot(uint slotHash, ItemTagFlags containerTag, int targetSlotIndex)
        {
            if (targetSlotIndex < 0)
                return false;

            InventoryEquipSlot equipSlot = FindEquipSlot(slotHash);
            if (equipSlot == null || equipSlot._equippedItemInstance == null)
                return false;

            InventoryItemInstance itemInstance = equipSlot._equippedItemInstance;
            ItemInfo itemInfo = itemInstance.ItemInfo;
            if (!CanStoreItemInContainer(containerTag, itemInfo))
                return false;

            InventoryItemContainer container = FindItemContainer(containerTag);
            if (container == null)
                return false;

            EnsureItemSlotIndices(container);
            if (!IsValidSlotIndex(container, targetSlotIndex))
                return false;

            if (GetItemStackAtSlotIndex(targetSlotIndex, containerTag) != null)
                return false;

            equipSlot._equippedItemInstance = null;
            equipSlot.SyncEquippedItem();

            UnapplyEquippedItemSkill(equipSlot._slotHash, itemInstance);
            ReleaseEquippedGimmick(equipSlot);

            return AddItemInstanceInternal(container, itemInstance, targetSlotIndex);
        }

        public bool DropEquippedItem(uint slotHash)
        {
            InventoryEquipSlot equipSlot = FindEquipSlot(slotHash);
            if (equipSlot == null || equipSlot._equippedItemInstance == null || _ownerActor == null)
                return false;

            InventoryItemInstance itemInstance = equipSlot._equippedItemInstance;
            ItemInfo itemInfo = itemInstance.ItemInfo;
            Vector3 spawnPosition = _ownerActor.GetCenterPosition();
            GimmickActor gimmickActor = ItemSpawnUtility.SpawnPickupGimmick(_ownerActor, itemInstance, spawnPosition);
            if (gimmickActor == null)
                return false;

            GimmickActorComponent gimmickComponent = gimmickActor.GetActorComponent<GimmickActorComponent>();
            if (gimmickComponent != null)
            {
                ShotParams shotParams = ShotParams.FromAngle(
                    UnityEngine.Random.Range(45f, 135f),
                    UnityEngine.Random.Range(12f, 15f),
                    false);
                gimmickComponent._movementController.StartShot(shotParams, 1);
            }

            equipSlot._equippedItemInstance = null;
            equipSlot.SyncEquippedItem();
            UnapplyEquippedItemSkill(equipSlot._slotHash, itemInstance);
            ReleaseEquippedGimmick(equipSlot);
            return true;
        }

        public bool TryUseItem(uint itemKeyHash)
        {
            InventoryItemInstance itemInstance = PeekStoredItemInstance(itemKeyHash);
            ItemInfo itemInfo = itemInstance != null ? itemInstance.ItemInfo : null;
            if (itemInfo == null || !itemInfo.CanUse)
                return false;

            if (!ExecuteItemSkillEvents(itemInstance, EventRegistryID.kEventRegistryID_OnUse))
                return false;

            if (itemInfo.ConsumeOnUse)
                return RemoveItemInstance(itemInstance._instanceId);

            return true;
        }

        public bool TryActiveItem(uint itemKeyHash)
        {
            InventoryItemInstance itemInstance = PeekStoredItemInstance(itemKeyHash);
            ItemInfo itemInfo = itemInstance != null ? itemInstance.ItemInfo : null;
            if (itemInfo == null || !itemInfo.CanActive)
                return false;

            return ExecuteItemSkillEvents(itemInstance, EventRegistryID.kEventRegistryID_OnActive);
        }

        private void InitializeDefaultSlots()
        {
            EquipmentSlotProfile profile = ResolveEquipmentSlotProfile();
            if (profile != null)
            {
                SetEquipSlots(profile._slotHashes);
                return;
            }

            InitializeSlots(GameMaster.Instance._itemSlotData);
        }

        private EquipmentSlotProfile ResolveEquipmentSlotProfile()
        {
            CharacterActorComponent characterComponent = _ownerActor.GetActorComponent<CharacterActorComponent>();
            CharacterInfo characterInfo = characterComponent != null ? characterComponent._characterInfo : null;
            if (characterInfo == null || characterInfo._equipmentSlotProfileKeyHash == 0)
                return null;

            return GameMaster.Instance._equipmentSlotProfileData.FindProfile(characterInfo._equipmentSlotProfileKeyHash);
        }

        private void ClearEquippedItems(bool returnToInventory)
        {
            for (int i = 0; i < _equipSlots.Count; i++)
            {
                InventoryEquipSlot equipSlot = _equipSlots[i];
                if (equipSlot == null || equipSlot._equippedItemInstance == null)
                    continue;

                InventoryItemInstance itemInstance = equipSlot._equippedItemInstance;
                equipSlot._equippedItemInstance = null;
                equipSlot.SyncEquippedItem();

                UnapplyEquippedItemSkill(equipSlot._slotHash, itemInstance);
                ReleaseEquippedGimmick(equipSlot);
                if (returnToInventory)
                    AddItemInstance(itemInstance);
            }
        }

        private InventoryEquipSlot FindEquipSlot(uint slotHash)
        {
            if (slotHash == 0)
                return null;

            for (int i = 0; i < _equipSlots.Count; i++)
            {
                InventoryEquipSlot equipSlot = _equipSlots[i];
                if (equipSlot != null && equipSlot._slotHash == slotHash)
                    return equipSlot;
            }

            return null;
        }

        private InventoryItemStack FindItemStack(uint itemKeyHash, ItemTagFlags containerTag = ItemTagFlags.None)
        {
            if (containerTag != ItemTagFlags.None)
            {
                InventoryItemContainer container = FindItemContainer(containerTag);
                if (container == null)
                    return null;

                EnsureItemSlotIndices(container);
                for (int i = 0; i < container._itemStacks.Count; i++)
                {
                    InventoryItemStack stack = container._itemStacks[i];
                    if (stack != null && stack.ItemKeyHash == itemKeyHash)
                        return stack;
                }

                return null;
            }

            for (int c = 0; c < _itemContainers.Count; c++)
            {
                InventoryItemStack stack = FindItemStack(itemKeyHash, _itemContainers[c]._containerTag);
                if (stack != null)
                    return stack;
            }

            return null;
        }

        private bool TryMergeItemStacks(InventoryItemContainer sourceContainer, InventoryItemStack sourceStack, InventoryItemStack targetStack)
        {
            if (sourceContainer == null || sourceStack == null || targetStack == null)
                return false;

            if (!CanMergeItemStacks(sourceStack, targetStack))
                return false;

            int transferableCount = Mathf.Min(sourceStack._count, GetRemainingStackCapacity(targetStack));
            if (transferableCount <= 0)
                return false;

            for (int i = 0; i < transferableCount; i++)
            {
                InventoryItemInstance transferredInstance = sourceStack.RemoveLastInstance();
                if (transferredInstance == null || !targetStack.AddInstance(transferredInstance))
                    return false;
            }

            if (sourceStack._count <= 0)
                sourceContainer._itemStacks.Remove(sourceStack);

            return true;
        }

        private bool CanMergeItemStacks(InventoryItemStack sourceStack, InventoryItemStack targetStack)
        {
            if (sourceStack == null || targetStack == null)
                return false;

            if (sourceStack.ItemKeyHash == 0u || targetStack.ItemKeyHash == 0u)
                return false;

            ItemInfo sourceItemInfo = sourceStack.ItemInfo;
            ItemInfo targetItemInfo = targetStack.ItemInfo;
            if (sourceItemInfo == null || targetItemInfo == null)
                return false;

            if (!sourceItemInfo.Stackable || !targetItemInfo.Stackable)
                return false;

            InventoryItemInstance sourceItemInstance = sourceStack.PrimaryItemInstance;
            InventoryItemInstance targetItemInstance = targetStack.PrimaryItemInstance;
            if (sourceItemInstance == null || targetItemInstance == null)
                return false;

            if (!sourceItemInstance.HasSameStackSignature(targetItemInstance))
                return false;

            return GetRemainingStackCapacity(targetStack) > 0;
        }

        private ItemInfo PeekStoredItem(uint itemKeyHash)
        {
            InventoryItemInstance itemInstance = PeekStoredItemInstance(itemKeyHash);
            return itemInstance != null ? itemInstance.ItemInfo : null;
        }

        private InventoryItemInstance PeekStoredItemInstance(uint itemKeyHash)
        {
            InventoryItemStack stack = FindItemStack(itemKeyHash);
            return stack != null ? stack.PrimaryItemInstance : null;
        }

        private InventoryItemInstance FindItemInstance(uint instanceId)
        {
            if (instanceId == 0u)
                return null;

            for (int c = 0; c < _itemContainers.Count; c++)
            {
                List<InventoryItemStack> itemStacks = _itemContainers[c]._itemStacks;
                for (int i = 0; i < itemStacks.Count; i++)
                {
                    InventoryItemStack stack = itemStacks[i];
                    if (stack == null || stack.ItemInstances == null)
                        continue;

                    IReadOnlyList<InventoryItemInstance> itemInstances = stack.ItemInstances;
                    for (int j = 0; j < itemInstances.Count; j++)
                    {
                        InventoryItemInstance itemInstance = itemInstances[j];
                        if (itemInstance != null && itemInstance._instanceId == instanceId)
                            return itemInstance;
                    }
                }
            }

            return null;
        }

        private static void CollectItemInstancesFromContainer(List<InventoryItemInstance> results, InventoryItemContainer container)
        {
            if (results == null || container == null || container._itemStacks == null)
                return;

            for (int i = 0; i < container._itemStacks.Count; i++)
            {
                InventoryItemStack stack = container._itemStacks[i];
                if (stack == null || stack.ItemInstances == null)
                    continue;

                IReadOnlyList<InventoryItemInstance> itemInstances = stack.ItemInstances;
                for (int j = 0; j < itemInstances.Count; j++)
                {
                    InventoryItemInstance itemInstance = itemInstances[j];
                    if (itemInstance != null && itemInstance.IsValid)
                        results.Add(itemInstance);
                }
            }
        }

        private ItemInfo ResolveItemInfo(uint itemKeyHash)
        {
            return GameMaster.Instance._itemInfoData.FindItemInfo(itemKeyHash);
        }

        private bool TryEquipItem(uint slotHash, InventoryItemInstance itemInstance)
        {
            InventoryEquipSlot equipSlot = FindEquipSlot(slotHash);
            ItemInfo itemInfo = itemInstance != null ? itemInstance.ItemInfo : null;
            if (equipSlot == null || itemInfo == null || !CanEquipItemToSlot(slotHash, itemInfo))
                return false;

            if (equipSlot._equippedItemInstance != null && equipSlot._equippedItemInstance._instanceId == itemInstance._instanceId)
                return true;

            if (!RemoveItemInstance(itemInstance._instanceId))
                return false;

            if (equipSlot._equippedItemInstance != null)
            {
                InventoryItemInstance equippedItemInstance = equipSlot._equippedItemInstance;
                UnapplyEquippedItemSkill(equipSlot._slotHash, equippedItemInstance);
                ReleaseEquippedGimmick(equipSlot);
                AddItemInstance(equippedItemInstance);
            }

            equipSlot._equippedItemInstance = itemInstance;
            equipSlot.SyncEquippedItem();
            ApplyEquippedItemSkill(equipSlot._slotHash, itemInstance);
            SpawnEquippedGimmick(equipSlot, itemInfo);
            return true;
        }

        private void CollectResolvedItemSkills(InventoryItemInstance itemInstance, List<SkillInfo> results)
        {
            results.Clear();
            if (itemInstance == null || itemInstance._grantedSkillNames == null || itemInstance._grantedSkillNames.Length == 0)
                return;

            SkillInfoData skillInfoData = GameMaster.Instance != null ? GameMaster.Instance._skillInfoData : null;
            if (skillInfoData == null)
                return;

            for (int i = 0; i < itemInstance._grantedSkillNames.Length; i++)
            {
                string skillName = itemInstance._grantedSkillNames[i];
                if (string.IsNullOrWhiteSpace(skillName))
                    continue;

                SkillInfo skillInfo = skillInfoData.FindSkillInfo(skillName);
                if (skillInfo != null)
                    results.Add(skillInfo);
            }
        }

        private void ApplyEquippedItemSkill(uint slotHash, InventoryItemInstance itemInstance)
        {
            ForEachResolvedItemSkill(slotHash, itemInstance, static (skillComponent, ownerActor, skillInfo, source) => skillComponent.ApplySkillFromSource(ownerActor, skillInfo, source));
        }

        private void UnapplyEquippedItemSkill(uint slotHash, InventoryItemInstance itemInstance)
        {
            ForEachResolvedItemSkill(slotHash, itemInstance, static (skillComponent, ownerActor, skillInfo, source) => skillComponent.ReleaseSkillFromSource(skillInfo, source));
        }

        private bool ExecuteItemSkillEvents(InventoryItemInstance itemInstance, uint registryID)
        {
            if (itemInstance == null)
                return false;

            bool executed = false;
            CollectResolvedItemSkills(itemInstance, _resolvedItemSkills);
            for (int i = 0; i < _resolvedItemSkills.Count; i++)
            {
                if (ExecuteItemSkillEvent(_resolvedItemSkills[i], registryID))
                    executed = true;
            }

            return executed;
        }

        private void ForEachResolvedItemSkill(uint slotHash, InventoryItemInstance itemInstance, Action<SkillActorComponent, ActorBase, SkillInfo, SkillApplySource> action)
        {
            if (itemInstance == null || action == null)
                return;

            SkillActorComponent skillComponent = _ownerActor.GetActorComponent<SkillActorComponent>();
            if (skillComponent == null)
                return;

            SkillInfoData skillInfoData = GameMaster.Instance != null ? GameMaster.Instance._skillInfoData : null;
            if (skillInfoData == null || itemInstance._grantedSkillNames == null)
                return;

            for (int i = 0; i < itemInstance._grantedSkillNames.Length; i++)
            {
                string skillName = itemInstance._grantedSkillNames[i];
                if (string.IsNullOrWhiteSpace(skillName))
                    continue;

                SkillInfo skillInfo = skillInfoData.FindSkillInfo(skillName);
                if (skillInfo == null)
                    continue;

                action(skillComponent, _ownerActor, skillInfo, CreateEquipSkillSource(slotHash, itemInstance, i));
            }
        }

        public static InventoryItemInstance CreatePreviewItemInstance(ItemInfo itemInfo, IEnumerable<string> additionalSkillNames = null, uint sourceRecipeKeyHash = 0u, IEnumerable<uint> ingredientItemKeyHashes = null)
        {
            if (itemInfo == null || itemInfo._keyHash == 0u)
                return null;

            return new InventoryItemInstance
            {
                _instanceId = 0u,
                _itemKeyHash = itemInfo._keyHash,
                _sourceRecipeKeyHash = sourceRecipeKeyHash,
                _ingredientItemKeyHashes = BuildMergedIngredientItemKeyHashes(ingredientItemKeyHashes),
                _itemInfo = itemInfo,
                _grantedSkillNames = BuildMergedSkillNames(itemInfo, additionalSkillNames),
            };
        }

        public static InventoryItemInstance CreateItemInstance(ItemInfo itemInfo, IEnumerable<string> additionalSkillNames = null, uint sourceRecipeKeyHash = 0u, IEnumerable<uint> ingredientItemKeyHashes = null)
        {
            InventoryItemInstance previewInstance = CreatePreviewItemInstance(itemInfo, additionalSkillNames, sourceRecipeKeyHash, ingredientItemKeyHashes);
            if (previewInstance == null)
                return null;

            previewInstance._instanceId = GenerateNextItemInstanceId();
            return previewInstance;
        }

        private static uint GenerateNextItemInstanceId()
        {
            if (sNextItemInstanceId == 0u)
                sNextItemInstanceId = 1u;

            return sNextItemInstanceId++;
        }

        private static string[] BuildMergedSkillNames(ItemInfo itemInfo, IEnumerable<string> additionalSkillNames)
        {
            List<string> skillNames = new List<string>();
            HashSet<string> uniqueSkillNames = new HashSet<string>(StringComparer.Ordinal);

            AddSkillName(itemInfo != null ? itemInfo._skillName : string.Empty);

            if (additionalSkillNames != null)
            {
                foreach (string skillName in additionalSkillNames)
                    AddSkillName(skillName);
            }

            return skillNames.ToArray();

            void AddSkillName(string skillName)
            {
                if (string.IsNullOrWhiteSpace(skillName) || !uniqueSkillNames.Add(skillName))
                    return;

                skillNames.Add(skillName);
            }
        }

        private static uint[] BuildMergedIngredientItemKeyHashes(IEnumerable<uint> ingredientItemKeyHashes)
        {
            if (ingredientItemKeyHashes == null)
                return Array.Empty<uint>();

            List<uint> itemKeyHashes = new List<uint>();
            foreach (uint itemKeyHash in ingredientItemKeyHashes)
            {
                if (itemKeyHash == 0u)
                    continue;

                itemKeyHashes.Add(itemKeyHash);
            }

            return itemKeyHashes.ToArray();
        }

        private bool CanAddItemInstances(InventoryItemContainer container, InventoryItemInstance itemInstance, int count)
        {
            if (container == null || itemInstance == null || !itemInstance.IsValid || count <= 0)
                return false;

            EnsureItemSlotIndices(container);
            ItemInfo itemInfo = itemInstance.ItemInfo;
            if (itemInfo != null && itemInfo.Stackable)
            {
                int remainingCount = count;
                for (int i = 0; i < container._itemStacks.Count; i++)
                {
                    InventoryItemStack stack = container._itemStacks[i];
                    if (stack == null || !stack.CanMergeInstance(itemInstance))
                        continue;

                    remainingCount -= GetRemainingStackCapacity(stack);
                    if (remainingCount <= 0)
                        return true;
                }

                int availableSlotCount = GetAvailableItemSlotCount(container);
                if (availableSlotCount <= 0)
                    return false;

                return availableSlotCount * itemInfo.MaxStackCount >= remainingCount;
            }

            return GetAvailableItemSlotCount(container) >= count;
        }

        private bool AddItemInstanceInternal(InventoryItemContainer container, InventoryItemInstance itemInstance, int forcedSlotIndex = -1)
        {
            if (container == null || itemInstance == null || !itemInstance.IsValid)
                return false;

            EnsureItemSlotIndices(container);
            ItemInfo itemInfo = itemInstance.ItemInfo;
            if (itemInfo != null && itemInfo.Stackable && forcedSlotIndex < 0)
            {
                for (int i = 0; i < container._itemStacks.Count; i++)
                {
                    InventoryItemStack stack = container._itemStacks[i];
                    if (stack == null || !stack.CanMergeInstance(itemInstance))
                        continue;

                    return stack.AddInstance(itemInstance);
                }
            }

            int slotIndex = forcedSlotIndex >= 0 ? forcedSlotIndex : GetNextAvailableItemSlotIndex(container);
            if (slotIndex < 0 || !IsValidSlotIndex(container, slotIndex))
                return false;

            if (forcedSlotIndex >= 0 && GetItemStackAtSlotIndex(slotIndex, container._containerTag) != null)
                return false;

            InventoryItemStack newStack = new InventoryItemStack
            {
                _slotIndex = slotIndex,
            };

            if (!newStack.AddInstance(itemInstance))
                return false;

            container._itemStacks.Add(newStack);
            return true;
        }

        private void SpawnEquippedGimmick(InventoryEquipSlot equipSlot, ItemInfo itemInfo)
        {
            if (equipSlot == null || itemInfo == null || !itemInfo.HasEquipGimmick)
                return;

            GimmickActor gimmickActor = GameMaster.Instance._actorManager.SpawnGimmickActor(
                itemInfo._equipGimmickKeyHash,
                _ownerActor._transform.position,
                _ownerActor._actorRoomId,
                _ownerActor);

            if (gimmickActor == null)
                return;

            if (!gimmickActor.AttachToActor(
                _ownerActor._actorId,
                itemInfo._equipGimmickLocalOffset,
                itemInfo._equipGimmickOwnerSocketName,
                itemInfo._equipGimmickTargetSocketName))
            {
                gimmickActor.RequestRelease();
                return;
            }

            equipSlot._equippedGimmickActorId = gimmickActor._actorId;
        }

        private void ReleaseEquippedGimmick(InventoryEquipSlot equipSlot)
        {
            if (equipSlot == null)
                return;

            ActorID actorId = equipSlot._equippedGimmickActorId;
            equipSlot._equippedGimmickActorId = ActorID.Invalid;

            if (!actorId.IsValid())
                return;

            ActorBase gimmickActor = GameMaster.Instance._actorManager.GetActorById(actorId);
            gimmickActor?.RequestRelease();
        }

        private static SkillApplySource CreateEquipSkillSource(uint slotHash, InventoryItemInstance itemInstance, int skillIndex = -1)
        {
            return new SkillApplySource(
                SkillApplySourceType.EquipSlot,
                slotHash,
                itemInstance != null && itemInstance.ItemInfo != null ? itemInstance.ItemInfo._keyHash : 0u,
                itemInstance != null ? itemInstance._instanceId : 0u,
                skillIndex);
        }

        private bool ExecuteItemSkillEvent(SkillInfo skillInfo, uint registryID)
        {
            if (skillInfo == null || skillInfo._skillEvents == null)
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

        private void EnsureDefaultContainers()
        {
            for (int i = 0; i < kDefaultContainerOrder.Length; i++)
            {
                ItemTagFlags containerTag = kDefaultContainerOrder[i];
                if (FindItemContainer(containerTag) != null)
                    continue;

                _itemContainers.Add(new InventoryItemContainer
                {
                    _containerTag = containerTag,
                    _displayName = containerTag.ToString(),
                    _maxSlotCount = kDefaultMaxSlotCountPerContainer,
                });
            }
        }

        private InventoryItemContainer ResolveTargetContainer(ItemInfo itemInfo)
        {
            if (itemInfo == null)
                return null;

            for (int i = 0; i < kDefaultContainerOrder.Length; i++)
            {
                ItemTagFlags containerTag = kDefaultContainerOrder[i];
                if (!itemInfo.MatchesTagFilter(containerTag))
                    continue;

                InventoryItemContainer container = FindItemContainer(containerTag);
                if (container != null)
                    return container;
            }

            return FindItemContainer(ItemTagFlags.Misc);
        }

        private InventoryItemContainer FindItemContainer(ItemTagFlags containerTag)
        {
            if (containerTag == ItemTagFlags.None)
                return null;

            for (int i = 0; i < _itemContainers.Count; i++)
            {
                InventoryItemContainer container = _itemContainers[i];
                if (container != null && container._containerTag == containerTag)
                    return container;
            }

            return null;
        }

        private void AppendContainerEntries(List<InventoryItemDisplayEntry> results, ItemTagFlags containerTag)
        {
            InventoryItemContainer container = FindItemContainer(containerTag);
            if (container == null)
                return;

            EnsureItemSlotIndices(container);
            List<InventoryItemStack> itemStacks = container._itemStacks;
            itemStacks.Sort((left, right) =>
            {
                if (left == null && right == null)
                    return 0;

                if (left == null)
                    return 1;

                if (right == null)
                    return -1;

                return left._slotIndex.CompareTo(right._slotIndex);
            });

            for (int i = 0; i < itemStacks.Count; i++)
            {
                InventoryItemStack stack = itemStacks[i];
                if (stack == null || stack.ItemKeyHash == 0u || !IsValidSlotIndex(container, stack._slotIndex))
                    continue;

                results.Add(new InventoryItemDisplayEntry(containerTag, stack._slotIndex, stack));
            }
        }

        private void RefreshItemStackCache()
        {
            _itemStackCache.Clear();
            for (int c = 0; c < _itemContainers.Count; c++)
            {
                List<InventoryItemStack> itemStacks = _itemContainers[c]._itemStacks;
                for (int i = 0; i < itemStacks.Count; i++)
                {
                    if (itemStacks[i] != null)
                        _itemStackCache.Add(itemStacks[i]);
                }
            }
        }

        private void EnsureItemSlotIndices(InventoryItemContainer container)
        {
            if (container == null || container._itemStacks.Count == 0)
                return;

            HashSet<int> usedSlotIndices = new HashSet<int>();
            int nextSlotIndex = 0;

            for (int i = 0; i < container._itemStacks.Count; i++)
            {
                InventoryItemStack stack = container._itemStacks[i];
                if (stack == null)
                    continue;

                if (stack._slotIndex >= 0 && usedSlotIndices.Add(stack._slotIndex))
                {
                    nextSlotIndex = Mathf.Max(nextSlotIndex, stack._slotIndex + 1);
                    continue;
                }

                while (usedSlotIndices.Contains(nextSlotIndex))
                    nextSlotIndex++;

                stack._slotIndex = nextSlotIndex;
                usedSlotIndices.Add(nextSlotIndex);
                nextSlotIndex++;
            }
        }

        private int GetNextAvailableItemSlotIndex(InventoryItemContainer container)
        {
            HashSet<int> usedSlotIndices = new HashSet<int>();
            for (int i = 0; i < container._itemStacks.Count; i++)
            {
                InventoryItemStack stack = container._itemStacks[i];
                if (stack == null || !IsValidSlotIndex(container, stack._slotIndex))
                    continue;

                usedSlotIndices.Add(stack._slotIndex);
            }

            int maxSlotCount = GetMaxSlotCount(container);
            int slotIndex = 0;
            while (slotIndex < maxSlotCount && usedSlotIndices.Contains(slotIndex))
                slotIndex++;

            return slotIndex < maxSlotCount ? slotIndex : -1;
        }

        private int GetMaxSlotCount(InventoryItemContainer container)
        {
            return container != null ? Mathf.Max(0, container._maxSlotCount) : 0;
        }

        private int GetRemainingStackCapacity(InventoryItemStack stack)
        {
            if (stack == null || stack.ItemKeyHash == 0u)
                return 0;

            ItemInfo itemInfo = stack.ItemInfo;
            return itemInfo == null ? 0 : Mathf.Max(0, itemInfo.MaxStackCount - Mathf.Max(0, stack._count));
        }

        private int GetAvailableItemSlotCount(InventoryItemContainer container)
        {
            if (container == null)
                return 0;

            EnsureItemSlotIndices(container);

            int occupiedSlotCount = 0;
            HashSet<int> usedSlotIndices = new HashSet<int>();
            for (int i = 0; i < container._itemStacks.Count; i++)
            {
                InventoryItemStack stack = container._itemStacks[i];
                if (stack == null || !IsValidSlotIndex(container, stack._slotIndex))
                    continue;

                if (usedSlotIndices.Add(stack._slotIndex))
                    occupiedSlotCount++;
            }

            return Mathf.Max(0, GetMaxSlotCount(container) - occupiedSlotCount);
        }

        private bool IsValidSlotIndex(InventoryItemContainer container, int slotIndex)
        {
            return container != null && slotIndex >= 0 && slotIndex < GetMaxSlotCount(container);
        }
    }
}
