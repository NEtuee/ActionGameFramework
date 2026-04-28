using UnityEditor;
using UnityEngine;
using System.Collections.Generic;
using System;

namespace GameFramework
{
    [CustomEditor(typeof(GimmickActor))]
    public class GimmickActorEditor : Editor
    {
        private static string[] s_cachedPhysicsMaterialKeys;
        private static Dictionary<uint, ItemInfo> s_cachedItemInfos;
        private static bool s_assetCachesDirty = true;

        private SerializedProperty _gimmickDataProp;
        private SerializedProperty _defaultItemKeyStringProp;
        private SerializedProperty _defaultItemKeyHashProp;
        private SerializedProperty _initialStateIndexProp;
        private SerializedProperty _trackComponentProp;
        private SerializedProperty _initialTrackPointIndexProp;
        private SerializedProperty _initialTrackSegmentTProp;
        private SerializedProperty _customValueOverridesProp;
        private SerializedProperty _physicsMaterialKeyProp;

        private string[] _physicsMaterialKeys;
        private int _syncedGimmickDataInstanceId = 0;
        private int _syncedCustomValueSignature = int.MinValue;

        static GimmickActorEditor()
        {
            EditorApplication.projectChanged -= MarkAssetCachesDirty;
            EditorApplication.projectChanged += MarkAssetCachesDirty;
        }

        private void OnEnable()
        {
            _gimmickDataProp = serializedObject.FindProperty("_gimmickData");
            _defaultItemKeyStringProp = serializedObject.FindProperty("_defaultItemKeyString");
            _defaultItemKeyHashProp = serializedObject.FindProperty("_defaultItemKeyHash");
            _initialStateIndexProp = serializedObject.FindProperty("_initialStateIndex");
            _trackComponentProp = serializedObject.FindProperty("_trackComponent");
            _initialTrackPointIndexProp = serializedObject.FindProperty("_initialTrackPointIndex");
            _initialTrackSegmentTProp = serializedObject.FindProperty("_initialTrackSegmentT");
            _customValueOverridesProp = serializedObject.FindProperty("_customValueOverrides");
            _physicsMaterialKeyProp = serializedObject.FindProperty("_physicsMaterialKey");

            EnsureAssetCaches();
            _physicsMaterialKeys = s_cachedPhysicsMaterialKeys;
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            DrawPropertiesExcluding(serializedObject, "_initialStateIndex", "_initialTrackPointIndex", "_initialTrackSegmentT", "_customValueOverrides", "_physicsMaterialKey");

            DrawInitialStateSelector();
            DrawCustomValueOverrideSection();
            DrawItemGimmickBuildSection();
            DrawPhysicsMaterialSelector();
            DrawInitialTrackPointSelector();

            serializedObject.ApplyModifiedProperties();
        }

        private void DrawItemGimmickBuildSection()
        {
            EditorGUILayout.Space();
            EditorGUILayout.BeginVertical("box");
            EditorGUILayout.LabelField("Item Gimmick", EditorStyles.boldLabel);

            if (serializedObject.isEditingMultipleObjects)
            {
                EditorGUILayout.HelpBox("멀티 오브젝트 편집에서는 Item Gimmick Build를 지원하지 않습니다.", MessageType.Info);
                EditorGUILayout.EndVertical();
                return;
            }

            uint itemKeyHash = GetConfiguredItemKeyHash();
            if (itemKeyHash == 0u)
            {
                EditorGUILayout.HelpBox("Default Item Key가 설정되어 있지 않습니다.", MessageType.Info);
                EditorGUILayout.EndVertical();
                return;
            }

            ItemInfo itemInfo = FindItemInfo(itemKeyHash);
            if (itemInfo == null)
            {
                EditorGUILayout.HelpBox($"ItemInfo를 찾을 수 없습니다. [KeyHash: {itemKeyHash}]", MessageType.Warning);
                EditorGUILayout.EndVertical();
                return;
            }

            EditorGUILayout.LabelField("Item", itemInfo._key);
            if (GUILayout.Button("Build Item Gimmick"))
            {
                BuildItemGimmick(itemInfo);
            }

            EditorGUILayout.EndVertical();
        }

        private void DrawCustomValueOverrideSection()
        {
            EditorGUILayout.Space();
            EditorGUILayout.BeginVertical("box");
            EditorGUILayout.LabelField("Custom Value Overrides", EditorStyles.boldLabel);

            GimmickData gimmickData = _gimmickDataProp.objectReferenceValue as GimmickData;
            if (gimmickData == null || gimmickData._customValues == null || gimmickData._customValues.Length == 0)
            {
                EditorGUILayout.HelpBox("GimmickData에 CustomValue가 없습니다.", MessageType.Info);
                if (_customValueOverridesProp != null && _customValueOverridesProp.arraySize != 0)
                    _customValueOverridesProp.arraySize = 0;
                _syncedGimmickDataInstanceId = gimmickData != null ? gimmickData.GetInstanceID() : 0;
                _syncedCustomValueSignature = 0;
                EditorGUILayout.EndVertical();
                return;
            }

            TrySyncCustomValueOverrides(gimmickData);

            for (int i = 0; i < gimmickData._customValues.Length; i++)
            {
                SerializedProperty itemProp = _customValueOverridesProp.GetArrayElementAtIndex(i);
                if (itemProp == null)
                    continue;

                SerializedProperty overrideProp = itemProp.FindPropertyRelative("_override");
                SerializedProperty valueProp = itemProp.FindPropertyRelative("_value");
                string valueName = GetCustomValueName(gimmickData._customValues[i], i);

                EditorGUILayout.BeginHorizontal();
                overrideProp.boolValue = EditorGUILayout.ToggleLeft(valueName, overrideProp.boolValue, GUILayout.Width(240f));
                EditorGUI.BeginDisabledGroup(!overrideProp.boolValue);
                EditorGUILayout.PropertyField(valueProp, GUIContent.none, true);
                EditorGUI.EndDisabledGroup();
                EditorGUILayout.EndHorizontal();
            }

            EditorGUILayout.EndVertical();
        }

        private void SyncCustomValueOverrides(CustomValueData[] customValues)
        {
            if (_customValueOverridesProp == null)
                return;

            var prev = new Dictionary<uint, (bool useOverride, long rawValue)>();
            for (int i = 0; i < _customValueOverridesProp.arraySize; i++)
            {
                SerializedProperty oldItem = _customValueOverridesProp.GetArrayElementAtIndex(i);
                if (oldItem == null)
                    continue;

                uint nameHash = (uint)oldItem.FindPropertyRelative("_nameHash").longValue;
                if (nameHash == 0)
                    continue;

                bool useOverride = oldItem.FindPropertyRelative("_override").boolValue;
                SerializedProperty valueProp = oldItem.FindPropertyRelative("_value");
                long raw = valueProp != null ? valueProp.FindPropertyRelative("_value").longValue : 0L;
                prev[nameHash] = (useOverride, raw);
            }

            _customValueOverridesProp.arraySize = customValues.Length;
            for (int i = 0; i < customValues.Length; i++)
            {
                CustomValueData data = customValues[i];
                SerializedProperty itemProp = _customValueOverridesProp.GetArrayElementAtIndex(i);
                if (itemProp == null)
                    continue;

#if UNITY_EDITOR
                SerializedProperty nameProp = itemProp.FindPropertyRelative("_name");
                if (nameProp != null)
                    nameProp.stringValue = data._name;
#endif

                itemProp.FindPropertyRelative("_nameHash").longValue = data._nameHash;

                SerializedProperty overrideProp = itemProp.FindPropertyRelative("_override");
                SerializedProperty valueProp = itemProp.FindPropertyRelative("_value");

                if (prev.TryGetValue(data._nameHash, out var old))
                {
                    overrideProp.boolValue = old.useOverride;
                    SerializedProperty statRawProp = valueProp.FindPropertyRelative("_value");
                    statRawProp.longValue = old.rawValue;
                }
                else
                {
                    overrideProp.boolValue = false;
                    SerializedProperty statRawProp = valueProp.FindPropertyRelative("_value");
					statRawProp.longValue = data.ResolveValue(null, EventExecutionSource.Gimmick).RawValue;
                }
            }
        }

        private static string GetCustomValueName(CustomValueData data, int index)
        {
#if UNITY_EDITOR
            if (!string.IsNullOrEmpty(data._name))
                return data._name;
#endif
            return $"Value {index} ({data._nameHash})";
        }

        private void TrySyncCustomValueOverrides(GimmickData gimmickData)
        {
            if (gimmickData == null)
                return;

            int gimmickDataInstanceId = gimmickData.GetInstanceID();
            CustomValueData[] customValues = gimmickData._customValues;
            int customValueCount = customValues != null ? customValues.Length : 0;
            int customValueSignature = ComputeCustomValueSignature(customValues);
            if (_syncedGimmickDataInstanceId == gimmickDataInstanceId
                && _syncedCustomValueSignature == customValueSignature
                && _customValueOverridesProp != null
                && _customValueOverridesProp.arraySize == customValueCount)
            {
                return;
            }

            SyncCustomValueOverrides(customValues);
            _syncedGimmickDataInstanceId = gimmickDataInstanceId;
            _syncedCustomValueSignature = customValueSignature;
        }

        private static int ComputeCustomValueSignature(CustomValueData[] customValues)
        {
            if (customValues == null || customValues.Length == 0)
                return 0;

            unchecked
            {
                int hash = 17;
                for (int i = 0; i < customValues.Length; i++)
                {
                    CustomValueData data = customValues[i];
                    hash = (hash * 31) + (int)data._nameHash;
                }

                return hash;
            }
        }

        private void RefreshPhysicsMaterialKeys()
        {
            MarkAssetCachesDirty();
            EnsureAssetCaches();
            _physicsMaterialKeys = s_cachedPhysicsMaterialKeys;
        }

        private void DrawPhysicsMaterialSelector()
        {
            EditorGUILayout.Space();
            EditorGUILayout.BeginVertical("box");
            EditorGUILayout.LabelField("Physics Material", EditorStyles.boldLabel);

            if (_physicsMaterialKeys == null || _physicsMaterialKeys.Length == 0)
            {
                EditorGUILayout.HelpBox("PhysicsMaterialData 에셋을 찾을 수 없습니다.", MessageType.Info);
                EditorGUILayout.EndVertical();
                return;
            }

            string currentKey = _physicsMaterialKeyProp.stringValue;
            int currentIndex = 0;
            if (!string.IsNullOrEmpty(currentKey))
            {
                for (int i = 1; i < _physicsMaterialKeys.Length; i++)
                {
                    if (_physicsMaterialKeys[i] == currentKey)
                    {
                        currentIndex = i;
                        break;
                    }
                }
            }

            int newIndex = EditorGUILayout.Popup("Material", currentIndex, _physicsMaterialKeys);
            if (newIndex != currentIndex)
            {
                _physicsMaterialKeyProp.stringValue = newIndex == 0 ? "" : _physicsMaterialKeys[newIndex];
            }

            if (GUILayout.Button("Refresh", GUILayout.Width(80f)))
            {
                RefreshPhysicsMaterialKeys();
            }

            EditorGUILayout.EndVertical();
        }

        private void DrawInitialTrackPointSelector()
        {
            EditorGUILayout.Space();
            EditorGUILayout.BeginVertical("box");
            EditorGUILayout.LabelField("Track Start Point", EditorStyles.boldLabel);

            if (serializedObject.isEditingMultipleObjects)
            {
                EditorGUILayout.HelpBox("멀티 오브젝트 편집에서는 Track Start Point 설정을 지원하지 않습니다.", MessageType.Info);
                EditorGUILayout.EndVertical();
                return;
            }

            TrackComponent track = _trackComponentProp != null
                ? _trackComponentProp.objectReferenceValue as TrackComponent
                : null;

            if (track == null)
            {
                EditorGUILayout.HelpBox("TrackComponent가 할당되어 있지 않습니다.", MessageType.Info);
                _initialTrackPointIndexProp.intValue = -1;
                EditorGUILayout.EndVertical();
                return;
            }

            if (track.Type != TrackType.Linear)
            {
                _initialTrackPointIndexProp.intValue = -1;

                float currentT = _initialTrackSegmentTProp.floatValue;
                float newT = EditorGUILayout.Slider("Start Position", currentT, 0f, 1f);
                if (!Mathf.Approximately(currentT, newT))
                {
                    _initialTrackSegmentTProp.floatValue = newT;
                    SnapActorToTrackStart(track);
                }

                EditorGUILayout.EndVertical();
                return;
            }

            var points = track.Points;
            if (points == null || points.Count == 0)
            {
                EditorGUILayout.HelpBox("Track의 Point 목록이 없습니다.", MessageType.Info);
                _initialTrackPointIndexProp.intValue = -1;
                EditorGUILayout.EndVertical();
                return;
            }

            string[] options = new string[points.Count + 1];
            options[0] = "Default";
            for (int i = 0; i < points.Count; i++)
            {
                Vector2 p = points[i];
                options[i + 1] = $"Point {i} ({p.x:0.##}, {p.y:0.##})";
            }

            int currentIndex = _initialTrackPointIndexProp.intValue;
            if (currentIndex >= points.Count)
                currentIndex = -1;

            int popupIndex = currentIndex < 0 ? 0 : currentIndex + 1;

            EditorGUI.BeginChangeCheck();
            int newPopupIndex = EditorGUILayout.Popup("Start Point", popupIndex, options);
            bool changed = EditorGUI.EndChangeCheck();

            float currentTLinear = _initialTrackSegmentTProp.floatValue;
            float newTLinear = EditorGUILayout.Slider("Segment T", currentTLinear, 0f, 1f);
            bool tChanged = !Mathf.Approximately(currentTLinear, newTLinear);
            if (tChanged)
                _initialTrackSegmentTProp.floatValue = newTLinear;

            if (changed)
            {
                int newIndex = newPopupIndex == 0 ? -1 : newPopupIndex - 1;
                _initialTrackPointIndexProp.intValue = newIndex;
            }

            if (changed || tChanged)
            {
                SnapActorToTrackStart(track);
            }

            EditorGUILayout.EndVertical();
        }

        private void SnapActorToTrackStart(TrackComponent track)
        {
            GimmickActor actor = (GimmickActor)target;
            if (actor == null || track == null)
                return;

            Vector3 currentPos = actor.transform.position;
            float segmentT = Mathf.Clamp01(_initialTrackSegmentTProp.floatValue);

            Vector3 targetPos = currentPos;
            bool hasTarget = false;

            if (track.Type == TrackType.Circular)
            {
                float angleRad = segmentT * Mathf.PI * 2f;
                Vector3 center = track.transform.position;
                targetPos = new Vector3(
                    center.x + Mathf.Cos(angleRad) * track.Radius,
                    center.y + Mathf.Sin(angleRad) * track.Radius,
                    currentPos.z
                );
                hasTarget = true;
            }
            else
            {
                var points = track.Points;
                int index = _initialTrackPointIndexProp.intValue;
                if (points != null && points.Count > 0 && index >= 0 && index < points.Count)
                {
                    if (track.Loop)
                    {
                        int a = index;
                        int b = (a + 1) % points.Count;
                        Vector3 pa = track.GetPointWorld(a);
                        Vector3 pb = track.GetPointWorld(b);
                        targetPos = Vector3.Lerp(pa, pb, segmentT);
                        targetPos.z = currentPos.z;
                        hasTarget = true;
                    }
                    else
                    {
                        if (index >= points.Count - 1)
                        {
                            targetPos = track.GetPointWorld(points.Count - 1);
                            targetPos.z = currentPos.z;
                            hasTarget = true;
                        }
                        else
                        {
                            int a = index;
                            int b = a + 1;
                            Vector3 pa = track.GetPointWorld(a);
                            Vector3 pb = track.GetPointWorld(b);
                            targetPos = Vector3.Lerp(pa, pb, segmentT);
                            targetPos.z = currentPos.z;
                            hasTarget = true;
                        }
                    }
                }
            }

            if (!hasTarget)
                return;

            Undo.RecordObject(actor.transform, "Snap To Track Start");
            actor.transform.position = targetPos;
            EditorUtility.SetDirty(actor.transform);
        }

        private void DrawInitialStateSelector()
        {
            EditorGUILayout.Space();
            EditorGUILayout.BeginVertical("box");
            EditorGUILayout.LabelField("Initial State", EditorStyles.boldLabel);

            GimmickData gimmickData = _gimmickDataProp.objectReferenceValue as GimmickData;
            if (gimmickData == null || gimmickData._states == null || gimmickData._states.Length == 0)
            {
                EditorGUILayout.HelpBox("GimmickData 또는 State 목록이 없습니다.", MessageType.Info);
                _initialStateIndexProp.intValue = -1;
                EditorGUILayout.EndVertical();
                return;
            }

            string[] options = new string[gimmickData._states.Length + 1];
            options[0] = "Default";
            for (int i = 0; i < gimmickData._states.Length; i++)
            {
                string name = string.IsNullOrEmpty(gimmickData._states[i]._name) ? $"State {i}" : gimmickData._states[i]._name;
                options[i + 1] = name;
            }

            int currentIndex = _initialStateIndexProp.intValue;
            if (currentIndex >= gimmickData._states.Length)
                currentIndex = -1;

            int popupIndex = currentIndex < 0 ? 0 : currentIndex + 1;
            int newPopupIndex = EditorGUILayout.Popup("Initial State", popupIndex, options);

            if (newPopupIndex == 0)
                _initialStateIndexProp.intValue = -1;
            else
                _initialStateIndexProp.intValue = newPopupIndex - 1;

            EditorGUILayout.EndVertical();
        }

        private void BuildItemGimmick(ItemInfo itemInfo)
        {
            if (itemInfo == null)
                return;

            serializedObject.ApplyModifiedProperties();

            GimmickActor actor = (GimmickActor)target;
            Undo.RecordObject(actor, "Build Item Gimmick");

            SpriteRenderer spriteRenderer = EnsureSpriteRenderer(actor);
            if (spriteRenderer != null)
            {
                Undo.RecordObject(spriteRenderer, "Build Item Gimmick");
                spriteRenderer.sprite = itemInfo._sprite;
            }

            PolygonCollider2D polygonCollider = EnsureItemHitCollider(actor);
            if (polygonCollider != null)
                Undo.RecordObject(polygonCollider, "Build Item Gimmick");

            actor.BuildSerializedItemGimmick(itemInfo);

            MarkDirty(actor);
            if (spriteRenderer != null)
                MarkDirty(spriteRenderer);

            if (polygonCollider != null)
                MarkDirty(polygonCollider);

            serializedObject.Update();
        }

        private uint GetConfiguredItemKeyHash()
        {
            if (_defaultItemKeyStringProp != null && !string.IsNullOrWhiteSpace(_defaultItemKeyStringProp.stringValue))
                return MathEx.ComputeHash(_defaultItemKeyStringProp.stringValue);

            if (_defaultItemKeyHashProp == null)
                return 0u;

            return Convert.ToUInt32(_defaultItemKeyHashProp.longValue);
        }

        private static ItemInfo FindItemInfo(uint itemKeyHash)
        {
            if (itemKeyHash == 0u)
                return null;

            EnsureAssetCaches();
            if (s_cachedItemInfos != null && s_cachedItemInfos.TryGetValue(itemKeyHash, out ItemInfo itemInfo))
                return itemInfo;

            MarkAssetCachesDirty();
            EnsureAssetCaches();
            return s_cachedItemInfos != null && s_cachedItemInfos.TryGetValue(itemKeyHash, out itemInfo) ? itemInfo : null;
        }

        private static void EnsureAssetCaches()
        {
            if (!s_assetCachesDirty && s_cachedPhysicsMaterialKeys != null && s_cachedItemInfos != null)
                return;

            s_cachedPhysicsMaterialKeys = BuildPhysicsMaterialKeys();
            s_cachedItemInfos = BuildItemInfoCache();
            s_assetCachesDirty = false;
        }

        private static void MarkAssetCachesDirty()
        {
            s_assetCachesDirty = true;
        }

        private static string[] BuildPhysicsMaterialKeys()
        {
            HashSet<string> keys = new HashSet<string>(StringComparer.Ordinal) { "(None)" };
            string[] guids = AssetDatabase.FindAssets("t:PhysicsMaterialData");
            for (int guidIndex = 0; guidIndex < guids.Length; guidIndex++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[guidIndex]);
                PhysicsMaterialData data = AssetDatabase.LoadAssetAtPath<PhysicsMaterialData>(path);
                if (data == null || data.Materials == null)
                    continue;

                foreach (var mat in data.Materials)
                {
                    if (mat != null && !string.IsNullOrEmpty(mat.Key))
                        keys.Add(mat.Key);
                }
            }

            string[] results = new string[keys.Count];
            keys.CopyTo(results);
            if (results.Length > 1)
                Array.Sort(results, 1, results.Length - 1, StringComparer.Ordinal);
            return results;
        }

        private static Dictionary<uint, ItemInfo> BuildItemInfoCache()
        {
            Dictionary<uint, ItemInfo> itemInfos = new Dictionary<uint, ItemInfo>();
            string[] guids = AssetDatabase.FindAssets("t:ItemInfoData");
            for (int guidIndex = 0; guidIndex < guids.Length; guidIndex++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[guidIndex]);
                ItemInfoData itemInfoData = AssetDatabase.LoadAssetAtPath<ItemInfoData>(path);
                if (itemInfoData == null || itemInfoData._itemInfos == null)
                    continue;

                for (int itemIndex = 0; itemIndex < itemInfoData._itemInfos.Length; itemIndex++)
                {
                    ItemInfo itemInfo = itemInfoData._itemInfos[itemIndex];
                    if (itemInfo == null || itemInfo._keyHash == 0u)
                        continue;

                    itemInfos[itemInfo._keyHash] = itemInfo;
                }
            }

            return itemInfos;
        }

        private static SpriteRenderer EnsureSpriteRenderer(GimmickActor actor)
        {
            if (actor == null)
                return null;

            SpriteRenderer spriteRenderer = actor.GetComponent<SpriteRenderer>();
            if (spriteRenderer != null)
                return spriteRenderer;

            spriteRenderer = Undo.AddComponent<SpriteRenderer>(actor.gameObject);
            spriteRenderer.sortingLayerName = "Object";
            spriteRenderer.sortingOrder = 5;
            return spriteRenderer;
        }

        private static PolygonCollider2D EnsureItemHitCollider(GimmickActor actor)
        {
            if (actor == null)
                return null;

            PolygonCollider2D polygonCollider = actor._hitCollider as PolygonCollider2D;
            if (polygonCollider == null)
            {
                polygonCollider = actor.GetComponent<PolygonCollider2D>();
                if (polygonCollider == null)
                    polygonCollider = Undo.AddComponent<PolygonCollider2D>(actor.gameObject);

                actor._hitCollider = polygonCollider;
            }

            polygonCollider.isTrigger = false;
            return polygonCollider;
        }

        private static void MarkDirty(UnityEngine.Object targetObject)
        {
            if (targetObject == null)
                return;

            EditorUtility.SetDirty(targetObject);
            PrefabUtility.RecordPrefabInstancePropertyModifications(targetObject);
        }
    }
}
