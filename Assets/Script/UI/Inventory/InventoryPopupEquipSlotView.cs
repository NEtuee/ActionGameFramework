using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GameFramework
{
	public class InventoryPopupEquipSlotView : InventoryPopupSlotViewBase, IDropHandler
	{
		[SerializeField] private Button _button;
		[KeySelector(KeySelectorIds.ItemSlot)]
		[SerializeField] private string _slotName = string.Empty;
		[HideInInspector]
		[SerializeField] private uint _slotHash;
		[SerializeField] private TMPro.TMP_Text _slotNameText;
		[SerializeField] private TMPro.TMP_Text _itemNameText;
		[SerializeField] private Image _itemIconImage;
		[SerializeField] private GameObject _selectedObject;

		private Action<uint> _onClick;
		private Action<ItemTagFlags, int, uint> _onItemSlotDropped;
		private Action<uint, string, RectTransform> _onHoverEnter;
		private Action _onHoverExit;
		private InventoryPopupItemView _itemView;

		public uint SlotHash => _slotHash;
		public string SlotName => _slotName;

		protected override Button ClickButton => _button;
		protected override GameObject SelectedObject => _selectedObject;

		public void Refresh(InventoryEquipSlot equipSlot, Action<uint> onClick, Action<ItemTagFlags, int, uint> onItemSlotDropped, Action<uint, PointerEventData> onEndDrag, Action<uint, string, RectTransform> onHoverEnter, Action onHoverExit)
		{
			_onClick = onClick;
			_onItemSlotDropped = onItemSlotDropped;
			_onHoverEnter = onHoverEnter;
			_onHoverExit = onHoverExit;

			if (_slotNameText != null)
				_slotNameText.text = string.IsNullOrWhiteSpace(_slotName) ? $"Slot {_slotHash}" : _slotName;

			EnsureItemView(ref _itemView, _itemIconImage, null, _itemNameText)?.BindEquippedItem(_slotHash, equipSlot, onEndDrag);

			SetSelected(false);
			RefreshButtonBinding();
			RefreshHoverBinding();
		}

		protected override void HandleSlotClicked()
		{
			_onClick?.Invoke(_slotHash);
		}

		public void OnDrop(PointerEventData eventData)
		{
			if (!TryGetDraggedItemView(eventData, out InventoryPopupItemView sourceItemView) || sourceItemView.SourceType != InventoryPopupItemSourceType.InventorySlot)
				return;

			if (sourceItemView.SlotIndex < 0 || _slotHash == 0u)
				return;

			_onItemSlotDropped?.Invoke(sourceItemView.ContainerTag, sourceItemView.SlotIndex, _slotHash);
		}

		protected override void HandleSlotHoverEnter()
		{
			if (_itemView == null || !_itemView.HasItem)
			{
				_onHoverExit?.Invoke();
				return;
			}

			_onHoverEnter?.Invoke(_slotHash, _slotName, RectTransform);
		}

		protected override void HandleSlotHoverExit()
		{
			_onHoverExit?.Invoke();
		}

#if UNITY_EDITOR
		protected override void OnValidate()
		{
			base.OnValidate();
			_slotHash = string.IsNullOrWhiteSpace(_slotName) ? 0u : MathEx.ComputeHash(_slotName);
		}
#endif
	}
}