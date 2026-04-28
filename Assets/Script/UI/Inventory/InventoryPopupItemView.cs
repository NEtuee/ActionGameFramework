using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GameFramework
{
	public enum InventoryPopupItemSourceType
	{
		None = 0,
		InventorySlot,
		EquipSlot,
	}

	public class InventoryPopupItemView : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
	{
		private const float kDraggingSourceAlpha = 0.35f;
		private const float kDragIconAlpha = 0.9f;

		private InventoryPopupItemSourceType _sourceType = InventoryPopupItemSourceType.None;
		private ItemTagFlags _containerTag = ItemTagFlags.None;
		private int _slotIndex = -1;
		private uint _slotHash = 0u;
		private ItemInfo _itemInfo;
		private Image _iconImage;
		private TMP_Text _countText;
		private TMP_Text _nameText;
		private Action<ItemTagFlags, int, PointerEventData> _onInventoryItemEndDrag;
		private Action<uint, PointerEventData> _onEquipItemEndDrag;
		private Canvas _rootCanvas;
		private CanvasGroup _canvasGroup;
		private GameObject _dragIconObject;
		private RectTransform _dragIconRectTransform;
		private Image _dragIconImage;

		public InventoryPopupItemSourceType SourceType => _sourceType;
		public ItemTagFlags ContainerTag => _containerTag;
		public int SlotIndex => _slotIndex;
		public uint SlotHash => _slotHash;
		public ItemInfo ItemInfo => _itemInfo;
		public bool HasItem => _itemInfo != null;

		public void ConfigureVisuals(Image iconImage, TMP_Text countText, TMP_Text nameText)
		{
			_iconImage = iconImage;
			_countText = countText;
			_nameText = nameText;
		}

		public void BindInventoryItem(ItemTagFlags containerTag, int slotIndex, InventoryItemStack stack, Action<ItemTagFlags, int, PointerEventData> onEndDrag)
		{
			ResetTransientState();

			_sourceType = InventoryPopupItemSourceType.InventorySlot;
			_containerTag = containerTag;
			_slotIndex = slotIndex;
			_slotHash = 0u;
			_itemInfo = stack != null ? stack.ItemInfo : null;
			_onInventoryItemEndDrag = onEndDrag;
			_onEquipItemEndDrag = null;

			RefreshVisuals(stack != null ? Mathf.Max(0, stack._count) : 0, _itemInfo != null ? _itemInfo._key : string.Empty);
		}

		public void BindEquippedItem(uint slotHash, InventoryEquipSlot equipSlot, Action<uint, PointerEventData> onEndDrag)
		{
			ResetTransientState();

			_sourceType = InventoryPopupItemSourceType.EquipSlot;
			_containerTag = ItemTagFlags.None;
			_slotIndex = -1;
			_slotHash = slotHash;
			_itemInfo = equipSlot != null ? equipSlot._equippedItem : null;
			_onInventoryItemEndDrag = null;
			_onEquipItemEndDrag = onEndDrag;

			RefreshVisuals(0, _itemInfo != null ? _itemInfo._key : "Empty");
		}

		public void OnBeginDrag(PointerEventData eventData)
		{
			if (!HasItem || _iconImage == null || _iconImage.sprite == null)
			{
				if (eventData != null)
					eventData.pointerDrag = null;
				return;
			}

			if (!InventoryPopupDragUtility.TryBeginDrag(this, eventData, _canvasGroup, _iconImage, "InventoryDragIcon", kDraggingSourceAlpha, kDragIconAlpha, out _rootCanvas, out _canvasGroup, out _dragIconObject, out _dragIconRectTransform, out _dragIconImage))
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

			if (!HasItem)
				return;

			if (_sourceType == InventoryPopupItemSourceType.InventorySlot)
				_onInventoryItemEndDrag?.Invoke(_containerTag, _slotIndex, eventData);
			else if (_sourceType == InventoryPopupItemSourceType.EquipSlot)
				_onEquipItemEndDrag?.Invoke(_slotHash, eventData);
		}

		private void RefreshVisuals(int count, string itemName)
		{
			InventoryPopupDragUtility.ApplyOptionalSprite(_iconImage, _itemInfo != null ? _itemInfo._sprite : null);

			if (_countText != null)
				_countText.text = count > 1 ? $"x{count}" : string.Empty;

			if (_nameText != null)
				_nameText.text = itemName;
		}

		private void ResetTransientState()
		{
			InventoryPopupDragUtility.EndDrag(_canvasGroup, _dragIconObject);
			_dragIconObject = null;
			_dragIconRectTransform = null;
			_dragIconImage = null;
		}

		private RectTransform RectTransform => transform as RectTransform;
	}
}