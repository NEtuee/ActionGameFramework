using System;
using System.Collections.Generic;
using UnityEngine;

namespace GameFramework
{
    public enum InteractionMatchingType
    {
        Selectable = 0,
        Persistent,
    }

    public enum InteractionType
    {
        Button = 0,
        Manual,
    }

    public enum InteractionConditionType
    {
        None = 0,
        CanAddTargetItemToInventory,
    }

    public enum InteractionSessionResult
    {
        None = 0,
        Pending,
        Succeeded,
        Failed,
        Interrupted,
    }

    [Serializable]
    public class InteractionInfo
    {

#if UNITY_EDITOR
        public string _nameString = "";
#endif

        public InteractionMatchingType _matchingType = InteractionMatchingType.Selectable;
        public InteractionType _interactionType = InteractionType.Button;
        public InteractionConditionType[] _conditions = null;
#if UNITY_EDITOR
        public string _eventKeyString = "";
#endif

        public string _buttonString = "";
        public float _interactionRange = 2f;

        [HideInInspector] public uint _nameHash = 0u;
        [HideInInspector] public uint _eventKeyHash = 0u;
    }

    public static class InteractionConditionProcessor
    {
        public static MessageSymbol CheckConditions(InteractionConditionType[] conditionTypes, ActorBase interactor, ActorBase interactionTarget)
        {
            if (conditionTypes == null || conditionTypes.Length == 0)
                return MessageSymbol.None;

            for (int i = 0; i < conditionTypes.Length; i++)
            {
                MessageSymbol result = CheckCondition(conditionTypes[i], interactor, interactionTarget);
                if (result.IsFail)
                    return result;
            }

            return MessageSymbol.None;
        }

        public static MessageSymbol CheckCondition(InteractionConditionType conditionType, ActorBase interactor, ActorBase interactionTarget)
        {
            switch (conditionType)
            {
                case InteractionConditionType.None:
                    return MessageSymbol.None;
                case InteractionConditionType.CanAddTargetItemToInventory:
                    {
                        InventoryActorComponent inventoryComponent = interactor != null ? interactor.GetActorComponent<InventoryActorComponent>() : null;
                        if (inventoryComponent == null)
                            return MessageCatalog.ErrInventoryUnavailable;

                        GimmickActor gimmickActor = interactionTarget as GimmickActor;
                        if (gimmickActor == null || gimmickActor.IsItemGimmick == false)
                            return MessageCatalog.ErrInvalidTargetItem;

                        ItemInfo itemInfo = gimmickActor.ItemInfo;
                        if (itemInfo == null)
                            return MessageCatalog.ErrInvalidTargetItem;

                        InventoryItemInstance itemInstance = gimmickActor.ItemInstance;
                        if (itemInstance != null && itemInstance.IsValid)
                            return inventoryComponent.CanAddItemInstance(itemInstance) ? MessageSymbol.None : MessageCatalog.ErrInventoryNoEmptySlot;

                        if (inventoryComponent.CanAddItem(itemInfo, 1))
                            return MessageSymbol.None;

                        return MessageCatalog.ErrInventoryNoEmptySlot;
                    }
                default:
                    DebugUtill.Assert(false, $"존재하지 않는 InteractionConditionType 입니다. [type: {conditionType}]");
                    return MessageCatalog.ErrInvalidTargetItem;
            }
        }
    }

    [CreateAssetMenu(fileName = "InteractionData", menuName = "Scriptable Objects/InteractionData")]
    public class InteractionData : ScriptableObject
    {
        public InteractionInfo[] _interactionInfos = null;

        public InteractionInfo FindInteractionInfo(uint interactionKeyHash)
        {
            if (interactionKeyHash == 0u)
                return null;

            if (_interactionInfos == null)
                return null;

            for (int i = 0; i < _interactionInfos.Length; i++)
            {
                InteractionInfo info = _interactionInfos[i];
                if (info == null)
                    continue;

                if (info._nameHash == interactionKeyHash)
                    return info;
            }

            return null;
        }

        public float GetMaxSelectableSearchRange()
        {
            return GlobalVariables.Instance != null
                ? Mathf.Max(0f, GlobalVariables.Instance.gv_MaxSelectableInteractionSearchRange)
                : 0f;
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (_interactionInfos == null)
                return;

            HashSet<uint> seenInteractionKeys = new HashSet<uint>();

            foreach (var info in _interactionInfos)
            {
                if (info == null)
                    continue;

                if (!string.IsNullOrEmpty(info._nameString))
                {
                    if (!uint.TryParse(info._nameString, out info._nameHash))
                        info._nameHash = MathEx.ComputeHash(info._nameString);
                }
                else
                {
                    info._nameHash = 0u;
                }

                if (info._nameHash != 0u)
                {
                    if (!seenInteractionKeys.Add(info._nameHash))
                    {
                        DebugUtill.Assert(false, $"InteractionData에 중복 InteractionKeyHash가 있습니다. [keyHash: {info._nameHash}] ");
                    }
                }

                if (!string.IsNullOrEmpty(info._eventKeyString))
                {
                    if (!uint.TryParse(info._eventKeyString, out info._eventKeyHash))
                        info._eventKeyHash = MathEx.ComputeHash(info._eventKeyString);
                }
                else
                {
                    info._eventKeyHash = 0u;
                }
            }
        }
#endif
    }
}
