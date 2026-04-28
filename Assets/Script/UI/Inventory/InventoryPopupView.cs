using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Serialization;
using UnityEngine.UI;

namespace GameFramework
{
	public class InventoryPopupView : MonoBehaviour
	{
		private const float kSlotTooltipOffsetY = 24f;

		[SerializeField] private GameObject _rootObject;
		[SerializeField] private Button _closeButton;
		[SerializeField] private TMP_Text _titleText;
		[FormerlySerializedAs("_itemInfoNameText")]
		[SerializeField] private TMP_Text _slotTooltipText;
		[SerializeField] private RectTransform _itemContentRoot;
		[SerializeField] private InventoryPopupItemSlotView _itemSlotPrefab;
		[SerializeField] private List<InventoryPopupEquipSlotView> _equipSlotViews = new List<InventoryPopupEquipSlotView>();
		[SerializeField] private GameObject _skillRootObject;
		[SerializeField] private RectTransform _skillContentRoot;
		[SerializeField] private InventoryPopupSkillSlotView _skillSlotPrefab;
		[SerializeField] private Vector2Int _skillGridSize = new Vector2Int(2, 4);
		[SerializeField] private Vector2 _skillSlotGap = new Vector2(8f, 8f);
		[SerializeField] private List<InventoryPopupShortcutSlotView> _shortcutSlotViews = new List<InventoryPopupShortcutSlotView>();
		[SerializeField] private GameObject _craftRootObject;
		[SerializeField] private TMP_Text _craftStatusText;
		[SerializeField] private List<CraftingPopupIngredientSlotView> _craftIngredientSlotViews = new List<CraftingPopupIngredientSlotView>();
		[SerializeField] private CraftingPopupResultSlotView _craftResultSlotView;
		[SerializeField] private Button _craftCommitButton;
		[SerializeField] private Button _craftCancelButton;
		[SerializeField] private ItemTagFlags _defaultItemContainerTag = ItemTagFlags.None;
		[SerializeField] private Vector2Int _itemGridSize = new Vector2Int(5, 4);
		[SerializeField] private Vector2 _itemSlotGap = new Vector2(8f, 8f);

		private readonly List<InventoryPopupItemSlotView> _itemSlotViews = new List<InventoryPopupItemSlotView>();
		private readonly List<InventoryPopupSkillSlotView> _skillSlotViews = new List<InventoryPopupSkillSlotView>();
		private readonly List<InventoryItemDisplayEntry> _displayItemEntries = new List<InventoryItemDisplayEntry>();
		private readonly List<AppliedSkillView> _appliedSkillViews = new List<AppliedSkillView>();
		private readonly List<RaycastResult> _uiRaycastResults = new List<RaycastResult>();
		private readonly CraftingSession _craftingSession = new CraftingSession();

		private InventoryActorComponent _boundInventory;
		private SkillActorComponent _boundSkillComponent;
		private ItemSlotTooltipPresenter _itemTooltipPresenter;
		private SkillSlotTooltipPresenter _skillTooltipPresenter;
		private ItemTagFlags _currentItemContainerTag = ItemTagFlags.None;
		private ItemTagFlags _selectedItemContainerTag = ItemTagFlags.None;
		private int _selectedItemIndex = -1;
		private uint _selectedEquipSlotHash = 0u;
		private int _selectedCraftIngredientIndex = -1;

		public event Action OnCloseClicked;

		public void Initialize()
		{
			_currentItemContainerTag = _defaultItemContainerTag;
			for (int i = _equipSlotViews.Count - 1; i >= 0; i--)
			{
				if (_equipSlotViews[i] == null)
					_equipSlotViews.RemoveAt(i);
			}

			for (int i = _shortcutSlotViews.Count - 1; i >= 0; i--)
			{
				if (_shortcutSlotViews[i] == null)
					_shortcutSlotViews.RemoveAt(i);
			}

			for (int i = _craftIngredientSlotViews.Count - 1; i >= 0; i--)
			{
				if (_craftIngredientSlotViews[i] == null)
					_craftIngredientSlotViews.RemoveAt(i);
			}

			_craftingSession.ConfigureInputSlotCount(_craftIngredientSlotViews.Count);

			if (_closeButton != null)
			{
				_closeButton.onClick.RemoveAllListeners();
				_closeButton.onClick.AddListener(() => OnCloseClicked?.Invoke());
			}

			if (_craftCommitButton != null)
			{
				_craftCommitButton.onClick.RemoveAllListeners();
				_craftCommitButton.onClick.AddListener(HandleCraftCommitClicked);
			}

			if (_craftCancelButton != null)
			{
				_craftCancelButton.onClick.RemoveAllListeners();
				_craftCancelButton.onClick.AddListener(HandleCraftCancelClicked);
			}

			HideSlotTooltip();
			Hide();
		}

		private void OnDestroy()
		{
			BindSkillComponent(null);
		}

		public void Bind(ActorBase actor)
		{
			InventoryActorComponent inventoryComponent = actor != null ? actor.GetActorComponent<InventoryActorComponent>() : null;
			SkillActorComponent skillComponent = actor != null ? actor.GetActorComponent<SkillActorComponent>() : null;

			BindSkillComponent(skillComponent);
			_boundInventory = inventoryComponent;
			_craftingSession.Reset();
			if (_titleText != null)
				_titleText.text = actor != null ? $"Inventory - {actor.name}" : "Inventory";
			_selectedItemIndex = -1;
			_selectedEquipSlotHash = 0u;
			_selectedCraftIngredientIndex = -1;
			_craftingSession.ConfigureInputSlotCount(_craftIngredientSlotViews.Count);
			HideSlotTooltip();
			RefreshContents();
		}

		public void SetCurrentContainerTag(ItemTagFlags containerTag)
		{
			_currentItemContainerTag = containerTag;
			_selectedItemContainerTag = ItemTagFlags.None;
			_selectedItemIndex = -1;
			RefreshContents();
		}

		public void Show()
		{
			SetInventoryUiActive(true);
			RefreshSkillPanel();
			RefreshCraftingPanel();
		}

		public void Hide()
		{
			ClearSelection();
			_craftingSession.Reset();
			_selectedCraftIngredientIndex = -1;
			HideSlotTooltip();
			SetInventoryUiActive(false);
		}

		public void RefreshContents()
		{
			RefreshItemSlots();
			RebuildEquipSlots();
			RefreshSkillPanel();
			RefreshCraftingPanel();
			RefreshSelectionVisuals();
		}

		public void SetSelectedItem(ItemTagFlags containerTag, int itemIndex)
		{
			_selectedEquipSlotHash = 0u;
			_selectedItemContainerTag = containerTag;
			_selectedItemIndex = itemIndex;
			RefreshSelectionVisuals();
		}

		public void SetSelectedEquipSlot(uint slotHash)
		{
			_selectedItemIndex = -1;
			_selectedEquipSlotHash = slotHash;
			RefreshSelectionVisuals();
		}

		public void ClearSelection()
		{
			_selectedItemContainerTag = ItemTagFlags.None;
			_selectedItemIndex = -1;
			_selectedEquipSlotHash = 0u;
			RefreshSelectionVisuals();
		}

		private void RefreshSkillPanel()
		{
			bool canShowSkills = CanShowSkillPanel();
			if (_skillRootObject != null)
				_skillRootObject.SetActive(canShowSkills);

			if (!canShowSkills)
				return;

			RebuildSkillSlots();
			RebuildShortcutSlots();
		}

		private void RefreshCraftingPanel()
		{
			bool canShowCrafting = CanShowCraftingPanel();
			if (_craftRootObject != null)
				_craftRootObject.SetActive(canShowCrafting);

			if (!canShowCrafting)
				return;

			RebuildCraftIngredientSlots();
			RefreshCraftResultView();
			RefreshCraftActionButtons();
		}

		private void RebuildCraftIngredientSlots()
		{
			for (int i = 0; i < _craftIngredientSlotViews.Count; i++)
			{
				CraftingPopupIngredientSlotView slotView = _craftIngredientSlotViews[i];
				if (slotView == null)
					continue;

				slotView.gameObject.SetActive(true);
				slotView.Bind(i, BuildCraftInputSlotLabel(i), _craftingSession.GetInputItem(i), HandleCraftIngredientClicked, HandleItemDroppedToCraftIngredient, HandleCraftIngredientCleared, HandleCraftIngredientHoverEnter, HideSlotTooltip);
				slotView.SetSelected(i == _selectedCraftIngredientIndex);
			}
		}

		private void RefreshCraftResultView()
		{
			InventoryItemInstance previewItemInstance = _craftingSession.BuildPreviewResultItemInstance();
			if (_craftResultSlotView != null)
				_craftResultSlotView.Bind(previewItemInstance, _craftingSession.Recipe, (itemInstance, recipe, slotRectTransform) => HandleCraftResultHoverEnter(itemInstance, recipe, slotRectTransform), () => HideSlotTooltip());

			if (_craftStatusText != null)
				_craftStatusText.text = BuildCraftStatusText(previewItemInstance);
		}

		private void RefreshCraftActionButtons()
		{
			CraftValidationResult validationResult = _craftingSession.Validate(_boundInventory);
			if (_craftCommitButton != null)
				_craftCommitButton.interactable = validationResult.IsValid;

			if (_craftCancelButton != null)
				_craftCancelButton.interactable = _craftingSession.HasAnyInputItems;
		}

		private string BuildCraftStatusText(InventoryItemInstance previewItemInstance)
		{
			if (_craftingSession.LastCraftedResultItemInstance != null && !_craftingSession.HasAnyInputItems)
				return $"제작 완료: {_craftingSession.LastCraftedResultItemInstance.ItemInfo._key}";

			if (!_craftingSession.HasAnyInputItems)
				return "제작 슬롯에 아이템을 배치하세요.";

			if (_craftingSession.RecipeResolutionState == CraftRecipeResolutionState.Ambiguous)
				return _craftingSession.MatchedRecipeCount > 1
					? $"여러 레시피가 일치합니다. ({_craftingSession.MatchedRecipeCount}개)"
					: "여러 레시피가 일치합니다.";

			if (_craftingSession.Recipe == null)
				return "해당 조합으로 제작 가능한 아이템이 없습니다.";

			CraftValidationResult validationResult = _craftingSession.Validate(_boundInventory);
			if (!validationResult.IsValid)
				return ResolveCraftValidationMessage(validationResult);

			if (previewItemInstance == null || !previewItemInstance.IsValid)
				return "결과 아이템 미리보기를 만들 수 없습니다.";

			int skillCount = previewItemInstance.GrantedSkillNames != null ? previewItemInstance.GrantedSkillNames.Count : 0;
			return skillCount > 0
				? $"제작 가능: {previewItemInstance.ItemInfo._key} / 스킬 {skillCount}개"
				: $"제작 가능: {previewItemInstance.ItemInfo._key}";
		}

		private string ResolveCraftValidationMessage(CraftValidationResult validationResult)
		{
			switch (validationResult._error)
			{
				case CraftValidationError.MissingRecipe:
					return "제작 슬롯에 아이템을 배치하세요.";
				case CraftValidationError.NoMatchingRecipe:
					return "해당 조합으로 제작 가능한 아이템이 없습니다.";
				case CraftValidationError.AmbiguousRecipe:
					return _craftingSession.MatchedRecipeCount > 1
						? $"여러 레시피가 일치합니다. ({_craftingSession.MatchedRecipeCount}개)"
						: "여러 레시피가 일치합니다.";
				case CraftValidationError.MissingResultItem:
					return "결과 아이템 정보가 없습니다.";
				case CraftValidationError.MissingRequiredIngredient:
					return $"{BuildCraftInputSlotLabel(validationResult._ingredientIndex)} 재료가 부족합니다.";
				case CraftValidationError.InvalidIngredient:
					return $"{BuildCraftInputSlotLabel(validationResult._ingredientIndex)} 슬롯의 재료가 올바르지 않습니다.";
				case CraftValidationError.DuplicateIngredientInstance:
					return "같은 아이템 인스턴스를 중복으로 사용할 수 없습니다.";
				case CraftValidationError.IngredientNotInInventory:
					return "인벤토리에 없는 재료가 포함되어 있습니다.";
				case CraftValidationError.ResultInventoryFull:
					return "결과 아이템을 넣을 인벤토리 칸이 부족합니다.";
				case CraftValidationError.CommitFailed:
					return "제작 처리에 실패했습니다.";
				default:
					return string.Empty;
			}
		}

		private string BuildCraftInputSlotLabel(int slotIndex)
		{
			return slotIndex >= 0 ? $"재료 {slotIndex + 1}" : "재료";
		}

		private void HandleCraftIngredientClicked(int ingredientIndex)
		{
			_selectedCraftIngredientIndex = ingredientIndex;
			for (int i = 0; i < _craftIngredientSlotViews.Count; i++)
			{
				CraftingPopupIngredientSlotView slotView = _craftIngredientSlotViews[i];
				if (slotView != null && slotView.gameObject.activeSelf)
					slotView.SetSelected(i == ingredientIndex);
			}
		}

		private void HandleItemDroppedToCraftIngredient(ItemTagFlags containerTag, int sourceSlotIndex, int ingredientIndex)
		{
			if (_boundInventory == null)
				return;

			CraftingPopupIngredientSlotView slotView = GetCraftIngredientSlotView(ingredientIndex);

			InventoryItemStack stack = _boundInventory.GetItemStackAtSlotIndex(sourceSlotIndex, containerTag);
			if (slotView != null && !slotView.CanAcceptItem(stack != null ? stack.ItemInfo : null))
				return;

			InventoryItemInstance itemInstance = ResolveCraftInputItemInstance(stack, ingredientIndex);
			if (itemInstance == null)
				return;

			if (!_craftingSession.TrySetInputItem(ingredientIndex, itemInstance))
				return;

			_selectedCraftIngredientIndex = ingredientIndex;
			RefreshCraftingPanel();
		}

		private void HandleCraftIngredientCleared(int ingredientIndex)
		{
			_craftingSession.ClearInputItem(ingredientIndex);

			RefreshCraftingPanel();
		}

		private void HandleCraftCommitClicked()
		{
			if (_boundInventory == null)
				return;

			CraftValidationResult validationResult = _craftingSession.Commit(_boundInventory, out _);
			if (!validationResult.IsValid)
			{
				RefreshCraftingPanel();
				return;
			}

			RefreshContents();
		}

		private void HandleCraftCancelClicked()
		{
			_craftingSession.Reset();
			RefreshCraftingPanel();
		}

		private InventoryItemInstance ResolveCraftInputItemInstance(InventoryItemStack stack, int ingredientIndex)
		{
			if (stack == null)
				return null;

			InventoryItemInstance currentItemInstance = _craftingSession.GetInputItem(ingredientIndex);
			if (currentItemInstance != null && currentItemInstance.IsValid && !_craftingSession.IsInputItemAssigned(currentItemInstance._instanceId, ingredientIndex))
				return currentItemInstance;

			IReadOnlyList<InventoryItemInstance> itemInstances = stack.ItemInstances;
			for (int i = 0; i < itemInstances.Count; i++)
			{
				InventoryItemInstance itemInstance = itemInstances[i];
				if (itemInstance == null || !itemInstance.IsValid)
					continue;

				if (_craftingSession.IsInputItemAssigned(itemInstance._instanceId, ingredientIndex))
					continue;

				return itemInstance;
			}

			return null;
		}

		private void RefreshItemSlots()
		{
			if (_itemContentRoot == null || _itemSlotPrefab == null)
				return;

			EnsureItemGridSlots();
			_displayItemEntries.Clear();
			if (_boundInventory != null)
				_boundInventory.CollectItemDisplayEntries(_displayItemEntries, _currentItemContainerTag);

			bool canDragItems = _currentItemContainerTag != ItemTagFlags.None;

			for (int i = 0; i < _itemSlotViews.Count; i++)
			{
				InventoryItemDisplayEntry? entry = null;
				ItemTagFlags containerTag = _currentItemContainerTag;
				int slotIndex = i;
				InventoryItemStack stack = null;

				if (_currentItemContainerTag == ItemTagFlags.None)
				{
					entry = i < _displayItemEntries.Count ? _displayItemEntries[i] : null;
					containerTag = entry.HasValue ? entry.Value._containerTag : ItemTagFlags.None;
					slotIndex = entry.HasValue ? entry.Value._slotIndex : i;
					stack = entry.HasValue ? entry.Value._stack : null;
				}
				else if (_boundInventory != null)
				{
					stack = _boundInventory.GetItemStackAtSlotIndex(i, _currentItemContainerTag);
				}

				_itemSlotViews[i].Bind(
					containerTag,
					slotIndex,
					stack,
					SetSelectedItem,
					canDragItems ? HandleItemDropped : null,
					canDragItems ? HandleEquipSlotDroppedToItem : null,
					canDragItems ? HandleItemDragEnded : null,
					HandleItemHoverEnter,
					HideSlotTooltip);
			}
		}

		private void EnsureItemGridSlots()
		{
			int columnCount = Mathf.Max(1, _itemGridSize.x);
			int fallbackCount = Mathf.Max(1, _itemGridSize.x * _itemGridSize.y);
			int targetCount = _boundInventory != null
				? Mathf.Max(1, _boundInventory.GetDisplaySlotCapacity(_currentItemContainerTag))
				: fallbackCount;
			int rowCount = Mathf.Max(1, Mathf.CeilToInt((float)targetCount / columnCount));

			if (_itemSlotViews.Count > targetCount)
			{
				for (int i = _itemSlotViews.Count - 1; i >= targetCount; i--)
				{
					if (_itemSlotViews[i] != null)
						Destroy(_itemSlotViews[i].gameObject);

					_itemSlotViews.RemoveAt(i);
				}
			}

			for (int i = _itemSlotViews.Count; i < targetCount; i++)
			{
				InventoryPopupItemSlotView slotView = Instantiate(_itemSlotPrefab, _itemContentRoot);
				slotView.gameObject.SetActive(true);
				_itemSlotViews.Add(slotView);
			}

			LayoutItemGridSlots(columnCount, rowCount);
		}

		private void LayoutItemGridSlots(int columnCount, int rowCount)
		{
			if (_itemSlotViews.Count == 0)
				return;

			Vector2 gap = new Vector2(Mathf.Max(0f, _itemSlotGap.x), Mathf.Max(0f, _itemSlotGap.y));

			RectTransform prefabRect = _itemSlotPrefab.RectTransform;
			Vector2 slotSize = prefabRect != null ? prefabRect.rect.size : Vector2.zero;
			float stepX = slotSize.x + gap.x;
			float stepY = slotSize.y + gap.y;

			for (int i = 0; i < _itemSlotViews.Count; i++)
			{
				InventoryPopupItemSlotView slotView = _itemSlotViews[i];
				if (slotView == null)
					continue;

				RectTransform rectTransform = slotView.RectTransform;
				if (rectTransform == null)
					continue;

				int column = i % columnCount;
				int row = i / columnCount;

				rectTransform.anchorMin = new Vector2(0f, 1f);
				rectTransform.anchorMax = new Vector2(0f, 1f);
				rectTransform.pivot = new Vector2(0f, 1f);
				rectTransform.anchoredPosition = new Vector2(column * stepX, -(row * stepY));
			}

			float width = columnCount > 0 ? (columnCount * slotSize.x) + ((columnCount - 1) * gap.x) : 0f;
			float height = rowCount > 0 ? (rowCount * slotSize.y) + ((rowCount - 1) * gap.y) : 0f;
			_itemContentRoot.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
			_itemContentRoot.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
		}

		private void RebuildEquipSlots()
		{
			for (int i = _equipSlotViews.Count - 1; i >= 0; i--)
			{
				if (_equipSlotViews[i] == null)
					_equipSlotViews.RemoveAt(i);
			}

			if (_boundInventory == null)
				return;

			for (int i = 0; i < _equipSlotViews.Count; i++)
			{
				InventoryPopupEquipSlotView slotView = _equipSlotViews[i];
				if (slotView == null)
					continue;

				slotView.gameObject.SetActive(true);
				slotView.Refresh(FindEquipSlot(slotView.SlotHash), SetSelectedEquipSlot, HandleItemDroppedToEquipSlot, HandleEquipSlotDragEnded, HandleEquipSlotHoverEnter, HideSlotTooltip);
			}
		}

		private void RebuildSkillSlots()
		{
			if (_boundSkillComponent == null || _skillContentRoot == null || _skillSlotPrefab == null)
				return;

			_boundSkillComponent.CollectEquippableSkillViews(_appliedSkillViews);

			EnsureSkillGridSlots(_appliedSkillViews.Count);
			for (int i = 0; i < _skillSlotViews.Count; i++)
			{
				InventoryPopupSkillSlotView slotView = _skillSlotViews[i];
				if (slotView == null)
					continue;

				bool hasSkill = i < _appliedSkillViews.Count;
				slotView.gameObject.SetActive(hasSkill);
				if (!hasSkill)
					continue;

				slotView.Refresh(_appliedSkillViews[i], HandleShortcutSlotDroppedToSkillInventory, HandleSkillSlotHoverEnter, HideSlotTooltip);
			}
		}

		private void EnsureSkillGridSlots(int targetCount)
		{
			targetCount = Mathf.Max(0, targetCount);
			if (_skillContentRoot == null || _skillSlotPrefab == null)
				return;

			if (_skillSlotViews.Count > targetCount)
			{
				for (int i = _skillSlotViews.Count - 1; i >= targetCount; i--)
				{
					if (_skillSlotViews[i] != null)
						Destroy(_skillSlotViews[i].gameObject);

					_skillSlotViews.RemoveAt(i);
				}
			}

			for (int i = _skillSlotViews.Count; i < targetCount; i++)
			{
				InventoryPopupSkillSlotView slotView = Instantiate(_skillSlotPrefab, _skillContentRoot);
				slotView.gameObject.SetActive(true);
				_skillSlotViews.Add(slotView);
			}

			LayoutSkillGridSlots(targetCount);
		}

		private void LayoutSkillGridSlots(int targetCount)
		{
			if (_skillSlotViews.Count == 0 || _skillSlotPrefab == null || _skillContentRoot == null)
				return;

			int columnCount = Mathf.Max(1, _skillGridSize.x);
			int rowCount = Mathf.Max(1, Mathf.CeilToInt((float)Mathf.Max(1, targetCount) / columnCount));
			Vector2 gap = new Vector2(Mathf.Max(0f, _skillSlotGap.x), Mathf.Max(0f, _skillSlotGap.y));
			RectTransform prefabRect = _skillSlotPrefab.RectTransform;
			Vector2 slotSize = prefabRect != null ? prefabRect.rect.size : Vector2.zero;
			float stepX = slotSize.x + gap.x;
			float stepY = slotSize.y + gap.y;

			for (int i = 0; i < _skillSlotViews.Count; i++)
			{
				InventoryPopupSkillSlotView slotView = _skillSlotViews[i];
				if (slotView == null)
					continue;

				RectTransform rectTransform = slotView.RectTransform;
				if (rectTransform == null)
					continue;

				int column = i % columnCount;
				int row = i / columnCount;
				rectTransform.anchorMin = new Vector2(0f, 1f);
				rectTransform.anchorMax = new Vector2(0f, 1f);
				rectTransform.pivot = new Vector2(0f, 1f);
				rectTransform.anchoredPosition = new Vector2(column * stepX, -(row * stepY));
			}

			float width = columnCount > 0 ? (columnCount * slotSize.x) + ((columnCount - 1) * gap.x) : 0f;
			float height = rowCount > 0 ? (rowCount * slotSize.y) + ((rowCount - 1) * gap.y) : 0f;
			_skillContentRoot.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
			_skillContentRoot.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
		}

		private void RebuildShortcutSlots()
		{
			if (_boundSkillComponent == null)
				return;

			for (int i = 0; i < _shortcutSlotViews.Count; i++)
			{
				InventoryPopupShortcutSlotView slotView = _shortcutSlotViews[i];
				if (slotView == null)
					continue;

				ShortcutSkillSlotView shortcutView = _boundSkillComponent.GetShortcutSlotView(i);
				slotView.gameObject.SetActive(i < _boundSkillComponent.ShortcutSlotCount);
				slotView.Refresh(shortcutView, HandleShortcutSlotClicked, HandleSkillDroppedToShortcutSlot, HandleShortcutSlotHoverEnter, HideSlotTooltip);
			}
		}

		private void RefreshSelectionVisuals()
		{
			for (int i = 0; i < _itemSlotViews.Count; i++)
				_itemSlotViews[i].SetSelected(
					_itemSlotViews[i].ContainerTag == _selectedItemContainerTag
					&& _itemSlotViews[i].SlotIndex == _selectedItemIndex
					&& _selectedItemIndex >= 0);

			for (int i = 0; i < _equipSlotViews.Count; i++)
			{
				InventoryPopupEquipSlotView slotView = _equipSlotViews[i];
				if (slotView == null)
					continue;

				slotView.SetSelected(slotView.SlotHash == _selectedEquipSlotHash && _selectedEquipSlotHash != 0u);
			}

		}

		private void HandleShortcutSlotClicked(int slotIndex)
		{
			if (_boundSkillComponent == null)
				return;

			if (_boundSkillComponent.ClearShortcutSlot(slotIndex))
				RefreshSkillPanel();
		}

		private void HandleSkillDroppedToShortcutSlot(uint runtimeID, int slotIndex)
		{
			if (_boundSkillComponent == null)
				return;

			if (_boundSkillComponent.TryAssignShortcutSlot(runtimeID, slotIndex))
				RefreshSkillPanel();
		}

		private void HandleShortcutSlotDroppedToSkillInventory(int slotIndex)
		{
			if (_boundSkillComponent == null)
				return;

			if (_boundSkillComponent.ClearShortcutSlot(slotIndex))
				RefreshSkillPanel();
		}

		private void HandleItemDropped(ItemTagFlags sourceContainerTag, int sourceSlotIndex, ItemTagFlags targetContainerTag, int targetSlotIndex)
		{
			if (_boundInventory == null)
				return;

			if (!_boundInventory.MoveItemStackToContainer(sourceContainerTag, sourceSlotIndex, targetContainerTag, targetSlotIndex))
				return;

			_selectedEquipSlotHash = 0u;
			_selectedItemContainerTag = targetContainerTag;
			_selectedItemIndex = targetSlotIndex;
			RefreshItemSlots();
			RefreshSelectionVisuals();
			RefreshHoveredItemFromSlot(targetContainerTag, targetSlotIndex);
		}

		private void HandleItemDroppedToEquipSlot(ItemTagFlags sourceContainerTag, int sourceSlotIndex, uint targetSlotHash)
		{
			if (_boundInventory == null || targetSlotHash == 0u)
				return;

			InventoryItemStack stack = _boundInventory.GetItemStackAtSlotIndex(sourceSlotIndex, sourceContainerTag);
			ItemInfo itemInfo = stack != null ? stack.ItemInfo : null;
			if (itemInfo == null)
				return;

			if (!_boundInventory.CanEquipItemToSlot(targetSlotHash, itemInfo))
				return;

			if (!_boundInventory.TryEquipItemFromSlot(targetSlotHash, sourceContainerTag, sourceSlotIndex))
				return;

			_selectedItemContainerTag = ItemTagFlags.None;
			_selectedItemIndex = -1;
			_selectedEquipSlotHash = targetSlotHash;
			HideSlotTooltip();
			RefreshContents();
		}

		private void HandleEquipSlotDroppedToItem(uint sourceSlotHash, ItemTagFlags targetContainerTag, int targetSlotIndex)
		{
			if (_boundInventory == null)
				return;

			if (!_boundInventory.TryUnequipItemToSlot(sourceSlotHash, targetContainerTag, targetSlotIndex))
				return;

			_selectedEquipSlotHash = 0u;
			_selectedItemContainerTag = targetContainerTag;
			_selectedItemIndex = targetSlotIndex;
			RefreshContents();
			RefreshSelectionVisuals();
			RefreshHoveredItemFromSlot(targetContainerTag, targetSlotIndex);
		}

		private void HandleEquipSlotDragEnded(uint slotHash, PointerEventData eventData)
		{
			if (_boundInventory == null || slotHash == 0u)
				return;

			if (IsPointerOverInventorySlot(eventData) || IsPointerOverInventoryUi(eventData))
				return;

			if (!_boundInventory.DropEquippedItem(slotHash))
				return;

			_selectedEquipSlotHash = 0u;
			HideSlotTooltip();
			RefreshContents();
		}

		private void HandleItemDragEnded(ItemTagFlags containerTag, int slotIndex, PointerEventData eventData)
		{
			if (_boundInventory == null)
				return;

			if (IsPointerOverInventorySlot(eventData) || IsPointerOverInventoryUi(eventData))
				return;

			if (!_boundInventory.DropItemStackAtSlotIndex(containerTag, slotIndex))
				return;

			ClearSelection();
			HideSlotTooltip();
			RefreshContents();
		}

		private void HandleItemHoverEnter(ItemTagFlags containerTag, int slotIndex, RectTransform slotRectTransform)
		{
			InventoryItemStack stack = _boundInventory != null ? _boundInventory.GetItemStackAtSlotIndex(slotIndex, containerTag) : null;
			if (stack == null || stack.ItemInfo == null || slotRectTransform == null)
			{
				HideSlotTooltip();
				return;
			}

			EnsureTooltipPresenters();
			_itemTooltipPresenter?.Show(stack, slotRectTransform);
		}

		private void HandleEquipSlotHoverEnter(uint slotHash, string slotLabel, RectTransform slotRectTransform)
		{
			InventoryEquipSlot equipSlot = FindEquipSlot(slotHash);
			if (equipSlot == null || equipSlot._equippedItemInstance == null || slotRectTransform == null)
			{
				HideSlotTooltip();
				return;
			}

			EnsureTooltipPresenters();
			_itemTooltipPresenter?.Show(equipSlot, slotRectTransform, slotLabel);
		}

		private void HandleSkillSlotHoverEnter(AppliedSkillView skillView, RectTransform slotRectTransform)
		{
			if (skillView._skillInfo == null || slotRectTransform == null)
			{
				HideSlotTooltip();
				return;
			}

			EnsureTooltipPresenters();
			_skillTooltipPresenter?.Show(skillView, slotRectTransform);
		}

		private void HandleShortcutSlotHoverEnter(ShortcutSkillSlotView slotView, RectTransform slotRectTransform)
		{
			if (slotView._skillInfo == null || slotRectTransform == null)
			{
				HideSlotTooltip();
				return;
			}

			EnsureTooltipPresenters();
			_skillTooltipPresenter?.Show(slotView, slotRectTransform);
		}

		private void HandleCraftIngredientHoverEnter(InventoryItemInstance itemInstance, string slotLabel, RectTransform slotRectTransform)
		{
			if (itemInstance == null || !itemInstance.IsValid || slotRectTransform == null)
			{
				HideSlotTooltip();
				return;
			}

			EnsureTooltipPresenters();
			_itemTooltipPresenter?.Show(itemInstance, slotRectTransform, slotLabel);
		}

		private void HandleCraftResultHoverEnter(InventoryItemInstance itemInstance, CraftRecipe recipe, RectTransform slotRectTransform)
		{
			if (itemInstance == null || !itemInstance.IsValid || slotRectTransform == null)
			{
				HideSlotTooltip();
				return;
			}

			string slotLabel = "결과";
			if (recipe != null && !string.IsNullOrWhiteSpace(recipe._key))
				slotLabel = $"결과 / {recipe._key}";

			EnsureTooltipPresenters();
			_itemTooltipPresenter?.Show(itemInstance, slotRectTransform, slotLabel);
		}

		private InventoryEquipSlot FindEquipSlot(uint slotHash)
		{
			if (_boundInventory == null || slotHash == 0u)
				return null;

			IReadOnlyList<InventoryEquipSlot> slots = _boundInventory._slots;
			for (int i = 0; i < slots.Count; i++)
			{
				InventoryEquipSlot equipSlot = slots[i];
				if (equipSlot != null && equipSlot._slotHash == slotHash)
					return equipSlot;
			}

			return null;
		}

		private void HideSlotTooltip()
		{
			_itemTooltipPresenter?.Hide();
			_skillTooltipPresenter?.Hide();
		}

		private void EnsureTooltipPresenters()
		{
			if (_slotTooltipText == null)
				return;

			if (_itemTooltipPresenter == null)
				_itemTooltipPresenter = new ItemSlotTooltipPresenter(_slotTooltipText, kSlotTooltipOffsetY);

			if (_skillTooltipPresenter == null)
				_skillTooltipPresenter = new SkillSlotTooltipPresenter(_slotTooltipText, kSlotTooltipOffsetY);
		}

		private bool IsInventoryUiActive()
		{
			GameObject rootObject = _rootObject != null ? _rootObject : gameObject;
			return rootObject != null && rootObject.activeSelf;
		}

		private bool CanShowSkillPanel()
		{
			return IsInventoryUiActive() && _boundSkillComponent != null;
		}

		private bool CanShowCraftingPanel()
		{
			return IsInventoryUiActive()
				&& _craftRootObject != null
				&& _boundInventory != null
				&& GameMaster.Instance != null
				&& GameMaster.Instance._craftRecipeData != null;
		}

		private void SetInventoryUiActive(bool active)
		{
			GameObject rootObject = _rootObject != null ? _rootObject : gameObject;
			if (rootObject != null)
				rootObject.SetActive(active);

			if (!active && _skillRootObject != null)
				_skillRootObject.SetActive(false);

			if (!active && _craftRootObject != null)
				_craftRootObject.SetActive(false);
		}

		private InventoryPopupItemSlotView FindItemSlotView(ItemTagFlags containerTag, int slotIndex)
		{
			for (int i = 0; i < _itemSlotViews.Count; i++)
			{
				InventoryPopupItemSlotView slotView = _itemSlotViews[i];
				if (slotView != null && slotView.ContainerTag == containerTag && slotView.SlotIndex == slotIndex)
					return slotView;
			}

			return null;
		}

		private CraftingPopupIngredientSlotView GetCraftIngredientSlotView(int ingredientIndex)
		{
			if (ingredientIndex < 0 || ingredientIndex >= _craftIngredientSlotViews.Count)
				return null;

			return _craftIngredientSlotViews[ingredientIndex];
		}

		private void RefreshHoveredItemFromSlot(ItemTagFlags containerTag, int slotIndex)
		{
			InventoryPopupItemSlotView targetSlotView = FindItemSlotView(containerTag, slotIndex);
			if (targetSlotView == null)
				return;

			HandleItemHoverEnter(containerTag, slotIndex, targetSlotView.RectTransform);
		}

		private bool IsPointerOverInventorySlot(PointerEventData eventData)
		{
			if (!TryRaycastUi(eventData))
				return false;

			for (int i = 0; i < _uiRaycastResults.Count; i++)
			{
				GameObject targetObject = _uiRaycastResults[i].gameObject;
				if (targetObject == null)
					continue;

				if (targetObject.GetComponentInParent<InventoryPopupItemSlotView>() != null)
					return true;
			}

			return false;
		}

		private bool IsPointerOverInventoryUi(PointerEventData eventData)
		{
			if (!TryRaycastUi(eventData))
				return false;

			for (int i = 0; i < _uiRaycastResults.Count; i++)
			{
				if (_uiRaycastResults[i].gameObject != null)
					return true;
			}

			return false;
		}

		private bool TryRaycastUi(PointerEventData eventData)
		{
			if (eventData == null || EventSystem.current == null)
				return false;

			_uiRaycastResults.Clear();
			EventSystem.current.RaycastAll(eventData, _uiRaycastResults);
			return _uiRaycastResults.Count > 0;
		}

		private void BindSkillComponent(SkillActorComponent skillComponent)
		{
			if (_boundSkillComponent == skillComponent)
				return;

			if (_boundSkillComponent != null)
				_boundSkillComponent.OnSkillLoadoutChanged -= HandleSkillLoadoutChanged;

			_boundSkillComponent = skillComponent;
			if (_boundSkillComponent != null)
				_boundSkillComponent.OnSkillLoadoutChanged += HandleSkillLoadoutChanged;
		}

		private void HandleSkillLoadoutChanged()
		{
			RefreshSkillPanel();
			RefreshSelectionVisuals();
		}

	}
}