using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GameFramework
{
	public class InventoryPopupSkillSlotView : InventoryPopupSlotViewBase, IBeginDragHandler, IDragHandler, IEndDragHandler, IDropHandler
	{
		private const float kDraggingSourceAlpha = 0.35f;
		private const float kDragIconAlpha = 0.9f;

		[SerializeField] private Button _button;
		[SerializeField] private Image _iconImage;
		[SerializeField] private TMP_Text _skillNameText;
		[SerializeField] private TMP_Text _sourceText;
		[SerializeField] private TMP_Text _shortcutText;
		[SerializeField] private GameObject _selectedObject;

		private uint _runtimeID;
		private Canvas _rootCanvas;
		private CanvasGroup _canvasGroup;
		private GameObject _dragIconObject;
		private RectTransform _dragIconRectTransform;
		private Image _dragIconImage;
		private Action<int> _onShortcutSlotDroppedToInventory;
		private Action<AppliedSkillView, RectTransform> _onHoverEnter;
		private Action _onHoverExit;
		private AppliedSkillView _boundSkillView;

		public uint RuntimeID => _runtimeID;

		protected override Button ClickButton => _button;
		protected override GameObject SelectedObject => _selectedObject;

		public void Refresh(AppliedSkillView skillView, Action<int> onShortcutSlotDroppedToInventory, Action<AppliedSkillView, RectTransform> onHoverEnter, Action onHoverExit)
		{
			ResetTransientState();
			_boundSkillView = skillView;
			_runtimeID = skillView._runtimeID;
			_onShortcutSlotDroppedToInventory = onShortcutSlotDroppedToInventory;
			_onHoverEnter = onHoverEnter;
			_onHoverExit = onHoverExit;

			SkillInfo skillInfo = skillView._skillInfo;
			ItemInfo sourceItemInfo = InventoryPopupDragUtility.ResolveSourceItemInfo(skillView._source._itemKeyHash);
			InventoryPopupDragUtility.ApplyOptionalSprite(_iconImage, InventoryPopupDragUtility.ResolveSkillIcon(skillInfo, skillView._source));

			if (_skillNameText != null)
				_skillNameText.text = skillInfo != null ? skillInfo._name : string.Empty;

			if (_sourceText != null)
				_sourceText.text = sourceItemInfo != null ? sourceItemInfo._key : string.Empty;

			if (_shortcutText != null)
				_shortcutText.text = skillView._shortcutSlotIndex >= 0 ? $"Slot {skillView._shortcutSlotIndex + 1}" : string.Empty;

			if (_button != null)
				_button.interactable = skillInfo != null;

			SetSelected(false);
			RefreshButtonBinding();
			RefreshHoverBinding();
		}

		protected override void HandleSlotClicked()
		{
		}

		public void OnBeginDrag(PointerEventData eventData)
		{
			if (_runtimeID == 0u || _iconImage == null || _iconImage.sprite == null)
			{
				if (eventData != null)
					eventData.pointerDrag = null;
				return;
			}

			if (!InventoryPopupDragUtility.TryBeginDrag(this, eventData, _canvasGroup, _iconImage, "SkillDragIcon", kDraggingSourceAlpha, kDragIconAlpha, out _rootCanvas, out _canvasGroup, out _dragIconObject, out _dragIconRectTransform, out _dragIconImage))
			{
				if (eventData != null)
					eventData.pointerDrag = null;
			}
		}

		public void OnDrag(PointerEventData eventData)
		{
			InventoryPopupDragUtility.UpdateDragVisualPosition(_rootCanvas, _dragIconRectTransform, eventData);
		}

		public void OnEndDrag(PointerEventData eventData)
		{
			ResetTransientState();
		}

		public void OnDrop(PointerEventData eventData)
		{
			if (!TryGetDraggedComponent(eventData, out InventoryPopupShortcutSlotView sourceShortcutView))
				return;

			if (sourceShortcutView.SlotIndex < 0)
				return;

			_onShortcutSlotDroppedToInventory?.Invoke(sourceShortcutView.SlotIndex);
		}

		private void ResetTransientState()
		{
			InventoryPopupDragUtility.EndDrag(_canvasGroup, _dragIconObject);
			_dragIconObject = null;
			_dragIconRectTransform = null;
			_dragIconImage = null;
		}

		protected override void HandleSlotHoverEnter()
		{
			if (_boundSkillView._skillInfo == null)
			{
				_onHoverExit?.Invoke();
				return;
			}

			_onHoverEnter?.Invoke(_boundSkillView, RectTransform);
		}

		protected override void HandleSlotHoverExit()
		{
			_onHoverExit?.Invoke();
		}
	}
}
