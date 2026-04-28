using System;
using System.Collections.Generic;
using UnityEngine;

namespace GameFramework
{
    public enum ItemDropGroupMode
    {
        Independent = 0,
        WeightedPickOne,
        WeightedPickMultiple,
    }

    [Serializable]
    public class ItemDropTableInfo
    {
        public string _key = "NewDropTable";
        [HideInInspector] public uint _keyHash = 0u;
        public ItemDropGroup[] _groups = Array.Empty<ItemDropGroup>();
    }

    [Serializable]
    public struct ItemDropResult
    {
        public uint _itemKeyHash;
        public int _count;
        public ItemInfo _itemInfo;

        public ItemDropResult(uint itemKeyHash, int count, ItemInfo itemInfo)
        {
            _itemKeyHash = itemKeyHash;
            _count = count;
            _itemInfo = itemInfo;
        }
    }

    [Serializable]
    public class ItemDropEntry
    {
#if UNITY_EDITOR
    [KeySelector(KeySelectorIds.ItemInfo)] public string _itemKey = string.Empty;
#endif
        [HideInInspector] public uint _itemKeyHash = 0u;

        [StatRange(0f, 100f)] public Stat _chance = 100;
        public Stat _weight = 1;
        [Min(1)] public int _minCount = 1;
        [Min(1)] public int _maxCount = 1;

        public bool IsValid => _itemKeyHash != 0u;

        public bool PassChanceRoll()
        {
            if (_chance <= Stat.k0)
                return false;

            if (_chance >= Stat.k100)
                return true;

            return Stat.Random100() <= _chance;
        }

        public int RollCount()
        {
            int minCount = Mathf.Max(1, _minCount);
            int maxCount = Mathf.Max(minCount, _maxCount);
            if (minCount == maxCount)
                return minCount;

            return UnityEngine.Random.Range(minCount, maxCount + 1);
        }
    }

    [Serializable]
    public class ItemDropGroup
    {
#if UNITY_EDITOR
        public string _name = "NewDropGroup";
#endif
        public ItemDropGroupMode _mode = ItemDropGroupMode.Independent;
        [StatRange(0f, 100f)] public Stat _groupChance = 100;
        [Min(1)] public int _pickCount = 1;
        public bool _allowDuplicatePicks = false;
        public ItemDropEntry[] _entries = Array.Empty<ItemDropEntry>();

        public bool PassGroupRoll()
        {
            if (_groupChance <= Stat.k0)
                return false;

            if (_groupChance >= Stat.k100)
                return true;

            return Stat.Random100() <= _groupChance;
        }
    }

    [CreateAssetMenu(fileName = "ItemDropTableData", menuName = "Scriptable Objects/ItemDropTableData")]
    public class ItemDropTableData : ScriptableObject
    {
        public ItemDropTableInfo[] _dropTables = Array.Empty<ItemDropTableInfo>();

        public ItemDropTableInfo FindDropTable(string key)
        {
            if (string.IsNullOrWhiteSpace(key))
                return null;

            return FindDropTable(MathEx.ComputeHash(key));
        }

        public ItemDropTableInfo FindDropTable(uint keyHash)
        {
            if (keyHash == 0u || _dropTables == null)
                return null;

            for (int i = 0; i < _dropTables.Length; i++)
            {
                ItemDropTableInfo dropTable = _dropTables[i];
                if (dropTable == null)
                    continue;

                if (dropTable._keyHash == keyHash)
                    return dropTable;
            }

            return null;
        }

        public int RollDrops(uint dropTableKeyHash, List<ItemDropResult> results)
        {
            if (results == null)
                return 0;

            results.Clear();
            return AppendRolledDrops(dropTableKeyHash, results);
        }

        public int RollDrops(string dropTableKey, List<ItemDropResult> results)
        {
            if (results == null)
                return 0;

            results.Clear();
            return AppendRolledDrops(dropTableKey, results);
        }

        public int AppendRolledDrops(string dropTableKey, List<ItemDropResult> results)
        {
            if (string.IsNullOrWhiteSpace(dropTableKey))
                return 0;

            return AppendRolledDrops(MathEx.ComputeHash(dropTableKey), results);
        }

        public int AppendRolledDrops(uint dropTableKeyHash, List<ItemDropResult> results)
        {
            if (results == null || dropTableKeyHash == 0u)
                return 0;

            ItemDropTableInfo dropTable = FindDropTable(dropTableKeyHash);
            if (dropTable == null || dropTable._groups == null || dropTable._groups.Length == 0)
                return 0;

            ItemInfoData itemInfoData = ResolveItemInfoData();
            int resultCountBefore = results.Count;

            for (int i = 0; i < dropTable._groups.Length; i++)
            {
                ItemDropGroup group = dropTable._groups[i];
                if (group == null || group.PassGroupRoll() == false)
                    continue;

                AppendGroupDrops(group, results, itemInfoData);
            }

            return results.Count - resultCountBefore;
        }

        public int SpawnPickupGimmicks(ActorBase sourceActor, uint dropTableKeyHash, Vector3 position, float scatterRadius = 0f)
        {
            if (sourceActor == null)
                return 0;

            List<ItemDropResult> results = new List<ItemDropResult>();
            AppendRolledDrops(dropTableKeyHash, results);
            if (results.Count == 0)
                return 0;

            int spawnCount = 0;
            for (int i = 0; i < results.Count; i++)
            {
                ItemDropResult result = results[i];
                for (int countIndex = 0; countIndex < result._count; countIndex++)
                {
                    Vector2 offset = scatterRadius > 0f ? UnityEngine.Random.insideUnitCircle * scatterRadius : Vector2.zero;
                    offset += Vector2.up * 0.5f;

                    GimmickActor gimmickActor = ItemSpawnUtility.SpawnPickupGimmick(sourceActor, result._itemKeyHash, position + new Vector3(offset.x, offset.y, 0f));
                    if (gimmickActor != null)
                    {
                        spawnCount++;

                        ShotParams shotParams = ShotParams.FromAngle(UnityEngine.Random.Range(45, 135f), UnityEngine.Random.Range(12f, 15f), false);
                        gimmickActor.GetActorComponent<GimmickActorComponent>()._movementController.StartShot(shotParams,1);
                    }
                }
            }

            return spawnCount;
        }

        public int SpawnPickupGimmicks(ActorBase sourceActor, string dropTableKey, Vector3 position, float scatterRadius = 0f)
        {
            if (string.IsNullOrWhiteSpace(dropTableKey))
                return 0;

            return SpawnPickupGimmicks(sourceActor, MathEx.ComputeHash(dropTableKey), position, scatterRadius);
        }

        public bool TryRollSingleDrop(uint dropTableKeyHash, out ItemDropResult result)
        {
            List<ItemDropResult> results = new List<ItemDropResult>();
            AppendRolledDrops(dropTableKeyHash, results);
            if (results.Count <= 0)
            {
                result = default;
                return false;
            }

            result = results[0];
            return true;
        }

        private static void AppendGroupDrops(ItemDropGroup group, List<ItemDropResult> results, ItemInfoData itemInfoData)
        {
            switch (group._mode)
            {
                case ItemDropGroupMode.Independent:
                    AppendIndependentDrops(group, results, itemInfoData);
                    break;
                case ItemDropGroupMode.WeightedPickOne:
                    AppendWeightedDrops(group, 1, false, results, itemInfoData);
                    break;
                case ItemDropGroupMode.WeightedPickMultiple:
                    AppendWeightedDrops(group, Mathf.Max(1, group._pickCount), group._allowDuplicatePicks, results, itemInfoData);
                    break;
            }
        }

        private static void AppendIndependentDrops(ItemDropGroup group, List<ItemDropResult> results, ItemInfoData itemInfoData)
        {
            ItemDropEntry[] entries = group._entries;
            if (entries == null)
                return;

            for (int i = 0; i < entries.Length; i++)
            {
                ItemDropEntry entry = entries[i];
                if (entry == null || entry.IsValid == false || entry.PassChanceRoll() == false)
                    continue;

                AddResult(results, entry, itemInfoData);
            }
        }

        private static void AppendWeightedDrops(ItemDropGroup group, int pickCount, bool allowDuplicatePicks, List<ItemDropResult> results, ItemInfoData itemInfoData)
        {
            ItemDropEntry[] entries = group._entries;
            if (entries == null || entries.Length == 0 || pickCount <= 0)
                return;

            List<ItemDropEntry> candidates = new List<ItemDropEntry>(entries.Length);
            for (int i = 0; i < entries.Length; i++)
            {
                ItemDropEntry entry = entries[i];
                if (entry == null || entry.IsValid == false)
                    continue;

                if (entry._weight <= Stat.k0 || entry.PassChanceRoll() == false)
                    continue;

                candidates.Add(entry);
            }

            if (candidates.Count == 0)
                return;

            int remainingPickCount = allowDuplicatePicks ? pickCount : Mathf.Min(pickCount, candidates.Count);
            for (int i = 0; i < remainingPickCount; i++)
            {
                ItemDropEntry selectedEntry = SelectWeightedEntry(candidates);
                if (selectedEntry == null)
                    break;

                AddResult(results, selectedEntry, itemInfoData);
                if (allowDuplicatePicks == false)
                    candidates.Remove(selectedEntry);

                if (candidates.Count == 0)
                    break;
            }
        }

        private static ItemDropEntry SelectWeightedEntry(List<ItemDropEntry> entries)
        {
            if (entries == null || entries.Count == 0)
                return null;

            Stat totalWeight = Stat.k0;
            for (int i = 0; i < entries.Count; i++)
            {
                ItemDropEntry entry = entries[i];
                if (entry == null || entry._weight <= Stat.k0)
                    continue;

                totalWeight += entry._weight;
            }

            if (totalWeight <= Stat.k0)
                return null;

            Stat randomWeight = Stat.Random(Stat.k0, totalWeight);
            Stat currentWeight = Stat.k0;
            for (int i = 0; i < entries.Count; i++)
            {
                ItemDropEntry entry = entries[i];
                if (entry == null || entry._weight <= Stat.k0)
                    continue;

                currentWeight += entry._weight;
                if (randomWeight <= currentWeight)
                    return entry;
            }

            return entries[entries.Count - 1];
        }

        private static void AddResult(List<ItemDropResult> results, ItemDropEntry entry, ItemInfoData itemInfoData)
        {
            uint itemKeyHash = entry._itemKeyHash;
            if (itemKeyHash == 0u)
                return;

            int count = entry.RollCount();
            if (count <= 0)
                return;

            ItemInfo itemInfo = itemInfoData != null ? itemInfoData.FindItemInfo(itemKeyHash) : null;
            AddOrMergeResult(results, itemKeyHash, count, itemInfo);
        }

        private static void AddOrMergeResult(List<ItemDropResult> results, uint itemKeyHash, int count, ItemInfo itemInfo)
        {
            for (int i = 0; i < results.Count; i++)
            {
                if (results[i]._itemKeyHash != itemKeyHash)
                    continue;

                ItemDropResult mergedResult = results[i];
                mergedResult._count += count;
                if (mergedResult._itemInfo == null)
                    mergedResult._itemInfo = itemInfo;

                results[i] = mergedResult;
                return;
            }

            results.Add(new ItemDropResult(itemKeyHash, count, itemInfo));
        }

        private static ItemInfoData ResolveItemInfoData()
        {
            GameMaster master = GameMaster.InstanceOrNull;
            return master != null ? master._itemInfoData : null;
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (_dropTables == null)
                return;

            for (int tableIndex = 0; tableIndex < _dropTables.Length; tableIndex++)
            {
                ItemDropTableInfo dropTable = _dropTables[tableIndex];
                if (dropTable == null)
                    continue;

                dropTable._keyHash = BuildHash(dropTable._keyHash, dropTable._key);

                ItemDropGroup[] groups = dropTable._groups;
                if (groups == null)
                    continue;

                for (int groupIndex = 0; groupIndex < groups.Length; groupIndex++)
                {
                    ItemDropGroup group = groups[groupIndex];
                    if (group == null)
                        continue;

                    group._groupChance = Stat.Clamp(group._groupChance, Stat.k0, Stat.k100);
                    group._pickCount = Mathf.Max(1, group._pickCount);

                    ItemDropEntry[] entries = group._entries;
                    if (entries == null)
                        continue;

                    for (int entryIndex = 0; entryIndex < entries.Length; entryIndex++)
                    {
                        ItemDropEntry entry = entries[entryIndex];
                        if (entry == null)
                            continue;

                        entry._chance = Stat.Clamp(entry._chance, Stat.k0, Stat.k100);
                        entry._weight = Stat.Max(entry._weight, Stat.k0);
                        entry._minCount = Mathf.Max(1, entry._minCount);
                        entry._maxCount = Mathf.Max(entry._minCount, entry._maxCount);
                        entry._itemKeyHash = BuildHash(entry._itemKeyHash, entry._itemKey);
                    }
                }
            }
        }

        private static uint BuildHash(uint currentHash, string key)
        {
            if (string.IsNullOrWhiteSpace(key))
                return 0u;

            if (!uint.TryParse(key, out uint hash))
                hash = MathEx.ComputeHash(key);

            return hash;
        }
#endif
    }
}