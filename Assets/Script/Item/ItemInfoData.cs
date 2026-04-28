using System;
using System.Collections.Generic;
using UnityEngine;

namespace GameFramework
{
    [Flags]
    public enum ItemFlags
    {
        None = 0,
        CanUse = 1 << 0,
        CanActive = 1 << 1,
        ConsumeOnUse = 1 << 2,
        Stackable = 1 << 3,
    }

    [Flags]
    public enum ItemTagFlags
    {
        None = 0,
        Misc = 1 << 0,
        Consumable = 1 << 1,
        Equipment = 1 << 2,
        Material = 1 << 3,
        Quest = 1 << 4,
    }

    [Serializable]
    public class ItemInfo
    {
        private static readonly uint kDefaultPickupGimmickKeyHash = MathEx.ComputeHash("Item");

        public string _key = "NewItem";
        [HideInInspector] public uint _keyHash = 0;

        public string _displayName = "new item";

        public Sprite _sprite = null;
        [KeySelector(KeySelectorIds.SkillInfo)] public string _skillName = string.Empty;
        public ItemFlags _flags = ItemFlags.None;
        public ItemTagFlags _tags = ItemTagFlags.Misc;
        public int _maxStackCount = 99;
        public Vector3 _equipGimmickLocalOffset = Vector3.zero;
        public string _equipGimmickOwnerSocketName = string.Empty;
        public string _equipGimmickTargetSocketName = string.Empty;

#if UNITY_EDITOR
        public string[] _categoryKeys = Array.Empty<string>();
        [KeySelector(KeySelectorIds.GimmickPrefab)] public string _pickupGimmickKey = string.Empty;
        [KeySelector(KeySelectorIds.GimmickPrefab)] public string _equipGimmickKey = string.Empty;
        [KeySelector(KeySelectorIds.ItemSlot)] public string[] _equipSlotNames = Array.Empty<string>();
#endif
        [HideInInspector] public uint[] _categoryHashes = Array.Empty<uint>();
        [HideInInspector] public uint _pickupGimmickKeyHash = 0u;
        [HideInInspector] public uint _equipGimmickKeyHash = 0u;
        [HideInInspector] public uint[] _equipSlotHashes = Array.Empty<uint>();

        public uint PickupGimmickKeyHash => _pickupGimmickKeyHash != 0u ? _pickupGimmickKeyHash : kDefaultPickupGimmickKeyHash;

        public bool CanUse => (_flags & ItemFlags.CanUse) != 0;
        public bool CanActive => (_flags & ItemFlags.CanActive) != 0;
        public bool ConsumeOnUse => (_flags & ItemFlags.ConsumeOnUse) != 0;
        public bool Stackable => (_flags & ItemFlags.Stackable) != 0;
        public int MaxStackCount => Stackable ? Mathf.Max(1, _maxStackCount) : 1;
        public bool CanEquip => _equipSlotHashes != null && _equipSlotHashes.Length > 0;
        public bool HasPickupGimmick => PickupGimmickKeyHash != 0u;
        public bool HasEquipGimmick => _equipGimmickKeyHash != 0u;

        public bool MatchesTagFilter(ItemTagFlags filter)
        {
            if (filter == ItemTagFlags.None)
                return true;

            return (_tags & filter) != 0;
        }

        public bool HasCategory(uint categoryHash)
        {
            if (categoryHash == 0u || _categoryHashes == null)
                return false;

            for (int i = 0; i < _categoryHashes.Length; i++)
            {
                if (_categoryHashes[i] == categoryHash)
                    return true;
            }

            return false;
        }

        public bool MatchesCategoryFilter(uint[] categoryHashes)
        {
            if (categoryHashes == null || categoryHashes.Length == 0)
                return true;

            for (int i = 0; i < categoryHashes.Length; i++)
            {
                if (HasCategory(categoryHashes[i]))
                    return true;
            }

            return false;
        }

        public bool CanEquipToSlot(uint slotHash)
        {
            if (slotHash == 0 || _equipSlotHashes == null)
                return false;

            for (int i = 0; i < _equipSlotHashes.Length; i++)
            {
                if (_equipSlotHashes[i] == slotHash)
                    return true;
            }

            return false;
        }
    }

    [CreateAssetMenu(fileName = "ItemInfoData", menuName = "Scriptable Objects/ItemInfoData")]
    public class ItemInfoData : ScriptableObject
    {
        public ItemInfo[] _itemInfos = null;

        public ItemInfo FindItemInfo(uint keyHash)
        {
            if (keyHash == 0 || _itemInfos == null)
                return null;

            for (int i = 0; i < _itemInfos.Length; i++)
            {
                ItemInfo info = _itemInfos[i];
                if (info == null)
                    continue;

                if (info._keyHash == keyHash)
                    return info;
            }

            return null;
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (_itemInfos == null)
                return;

            for (int i = 0; i < _itemInfos.Length; i++)
            {
                ItemInfo info = _itemInfos[i];
                if (info == null)
                    continue;

                NormalizeItemInfo(info);
            }
        }

        private static void NormalizeItemInfo(ItemInfo info)
        {
            info._keyHash = BuildHash(info._key);
            info._categoryHashes = BuildCategoryHashes(info._categoryKeys);
            info._pickupGimmickKeyHash = BuildHash(info._pickupGimmickKey);
            info._equipGimmickKeyHash = BuildHash(info._equipGimmickKey);
            info._equipSlotHashes = BuildSlotHashes(info._equipSlotNames);
            info._maxStackCount = info.Stackable ? Mathf.Max(1, info._maxStackCount) : 1;

            ItemSpritePhysicsShapeUtility.QueueGeneration(info._sprite);
        }

        private static uint[] BuildCategoryHashes(string[] categoryKeys)
        {
            if (categoryKeys == null || categoryKeys.Length == 0)
                return Array.Empty<uint>();

            List<uint> hashes = new List<uint>(categoryKeys.Length);
            for (int i = 0; i < categoryKeys.Length; i++)
            {
                uint hash = BuildHash(categoryKeys[i]);
                if (hash == 0u || hashes.Contains(hash))
                    continue;

                hashes.Add(hash);
            }

            return hashes.ToArray();
        }

        private static uint[] BuildSlotHashes(string[] slotNames)
        {
            if (slotNames == null || slotNames.Length == 0)
                return Array.Empty<uint>();

            uint[] hashes = new uint[slotNames.Length];
            for (int i = 0; i < slotNames.Length; i++)
            {
                string slotName = slotNames[i];
                if (string.IsNullOrWhiteSpace(slotName))
                {
                    hashes[i] = 0u;
                    continue;
                }

                if (!uint.TryParse(slotName, out hashes[i]))
                    hashes[i] = MathEx.ComputeHash(slotName);
            }

            return hashes;
        }

        private static uint BuildHash(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return 0u;

            if (!uint.TryParse(value, out uint hash))
                hash = MathEx.ComputeHash(value);

            return hash;
        }
#endif
    }
}