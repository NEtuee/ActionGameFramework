using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace GameFramework
{
    internal readonly struct SearchableKeySelectorItem
    {
        public readonly string _key;
        public readonly string _label;
        public readonly string _description;

        public SearchableKeySelectorItem(string key, string label, string description)
        {
            _key = key ?? string.Empty;
            _label = string.IsNullOrWhiteSpace(label) ? _key : label;
            _description = description ?? string.Empty;
        }
    }

    internal interface IKeySelectorProvider
    {
        List<SearchableKeySelectorItem> BuildItems(SerializedProperty property);
    }

    internal static class KeySelectorProviderRegistry
    {
        private static bool _isInitialized;
        private static readonly Dictionary<string, IKeySelectorProvider> _providers = new Dictionary<string, IKeySelectorProvider>(StringComparer.Ordinal);

        public static void Register(string selectorId, IKeySelectorProvider provider)
        {
            if (string.IsNullOrWhiteSpace(selectorId) || provider == null)
                return;

            _providers[selectorId] = provider;
        }

        public static bool TryBuildItems(string selectorId, SerializedProperty property, out List<SearchableKeySelectorItem> items)
        {
            EnsureInitialized();
            if (_providers.TryGetValue(selectorId, out IKeySelectorProvider provider))
            {
                items = provider.BuildItems(property) ?? new List<SearchableKeySelectorItem>();
                return true;
            }

            items = null;
            return false;
        }

        private static void EnsureInitialized()
        {
            if (_isInitialized)
                return;

            _isInitialized = true;

            Register(KeySelectorIds.CharacterInfo, new SerializedArrayKeySelectorProvider(typeof(CharacterInfoData), "_characterInfos", "_name", "_name"));
            Register(KeySelectorIds.ItemInfo, new SerializedArrayKeySelectorProvider(typeof(ItemInfoData), "_itemInfos", "_key", "_key"));
            Register(KeySelectorIds.ItemSlot, new SerializedArrayKeySelectorProvider(typeof(ItemSlotData), "_slotInfos", "_name", "_name"));
            Register(KeySelectorIds.ItemDropTable, new SerializedArrayKeySelectorProvider(typeof(ItemDropTableData), "_dropTables", "_key", "_key"));
            Register(KeySelectorIds.SkillInfo, new SerializedArrayKeySelectorProvider(typeof(SkillInfoData), "_skills", "_name", "_name"));
            Register(KeySelectorIds.AllyInfo, new SerializedArrayKeySelectorProvider(typeof(AllyInfoData), "_allyInfo", "_name", "_name"));
            Register(KeySelectorIds.PhysicsMaterial, new SerializedArrayKeySelectorProvider(typeof(PhysicsMaterialData), "_materials", "_key", "_key"));
            Register(KeySelectorIds.EquipmentSlotProfile, new SerializedArrayKeySelectorProvider(typeof(EquipmentSlotProfileData), "_profiles", "_key", "_key"));
            Register(KeySelectorIds.EffectInfo, new SerializedArrayKeySelectorProvider(typeof(EffectInfoData), "_effectInfos", "_key", "_key"));
            Register(KeySelectorIds.GimmickPrefab, new GimmickPrefabKeySelectorProvider());
            Register(KeySelectorIds.NarrativeBinding, new NarrativeBindingKeySelectorProvider());
        }
    }

    internal sealed class NarrativeBindingKeySelectorProvider : IKeySelectorProvider
    {
        public List<SearchableKeySelectorItem> BuildItems(SerializedProperty property)
        {
            List<SearchableKeySelectorItem> items = new List<SearchableKeySelectorItem>();
            NarrativeAsset narrativeAsset = property?.serializedObject?.targetObject as NarrativeAsset;
            if (narrativeAsset == null)
                return items;

            items.Add(new SearchableKeySelectorItem(SequenceBindingKeys.kPlayer, "Player", "Built-in"));

            if (narrativeAsset.TryGetOwnerCharacterSpawns(out CharacterSpawnEntry[] characterSpawns) == false)
                return items;

            HashSet<string> seenSpawnIds = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < characterSpawns.Length; i++)
            {
                CharacterSpawnEntry spawnEntry = characterSpawns[i];
                if (spawnEntry == null)
                    continue;

                spawnEntry.EnsureSpawnId();
                if (string.IsNullOrWhiteSpace(spawnEntry._spawnId) || seenSpawnIds.Add(spawnEntry._spawnId) == false)
                    continue;

                string label = NarrativeBindingUtility.BuildCharacterSpawnLabel(spawnEntry);
                string description = narrativeAsset._ownerType.ToString();
                items.Add(new SearchableKeySelectorItem(spawnEntry._spawnId, label, description));
            }

            items.Sort((left, right) => string.Compare(left._label, right._label, StringComparison.OrdinalIgnoreCase));
            return items;
        }
    }

    internal sealed class SerializedArrayKeySelectorProvider : IKeySelectorProvider
    {
        private readonly Type _assetType;
        private readonly string _arrayPropertyName;
        private readonly string _keyPropertyName;
        private readonly string _labelPropertyName;

        public SerializedArrayKeySelectorProvider(Type assetType, string arrayPropertyName, string keyPropertyName, string labelPropertyName)
        {
            _assetType = assetType;
            _arrayPropertyName = arrayPropertyName;
            _keyPropertyName = keyPropertyName;
            _labelPropertyName = labelPropertyName;
        }

        public List<SearchableKeySelectorItem> BuildItems(SerializedProperty property)
        {
            List<SearchableKeySelectorItem> items = new List<SearchableKeySelectorItem>();
            HashSet<string> seenKeys = new HashSet<string>(StringComparer.Ordinal);

            string[] assetGuids = AssetDatabase.FindAssets($"t:{_assetType.Name}");
            for (int assetIndex = 0; assetIndex < assetGuids.Length; assetIndex++)
            {
                string assetPath = AssetDatabase.GUIDToAssetPath(assetGuids[assetIndex]);
                UnityEngine.Object asset = AssetDatabase.LoadAssetAtPath(assetPath, _assetType);
                if (asset == null)
                    continue;

                SerializedObject serializedObject = new SerializedObject(asset);
                SerializedProperty arrayProperty = serializedObject.FindProperty(_arrayPropertyName);
                if (arrayProperty == null || arrayProperty.isArray == false)
                    continue;

                for (int i = 0; i < arrayProperty.arraySize; i++)
                {
                    SerializedProperty elementProperty = arrayProperty.GetArrayElementAtIndex(i);
                    SerializedProperty keyProperty = elementProperty.FindPropertyRelative(_keyPropertyName);
                    if (keyProperty == null)
                        continue;

                    string key = keyProperty.stringValue;
                    if (string.IsNullOrWhiteSpace(key) || !seenKeys.Add(key))
                        continue;

                    string label = key;
                    if (string.IsNullOrWhiteSpace(_labelPropertyName) == false)
                    {
                        SerializedProperty labelProperty = elementProperty.FindPropertyRelative(_labelPropertyName);
                        if (labelProperty != null && string.IsNullOrWhiteSpace(labelProperty.stringValue) == false)
                            label = labelProperty.stringValue;
                    }

                    items.Add(new SearchableKeySelectorItem(key, label, asset.name));
                }
            }

            items.Sort(CompareItems);
            return items;
        }

        private static int CompareItems(SearchableKeySelectorItem left, SearchableKeySelectorItem right)
        {
            return string.Compare(left._label, right._label, StringComparison.OrdinalIgnoreCase);
        }
    }

    internal sealed class GimmickPrefabKeySelectorProvider : IKeySelectorProvider
    {
        public List<SearchableKeySelectorItem> BuildItems(SerializedProperty property)
        {
            List<SearchableKeySelectorItem> items = new List<SearchableKeySelectorItem>();
            HashSet<string> seenKeys = new HashSet<string>(StringComparer.Ordinal);

            string[] assetGuids = AssetDatabase.FindAssets($"t:{nameof(GimmickPrefabData)}");
            for (int assetIndex = 0; assetIndex < assetGuids.Length; assetIndex++)
            {
                string assetPath = AssetDatabase.GUIDToAssetPath(assetGuids[assetIndex]);
                GimmickPrefabData asset = AssetDatabase.LoadAssetAtPath<GimmickPrefabData>(assetPath);
                if (asset == null)
                    continue;

                SerializedObject serializedObject = new SerializedObject(asset);
                SerializedProperty entriesProperty = serializedObject.FindProperty("_entries");
                if (entriesProperty == null || entriesProperty.isArray == false)
                    continue;

                for (int i = 0; i < entriesProperty.arraySize; i++)
                {
                    SerializedProperty entryProperty = entriesProperty.GetArrayElementAtIndex(i);
                    SerializedProperty prefabProperty = entryProperty.FindPropertyRelative("_prefab");
                    UnityEngine.Object prefabObject = prefabProperty != null ? prefabProperty.objectReferenceValue : null;
                    if (prefabObject == null)
                        continue;

                    SerializedObject prefabSerializedObject = new SerializedObject(prefabObject);
                    SerializedProperty keyProperty = prefabSerializedObject.FindProperty("_gimmickActorKeyString");
                    string key = keyProperty != null ? keyProperty.stringValue : string.Empty;
                    if (string.IsNullOrWhiteSpace(key) || !seenKeys.Add(key))
                        continue;

                    items.Add(new SearchableKeySelectorItem(key, prefabObject.name, asset.name));
                }
            }

            items.Sort((left, right) => string.Compare(left._label, right._label, StringComparison.OrdinalIgnoreCase));
            return items;
        }
    }

    internal sealed class SearchableKeySelectorPopup : PopupWindowContent
    {
        private const float kRowHeight = 36f;
        private const float kHeaderHeight = 26f;

        private readonly List<SearchableKeySelectorItem> _items;
        private readonly string _currentKey;
        private readonly Action<string> _onSelected;
        private Vector2 _scrollPosition;
        private string _searchText = string.Empty;

        public SearchableKeySelectorPopup(List<SearchableKeySelectorItem> items, string currentKey, Action<string> onSelected)
        {
            _items = items ?? new List<SearchableKeySelectorItem>();
            _currentKey = currentKey ?? string.Empty;
            _onSelected = onSelected;
        }

        public override Vector2 GetWindowSize()
        {
            return new Vector2(420f, 360f);
        }

        public override void OnGUI(Rect rect)
        {
            DrawToolbar();
            DrawList();
        }

        private void DrawToolbar()
        {
            Rect toolbarRect = GUILayoutUtility.GetRect(10f, kHeaderHeight, GUILayout.ExpandWidth(true));
            Rect searchRect = new Rect(toolbarRect.x + 5, toolbarRect.y + 5, toolbarRect.width - 65f, toolbarRect.height);
            Rect clearRect = new Rect(toolbarRect.xMax - 56f, toolbarRect.y + 5, 56f, toolbarRect.height);

            _searchText = EditorGUI.TextField(searchRect, _searchText, EditorStyles.toolbarSearchField);
            if (GUI.Button(clearRect, "Clear", EditorStyles.toolbarButton))
            {
                Select(string.Empty);
            }
        }

        private void DrawList()
        {
            List<SearchableKeySelectorItem> filteredItems = GetFilteredItems();

            _scrollPosition = EditorGUILayout.BeginScrollView(_scrollPosition);
            if (filteredItems.Count == 0)
            {
                GUILayout.Space(8f);
                EditorGUILayout.LabelField("No matching entries", EditorStyles.centeredGreyMiniLabel);
            }
            else
            {
                for (int i = 0; i < filteredItems.Count; i++)
                {
                    DrawItem(filteredItems[i]);
                }
            }

            EditorGUILayout.EndScrollView();
        }

        private void DrawItem(SearchableKeySelectorItem item)
        {
            Rect rowRect = GUILayoutUtility.GetRect(10f, kRowHeight, GUILayout.ExpandWidth(true));
            bool isCurrent = string.Equals(item._key, _currentKey, StringComparison.Ordinal);

            if (Event.current.type == EventType.Repaint)
            {
                GUIStyle backgroundStyle = isCurrent ? "SelectionRect" : "CN EntryBackEven";
                backgroundStyle.Draw(rowRect, false, false, isCurrent, false);
            }

            if (GUI.Button(rowRect, GUIContent.none, GUIStyle.none))
            {
                Select(item._key);
            }

            Rect labelRect = new Rect(rowRect.x + 8f, rowRect.y + 3f, rowRect.width - 16f, 16f);
            Rect descRect = new Rect(rowRect.x + 8f, rowRect.y + 18f, rowRect.width - 16f, 14f);

            EditorGUI.LabelField(labelRect, item._label, EditorStyles.boldLabel);
            string description = string.IsNullOrWhiteSpace(item._description) ? item._key : $"{item._key}  |  {item._description}";
            EditorGUI.LabelField(descRect, description, EditorStyles.miniLabel);
        }

        private List<SearchableKeySelectorItem> GetFilteredItems()
        {
            if (string.IsNullOrWhiteSpace(_searchText))
                return _items;

            List<SearchableKeySelectorItem> filteredItems = new List<SearchableKeySelectorItem>();
            for (int i = 0; i < _items.Count; i++)
            {
                SearchableKeySelectorItem item = _items[i];
                if (ContainsIgnoreCase(item._label, _searchText)
                    || ContainsIgnoreCase(item._key, _searchText)
                    || ContainsIgnoreCase(item._description, _searchText))
                {
                    filteredItems.Add(item);
                }
            }

            return filteredItems;
        }

        private static bool ContainsIgnoreCase(string text, string searchText)
        {
            if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(searchText))
                return false;

            return text.IndexOf(searchText, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private void Select(string key)
        {
            _onSelected?.Invoke(key ?? string.Empty);
            editorWindow?.Close();
        }
    }

    [CustomPropertyDrawer(typeof(KeySelectorAttribute))]
    public sealed class KeySelectorPropertyDrawer : PropertyDrawer
    {
        private const float kButtonWidth = 48f;
        private const float kSpacing = 4f;

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            if (IsStringArrayProperty(property))
            {
                DrawStringArraySelector(position, property, label, (KeySelectorAttribute)attribute);
                return;
            }

            if (property.propertyType != SerializedPropertyType.String)
            {
                EditorGUI.LabelField(position, label.text, "KeySelector supports string fields only");
                return;
            }

            KeySelectorAttribute keySelectorAttribute = (KeySelectorAttribute)attribute;
            Rect fieldRect = new Rect(position.x, position.y, position.width - kButtonWidth - kSpacing, position.height);
            Rect buttonRect = new Rect(fieldRect.xMax + kSpacing, position.y, kButtonWidth, position.height);

            EditorGUI.BeginProperty(position, label, property);

            if (keySelectorAttribute._allowManualInput)
            {
                EditorGUI.PropertyField(fieldRect, property, label);
            }
            else
            {
                using (new EditorGUI.DisabledScope(true))
                    EditorGUI.TextField(fieldRect, label, property.stringValue);
            }

            if (GUI.Button(buttonRect, "Pick", EditorStyles.miniButton))
            {
                OpenSelector(buttonRect, property, keySelectorAttribute);
            }

            EditorGUI.EndProperty();
        }

        public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
        {
            if (IsStringArrayProperty(property))
                return EditorGUI.GetPropertyHeight(property, label, true);

            return EditorGUI.GetPropertyHeight(property, label, true);
        }

        private static bool IsStringArrayProperty(SerializedProperty property)
        {
            return property != null
                && property.isArray
                && property.propertyType != SerializedPropertyType.String;
        }

        private static void DrawStringArraySelector(Rect position, SerializedProperty property, GUIContent label, KeySelectorAttribute keySelectorAttribute)
        {
            EditorGUI.BeginProperty(position, label, property);
            Rect foldoutRect = new Rect(position.x, position.y, position.width, EditorGUIUtility.singleLineHeight);
            property.isExpanded = EditorGUI.Foldout(foldoutRect, property.isExpanded, label, true);

            if (property.isExpanded)
            {
                EditorGUI.indentLevel++;
                Rect sizeRect = new Rect(position.x, position.y + EditorGUIUtility.singleLineHeight + EditorGUIUtility.standardVerticalSpacing, position.width, EditorGUIUtility.singleLineHeight);
                EditorGUI.PropertyField(sizeRect, property.FindPropertyRelative("Array.size"));

                float currentY = sizeRect.yMax + EditorGUIUtility.standardVerticalSpacing;
                for (int i = 0; i < property.arraySize; i++)
                {
                    SerializedProperty elementProperty = property.GetArrayElementAtIndex(i);
                    Rect elementRect = new Rect(position.x, currentY, position.width, EditorGUIUtility.singleLineHeight);
                    DrawStringElementSelector(elementRect, elementProperty, new GUIContent($"Element {i}"), keySelectorAttribute);
                    currentY += EditorGUIUtility.singleLineHeight + EditorGUIUtility.standardVerticalSpacing;
                }
                EditorGUI.indentLevel--;
            }

            EditorGUI.EndProperty();
        }

        private static void DrawStringElementSelector(Rect position, SerializedProperty property, GUIContent label, KeySelectorAttribute keySelectorAttribute)
        {
            Rect fieldRect = new Rect(position.x, position.y, position.width - kButtonWidth - kSpacing, position.height);
            Rect buttonRect = new Rect(fieldRect.xMax + kSpacing, position.y, kButtonWidth, position.height);

            if (keySelectorAttribute._allowManualInput)
            {
                EditorGUI.PropertyField(fieldRect, property, label);
            }
            else
            {
                using (new EditorGUI.DisabledScope(true))
                    EditorGUI.TextField(fieldRect, label, property.stringValue);
            }

            if (GUI.Button(buttonRect, "Pick", EditorStyles.miniButton))
                OpenSelector(buttonRect, property, keySelectorAttribute);
        }

        private static void OpenSelector(Rect buttonRect, SerializedProperty property, KeySelectorAttribute keySelectorAttribute)
        {
            if (KeySelectorProviderRegistry.TryBuildItems(keySelectorAttribute._selectorId, property, out List<SearchableKeySelectorItem> items) == false)
            {
                Debug.LogWarning($"No key selector provider registered for '{keySelectorAttribute._selectorId}'.");
                return;
            }

            string propertyPath = property.propertyPath;
            UnityEngine.Object[] targets = property.serializedObject.targetObjects;
            string currentValue = property.stringValue;

            PopupWindow.Show(buttonRect, new SearchableKeySelectorPopup(items, currentValue, selectedKey =>
            {
                for (int i = 0; i < targets.Length; i++)
                {
                    UnityEngine.Object target = targets[i];
                    if (target == null)
                        continue;

                    SerializedObject serializedObject = new SerializedObject(target);
                    SerializedProperty targetProperty = serializedObject.FindProperty(propertyPath);
                    if (targetProperty == null)
                        continue;

                    targetProperty.stringValue = selectedKey;
                    serializedObject.ApplyModifiedProperties();
                    EditorUtility.SetDirty(target);
                }
            }));
        }
    }
}