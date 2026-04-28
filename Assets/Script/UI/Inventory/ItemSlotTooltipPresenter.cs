using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace GameFramework
{
	public sealed class ItemSlotTooltipPresenter : SlotTooltipPresenterBase
	{
		public ItemSlotTooltipPresenter(TMPro.TMP_Text tooltipText, float offsetY) : base(tooltipText, offsetY)
		{
		}

		public void Show(InventoryItemStack stack, RectTransform slotRectTransform, string slotLabel = null)
		{
			InventoryItemInstance itemInstance = stack != null ? stack.PrimaryItemInstance : null;
			Show(itemInstance, slotRectTransform, slotLabel, stack != null ? Mathf.Max(0, stack._count) : 0);
		}

		public void Show(InventoryItemInstance itemInstance, RectTransform slotRectTransform, string slotLabel = null, int count = 1)
		{
			ItemInfo itemInfo = itemInstance != null ? itemInstance.ItemInfo : null;
			if (itemInfo == null)
			{
				Hide();
				return;
			}

			StringBuilder builder = new StringBuilder(128);
			builder.Append(itemInfo._displayName);

			if (!string.IsNullOrWhiteSpace(slotLabel))
				builder.Append("\n슬롯: ").Append(slotLabel);

			builder.Append("\n태그: ").Append(itemInfo._tags);
			builder.Append("\n수량: ").Append(Mathf.Max(1, count));

			if (itemInfo.Stackable)
				builder.Append(" /").Append(itemInfo.MaxStackCount);

			string featureText = BuildFeatureText(itemInfo);
			if (!string.IsNullOrWhiteSpace(featureText))
				builder.Append("\n기능: ").Append(featureText);

			string skillText = BuildSkillText(itemInstance, itemInfo);
			if (!string.IsNullOrWhiteSpace(skillText))
				builder.Append("\n스킬: ").Append(skillText);

			ShowContent(builder.ToString(), slotRectTransform);
		}

		public void Show(InventoryEquipSlot equipSlot, RectTransform slotRectTransform, string slotLabel = null)
		{
			InventoryItemInstance itemInstance = equipSlot != null ? equipSlot._equippedItemInstance : null;
			Show(itemInstance, slotRectTransform, slotLabel, itemInstance != null ? 1 : 0);
		}

		private static string BuildFeatureText(ItemInfo itemInfo)
		{
			if (itemInfo == null)
				return string.Empty;

			List<string> features = new List<string>(4);
			if (itemInfo.CanUse)
				features.Add("사용");
			if (itemInfo.CanActive)
				features.Add("액티브");
			if (itemInfo.CanEquip)
				features.Add("장착");
			if (itemInfo.Stackable)
				features.Add("중첩");

			return features.Count > 0 ? string.Join(", ", features) : string.Empty;
		}

		private static string BuildSkillText(InventoryItemInstance itemInstance, ItemInfo itemInfo)
		{
			if (itemInstance != null)
			{
				IReadOnlyList<string> skillNames = itemInstance.GrantedSkillNames;
				if (skillNames != null && skillNames.Count > 0)
					return string.Join(", ", skillNames);
			}

			return itemInfo != null ? itemInfo._skillName : string.Empty;
		}
	}
}