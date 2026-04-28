using System;
using UnityEngine;

namespace GameFramework
{
    [Serializable]
    public class GimmickPrefabEntry
    {
        public GimmickActor _prefab = null;
    }

    [CreateAssetMenu(fileName = "GimmickPrefabData", menuName = "Scriptable Objects/GimmickPrefabData")]
    public class GimmickPrefabData : ScriptableObject
    {
        public GimmickPrefabEntry[] _entries = null;

        public GimmickPrefabEntry FindEntry(uint keyHash)
        {
            if (_entries == null || keyHash == 0)
                return null;

            for (int i = 0; i < _entries.Length; i++)
            {
                GimmickPrefabEntry entry = _entries[i];
                if (entry == null || entry._prefab == null)
                    continue;

                if (entry._prefab._gimmickActorKeyHash == keyHash)
                    return entry;
            }

            return null;
        }

        public GimmickPrefabEntry FindEntry(string key)
        {
            if (string.IsNullOrWhiteSpace(key) || _entries == null)
                return null;

            uint hash = MathEx.ComputeHash(key);
            return FindEntry(hash);
        }

        public GimmickActor FindPrefab(uint keyHash)
        {
            return FindEntry(keyHash)?._prefab;
        }

        public GimmickActor FindPrefab(string key)
        {
            return FindEntry(key)?._prefab;
        }

    }
}
