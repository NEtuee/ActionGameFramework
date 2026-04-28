using System;
using UnityEngine;

namespace GameFramework
{
    [Serializable]
    public class EquipmentSlotProfile
    {
        public string _key = "Default";
        [HideInInspector] public uint _keyHash = 0u;

#if UNITY_EDITOR
    [KeySelector(KeySelectorIds.ItemSlot)] public string[] _slotNames = Array.Empty<string>();
#endif
        [HideInInspector] public uint[] _slotHashes = Array.Empty<uint>();
    }

    [CreateAssetMenu(fileName = "EquipmentSlotProfileData", menuName = "Scriptable Objects/EquipmentSlotProfileData")]
    public class EquipmentSlotProfileData : ScriptableObject
    {
        public EquipmentSlotProfile[] _profiles = null;

        public EquipmentSlotProfile FindProfile(string key)
        {
            if (string.IsNullOrWhiteSpace(key) || _profiles == null)
                return null;

            return FindProfile(MathEx.ComputeHash(key));
        }

        public EquipmentSlotProfile FindProfile(uint keyHash)
        {
            if (keyHash == 0 || _profiles == null)
                return null;

            for (int i = 0; i < _profiles.Length; i++)
            {
                EquipmentSlotProfile profile = _profiles[i];
                if (profile == null)
                    continue;

                if (profile._keyHash == keyHash)
                    return profile;
            }

            return null;
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (_profiles == null)
                return;

            for (int i = 0; i < _profiles.Length; i++)
            {
                EquipmentSlotProfile profile = _profiles[i];
                if (profile == null)
                    continue;

                profile._keyHash = string.IsNullOrWhiteSpace(profile._key) ? 0u : MathEx.ComputeHash(profile._key);
                profile._slotHashes = BuildSlotHashes(profile._slotNames);
            }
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
#endif
    }
}