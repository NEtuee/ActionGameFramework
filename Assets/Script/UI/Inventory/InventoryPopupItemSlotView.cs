using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GameFramework
{
	public class InventoryPopupItemSlotView : InventoryPopupSlotViewBase, IDropHandler
	{
		[SerializeField] private Button _button;
		[SerializeField] private Image _iconImage;
		[SerializeField] private TMPro.TMP_Text _countText;
		[SerializeField] private GameObject _selectedObject;

		private ItemTagFlags _containerTag = ItemTagFlags.None;
		private int _slotIndex = -1;
		private Action<ItemTagFlags, int> _onClick;
		private Action<ItemTagFlags, int, ItemTagFlags, int> _onDrop;
		private Action<uint, ItemTagFlags, int> _onEquipSlotDropped;
		private Action<ItemTagFlags, int, RectTransform> _onHoverEnter;
		private Action _onHoverExit;
		private InventoryPopupItemView _itemView;

		public ItemTagFlags ContainerTag => _containerTag;
		public int SlotIndex => _slotIndex;

		protected override Button ClickButton => _button;
		protected override GameObject SelectedObject => _selectedObject;

		public void Bind(ItemTagFlags containerTag, int slotIndex, InventoryItemStack stack, Action<ItemTagFlags, int> onClick, Action<ItemTagFlags, int, ItemTagFlags, int> onDrop, Action<uint, ItemTagFlags, int> onEquipSlotDropped, Action<ItemTagFlags, int, PointerEventData> onEndDrag, Action<ItemTagFlags, int, RectTransform> onHoverEnter, Action onHoverExit)
		{
			_containerTag = containerTag;
			_slotIndex = slotIndex;
			_onClick = onClick;
			_onDrop = onDrop;
			_onEquipSlotDropped = onEquipSlotDropped;
			_onHoverEnter = onHoverEnter;
			_onHoverExit = onHoverExit;

			bool hasItem = stack != null && stack.ItemKeyHash != 0u;

			if (_button != null)
				_button.interactable = hasItem;

			EnsureItemView(ref _itemView, _iconImage, _countText, null)?.BindInventoryItem(containerTag, slotIndex, stack, onEndDrag);

			SetSelected(false);
			RefreshButtonBinding();
			RefreshHoverBinding();
		}

		protected override void HandleSlotClicked()
		{
			if (_itemView == null || !_itemView.HasItem)
				return;

			_onClick?.Invoke(_containerTag, _slotIndex);
		}

		public void OnDrop(PointerEventData eventData)
		{
			if (!TryGetDraggedItemView(eventData, out InventoryPopupItemView sourceItemView))
				return;

			if (sourceItemView.SourceType == InventoryPopupItemSourceType.InventorySlot)
			{
				if (sourceItemView.SlotIndex < 0 || _slotIndex < 0)
					return;

				_onDrop?.Invoke(sourceItemView.ContainerTag, sourceItemView.SlotIndex, _containerTag, _slotIndex);
				return;
			}

			if (sourceItemView.SourceType != InventoryPopupItemSourceType.EquipSlot || sourceItemView.SlotHash == 0u || _slotIndex < 0)
				return;

			_onEquipSlotDropped?.Invoke(sourceItemView.SlotHash, _containerTag, _slotIndex);
		}

		protected override void HandleSlotHoverEnter()
		{
			if (_itemView == null || !_itemView.HasItem)
			{
				_onHoverExit?.Invoke();
				return;
			}

			_onHoverEnter?.Invoke(_containerTag, _slotIndex, RectTransform);
		}

		protected override void HandleSlotHoverExit()
		{
			_onHoverExit?.Invoke();
		}

	}
}