using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GameFramework
{
	public abstract class InventoryPopupSlotViewBase : MonoBehaviour
	{
		[SerializeField] private string[] _allowedCategoryKeys = Array.Empty<string>();
		[SerializeField, HideInInspector] private uint[] _allowedCategoryHashes = Array.Empty<uint>();
		private UIHoverEventForwarder _hoverEventForwarder;

		public RectTransform RectTransform => transform as RectTransform;
		public bool HasCategoryFilter => _allowedCategoryHashes != null && _allowedCategoryHashes.Length > 0;

		protected abstract Button ClickButton { get; }
		protected abstract GameObject SelectedObject { get; }

		protected virtual void OnEnable()
		{
			RefreshButtonBinding();
			RefreshHoverBinding();
		}

		public void SetSelected(bool selected)
		{
			if (SelectedObject != null)
				SelectedObject.SetActive(selected);
		}

		protected void RefreshButtonBinding()
		{
			Button button = ClickButton;
			if (button == null)
				return;

			button.onClick.RemoveListener(HandleClick);
			button.onClick.AddListener(HandleClick);
		}

		protected void RefreshHoverBinding()
		{
			Button button = ClickButton;
			if (button == null)
				return;

			if (_hoverEventForwarder == null || _hoverEventForwarder.gameObject != button.gameObject)
			{
				_hoverEventForwarder = button.gameObject.GetComponent<UIHoverEventForwarder>();
				if (_hoverEventForwarder == null)
					_hoverEventForwarder = button.gameObject.AddComponent<UIHoverEventForwarder>();
			}

			_hoverEventForwarder.Bind(HandlePointerEnter, HandlePointerExit);
		}

		protected InventoryPopupItemView EnsureItemView(ref InventoryPopupItemView itemView, Image iconImage, TMP_Text countText, TMP_Text nameText)
		{
			Button button = ClickButton;
			if (button == null)
				return null;

			if (itemView == null)
				itemView = button.GetComponent<InventoryPopupItemView>();

			if (itemView == null)
				itemView = button.gameObject.AddComponent<InventoryPopupItemView>();

			itemView.ConfigureVisuals(iconImage, countText, nameText);
			return itemView;
		}

		public bool CanAcceptItem(ItemInfo itemInfo)
		{
			if (itemInfo == null)
				return false;

			if (!HasCategoryFilter)
				return true;

			return itemInfo.MatchesCategoryFilter(_allowedCategoryHashes);
		}

		protected static bool TryGetDraggedItemView(PointerEventData eventData, out InventoryPopupItemView sourceItemView)
		{
			sourceItemView = TryGetDraggedComponent(eventData, out InventoryPopupItemView draggedItemView)
				? draggedItemView
				: null;

			return sourceItemView != null && sourceItemView.HasItem;
		}

		protected static bool TryGetDraggedComponent<T>(PointerEventData eventData, out T component) where T : Component
		{
			component = null;
			if (eventData == null || eventData.pointerDrag == null)
				return false;

			component = eventData.pointerDrag.GetComponent<T>();
			if (component == null)
				component = eventData.pointerDrag.GetComponentInParent<T>();

			return component != null;
		}

		protected abstract void HandleSlotClicked();

		protected virtual void HandleSlotHoverEnter()
		{
		}

		protected virtual void HandleSlotHoverExit()
		{
		}

		protected virtual void OnValidate()
		{
			_allowedCategoryHashes = BuildCategoryHashes(_allowedCategoryKeys);
		}

		private void HandleClick()
		{
			HandleSlotClicked();
		}

		private void HandlePointerEnter()
		{
			HandleSlotHoverEnter();
		}

		private void HandlePointerExit()
		{
			HandleSlotHoverExit();
		}

		private static uint[] BuildCategoryHashes(string[] categoryKeys)
		{
			if (categoryKeys == null || categoryKeys.Length == 0)
				return Array.Empty<uint>();

			List<uint> hashes = new List<uint>(categoryKeys.Length);
			for (int i = 0; i < categoryKeys.Length; i++)
			{
				string categoryKey = categoryKeys[i];
				if (string.IsNullOrWhiteSpace(categoryKey))
					continue;

				uint hash = uint.TryParse(categoryKey, out uint parsedHash) ? parsedHash : MathEx.ComputeHash(categoryKey);
				if (hash == 0u || hashes.Contains(hash))
					continue;

				hashes.Add(hash);
			}

			return hashes.ToArray();
		}
	}
}