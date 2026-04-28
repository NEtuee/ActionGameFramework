using System;
using System.Collections.Generic;
using UnityEngine;

namespace GameFramework
{
    public enum CraftRecipeResolutionState
    {
        None = 0,
        Unique,
        Ambiguous,
    }

    public readonly struct CraftRecipeResolutionResult
    {
        public readonly CraftRecipeResolutionState _state;
        public readonly CraftRecipe _recipe;
        public readonly int _matchedRecipeCount;

        public bool HasResolvedRecipe => _state == CraftRecipeResolutionState.Unique && _recipe != null;

        public CraftRecipeResolutionResult(CraftRecipeResolutionState state, CraftRecipe recipe, int matchedRecipeCount)
        {
            _state = state;
            _recipe = recipe;
            _matchedRecipeCount = matchedRecipeCount;
        }
    }

    [Serializable]
    public sealed class CraftIngredientRequirement
    {
#if UNITY_EDITOR
        [KeySelector(KeySelectorIds.ItemInfo)] public string[] _itemKeys = Array.Empty<string>();
        public string[] _requiredCategoryKeys = Array.Empty<string>();
#endif
        [HideInInspector] public uint[] _itemKeyHashes = Array.Empty<uint>();
        [HideInInspector] public uint[] _requiredCategoryHashes = Array.Empty<uint>();

        [Min(1)] public int _requiredCount = 1;
        public bool _optional = false;

        public bool HasExplicitItemKeys => _itemKeyHashes != null && _itemKeyHashes.Length > 0;
        public bool HasCategoryRequirement => _requiredCategoryHashes != null && _requiredCategoryHashes.Length > 0;

        public int GetSpecificityScore()
        {
            int score = 0;
            if (HasExplicitItemKeys)
                score += 100;

            if (HasCategoryRequirement)
                score += 10;

            score += Mathf.Max(1, _requiredCount);
            return score;
        }

        public bool MatchesItem(ItemInfo itemInfo)
        {
            if (itemInfo == null || itemInfo._keyHash == 0u)
                return false;

            if (HasExplicitItemKeys)
            {
                for (int i = 0; i < _itemKeyHashes.Length; i++)
                {
                    if (_itemKeyHashes[i] == itemInfo._keyHash)
                        return true;
                }
            }

            if (!HasCategoryRequirement)
                return !HasExplicitItemKeys;

            return itemInfo.MatchesCategoryFilter(_requiredCategoryHashes);
        }
    }

    [Serializable]
    public sealed class CraftRecipe
    {
        public string _key = "NewRecipe";
        [HideInInspector] public uint _keyHash = 0u;
        public int _priority = 0;

#if UNITY_EDITOR
        [KeySelector(KeySelectorIds.ItemInfo)] public string _resultItemKey = string.Empty;
#endif
        [HideInInspector] public uint _resultItemKeyHash = 0u;

        public CraftIngredientRequirement[] _ingredients = Array.Empty<CraftIngredientRequirement>();

        public bool MatchesResultItem(uint itemKeyHash)
        {
            return itemKeyHash != 0u && _resultItemKeyHash == itemKeyHash;
        }

        public int GetSpecificityScore()
        {
            int score = Mathf.Max(0, _priority) * 1000;
            if (_ingredients == null)
                return score;

            for (int i = 0; i < _ingredients.Length; i++)
            {
                CraftIngredientRequirement ingredient = _ingredients[i];
                if (ingredient != null)
                    score += ingredient.GetSpecificityScore();
            }

            return score;
        }

        public bool MatchesIngredientSelection(List<InventoryItemInstance> itemInstances)
        {
            if (_ingredients == null || _ingredients.Length == 0)
                return itemInstances == null || itemInstances.Count == 0;

            int itemCount = itemInstances != null ? itemInstances.Count : 0;
            bool[] assignedItems = itemCount > 0 ? new bool[itemCount] : Array.Empty<bool>();
            return TryMatchIngredientSelection(itemInstances, assignedItems, 0);
        }

        private bool TryMatchIngredientSelection(List<InventoryItemInstance> itemInstances, bool[] assignedItems, int ingredientIndex)
        {
            if (_ingredients == null || ingredientIndex >= _ingredients.Length)
                return AreAllItemsAssigned(itemInstances, assignedItems);

            CraftIngredientRequirement ingredient = _ingredients[ingredientIndex];
            if (ingredient == null)
                return TryMatchIngredientSelection(itemInstances, assignedItems, ingredientIndex + 1);

            List<int> candidateIndices = CollectCandidateIndices(itemInstances, assignedItems, ingredient);
            int minimumAssignments = ingredient._optional ? 0 : ingredient._requiredCount;
            int maximumAssignments = Mathf.Min(ingredient._requiredCount, candidateIndices.Count);
            for (int assignmentCount = maximumAssignments; assignmentCount >= minimumAssignments; assignmentCount--)
            {
                if (TryMatchIngredientCandidates(itemInstances, assignedItems, ingredientIndex, candidateIndices, 0, assignmentCount))
                    return true;
            }

            return false;
        }

        private bool TryMatchIngredientCandidates(List<InventoryItemInstance> itemInstances, bool[] assignedItems, int ingredientIndex, List<int> candidateIndices, int candidateStartIndex, int remainingAssignments)
        {
            if (remainingAssignments == 0)
                return TryMatchIngredientSelection(itemInstances, assignedItems, ingredientIndex + 1);

            if (candidateIndices == null || candidateIndices.Count - candidateStartIndex < remainingAssignments)
                return false;

            for (int i = candidateStartIndex; i <= candidateIndices.Count - remainingAssignments; i++)
            {
                int itemIndex = candidateIndices[i];
                assignedItems[itemIndex] = true;
                if (TryMatchIngredientCandidates(itemInstances, assignedItems, ingredientIndex, candidateIndices, i + 1, remainingAssignments - 1))
                    return true;

                assignedItems[itemIndex] = false;
            }

            return false;
        }

        private static List<int> CollectCandidateIndices(List<InventoryItemInstance> itemInstances, bool[] assignedItems, CraftIngredientRequirement ingredient)
        {
            List<int> candidateIndices = new List<int>();
            if (itemInstances == null || ingredient == null)
                return candidateIndices;

            for (int i = 0; i < itemInstances.Count; i++)
            {
                if (assignedItems != null && i < assignedItems.Length && assignedItems[i])
                    continue;

                InventoryItemInstance itemInstance = itemInstances[i];
                if (itemInstance == null || !itemInstance.IsValid || !ingredient.MatchesItem(itemInstance.ItemInfo))
                    continue;

                candidateIndices.Add(i);
            }

            return candidateIndices;
        }

        private static bool AreAllItemsAssigned(List<InventoryItemInstance> itemInstances, bool[] assignedItems)
        {
            if (itemInstances == null)
                return true;

            for (int i = 0; i < itemInstances.Count; i++)
            {
                InventoryItemInstance itemInstance = itemInstances[i];
                if (itemInstance == null || !itemInstance.IsValid)
                    continue;

                if (assignedItems == null || i >= assignedItems.Length || !assignedItems[i])
                    return false;
            }

            return true;
        }
    }

    [CreateAssetMenu(fileName = "CraftRecipeData", menuName = "Scriptable Objects/CraftRecipeData")]
    public class CraftRecipeData : ScriptableObject
    {
        public CraftRecipe[] _recipes = Array.Empty<CraftRecipe>();

        public CraftRecipeResolutionResult ResolveRecipe(List<InventoryItemInstance> itemInstances, uint resultItemKeyHash = 0u)
        {
            List<CraftRecipe> matches = new List<CraftRecipe>();

            if (_recipes != null)
            {
                for (int i = 0; i < _recipes.Length; i++)
                {
                    CraftRecipe recipe = _recipes[i];
                    if (recipe == null)
                        continue;

                    if (resultItemKeyHash != 0u && !recipe.MatchesResultItem(resultItemKeyHash))
                        continue;

                    if (!recipe.MatchesIngredientSelection(itemInstances))
                        continue;

                    matches.Add(recipe);
                }
            }

            matches.Sort(CompareRecipeSpecificity);
            if (matches.Count == 0)
                return new CraftRecipeResolutionResult(CraftRecipeResolutionState.None, null, 0);

            if (matches.Count == 1)
                return new CraftRecipeResolutionResult(CraftRecipeResolutionState.Unique, matches[0], 1);

            int bestScore = matches[0].GetSpecificityScore();
            int equallySpecificCount = 1;
            for (int i = 1; i < matches.Count; i++)
            {
                if (matches[i].GetSpecificityScore() != bestScore)
                    break;

                equallySpecificCount++;
            }

            if (equallySpecificCount > 1)
                return new CraftRecipeResolutionResult(CraftRecipeResolutionState.Ambiguous, null, equallySpecificCount);

            return new CraftRecipeResolutionResult(CraftRecipeResolutionState.Unique, matches[0], matches.Count);
        }

        private static int CompareRecipeSpecificity(CraftRecipe left, CraftRecipe right)
        {
            if (left == null && right == null)
                return 0;

            if (left == null)
                return 1;

            if (right == null)
                return -1;

            int rightScore = right.GetSpecificityScore();
            int leftScore = left.GetSpecificityScore();
            int scoreCompare = rightScore.CompareTo(leftScore);
            if (scoreCompare != 0)
                return scoreCompare;

            return string.Compare(left._key, right._key, StringComparison.Ordinal);
        }
#if UNITY_EDITOR
        private void OnValidate()
        {
            if (_recipes == null)
                return;

            for (int i = 0; i < _recipes.Length; i++)
            {
                CraftRecipe recipe = _recipes[i];
                if (recipe == null)
                    continue;

                recipe._keyHash = BuildHash(recipe._key);
                recipe._resultItemKeyHash = BuildHash(recipe._resultItemKey);

                if (recipe._ingredients == null)
                    continue;

                for (int j = 0; j < recipe._ingredients.Length; j++)
                    NormalizeIngredientRequirement(recipe._ingredients[j]);
            }
        }

        private static void NormalizeIngredientRequirement(CraftIngredientRequirement requirement)
        {
            if (requirement == null)
                return;

            requirement._requiredCount = Mathf.Max(1, requirement._requiredCount);
            requirement._itemKeyHashes = BuildHashes(requirement._itemKeys);
            requirement._requiredCategoryHashes = BuildHashes(requirement._requiredCategoryKeys);
        }

        private static uint[] BuildHashes(string[] values)
        {
            if (values == null || values.Length == 0)
                return Array.Empty<uint>();

            List<uint> hashes = new List<uint>(values.Length);
            for (int i = 0; i < values.Length; i++)
            {
                uint hash = BuildHash(values[i]);
                if (hash == 0u || hashes.Contains(hash))
                    continue;

                hashes.Add(hash);
            }

            return hashes.ToArray();
        }

        private static uint BuildHash(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return 0u;

            if (!uint.TryParse(value, out uint hash))
                hash = MathEx.ComputeHash(value);

            return hash;
        }
#endif
    }
}