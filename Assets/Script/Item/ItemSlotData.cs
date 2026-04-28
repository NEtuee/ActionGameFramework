using System;
using UnityEngine;

namespace GameFramework
{
    [Serializable]
    public class ItemSlotInfo
    {
        public string _name = "NewSlot";
        [HideInInspector] public uint _nameHash = 0;
    }

    [CreateAssetMenu(fileName = "ItemSlotData", menuName = "Scriptable Objects/ItemSlotData")]
    public class ItemSlotData : ScriptableObject
    {
        public ItemSlotInfo[] _slotInfos = null;

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (_slotInfos == null)
                return;

            for (int i = 0; i < _slotInfos.Length; i++)
            {
                ItemSlotInfo info = _slotInfos[i];
                if (info == null)
                    continue;

                info._nameHash = string.IsNullOrWhiteSpace(info._name) ? 0u : MathEx.ComputeHash(info._name);
            }
        }
#endif
    }
}