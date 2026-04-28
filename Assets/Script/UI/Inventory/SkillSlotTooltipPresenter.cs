using System.Text;
using UnityEngine;

namespace GameFramework
{
	public sealed class SkillSlotTooltipPresenter : SlotTooltipPresenterBase
	{
		public SkillSlotTooltipPresenter(TMPro.TMP_Text tooltipText, float offsetY) : base(tooltipText, offsetY)
		{
		}

		public void Show(AppliedSkillView skillView, RectTransform slotRectTransform, string slotLabel = null)
		{
			Show(skillView._skillInfo, skillView._source, slotRectTransform, slotLabel);
		}

		public void Show(ShortcutSkillSlotView slotView, RectTransform slotRectTransform)
		{
			Show(slotView._skillInfo, slotView._source, slotRectTransform, slotView._actionName);
		}

		private void Show(SkillInfo skillInfo, SkillApplySource source, RectTransform slotRectTransform, string slotLabel)
		{
			if (skillInfo == null)
			{
				Hide();
				return;
			}

			StringBuilder builder = new StringBuilder(128);
			builder.Append(skillInfo._name);

			if (!string.IsNullOrWhiteSpace(slotLabel))
				builder.Append("\n슬롯: ").Append(slotLabel);

			builder.Append("\n분류: ").Append(skillInfo._isEquipSkill ? "장착 스킬" : "일반 스킬");

			if (skillInfo._cooltimeSeconds > 0f)
				builder.Append("\n쿨타임: ").Append(skillInfo._cooltimeSeconds.ToString("0.##")).Append("초");

			ItemInfo sourceItemInfo = InventoryPopupDragUtility.ResolveSourceItemInfo(source._itemKeyHash);
			if (sourceItemInfo != null)
				builder.Append("\n출처: ").Append(sourceItemInfo._key);

			int eventGroupCount = skillInfo._skillEvents != null ? skillInfo._skillEvents.Length : 0;
			if (eventGroupCount > 0)
				builder.Append("\n이벤트 그룹: ").Append(eventGroupCount);

			ShowContent(builder.ToString(), slotRectTransform);
		}
	}
}