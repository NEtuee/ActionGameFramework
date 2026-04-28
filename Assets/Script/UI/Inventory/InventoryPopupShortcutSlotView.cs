using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GameFramework
{
	public class InventoryPopupShortcutSlotView : InventoryPopupSlotViewBase, IBeginDragHandler, IDragHandler, IEndDragHandler, IDropHandler
	{
		private const float kDraggingSourceAlpha = 0.35f;
		private const float kDragIconAlpha = 0.9f;

		[SerializeField] private Button _button;
		[SerializeField] private Image _iconImage;
		[SerializeField] private TMP_Text _slotNameText;
		[SerializeField] private TMP_Text _skillNameText;
		[SerializeField] private GameObject _selectedObject;

		private int _slotIndex = -1;
		private uint _runtimeID = 0u;
		private Action<int> _onClick;
		private Action<uint, int> _onSkillDropped;
		private Canvas _rootCanvas;
		private CanvasGroup _canvasGroup;
		private GameObject _dragIconObject;
		private RectTransform _dragIconRectTransform;
		private Image _dragIconImage;
		private Action<ShortcutSkillSlotView, RectTransform> _onHoverEnter;
		private Action _onHoverExit;
		private ShortcutSkillSlotView _boundSlotView;

		public int SlotIndex => _slotIndex;
		public uint RuntimeID => _runtimeID;

		protected override Button ClickButton => _button;
		protected override GameObject SelectedObject => _selectedObject;

		public void Refresh(ShortcutSkillSlotView slotView, Action<int> onClick, Action<uint, int> onSkillDropped, Action<ShortcutSkillSlotView, RectTransform> onHoverEnter, Action onHoverExit)
		{
			_boundSlotView = slotView;
			_slotIndex = slotView._slotIndex;
			_runtimeID = slotView._runtimeID;
			_onClick = onClick;
			_onSkillDropped = onSkillDropped;
			_onHoverEnter = onHoverEnter;
			_onHoverExit = onHoverExit;
			ResetTransientState();

			if (_slotNameText != null)
				_slotNameText.text = string.IsNullOrWhiteSpace(slotView._actionName) ? $"Slot {_slotIndex + 1}" : slotView._actionName;

			if (_skillNameText != null)
				_skillNameText.text = slotView._skillInfo != null ? slotView._skillInfo._name : "Empty";

			Sprite iconSprite = slotView._skillInfo != null
				? InventoryPopupDragUtility.ResolveSkillIcon(slotView._skillInfo, slotView._source)
				: null;
			InventoryPopupDragUtility.ApplyOptionalSprite(_iconImage, iconSprite);

			if (_button != null)
				_button.interactable = _slotIndex >= 0;

			SetSelected(false);
			RefreshButtonBinding();
			RefreshHoverBinding();
		}

		protected override void HandleSlotClicked()
		{
			if (_slotIndex < 0)
				return;

			_onClick?.Invoke(_slotIndex);
		}

		public void OnDrop(PointerEventData eventData)
		{
			if (TryGetDraggedComponent(eventData, out InventoryPopupSkillSlotView sourceSkillView))
			{
				if (sourceSkillView.RuntimeID == 0u || _slotIndex < 0)
					return;

				_onSkillDropped?.Invoke(sourceSkillView.RuntimeID, _slotIndex);
				return;
			}

			if (!TryGetDraggedComponent(eventData, out InventoryPopupShortcutSlotView sourceShortcutView))
				return;

			if (sourceShortcutView.RuntimeID == 0u || _slotIndex < 0)
				return;

			_onSkillDropped?.Invoke(sourceShortcutView.RuntimeID, _slotIndex);
		}

		public void OnBeginDrag(PointerEventData eventData)
		{
			if (_runtimeID == 0u)
			{
				if (eventData != null)
					eventData.pointerDrag = null;
				return;
			}

			if (!InventoryPopupDragUtility.TryBeginDrag(this, eventData, _canvasGroup, _iconImage, "ShortcutSkillDragIcon", kDraggingSourceAlpha, kDragIconAlpha, out _rootCanvas, out _canvasGroup, out _dragIconObject, out _dragIconRectTransform, out _dragIconImage))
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

		private void ResetTransientState()
		{
			InventoryPopupDragUtility.EndDrag(_canvasGroup, _dragIconObject);
			_dragIconObject = null;
			_dragIconRectTransform = null;
			_dragIconImage = null;
		}

		protected override void HandleSlotHoverEnter()
		{
			if (_boundSlotView._skillInfo == null)
			{
				_onHoverExit?.Invoke();
				return;
			}

			_onHoverEnter?.Invoke(_boundSlotView, RectTransform);
		}

		protected override void HandleSlotHoverExit()
		{
			_onHoverExit?.Invoke();
		}
	}
}
