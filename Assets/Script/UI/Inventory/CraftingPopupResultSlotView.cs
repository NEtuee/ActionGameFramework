using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GameFramework
{
	public class CraftingPopupResultSlotView : MonoBehaviour
	{
		[SerializeField] private Image _itemIconImage;
		[SerializeField] private TMP_Text _itemNameText;
		[SerializeField] private TMP_Text _detailText;

		private Action<InventoryItemInstance, CraftRecipe, RectTransform> _onHoverEnter;
		private Action _onHoverExit;
		private UIHoverEventForwarder _hoverEventForwarder;
		private InventoryItemInstance _boundItemInstance;
		private CraftRecipe _boundRecipe;

		public void Bind(InventoryItemInstance itemInstance, CraftRecipe recipe, Action<InventoryItemInstance, CraftRecipe, RectTransform> onHoverEnter, Action onHoverExit)
		{
			_boundItemInstance = itemInstance;
			_boundRecipe = recipe;
			_onHoverEnter = onHoverEnter;
			_onHoverExit = onHoverExit;
			RefreshHoverBinding();

			ItemInfo itemInfo = itemInstance != null ? itemInstance.ItemInfo : null;
			InventoryPopupDragUtility.ApplyOptionalSprite(_itemIconImage, itemInfo != null ? itemInfo._sprite : null);

			if (_itemNameText != null)
				_itemNameText.text = itemInfo != null ? itemInfo._key : "No Preview";

			if (_detailText != null)
			{
				int skillCount = itemInstance != null && itemInstance.GrantedSkillNames != null ? itemInstance.GrantedSkillNames.Count : 0;
				string recipeKey = recipe != null && !string.IsNullOrWhiteSpace(recipe._key) ? recipe._key : string.Empty;
				if (itemInfo == null)
					_detailText.text = recipeKey;
				else if (skillCount > 0)
					_detailText.text = string.IsNullOrWhiteSpace(recipeKey) ? $"Skills {skillCount}" : $"{recipeKey} / Skills {skillCount}";
				else
					_detailText.text = recipeKey;
			}
		}

		private void RefreshHoverBinding()
		{
			if (_hoverEventForwarder == null)
			{
				_hoverEventForwarder = gameObject.GetComponent<UIHoverEventForwarder>();
				if (_hoverEventForwarder == null)
					_hoverEventForwarder = gameObject.AddComponent<UIHoverEventForwarder>();
			}

			_hoverEventForwarder.Bind(HandleHoverEnter, HandleHoverExit);
		}

		private void HandleHoverEnter()
		{
			if (_boundItemInstance == null || !_boundItemInstance.IsValid)
			{
				_onHoverExit?.Invoke();
				return;
			}

			_onHoverEnter?.Invoke(_boundItemInstance, _boundRecipe, transform as RectTransform);
		}

		private void HandleHoverExit()
		{
			_onHoverExit?.Invoke();
		}
	}
}
