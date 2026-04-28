using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GameFramework
{
	public class CraftingPopupIngredientSlotView : InventoryPopupSlotViewBase, IDropHandler
	{
		[SerializeField] private Button _button;
		[SerializeField] private Button _clearButton;
		[SerializeField] private TMP_Text _slotNameText;
		[SerializeField] private TMP_Text _itemNameText;
		[SerializeField] private TMP_Text _countText;
		[SerializeField] private Image _itemIconImage;
		[SerializeField] private GameObject _selectedObject;

		private int _ingredientIndex = -1;
		private Action<int> _onClick;
		private Action<ItemTagFlags, int, int> _onInventoryItemDropped;
		private Action<int> _onClearClicked;
		private Action<InventoryItemInstance, string, RectTransform> _onHoverEnter;
		private Action _onHoverExit;
		private InventoryItemInstance _boundItemInstance;

		protected override Button ClickButton => _button;
		protected override GameObject SelectedObject => _selectedObject;

		public void Bind(int ingredientIndex, string slotLabel, InventoryItemInstance itemInstance, Action<int> onClick, Action<ItemTagFlags, int, int> onInventoryItemDropped, Action<int> onClearClicked, Action<InventoryItemInstance, string, RectTransform> onHoverEnter, Action onHoverExit)
		{
			_ingredientIndex = ingredientIndex;
			_onClick = onClick;
			_onInventoryItemDropped = onInventoryItemDropped;
			_onClearClicked = onClearClicked;
			_onHoverEnter = onHoverEnter;
			_onHoverExit = onHoverExit;
			_boundItemInstance = itemInstance;

			ItemInfo itemInfo = itemInstance != null ? itemInstance.ItemInfo : null;
			int count = itemInstance != null && itemInstance.IsValid ? 1 : 0;

			if (_slotNameText != null)
				_slotNameText.text = string.IsNullOrWhiteSpace(slotLabel) ? $"Ingredient {ingredientIndex + 1}" : slotLabel;

			if (_itemNameText != null)
				_itemNameText.text = itemInfo != null ? itemInfo._key : "Empty";

			if (_countText != null)
				_countText.text = count > 1 ? $"x{count}" : string.Empty;

			InventoryPopupDragUtility.ApplyOptionalSprite(_itemIconImage, itemInfo != null ? itemInfo._sprite : null);

			if (_clearButton != null)
			{
				_clearButton.onClick.RemoveAllListeners();
				_clearButton.onClick.AddListener(() => _onClearClicked?.Invoke(_ingredientIndex));
				_clearButton.interactable = count > 0;
			}

			if (_button != null)
				_button.interactable = true;

			RefreshButtonBinding();
			RefreshHoverBinding();
		}

		protected override void HandleSlotClicked()
		{
			_onClick?.Invoke(_ingredientIndex);
		}

		public void OnDrop(PointerEventData eventData)
		{
			if (!TryGetDraggedItemView(eventData, out InventoryPopupItemView sourceItemView) || sourceItemView.SourceType != InventoryPopupItemSourceType.InventorySlot)
				return;

			if (sourceItemView.SlotIndex < 0 || _ingredientIndex < 0)
				return;

			if (!CanAcceptItem(sourceItemView.ItemInfo))
				return;

			_onInventoryItemDropped?.Invoke(sourceItemView.ContainerTag, sourceItemView.SlotIndex, _ingredientIndex);
		}

		protected override void HandleSlotHoverEnter()
		{
			if (_boundItemInstance == null || !_boundItemInstance.IsValid)
			{
				_onHoverExit?.Invoke();
				return;
			}

			_onHoverEnter?.Invoke(_boundItemInstance, _slotNameText != null ? _slotNameText.text : string.Empty, RectTransform);
		}

		protected override void HandleSlotHoverExit()
		{
			_onHoverExit?.Invoke();
		}
	}
}
