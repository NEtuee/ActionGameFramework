using System;
using UnityEngine;

namespace GameFramework
{
    public static class KeySelectorIds
    {
        public const string CharacterInfo = "CharacterInfo";
        public const string ItemInfo = "ItemInfo";
        public const string ItemSlot = "ItemSlot";
        public const string ItemDropTable = "ItemDropTable";
        public const string SkillInfo = "SkillInfo";
        public const string AllyInfo = "AllyInfo";
        public const string PhysicsMaterial = "PhysicsMaterial";
        public const string EquipmentSlotProfile = "EquipmentSlotProfile";
        public const string EffectInfo = "EffectInfo";
        public const string GimmickPrefab = "GimmickPrefab";
        public const string NarrativeBinding = "NarrativeBinding";
    }

    [AttributeUsage(AttributeTargets.Field)]
    public sealed class KeySelectorAttribute : PropertyAttribute
    {
        public readonly string _selectorId;
        public readonly bool _allowManualInput;

        public KeySelectorAttribute(string selectorId, bool allowManualInput = false)
        {
            _selectorId = selectorId;
            _allowManualInput = allowManualInput;
        }
    }
}