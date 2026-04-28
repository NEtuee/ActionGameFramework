using System;
using System.Collections.Generic;

namespace GameFramework
{
    public enum CraftValidationError
    {
        None = 0,
        MissingRecipe,
        NoMatchingRecipe,
        AmbiguousRecipe,
        MissingResultItem,
        MissingRequiredIngredient,
        InvalidIngredient,
        DuplicateIngredientInstance,
        IngredientNotInInventory,
        ResultInventoryFull,
        CommitFailed,
    }

    public sealed class CraftValidationResult
    {
        public static readonly CraftValidationResult Success = new CraftValidationResult(CraftValidationError.None);

        public readonly CraftValidationError _error;
        public readonly int _ingredientIndex;
        public readonly uint _itemInstanceId;

        public bool IsValid => _error == CraftValidationError.None;

        public CraftValidationResult(CraftValidationError error, int ingredientIndex = -1, uint itemInstanceId = 0u)
        {
            _error = error;
            _ingredientIndex = ingredientIndex;
            _itemInstanceId = itemInstanceId;
        }
    }

    [Serializable]
    public sealed class CraftingSessionIngredientBuffer
    {
        public readonly List<InventoryItemInstance> _itemInstances = new List<InventoryItemInstance>();

        public int Count => _itemInstances.Count;
    }

    [Serializable]
    public sealed class CraftingSession
    {
        private readonly List<InventoryItemInstance> _inputItemInstances = new List<InventoryItemInstance>();
        private readonly List<CraftingSessionIngredientBuffer> _ingredientBuffers = new List<CraftingSessionIngredientBuffer>();
        private readonly List<InventoryItemInstance> _recipeResolutionItemInstances = new List<InventoryItemInstance>();
        private readonly List<InventoryItemInstance> _ingredientItemInstances = new List<InventoryItemInstance>();
        private readonly List<InventoryItemInstance> _removedIngredientItemInstances = new List<InventoryItemInstance>();
        private readonly List<uint> _ingredientItemKeyHashes = new List<uint>();
        private readonly List<string> _mergedSkillNames = new List<string>();
        private readonly HashSet<string> _mergedSkillNameSet = new HashSet<string>(StringComparer.Ordinal);
        private readonly HashSet<uint> _validationSeenInstanceIds = new HashSet<uint>();

        private CraftRecipe _recipe = null;
        private CraftRecipeResolutionState _recipeResolutionState = CraftRecipeResolutionState.None;
        private int _matchedRecipeCount = 0;
        private InventoryItemInstance _previewResultItemInstance = null;
        private InventoryItemInstance _lastCraftedResultItemInstance = null;
        private int _assignedInputItemCount = 0;

        public CraftRecipe Recipe => _recipe;
        public CraftRecipeResolutionState RecipeResolutionState => _recipeResolutionState;
        public int MatchedRecipeCount => _matchedRecipeCount;
        public InventoryItemInstance PreviewResultItemInstance => _previewResultItemInstance;
        public InventoryItemInstance LastCraftedResultItemInstance => _lastCraftedResultItemInstance;
        public bool HasAnyInputItems => _assignedInputItemCount > 0;

        public void ConfigureInputSlotCount(int slotCount)
        {
            slotCount = Math.Max(0, slotCount);
            bool changed = false;

            if (_inputItemInstances.Count > slotCount)
            {
                for (int i = slotCount; i < _inputItemInstances.Count; i++)
                {
                    InventoryItemInstance itemInstance = _inputItemInstances[i];
                    if (itemInstance != null && itemInstance.IsValid)
                        _assignedInputItemCount = Math.Max(0, _assignedInputItemCount - 1);
                }

                _inputItemInstances.RemoveRange(slotCount, _inputItemInstances.Count - slotCount);
                changed = true;
            }

            while (_inputItemInstances.Count < slotCount)
            {
                _inputItemInstances.Add(null);
                changed = true;
            }

            if (changed)
                RebuildResolvedRecipe();
        }

        public InventoryItemInstance GetInputItem(int slotIndex)
        {
            return slotIndex >= 0 && slotIndex < _inputItemInstances.Count ? _inputItemInstances[slotIndex] : null;
        }

        public bool TrySetInputItem(int slotIndex, InventoryItemInstance itemInstance)
        {
            if (slotIndex < 0 || slotIndex >= _inputItemInstances.Count || itemInstance == null || !itemInstance.IsValid)
                return false;

            InventoryItemInstance currentItemInstance = _inputItemInstances[slotIndex];
            if (currentItemInstance != null && currentItemInstance._instanceId == itemInstance._instanceId)
                return true;

            for (int i = 0; i < _inputItemInstances.Count; i++)
            {
                if (i == slotIndex)
                    continue;

                InventoryItemInstance assignedItemInstance = _inputItemInstances[i];
                if (assignedItemInstance != null && assignedItemInstance._instanceId == itemInstance._instanceId)
                    return false;
            }

            if (currentItemInstance == null || !currentItemInstance.IsValid)
                _assignedInputItemCount++;

            _inputItemInstances[slotIndex] = itemInstance;
            RebuildResolvedRecipe();
            return true;
        }

        public void ClearInputItem(int slotIndex)
        {
            if (slotIndex < 0 || slotIndex >= _inputItemInstances.Count || _inputItemInstances[slotIndex] == null)
                return;

            if (_inputItemInstances[slotIndex].IsValid)
                _assignedInputItemCount = Math.Max(0, _assignedInputItemCount - 1);

            _inputItemInstances[slotIndex] = null;
            RebuildResolvedRecipe();
        }

        public void Reset()
        {
            ClearInputSlotsOnly();
            ClearIngredientBuffersOnly();
            ResetResolvedState(true);
        }

        public bool IsInputItemAssigned(uint itemInstanceId, int ignoreSlotIndex = -1)
        {
            if (itemInstanceId == 0u)
                return false;

            for (int i = 0; i < _inputItemInstances.Count; i++)
            {
                if (i == ignoreSlotIndex)
                    continue;

                InventoryItemInstance itemInstance = _inputItemInstances[i];
                if (itemInstance != null && itemInstance._instanceId == itemInstanceId)
                    return true;
            }

            return false;
        }

        public CraftValidationResult Validate(InventoryActorComponent inventoryComponent)
        {
            if (_recipeResolutionState == CraftRecipeResolutionState.Ambiguous)
                return new CraftValidationResult(CraftValidationError.AmbiguousRecipe);

            if (_recipe == null)
                return new CraftValidationResult(HasAnyInputItems ? CraftValidationError.NoMatchingRecipe : CraftValidationError.MissingRecipe);

            ItemInfo resultItemInfo = ResolveResultItemInfo();
            if (resultItemInfo == null)
                return new CraftValidationResult(CraftValidationError.MissingResultItem);

            _validationSeenInstanceIds.Clear();
            for (int i = 0; i < _ingredientBuffers.Count; i++)
            {
                CraftIngredientRequirement requirement = _recipe != null && _recipe._ingredients != null && i >= 0 && i < _recipe._ingredients.Length
                    ? _recipe._ingredients[i]
                    : null;
                CraftingSessionIngredientBuffer buffer = _ingredientBuffers[i];
                if (requirement == null || buffer == null)
                    continue;

                if (!requirement._optional && buffer.Count < requirement._requiredCount)
                    return new CraftValidationResult(CraftValidationError.MissingRequiredIngredient, i);

                for (int j = 0; j < buffer._itemInstances.Count; j++)
                {
                    InventoryItemInstance itemInstance = buffer._itemInstances[j];
                    if (itemInstance == null || !itemInstance.IsValid || !requirement.MatchesItem(itemInstance.ItemInfo))
                        return new CraftValidationResult(CraftValidationError.InvalidIngredient, i, itemInstance != null ? itemInstance._instanceId : 0u);

                    if (!_validationSeenInstanceIds.Add(itemInstance._instanceId))
                        return new CraftValidationResult(CraftValidationError.DuplicateIngredientInstance, i, itemInstance._instanceId);

                    if (inventoryComponent != null && !inventoryComponent.HasItemInstance(itemInstance._instanceId))
                        return new CraftValidationResult(CraftValidationError.IngredientNotInInventory, i, itemInstance._instanceId);
                }
            }

            InventoryItemInstance previewResultItemInstance = BuildPreviewResultItemInstance();
            if (previewResultItemInstance == null)
                return new CraftValidationResult(CraftValidationError.MissingResultItem);

            if (inventoryComponent != null && !inventoryComponent.CanAddItemInstance(previewResultItemInstance))
                return new CraftValidationResult(CraftValidationError.ResultInventoryFull);

            return CraftValidationResult.Success;
        }

        public CraftValidationResult Commit(InventoryActorComponent inventoryComponent, out InventoryItemInstance craftedItemInstance)
        {
            craftedItemInstance = null;
            if (inventoryComponent == null)
                return new CraftValidationResult(CraftValidationError.CommitFailed);

            CraftValidationResult validationResult = Validate(inventoryComponent);
            if (!validationResult.IsValid)
                return validationResult;

            if (!TryPrepareResolvedCraftData(true, out ItemInfo resultItemInfo))
                return new CraftValidationResult(CraftValidationError.MissingResultItem);

            craftedItemInstance = InventoryActorComponent.CreateItemInstance(resultItemInfo, _mergedSkillNames, _recipe != null ? _recipe._keyHash : 0u, _ingredientItemKeyHashes);
            if (craftedItemInstance == null)
                return new CraftValidationResult(CraftValidationError.CommitFailed);

            _removedIngredientItemInstances.Clear();
            if (!inventoryComponent.TryConsumeItemInstances(_ingredientItemInstances, _removedIngredientItemInstances))
                return new CraftValidationResult(CraftValidationError.CommitFailed);

            if (!inventoryComponent.AddItemInstance(craftedItemInstance))
            {
                for (int i = 0; i < _removedIngredientItemInstances.Count; i++)
                    inventoryComponent.AddItemInstance(_removedIngredientItemInstances[i]);

                craftedItemInstance = null;
                _removedIngredientItemInstances.Clear();
                return new CraftValidationResult(CraftValidationError.CommitFailed);
            }

            _lastCraftedResultItemInstance = craftedItemInstance;
            ClearInputSlotsOnly();
            ClearIngredientBuffersOnly();
            ResetResolvedState(false);
            _previewResultItemInstance = craftedItemInstance;
            _removedIngredientItemInstances.Clear();
            return CraftValidationResult.Success;
        }

        public InventoryItemInstance BuildPreviewResultItemInstance()
        {
            if (_previewResultItemInstance != null)
                return _previewResultItemInstance;

            if (!TryPrepareResolvedCraftData(false, out ItemInfo resultItemInfo))
                return null;

            _previewResultItemInstance = InventoryActorComponent.CreatePreviewItemInstance(resultItemInfo, _mergedSkillNames, _recipe != null ? _recipe._keyHash : 0u, _ingredientItemKeyHashes);
            return _previewResultItemInstance;
        }

        private ItemInfo ResolveResultItemInfo()
        {
            if (_recipe == null || _recipe._resultItemKeyHash == 0u)
                return null;

            GameMaster master = GameMaster.InstanceOrNull;
            return master != null && master._itemInfoData != null ? master._itemInfoData.FindItemInfo(_recipe._resultItemKeyHash) : null;
        }

        private void AppendSkillNames(InventoryItemInstance itemInstance)
        {
            if (itemInstance == null || itemInstance.SkillNames == null)
                return;

            for (int i = 0; i < itemInstance.SkillNames.Count; i++)
            {
                string skillName = itemInstance.SkillNames[i];
                if (string.IsNullOrWhiteSpace(skillName) || !_mergedSkillNameSet.Add(skillName))
                    continue;

                _mergedSkillNames.Add(skillName);
            }
        }

        private void ClearIngredientBuffersOnly()
        {
            for (int i = 0; i < _ingredientBuffers.Count; i++)
            {
                CraftingSessionIngredientBuffer buffer = _ingredientBuffers[i];
                if (buffer != null)
                    buffer._itemInstances.Clear();
            }

            _ingredientBuffers.Clear();
        }

        private void ClearInputSlotsOnly()
        {
            for (int i = 0; i < _inputItemInstances.Count; i++)
                _inputItemInstances[i] = null;

            _assignedInputItemCount = 0;
        }

        private void RebuildResolvedRecipe()
        {
            ResetResolvedState(true);

            _recipeResolutionItemInstances.Clear();
            for (int i = 0; i < _inputItemInstances.Count; i++)
            {
                InventoryItemInstance itemInstance = _inputItemInstances[i];
                if (itemInstance != null && itemInstance.IsValid)
                    _recipeResolutionItemInstances.Add(itemInstance);
            }

            ClearIngredientBuffersOnly();

            if (_recipeResolutionItemInstances.Count == 0)
                return;

            GameMaster master = GameMaster.InstanceOrNull;
            CraftRecipeData recipeData = master != null ? master._craftRecipeData : null;
            if (recipeData == null)
                return;

            CraftRecipeResolutionResult resolutionResult = recipeData.ResolveRecipe(_recipeResolutionItemInstances);
            _recipeResolutionState = resolutionResult._state;
            _matchedRecipeCount = resolutionResult._matchedRecipeCount;
            if (!resolutionResult.HasResolvedRecipe)
                return;

            _recipe = resolutionResult._recipe;
            RebuildIngredientBuffers(_recipeResolutionItemInstances);
        }

        private void RebuildIngredientBuffers(List<InventoryItemInstance> inputItemInstances)
        {
            if (_recipe == null)
                return;

            int ingredientCount = _recipe._ingredients != null ? _recipe._ingredients.Length : 0;
            for (int i = 0; i < ingredientCount; i++)
                _ingredientBuffers.Add(new CraftingSessionIngredientBuffer());

            if (ingredientCount == 0 || inputItemInstances == null || inputItemInstances.Count == 0)
                return;

            bool[] assignedItems = new bool[inputItemInstances.Count];
            TryAssignIngredientBuffers(inputItemInstances, assignedItems, 0);
        }

        private bool TryPrepareResolvedCraftData(bool includeIngredientInstances, out ItemInfo resultItemInfo)
        {
            resultItemInfo = ResolveResultItemInfo();
            if (resultItemInfo == null)
                return false;

            _mergedSkillNames.Clear();
            _mergedSkillNameSet.Clear();
            _ingredientItemKeyHashes.Clear();

            if (includeIngredientInstances)
                _ingredientItemInstances.Clear();

            for (int i = 0; i < _ingredientBuffers.Count; i++)
            {
                CraftingSessionIngredientBuffer buffer = _ingredientBuffers[i];
                if (buffer == null)
                    continue;

                for (int j = 0; j < buffer._itemInstances.Count; j++)
                {
                    InventoryItemInstance itemInstance = buffer._itemInstances[j];
                    if (itemInstance == null || !itemInstance.IsValid)
                        continue;

                    if (includeIngredientInstances)
                        _ingredientItemInstances.Add(itemInstance);

                    _ingredientItemKeyHashes.Add(itemInstance.ItemKeyHash);
                    AppendSkillNames(itemInstance);
                }
            }

            return true;
        }

        private void ResetResolvedState(bool clearLastCraftedResult)
        {
            _recipe = null;
            _recipeResolutionState = CraftRecipeResolutionState.None;
            _matchedRecipeCount = 0;
            _previewResultItemInstance = null;

            if (clearLastCraftedResult)
                _lastCraftedResultItemInstance = null;
        }

        private bool TryAssignIngredientBuffers(List<InventoryItemInstance> inputItemInstances, bool[] assignedItems, int ingredientIndex)
        {
            if (_recipe == null || _recipe._ingredients == null || ingredientIndex >= _recipe._ingredients.Length)
                return AreAllInputItemsAssigned(inputItemInstances, assignedItems);

            CraftIngredientRequirement requirement = _recipe._ingredients[ingredientIndex];
            CraftingSessionIngredientBuffer buffer = ingredientIndex >= 0 && ingredientIndex < _ingredientBuffers.Count ? _ingredientBuffers[ingredientIndex] : null;
            if (buffer != null)
                buffer._itemInstances.Clear();

            if (requirement == null)
                return TryAssignIngredientBuffers(inputItemInstances, assignedItems, ingredientIndex + 1);

            List<int> candidateIndices = CollectCandidateItemIndices(inputItemInstances, assignedItems, requirement);
            int minimumAssignments = requirement._optional ? 0 : requirement._requiredCount;
            int maximumAssignments = Math.Min(requirement._requiredCount, candidateIndices.Count);
            for (int assignmentCount = maximumAssignments; assignmentCount >= minimumAssignments; assignmentCount--)
            {
                if (TryAssignIngredientCandidates(inputItemInstances, assignedItems, ingredientIndex, buffer, candidateIndices, 0, assignmentCount))
                    return true;
            }

            if (buffer != null)
                buffer._itemInstances.Clear();

            return false;
        }

        private bool TryAssignIngredientCandidates(List<InventoryItemInstance> inputItemInstances, bool[] assignedItems, int ingredientIndex, CraftingSessionIngredientBuffer buffer, List<int> candidateIndices, int candidateStartIndex, int remainingAssignments)
        {
            if (remainingAssignments == 0)
                return TryAssignIngredientBuffers(inputItemInstances, assignedItems, ingredientIndex + 1);

            if (candidateIndices == null || candidateIndices.Count - candidateStartIndex < remainingAssignments)
                return false;

            for (int i = candidateStartIndex; i <= candidateIndices.Count - remainingAssignments; i++)
            {
                int itemIndex = candidateIndices[i];
                InventoryItemInstance itemInstance = inputItemInstances[itemIndex];
                if (itemInstance == null || !itemInstance.IsValid)
                    continue;

                assignedItems[itemIndex] = true;
                if (buffer != null)
                    buffer._itemInstances.Add(itemInstance);

                if (TryAssignIngredientCandidates(inputItemInstances, assignedItems, ingredientIndex, buffer, candidateIndices, i + 1, remainingAssignments - 1))
                    return true;

                if (buffer != null)
                    buffer._itemInstances.RemoveAt(buffer._itemInstances.Count - 1);

                assignedItems[itemIndex] = false;
            }

            return false;
        }

        private static List<int> CollectCandidateItemIndices(List<InventoryItemInstance> inputItemInstances, bool[] assignedItems, CraftIngredientRequirement requirement)
        {
            List<int> candidateIndices = new List<int>();
            if (inputItemInstances == null || requirement == null)
                return candidateIndices;

            for (int i = 0; i < inputItemInstances.Count; i++)
            {
                if (assignedItems != null && i < assignedItems.Length && assignedItems[i])
                    continue;

                InventoryItemInstance itemInstance = inputItemInstances[i];
                if (itemInstance == null || !itemInstance.IsValid || !requirement.MatchesItem(itemInstance.ItemInfo))
                    continue;

                candidateIndices.Add(i);
            }

            return candidateIndices;
        }

        private static bool AreAllInputItemsAssigned(List<InventoryItemInstance> inputItemInstances, bool[] assignedItems)
        {
            if (inputItemInstances == null)
                return true;

            for (int i = 0; i < inputItemInstances.Count; i++)
            {
                InventoryItemInstance itemInstance = inputItemInstances[i];
                if (itemInstance == null || !itemInstance.IsValid)
                    continue;

                if (assignedItems == null || i >= assignedItems.Length || !assignedItems[i])
                    return false;
            }

            return true;
        }
    }
}