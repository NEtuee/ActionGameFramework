using UnityEditor;
using UnityEditor.EditorTools;
using UnityEditor.SceneManagement;
using UnityEditor.Tilemaps;
using UnityEngine;
using UnityEngine.SceneManagement;
using Unity.Cinemachine;
using GameFramework;
using GameFramework.SequencerEditor;
using System;
using System.Collections.Generic;
using UnityEngine.Tilemaps;
using System.Text;

namespace GameFramework.EditorTools
{
    /// <summary>
    /// Scene-based world map editor. Room prefabs are instantiated as unpacked objects
    /// in a temporary additive scene for editing, then saved back to prefab assets on Ctrl+S.
    /// Replaces the old PreviewSceneStage-based WorldMapStage.
    /// </summary>
    internal sealed class WorldMapSceneEditor
    {
        internal const string kEditSceneName = "[WorldMapEdit]";
        private const string kDecoObjectName = "Deco";
        private const string kWallLayerObjectName = "WallLayer";
        private const string kPlatformLayerObjectName = "PlatformLayer";
        private const string kEventLayerObjectName = "EventLayer";

        private readonly Dictionary<int, GameObject> _loadedRoomInstancesById = new Dictionary<int, GameObject>();
        private readonly Dictionary<int, ProtectedRoomStructure> _protectedRoomStructuresById = new Dictionary<int, ProtectedRoomStructure>();
        private readonly List<string> _removedCharacterSpawnIds = new List<string>();
        private int _suppressCharacterSpawnDeleteSyncCount;
        private int _activeRoomId = -1;

        private WorldMapData _loadedData;
        private Scene _editScene;

        private bool _suppressAutoParent = false;
        private bool _suppressStructureGuard;
        private bool _ctrlHeldLast;
        private bool _ctrlActivatedBoundsTool;

        // ── 편집용 Cinemachine 카메라 ──
        private GameObject _editCameraObj;
        private CinemachineCamera _editCamera;

        private sealed class ProtectedRoomStructure
        {
            internal GameObject _roomRoot;
            internal ProtectedHierarchyNode _wallLayer;
            internal ProtectedHierarchyNode _platformLayer;
            internal ProtectedHierarchyNode _eventLayer;
            internal ProtectedHierarchyNode _deco;
        }

        private sealed class ProtectedHierarchyNode
        {
            internal ProtectedHierarchyNode(string name, Transform transform, int siblingIndex)
            {
                _name = name;
                _transform = transform;
                _siblingIndex = siblingIndex;
            }

            internal string _name;
            internal Transform _transform;
            internal int _siblingIndex;
        }

        internal Scene EditScene => _editScene;

        internal void SetData(WorldMapData data)
        {
            if (data == null)
                return;
            if (WorldMapToolContext.IsSelectionLocked && WorldMapToolContext.LockedWorldMapData != null && data != WorldMapToolContext.LockedWorldMapData)
                return;

            if (WorldMapStageContext.IsActive)
            {
                if (_loadedData != null && _loadedData != data)
                    PromptSaveIfDirtyBeforeDataSwitch(nextData: data);

                WorldMapToolContext.CurrentData = data;

                if (_loadedData != data)
                {
                    DestroyAllLoadedRoomInstances();
                    LoadAllRoomInstances(data);
                }

                ReloadSelectedRoomIfNeeded(force: true);
                ApplyEditLockToNonSelectedRooms();
            }
            else
            {
                WorldMapToolContext.CurrentData = data;
            }
        }

        internal void Init(Scene editScene, WorldMapData data)
        {
            _editScene = editScene;

            SceneView.duringSceneGui += OnSceneGUI;
            WorldMapToolContext.Changed += OnContextChanged;
            WorldMapToolContext.BoundsChanged += OnBoundsChanged;
            WorldMapToolContext.TileSizeChanged += OnTileSizeChanged;
            ObjectChangeEvents.changesPublished += OnObjectChanges;
            Undo.postprocessModifications += OnPostprocessModifications;
            Undo.undoRedoPerformed += OnUndoRedoPerformed;
            EditorApplication.update += OnEditorUpdate;
            EditorApplication.hierarchyChanged += OnHierarchyChanged;

            WorldMapToolContext.CurrentData = data;

            LoadAllRoomInstances(WorldMapToolContext.CurrentData);
            ApplyTileSizeToAllLoadedRooms(WorldMapToolContext.CurrentData);
            ReloadSelectedRoomIfNeeded(force: true);
            ApplyEditLockToNonSelectedRooms();

            CreateEditCamera();

            SceneView.RepaintAll();
        }

        internal void Cleanup()
        {
            WorldMapToolContext.Changed -= OnContextChanged;
            WorldMapToolContext.BoundsChanged -= OnBoundsChanged;
            WorldMapToolContext.TileSizeChanged -= OnTileSizeChanged;
            SceneView.duringSceneGui -= OnSceneGUI;
            ObjectChangeEvents.changesPublished -= OnObjectChanges;
            Undo.postprocessModifications -= OnPostprocessModifications;
            Undo.undoRedoPerformed -= OnUndoRedoPerformed;
            EditorApplication.update -= OnEditorUpdate;
            EditorApplication.hierarchyChanged -= OnHierarchyChanged;

            PromptSaveIfDirtyOnClose();

            DestroyEditCamera();
            RestoreToolsHidden();
            DestroyAllLoadedRoomInstances();
        }

        /// <summary>
        /// 예외 상황 강제 종료용 — 저장 다이얼로그 없이 즉시 정리.
        /// 플레이 모드 진입, 편집 씬 외부 종료 등에서 호출.
        /// </summary>
        internal void ForceCleanup()
        {
            WorldMapToolContext.Changed -= OnContextChanged;
            WorldMapToolContext.BoundsChanged -= OnBoundsChanged;
            WorldMapToolContext.TileSizeChanged -= OnTileSizeChanged;
            SceneView.duringSceneGui -= OnSceneGUI;
            ObjectChangeEvents.changesPublished -= OnObjectChanges;
            Undo.postprocessModifications -= OnPostprocessModifications;
            Undo.undoRedoPerformed -= OnUndoRedoPerformed;
            EditorApplication.update -= OnEditorUpdate;
            EditorApplication.hierarchyChanged -= OnHierarchyChanged;

            DestroyEditCamera();
            RestoreToolsHidden();
            DestroyAllLoadedRoomInstances();
        }

        private void ForceCloseNoData()
        {
            Debug.LogWarning("[WorldMapSceneEditor] 월드맵 데이터가 없는 상태입니다. 편집을 종료합니다.");
            EditorApplication.delayCall += () =>
            {
                WorldMapStageContext.Close();
            };
        }

        private void OnEditorUpdate()
        {
            if (!WorldMapStageContext.IsActive)
                return;

            // 편집 씬이 외부에서 사라졌는지 확인
            WorldMapStageContext.ValidateEditSceneIntegrity();

            if (_loadedData == null)
            {
                ForceCloseNoData();
                return;
            }

            SyncRoomCharacterSpawnPreviewPositions();
        }

        private void OnHierarchyChanged()
        {
            if (!WorldMapStageContext.IsActive)
                return;

            if (SequenceStageContext.IsActive)
                return;

            if (_loadedData == null)
                return;

            if (_suppressStructureGuard || IsSaving)
                return;
            if (_suppressCharacterSpawnDeleteSyncCount > 0)
                return;

            SyncDeletedCharacterSpawnEntries();

            if (ValidateProtectedRoomStructures())
                ApplyEditLockToNonSelectedRooms();
        }


        private UndoPropertyModification[] OnPostprocessModifications(UndoPropertyModification[] modifications)
        {
            if (!WorldMapStageContext.IsActive)
                return modifications;

            if (_loadedData == null)
                return modifications;

            if (modifications == null || modifications.Length == 0)
                return modifications;

            for (int i = 0; i < modifications.Length; i++)
            {
                var mod = modifications[i];
                var target = mod.currentValue?.target != null ? mod.currentValue.target : mod.previousValue?.target;
                if (target == null)
                    continue;

                if (IsObjectPartOfAnyLoadedRoomInstance(target))
                {
                    MarkWorldMapDataDirty();
                    break;
                }
            }

            return modifications;
        }

        private void OnUndoRedoPerformed()
        {
            if (!WorldMapStageContext.IsActive)
                return;

            if (_loadedData == null)
                return;

            if (HasUnsavedChanges())
                MarkWorldMapDataDirty();
        }

        private void MarkWorldMapDataDirty()
        {
            if (_loadedData == null)
                return;

            EditorUtility.SetDirty(_loadedData);
            if (_editScene.IsValid())
                EditorSceneManager.MarkSceneDirty(_editScene);
        }

        private bool IsObjectPartOfAnyLoadedRoomInstance(UnityEngine.Object obj)
        {
            if (obj == null)
                return false;

            GameObject go = null;
            if (obj is GameObject gameObject)
                go = gameObject;
            else if (obj is Component component)
                go = component.gameObject;

            if (go == null)
                return false;

            if (!_editScene.IsValid() || go.scene != _editScene)
                return false;

            foreach (var kvp in _loadedRoomInstancesById)
            {
                var root = kvp.Value;
                if (root == null)
                    continue;

                if (go == root || go.transform.IsChildOf(root.transform))
                    return true;
            }

            return false;
        }

        private void OnContextChanged()
        {
            var data = WorldMapToolContext.CurrentData;

            if (_loadedData != null && _loadedData != data)
                PromptSaveIfDirtyBeforeDataSwitch(nextData: data);

            if (data == null)
            {
                DestroyAllLoadedRoomInstances();
                _loadedData = null;
                ForceCloseNoData();
                return;
            }

            if (_loadedData != data)
            {
                DestroyAllLoadedRoomInstances();
                LoadAllRoomInstances(data);
            }

            ReloadSelectedRoomIfNeeded(force: false);
            ApplyEditLockToNonSelectedRooms();
            ApplyDecoVisibilityToNonSelectedRooms();
        }

        private void ApplyDecoVisibilityToNonSelectedRooms()
        {
            bool showAll = WorldMapToolContext.ShowAllDeco;

            foreach (var kvp in _loadedRoomInstancesById)
            {
                if (kvp.Key == _activeRoomId)
                    continue;

                var instance = kvp.Value;
                if (instance == null)
                    continue;

                SetDecoActive(instance, active: showAll);
            }
        }

        private void LoadAllRoomInstances(WorldMapData data)
        {
            _loadedData = data;
            if (data == null || data._rooms == null || data._rooms.Length == 0)
                return;

            for (int i = 0; i < data._rooms.Length; i++)
            {
                var room = data._rooms[i];
                if (room == null)
                    continue;

                if (room._roomPrefab == null)
                    continue;

                if (_loadedRoomInstancesById.TryGetValue(room._roomId, out var existing) && existing != null)
                {
                    existing.SetActive(true);
                    PositionInstanceAtRoomBounds(existing, room);
                    SetDecoActive(existing, active: WorldMapToolContext.ShowAllDeco);
                    CacheProtectedRoomStructure(room._roomId, existing);
                    continue;
                }

                var instance = (GameObject)PrefabUtility.InstantiatePrefab(room._roomPrefab, _editScene);
                if (instance == null)
                    continue;

                // Work with regular objects (not prefab instances), but keep nested prefabs intact.
                UnpackRoomRootOnly(instance, InteractionMode.AutomatedAction);

                _loadedRoomInstancesById[room._roomId] = instance;
                instance.name = $"[WorldMapEdit] {room._roomName} ({room._roomId})";
                instance.SetActive(true);
                PositionInstanceAtRoomBounds(instance, room);
                ApplyTileSizeToRoomInstance(instance, Mathf.Max(0.0001f, data._tileSize));
                SetDecoActive(instance, active: WorldMapToolContext.ShowAllDeco);
                CacheProtectedRoomStructure(room._roomId, instance);
                SyncCharacterSpawnPreviewObjects(room._characterSpawns, instance.transform);
            }

            ApplyEditLockToNonSelectedRooms();
        }

        private void CacheProtectedRoomStructure(int roomId, GameObject roomRoot)
        {
            if (roomRoot == null)
                return;

            var rootTransform = roomRoot.transform;
            _protectedRoomStructuresById[roomId] = new ProtectedRoomStructure
            {
                _roomRoot = roomRoot,
                _wallLayer = CreateProtectedHierarchyNode(rootTransform, kWallLayerObjectName, fallbackSiblingIndex: 0),
                _platformLayer = CreateProtectedHierarchyNode(rootTransform, kPlatformLayerObjectName, fallbackSiblingIndex: 1),
                _eventLayer = CreateProtectedHierarchyNode(rootTransform, kEventLayerObjectName, fallbackSiblingIndex: 2),
                _deco = CreateProtectedHierarchyNode(rootTransform, kDecoObjectName, fallbackSiblingIndex: 3),
            };
        }

        private static ProtectedHierarchyNode CreateProtectedHierarchyNode(Transform roomRoot, string childName, int fallbackSiblingIndex)
        {
            Transform child = FindDirectChild(roomRoot, childName);
            int siblingIndex = child != null ? child.GetSiblingIndex() : fallbackSiblingIndex;
            return new ProtectedHierarchyNode(childName, child, siblingIndex);
        }

        private static void UnpackRoomRootOnly(GameObject instance, InteractionMode interactionMode)
        {
            if (instance == null)
                return;

            // If the instance is not a prefab instance, there's nothing to unpack.
            var outermostRoot = PrefabUtility.GetOutermostPrefabInstanceRoot(instance);
            if (outermostRoot == null)
                return;

            // IMPORTANT: Only unpack the outermost root so that nested/child prefabs remain as prefab instances.
            PrefabUtility.UnpackPrefabInstance(outermostRoot, PrefabUnpackMode.OutermostRoot, interactionMode);
        }

        private void OnObjectChanges(ref ObjectChangeEventStream stream)
        {
            if (!WorldMapStageContext.IsActive)
                return;
            if (SequenceStageContext.IsActive)
                return;

            if (_loadedData == null)
                return;

            if (_suppressAutoParent)
                return;

            for (int i = 0; i < stream.length; i++)
            {
                var kind = stream.GetEventType(i);
                if (kind != ObjectChangeKind.CreateGameObjectHierarchy)
                    continue;

                stream.GetCreateGameObjectHierarchyEvent(i, out var evt);

                var go = EditorUtility.EntityIdToObject(evt.instanceId) as GameObject;
                if (go == null)
                    continue;

                if (IsRoomInstanceRoot(go))
                    continue;
                if (CharacterSpawnPreviewUtility.IsPreviewObject(go))
                    continue;

                // 편집용 카메라는 auto-parent 대상 아님
                if (_editCameraObj != null && go == _editCameraObj)
                    continue;

                if (_editScene.IsValid() && go.scene != _editScene)
                {
                    _suppressAutoParent = true;
                    try
                    {
                        Undo.MoveGameObjectToScene(go, _editScene, "Move To WorldMap Edit Scene");
                    }
                    finally
                    {
                        _suppressAutoParent = false;
                    }
                }

                var deco = GetTargetDecoTransformFor(go);
                if (deco == null)
                    continue;

                if (go.transform.IsChildOf(deco))
                    continue;

                _suppressAutoParent = true;
                try
                {
                    Undo.SetTransformParent(go.transform, deco, "Move Under Deco");
                }
                finally
                {
                    _suppressAutoParent = false;
                }
            }
        }

        private bool IsRoomInstanceRoot(GameObject go)
        {
            foreach (var kvp in _loadedRoomInstancesById)
            {
                if (kvp.Value == go)
                    return true;
            }
            return false;
        }

        private Transform GetTargetDecoTransformFor(GameObject newlyCreated)
        {
            foreach (var kvp in _loadedRoomInstancesById)
            {
                var root = kvp.Value;
                if (root == null) continue;

                if (newlyCreated.transform.IsChildOf(root.transform))
                    return FindChildRecursive(root.transform, "Deco");
            }

            // 그 외에는 active 룸의 Deco
            if (_activeRoomId != -1 && _loadedRoomInstancesById.TryGetValue(_activeRoomId, out var activeRoot) && activeRoot != null)
                return FindChildRecursive(activeRoot.transform, "Deco");

            return null;
        }

        private void OnBoundsChanged()
        {
            if(WorldMapToolContext.TryGetSelectedRoom(out var room) == false)
                return;

            // Incrementally update adjacency graph for the changed room.
            var data = WorldMapToolContext.CurrentData;
            if (data != null)
            {
                data.UpdateAdjacencyForRoom(room._roomId);
            }

            if (_activeRoomId == room._roomId)
            {
                if (_loadedRoomInstancesById.TryGetValue(room._roomId, out var loadedObject) && loadedObject != null)
                {
                    PositionInstanceAtRoomBounds(loadedObject, room);
                    if (loadedObject.TryGetComponent<BoxCollider2D>(out var box))
                    {
                        Vector2 size = new Vector2(
                            room._bound.Max.x - room._bound.Min.x,
                            room._bound.Max.y - room._bound.Min.y);

                        Vector2 pivot = new Vector2(room.GetRoomPosition().x, room.GetRoomPosition().y);
                        Vector2 min = new Vector2(room._bound.Min.x, room._bound.Min.y);
                        Vector2 offset = (min - pivot) + size * 0.5f;

                        box.size = size;
                        box.offset = offset;
                    }
                }

                return;
            }
        }

        private void ReloadSelectedRoomIfNeeded(bool force)
        {
            var data = WorldMapToolContext.CurrentData;
            if (data == null || data._rooms == null || data._rooms.Length == 0)
                return;

            if(WorldMapToolContext.TryGetSelectedRoom(out var room) == false)
                return;

            if (!force && _activeRoomId == room._roomId)
            {
                if (_loadedRoomInstancesById.TryGetValue(room._roomId, out var alreadyLoaded) && alreadyLoaded != null)
                    PositionInstanceAtRoomBounds(alreadyLoaded, room);

                ApplyEditLockToNonSelectedRooms();
                return;
            }

            if (_activeRoomId != -1 && _loadedRoomInstancesById.TryGetValue(_activeRoomId, out var prev) && prev != null)
                SetDecoActive(prev, active: WorldMapToolContext.ShowAllDeco);
            
            if (room._roomPrefab == null)
            {
                bool create = EditorUtility.DisplayDialog(
                    "RoomPrefab 없음",
                    $"'{room._roomName}' 방에 RoomPrefab이 없습니다. 생성할까요?\n\n생성 위치: {WorldMapRoomPrefabUtility.RoomPrefabFolder}",
                    "생성",
                    "취소");

                if (create == false)
                    return;

                if (!WorldMapRoomPrefabUtility.IsRoomNameUnique(data, room._roomName, room))
                {
                    EditorUtility.DisplayDialog("생성 실패", "방 이름이 중복되어 RoomPrefab을 생성할 수 없습니다.", "확인");
                    return;
                }

                var prefab = WorldMapRoomPrefabUtility.CreateRoomPrefabAsset(room._roomName, out string prefabErr);
                if (prefab == null)
                {
                    EditorUtility.DisplayDialog("생성 실패", prefabErr, "확인");
                    return;
                }

                Undo.RecordObject(data, "Create Room Prefab");
                room._roomPrefab = prefab;
                EditorUtility.SetDirty(data);
                WorldMapToolContext.NotifyChanged();
            }

            if (room._roomPrefab == null)
                return;

            if (_loadedRoomInstancesById.TryGetValue(room._roomId, out var instance) == false || instance == null)
            {
                instance = (GameObject)PrefabUtility.InstantiatePrefab(room._roomPrefab, _editScene);
                _loadedRoomInstancesById[room._roomId] = instance;

                if (instance != null)
                    UnpackRoomRootOnly(instance, InteractionMode.AutomatedAction);
            }

            CacheProtectedRoomStructure(room._roomId, instance);

            instance.name = $"[WorldMapEdit] {room._roomName} ({room._roomId})";
            instance.SetActive(true);
            PositionInstanceAtRoomBounds(instance, room);
            ApplyTileSizeToRoomInstance(instance, Mathf.Max(0.0001f, data._tileSize));
            SetDecoActive(instance, active: true);
            CharacterSpawnPreviewUtility.SyncPreviewObjects(room._characterSpawns, instance.transform);
            _activeRoomId = room._roomId;

            if (ToolManager.activeToolType == typeof(WorldMapBoundsTool))
            {
                Selection.activeGameObject = null;
            }
            else
            {
                // Hierarchy에서 루트를 펼치고 Deco 오브젝트를 선택
                var deco = FindChildRecursive(instance.transform, "Deco");
                if (deco != null)
                {
                    // 루트를 펼치기 위해 먼저 루트를 선택 → Hierarchy가 해당 노드를 표시
                    // 그 후 Deco를 선택하면 루트가 자동으로 펼쳐진 상태로 Deco가 선택됨
                    EditorGUIUtility.PingObject(deco);
                    Selection.activeGameObject = deco.gameObject;
                }
                else
                {
                    Selection.activeObject = instance;
                }
            }

            ApplyEditLockToNonSelectedRooms();

            TrySetTilePalettePaintTargetToWallLayer(instance);
        }

        private static bool TrySetTilePalettePaintTargetToWallLayer(GameObject roomInstanceRoot)
        {
            if (roomInstanceRoot == null)
                return false;

            Transform wallLayer = FindChildRecursive(roomInstanceRoot.transform, "WallLayer");
            if (wallLayer == null)
                return false;

            Tilemap wallTilemap = wallLayer.GetComponent<Tilemap>();
            if (wallTilemap == null)
                wallTilemap = wallLayer.GetComponentInChildren<Tilemap>(includeInactive: true);

            if (wallTilemap == null)
                return false;

            GridPaintingState.scenePaintTarget = wallTilemap.gameObject;
            return true;
        }

        private void DestroyAllLoadedRoomInstances()
        {
            foreach (var kvp in _loadedRoomInstancesById)
            {
                if (kvp.Value != null)
                    UnityEngine.Object.DestroyImmediate(kvp.Value);
            }

            _loadedRoomInstancesById.Clear();
            _protectedRoomStructuresById.Clear();
            _activeRoomId = -1;
        }

        internal void RemoveLoadedRoomInstance(int roomId)
        {
            if (roomId == -1)
                return;

            if (_loadedRoomInstancesById.TryGetValue(roomId, out var instance) && instance != null)
                UnityEngine.Object.DestroyImmediate(instance);

            _loadedRoomInstancesById.Remove(roomId);
            _protectedRoomStructuresById.Remove(roomId);
            if (_activeRoomId == roomId)
                _activeRoomId = -1;

            ApplyEditLockToNonSelectedRooms();
        }

        internal GameObject GetLoadedRoomInstance(int roomId)
        {
            if (roomId == -1)
                return null;

            if (_loadedRoomInstancesById.TryGetValue(roomId, out var instance))
                return instance;

            return null;
        }

        internal bool TryAddCharacterSpawnToSelectedRoom(string characterKey, Vector3 worldPosition)
        {
            if (_loadedData == null)
                return false;
            if (WorldMapToolContext.TryGetSelectedRoom(out RoomData room) == false || room == null)
                return false;
            if (_loadedRoomInstancesById.TryGetValue(room._roomId, out GameObject roomInstance) == false || roomInstance == null)
                return false;

            CharacterSpawnEntry spawnEntry = CharacterSpawnEditorUtility.CreateEntryFromWorldPosition(characterKey, worldPosition, roomInstance.transform);

            Undo.RecordObject(_loadedData, "Add Character Spawn");
            room._characterSpawns = CharacterSpawnEditorUtility.AppendEntry(room._characterSpawns, spawnEntry);

            SyncCharacterSpawnPreviewObjects(room._characterSpawns, roomInstance.transform);
            MarkWorldMapDataDirty();
            return true;
        }

        private void ApplyEditLockToNonSelectedRooms()
        {
            if (_activeRoomId == -1)
            {
                foreach (var kvp in _loadedRoomInstancesById)
                {
                    if (kvp.Value != null)
                    {
                        SetNotEditableRecursive(kvp.Value.transform, notEditable: false);
                        LockProtectedStructureTransforms(kvp.Key, kvp.Value);
                    }
                }
                return;
            }

            foreach (var kvp in _loadedRoomInstancesById)
            {
                var instance = kvp.Value;
                if (instance == null)
                    continue;

                bool isSelected = kvp.Key == _activeRoomId;
                SetNotEditableRecursive(instance.transform, notEditable: !isSelected);
                if (isSelected)
                    LockProtectedStructureTransforms(kvp.Key, instance);
            }
        }

        /// <summary>
        /// 구조 보호 대상은 GameObject 전체가 아니라 Transform만 잠가서
        /// 컴포넌트 값 수정은 허용하고 hierarchy/transform 변경만 제한한다.
        /// </summary>
        private void LockProtectedStructureTransforms(int roomId, GameObject roomRoot)
        {
            if (roomRoot == null)
                return;

            SetTransformLocked(roomRoot.transform, locked: true);

            if (_protectedRoomStructuresById.TryGetValue(roomId, out var structure) == false || structure == null)
                return;

            SetTransformLocked(structure._wallLayer?._transform, locked: true);
            SetTransformLocked(structure._platformLayer?._transform, locked: true);
            SetTransformLocked(structure._eventLayer?._transform, locked: true);
            SetTransformLocked(structure._deco?._transform, locked: true);
        }

        private static void SetTransformLocked(Transform target, bool locked)
        {
            if (target == null)
                return;

            if (locked)
                target.hideFlags |= HideFlags.NotEditable;
            else
                target.hideFlags &= ~HideFlags.NotEditable;
        }

        private static void SetNotEditableRecursive(Transform root, bool notEditable)
        {
            if (root == null)
                return;

            var go = root.gameObject;
            if (notEditable)
                go.hideFlags |= HideFlags.NotEditable;
            else
                go.hideFlags &= ~HideFlags.NotEditable;

            for (int i = 0; i < root.childCount; i++)
                SetNotEditableRecursive(root.GetChild(i), notEditable);
        }

        private bool ValidateProtectedRoomStructures()
        {
            if (_loadedData == null)
                return false;

            bool anyChanged = false;
            _suppressStructureGuard = true;
            try
            {
                var roomIds = new List<int>(_loadedRoomInstancesById.Keys);
                for (int i = 0; i < roomIds.Count; i++)
                {
                    int roomId = roomIds[i];
                    var room = FindRoomById(_loadedData, roomId);
                    if (room == null)
                        continue;

                    if (ValidateProtectedRoomStructure(room))
                        anyChanged = true;
                }
            }
            finally
            {
                _suppressStructureGuard = false;
            }

            return anyChanged;
        }

        private bool ValidateProtectedRoomStructure(RoomData room)
        {
            if (room == null)
                return false;

            if (_loadedRoomInstancesById.TryGetValue(room._roomId, out var roomRoot) == false || roomRoot == null)
                return RestoreMissingRoomInstance(room);

            if (_protectedRoomStructuresById.TryGetValue(room._roomId, out var structure) == false || structure == null || structure._roomRoot != roomRoot)
            {
                CacheProtectedRoomStructure(room._roomId, roomRoot);
                structure = _protectedRoomStructuresById[room._roomId];
            }

            bool changed = false;
            string expectedRootName = GetEditRoomRootName(room);
            if (roomRoot.name != expectedRootName)
            {
                roomRoot.name = expectedRootName;
                changed = true;
            }

            if (roomRoot.transform.parent != null)
            {
                roomRoot.transform.SetParent(null, true);
                changed = true;
            }

            changed |= EnsureProtectedNode(roomRoot, room, structure._wallLayer);
            changed |= EnsureProtectedNode(roomRoot, room, structure._platformLayer);
            changed |= EnsureProtectedNode(roomRoot, room, structure._eventLayer);
            changed |= EnsureProtectedNode(roomRoot, room, structure._deco);
            changed |= MoveUnexpectedDirectChildrenUnderDeco(roomRoot, structure);
            return changed;
        }

        private bool EnsureProtectedNode(GameObject roomRoot, RoomData room, ProtectedHierarchyNode node)
        {
            if (roomRoot == null || room == null || node == null)
                return false;

            bool changed = false;
            var target = node._transform;
            if (target == null)
            {
                target = RestoreProtectedNodeFromPrefab(roomRoot, room, node._name, node._siblingIndex);
                if (target == null)
                    return false;

                node._transform = target;
                changed = true;
            }

            if (target.name != node._name)
            {
                target.name = node._name;
                changed = true;
            }

            if (target.parent != roomRoot.transform)
            {
                target.SetParent(roomRoot.transform, true);
                changed = true;
            }

            int desiredSiblingIndex = Mathf.Clamp(node._siblingIndex, 0, Mathf.Max(0, roomRoot.transform.childCount - 1));
            if (target.GetSiblingIndex() != desiredSiblingIndex)
            {
                target.SetSiblingIndex(desiredSiblingIndex);
                changed = true;
            }

            return changed;
        }

        private bool MoveUnexpectedDirectChildrenUnderDeco(GameObject roomRoot, ProtectedRoomStructure structure)
        {
            if (roomRoot == null || structure == null)
                return false;

            Transform deco = structure._deco?._transform;
            if (deco == null)
                return false;

            var rootTransform = roomRoot.transform;
            var unexpectedChildren = new List<Transform>();
            for (int i = 0; i < rootTransform.childCount; i++)
            {
                Transform child = rootTransform.GetChild(i);
                if (child == null)
                    continue;

                if (IsProtectedDirectChild(structure, child))
                    continue;
                if (CharacterSpawnPreviewUtility.IsPreviewObject(child.gameObject))
                    continue;

                unexpectedChildren.Add(child);
            }

            bool changed = false;
            for (int i = 0; i < unexpectedChildren.Count; i++)
            {
                Transform child = unexpectedChildren[i];
                if (child == null)
                    continue;

                child.SetParent(deco, true);
                changed = true;
            }

            return changed;
        }

        private static bool IsProtectedDirectChild(ProtectedRoomStructure structure, Transform target)
        {
            if (structure == null || target == null)
                return false;

            return structure._wallLayer?._transform == target
                || structure._platformLayer?._transform == target
                || structure._eventLayer?._transform == target
                || structure._deco?._transform == target;
        }

        private bool RestoreMissingRoomInstance(RoomData room)
        {
            if (room == null || room._roomPrefab == null)
                return false;

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(room._roomPrefab, _editScene);
            if (instance == null)
                return false;

            UnpackRoomRootOnly(instance, InteractionMode.AutomatedAction);
            _loadedRoomInstancesById[room._roomId] = instance;
            instance.name = GetEditRoomRootName(room);
            instance.SetActive(true);
            PositionInstanceAtRoomBounds(instance, room);

            float tileSize = _loadedData != null ? Mathf.Max(0.0001f, _loadedData._tileSize) : 1f;
            ApplyTileSizeToRoomInstance(instance, tileSize);
            SetDecoActive(instance, active: room._roomId == _activeRoomId || WorldMapToolContext.ShowAllDeco);
            CacheProtectedRoomStructure(room._roomId, instance);

            if (room._roomId == _activeRoomId)
                TrySetTilePalettePaintTargetToWallLayer(instance);

            return true;
        }

        private Transform RestoreProtectedNodeFromPrefab(GameObject roomRoot, RoomData room, string childName, int siblingIndex)
        {
            if (roomRoot == null || room == null || room._roomPrefab == null)
                return null;

            string prefabPath = AssetDatabase.GetAssetPath(room._roomPrefab);
            if (string.IsNullOrEmpty(prefabPath))
                return null;

            GameObject prefabRoot = null;
            try
            {
                prefabRoot = PrefabUtility.LoadPrefabContents(prefabPath);
                if (prefabRoot == null)
                    return null;

                Transform source = FindDirectChild(prefabRoot.transform, childName);
                if (source == null)
                    return null;

                var restored = UnityEngine.Object.Instantiate(source.gameObject, roomRoot.transform);
                restored.name = childName;
                int desiredSiblingIndex = Mathf.Clamp(siblingIndex, 0, Mathf.Max(0, roomRoot.transform.childCount - 1));
                restored.transform.SetSiblingIndex(desiredSiblingIndex);
                return restored.transform;
            }
            finally
            {
                if (prefabRoot != null)
                    PrefabUtility.UnloadPrefabContents(prefabRoot);
            }
        }

        private static string GetEditRoomRootName(RoomData room)
        {
            if (room == null)
                return string.Empty;

            return $"[WorldMapEdit] {room._roomName} ({room._roomId})";
        }

        private static void PositionInstanceAtRoomBounds(GameObject instance, RoomData room)
        {
            instance.transform.position = room.GetRoomPosition();
        }

        private void OnTileSizeChanged()
        {
            if (!WorldMapStageContext.IsActive)
                return;

            var data = WorldMapToolContext.CurrentData;
            if (data == null)
                return;

            ApplyTileSizeToAllLoadedRooms(data);
            MarkWorldMapDataDirty();
            SceneView.RepaintAll();
        }

        internal void ApplyTileSizeToAllLoadedRooms(WorldMapData data)
        {
            if (data == null)
                return;

            float tileSize = Mathf.Max(0.0001f, data._tileSize);

            foreach (var kvp in _loadedRoomInstancesById)
            {
                var instance = kvp.Value;
                if (instance == null)
                    continue;

                ApplyTileSizeToRoomInstance(instance, tileSize);
            }
        }

        /// <summary>
        /// Applies the tile size to all Grid components in the room instance.
        /// Each tilemap layer (WallLayer, PlatformLayer, EventLayer) has its own Grid.
        /// We keep cellSize at (1,1,1) and scale the Grid's transform instead.
        /// This uniformly scales both cell positions AND tile sprite rendering,
        /// so existing tiles and newly painted tiles all match the desired tileSize.
        /// Deco and BoxCollider2D on the room root are unaffected since Grid is on child layers.
        /// </summary>
        private static void ApplyTileSizeToRoomInstance(GameObject roomInstance, float tileSize)
        {
            if (roomInstance == null)
                return;

            Vector3 defaultCellSize = Vector3.one;
            Vector3 desiredScale = new Vector3(tileSize, tileSize, 1f);

            var grids = roomInstance.GetComponentsInChildren<Grid>(includeInactive: true);
            for (int i = 0; i < grids.Length; i++)
            {
                var grid = grids[i];
                if (grid == null)
                    continue;

                // Reset cellSize to default — the Grid transform handles scaling.
                if (grid.cellSize != defaultCellSize)
                    grid.cellSize = defaultCellSize;

                // Scale the Grid (= tilemap layer) transform so that both tile positions
                // and sprite rendering match the desired tileSize.
                if (grid.transform.localScale != desiredScale)
                    grid.transform.localScale = desiredScale;
            }
        }

        private static void SetDecoActive(GameObject instance, bool active)
        {
            if (instance == null)
                return;

            var deco = FindChildRecursive(instance.transform, "Deco");
            if (deco == null)
                return;

            if (deco.gameObject.activeSelf != active)
                deco.gameObject.SetActive(active);
        }

        private static Transform FindChildRecursive(Transform root, string name)
        {
            if (root == null)
                return null;

            if (root.name == name)
                return root;

            for (int i = 0; i < root.childCount; i++)
            {
                var found = FindChildRecursive(root.GetChild(i), name);
                if (found != null)
                    return found;
            }

            return null;
        }

        private static Transform FindDirectChild(Transform root, string name)
        {
            if (root == null)
                return null;

            for (int i = 0; i < root.childCount; i++)
            {
                var child = root.GetChild(i);
                if (child != null && child.name == name)
                    return child;
            }

            return null;
        }

        // ─────────────── Transform Handle 숨김 ───────────────

        private bool _toolsWereHidden;

        /// <summary>
        /// 현재 선택이 룸 루트 또는 루트의 직접 자식(구조 오브젝트)이면
        /// Scene 뷰 핸들(이동/회전/스케일)을 숨겨서 Transform 조작을 방지.
        /// </summary>
        private void UpdateToolsHiddenForSelection()
        {
            var selected = Selection.activeGameObject;
            bool shouldHide = selected != null && IsRoomRootOrStructuralChild(selected);

            if (Tools.hidden != shouldHide)
                Tools.hidden = shouldHide;
        }

        private void RestoreToolsHidden()
        {
            if (Tools.hidden)
                Tools.hidden = false;
        }

        /// <summary>
        /// 오브젝트가 룸 루트 자체이거나 룸 루트의 직접 자식인지 확인.
        /// </summary>
        private bool IsRoomRootOrStructuralChild(GameObject go)
        {
            if (go == null)
                return false;

            // 룸 루트 자체
            foreach (var kvp in _loadedRoomInstancesById)
            {
                if (kvp.Value == go)
                    return true;
            }

            // 룸 루트의 직접 자식 (WallLayer, PlatformLayer, EventLayer, Deco 등)
            var parent = go.transform.parent;
            if (parent == null)
                return false;

            foreach (var kvp in _loadedRoomInstancesById)
            {
                if (kvp.Value != null && kvp.Value.transform == parent)
                    return true;
            }

            return false;
        }

        private void OnSceneGUI(SceneView view)
        {
            UpdateToolsHiddenForSelection();
            HandleCtrlHoldBoundsTool();
            if (WorldMapToolContext.CurrentData == null || WorldMapToolContext.CurrentData._rooms == null) 
                return;

            HandleInput();
        }

        private void HandleCtrlHoldBoundsTool()
        {
            var e = Event.current;
            if (e == null) return;

            if (EditorGUIUtility.editingTextField)
                return;

            if (e.alt)
                return;

            bool ctrlNow = e.control;
            if (ctrlNow == _ctrlHeldLast)
                return;

            _ctrlHeldLast = ctrlNow;

            if (ctrlNow)
            {
                ToolManager.SetActiveTool<WorldMapBoundsTool>();
                _ctrlActivatedBoundsTool = true;
                SceneView.RepaintAll();
            }
            else
            {
                if (_ctrlActivatedBoundsTool)
                {
                    _ctrlActivatedBoundsTool = false;
                    ToolManager.RestorePreviousTool();
                    SceneView.RepaintAll();
                }
            }
        }

        private void HandleInput()
        {
            if (!WorldMapStageContext.IsActive)
                return;
            if (SequenceStageContext.IsActive)
                return;

            var e = Event.current;
            if (e == null)
                return;

            if (e.type == EventType.KeyDown && e.control && !e.alt && !e.shift && e.keyCode == KeyCode.S)
            {
                SaveNow();
                e.Use();
                return;
            }

            if (e.type == EventType.ValidateCommand || e.type == EventType.ExecuteCommand)
            {
                if (e.commandName == "Save" || e.commandName == "SaveProject" || e.commandName == "SaveScene")
                {
                    if (e.type == EventType.ExecuteCommand)
                        SaveNow();
                    e.Use();
                }
            }
        }

        internal bool HasUnsavedChanges()
        {
            return HasUnsavedChanges(WorldMapToolContext.CurrentData);
        }

        private bool HasUnsavedChanges(WorldMapData data)
        {
            if (data != null && EditorUtility.IsDirty(data))
                return true;

            // Unpacked room objects live in the edit scene.
            // Scene dirty is the authoritative signal for unsaved room changes.
            if (_editScene.IsValid() && _editScene.isDirty)
                return true;

            return false;
        }

        private void PromptSaveIfDirtyOnClose()
        {
            if (!HasUnsavedChanges(_loadedData))
                return;

            bool save = EditorUtility.DisplayDialog(
                "저장되지 않은 변경사항",
                "저장되지 않은 변경사항이 있습니다. 저장할까요?\n\n저장하지 않고 편집을 종료하면 의도치 않은 오류가 발생할 수 있습니다.",
                "저장",
                "저장 안 함");

            if (save)
                SaveNow(_loadedData);
            else
                RevertUnsavedChanges(_loadedData);
        }

        private void PromptSaveIfDirtyBeforeDataSwitch(WorldMapData nextData)
        {
            if (!WorldMapStageContext.IsActive)
                return;

            if (_loadedData == null)
                return;

            if (_loadedData == nextData)
                return;

            if (!HasUnsavedChanges(_loadedData))
                return;

            bool save = EditorUtility.DisplayDialog(
                "저장되지 않은 변경사항",
                "저장되지 않은 변경사항이 있습니다. 저장할까요?\n\n저장하지 않고 데이터를 전환하면 의도치 않은 오류가 발생할 수 있습니다.",
                "저장",
                "저장 안 함");

            if (save)
                SaveNow(_loadedData);
            else
                RevertUnsavedChanges(_loadedData);
        }

        internal void RevertUnsavedChanges()
        {
            RevertUnsavedChanges(_loadedData);
        }

        private void RevertUnsavedChanges(WorldMapData data)
        {
            if (data == null)
                return;

            // 1. WorldMapData ScriptableObject를 디스크 상태로 강제 리로드
            string dataPath = AssetDatabase.GetAssetPath(data);
            if (!string.IsNullOrEmpty(dataPath))
            {
                Undo.ClearUndo(data);
                AssetDatabase.ImportAsset(dataPath, ImportAssetOptions.ForceUpdate);
            }

            // 2. 편집 씬의 룸 인스턴스를 원본 프리팹에서 재생성
            // DestroyAllLoadedRoomInstances();
            // LoadAllRoomInstances(data);
            // ApplyTileSizeToAllLoadedRooms(data);
        }

        internal static bool IsSaving { get; private set; }

        internal void SaveNow()
        {
            SaveNow(WorldMapToolContext.CurrentData);
        }

        private void SaveNow(WorldMapData data)
        {
            if (IsSaving)
                return;

            if (data == null)
                return;

            if (data._rooms == null || data._rooms.Length == 0)
                return;

            IsSaving = true;
            try
            {
            if (SequenceStageContext.IsActive && SequenceStageContext.CurrentStage != null)
                SequencePreviewTransformGuard.RestorePreviewTransforms(SequenceStageContext.CurrentStage.SequenceAsset);

            _suppressStructureGuard = true;
            ClearRoomCharacterSpawnPreviews();

            foreach (var kvp in _loadedRoomInstancesById)
            {
                int roomId = kvp.Key;
                var instance = kvp.Value;
                if (instance == null)
                    continue;

                var room = FindRoomById(data, roomId);
                if (room == null)
                    continue;

                string roomName = (room._roomName ?? string.Empty).Trim();
                if (string.IsNullOrWhiteSpace(roomName))
                {
                    EditorUtility.DisplayDialog("저장 실패", "방 이름이 비어있습니다.", "확인");
                    return;
                }

                if (!WorldMapRoomPrefabUtility.IsRoomNameUnique(data, roomName, room))
                {
                    EditorUtility.DisplayDialog("저장 실패", "방 이름이 중복되었습니다.", "확인");
                    return;
                }

                if (room._roomPrefab == null)
                {
                    var prefab = WorldMapRoomPrefabUtility.CreateRoomPrefabAsset(roomName, out string prefabErr);
                    if (prefab == null)
                    {
                        EditorUtility.DisplayDialog("저장 실패", prefabErr, "확인");
                        return;
                    }

                    Undo.RecordObject(data, "Create Room Prefab");
                    room._roomPrefab = prefab;
                    EditorUtility.SetDirty(data);
                }
                else
                {
                    if (WorldMapRoomPrefabUtility.TryRenameRoomPrefab(room._roomPrefab, roomName, out string renameErr) == false)
                    {
                        EditorUtility.DisplayDialog("저장 실패", renameErr, "확인");
                        return;
                    }

                    string path = $"{WorldMapRoomPrefabUtility.RoomPrefabFolder}/{roomName}.prefab";
                    room._roomPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                }

                // Save current edit-scene object to prefab asset, then keep editing as unpacked.
                string prefabPath = AssetDatabase.GetAssetPath(room._roomPrefab);
                if (string.IsNullOrEmpty(prefabPath))
                {
                    EditorUtility.DisplayDialog("저장 실패", "RoomPrefab 경로를 찾을 수 없습니다.", "확인");
                    return;
                }

                string prevName = instance.name;
                instance.name = roomName;

                var saved = PrefabUtility.SaveAsPrefabAssetAndConnect(instance, prefabPath, InteractionMode.UserAction);
                if (saved == null)
                {
                    EditorUtility.DisplayDialog("저장 실패", "RoomPrefab 저장에 실패했습니다.", "확인");
                    return;
                }

                // Restore to unpacked object for continued editing.
                UnpackRoomRootOnly(instance, InteractionMode.UserAction);

                // Restore edit-friendly naming (must include roomId token for tools).
                instance.name = $"[WorldMapEdit] {roomName} ({roomId})";

                room._roomPrefab = saved;
                CacheProtectedRoomStructure(roomId, instance);
            }

            // Bake authored event tiles into lightweight serialized data.
            BakeRoomEvents(data);

            // Ensure adjacency is up to date in serialized data.
            data.BuildAdjacencyGraph();

            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            ShowOverlapWarningAfterSave(data);
            SyncRoomCharacterSpawnPreviews();
            if (SequenceStageContext.IsActive && SequenceStageContext.CurrentStage != null)
                SequenceEditorWindow.RefreshPausedPreviewWindows(SequenceStageContext.CurrentStage.SequenceAsset);
            }
            finally
            {
                _suppressStructureGuard = false;
                IsSaving = false;
            }
        }

        private void SyncRoomCharacterSpawnPreviews()
        {
            if (_loadedData == null || _loadedData._rooms == null)
                return;

            for (int i = 0; i < _loadedData._rooms.Length; i++)
            {
                RoomData roomData = _loadedData._rooms[i];
                if (roomData == null)
                    continue;
                if (_loadedRoomInstancesById.TryGetValue(roomData._roomId, out GameObject roomInstance) == false || roomInstance == null)
                    continue;

                SyncCharacterSpawnPreviewObjects(roomData._characterSpawns, roomInstance.transform);
            }
        }

        private void SyncRoomCharacterSpawnPreviewPositions()
        {
            if (_loadedData == null || _loadedData._rooms == null)
                return;

            bool isChanged = false;
            for (int i = 0; i < _loadedData._rooms.Length; i++)
            {
                RoomData roomData = _loadedData._rooms[i];
                if (roomData == null)
                    continue;
                if (_loadedRoomInstancesById.TryGetValue(roomData._roomId, out GameObject roomInstance) == false || roomInstance == null)
                    continue;

                if (CharacterSpawnEditorUtility.SyncEntriesFromPreview(roomData._characterSpawns, roomInstance.transform, SyncCharacterSpawnPreviewObjects))
                    isChanged = true;
            }

            if (isChanged)
                MarkWorldMapDataDirty();
        }

        private void SyncDeletedCharacterSpawnEntries()
        {
            if (_loadedData == null || _loadedData._rooms == null)
                return;

            bool isChanged = false;
            for (int i = 0; i < _loadedData._rooms.Length; i++)
            {
                RoomData roomData = _loadedData._rooms[i];
                if (roomData == null)
                    continue;
                if (_loadedRoomInstancesById.TryGetValue(roomData._roomId, out GameObject roomInstance) == false || roomInstance == null)
                    continue;
                CharacterSpawnEntry[] roomEntries = roomData._characterSpawns;
                if (CharacterSpawnEditorUtility.TryRemoveDeletedEntries(ref roomEntries, roomInstance.transform, _removedCharacterSpawnIds, SyncCharacterSpawnPreviewObjects) == false)
                    continue;

                Undo.RecordObject(_loadedData, "Delete Character Spawn");
                roomData._characterSpawns = roomEntries;
                isChanged = true;
            }

            if (isChanged)
                MarkWorldMapDataDirty();
        }

        private void ClearRoomCharacterSpawnPreviews()
        {
            foreach (var kvp in _loadedRoomInstancesById)
            {
                if (kvp.Value == null)
                    continue;

                CharacterSpawnPreviewUtility.DestroyPreviewRoot(kvp.Value.transform);
            }
        }

        private void SyncCharacterSpawnPreviewObjects(CharacterSpawnEntry[] spawnEntries, Transform ownerRoot)
        {
            SuppressCharacterSpawnDeleteSyncOnce();
            CharacterSpawnPreviewUtility.SyncPreviewObjects(spawnEntries, ownerRoot);
        }

        private void SuppressCharacterSpawnDeleteSyncOnce()
        {
            _suppressCharacterSpawnDeleteSyncCount++;
            EditorApplication.delayCall += ReleaseCharacterSpawnDeleteSync;
        }

        private void ReleaseCharacterSpawnDeleteSync()
        {
            if (_suppressCharacterSpawnDeleteSyncCount > 0)
                _suppressCharacterSpawnDeleteSyncCount--;
        }

        private static void ShowOverlapWarningAfterSave(WorldMapData data)
        {
            var overlapRegions = new List<WorldMapRoomOverlapRegion>();
            WorldMapRoomOverlapUtility.CollectOverlapRegions(data, overlapRegions);
            if (overlapRegions.Count == 0)
                return;

            var pairMessages = new HashSet<string>();
            float totalOverlapArea = 0f;
            float tileSize = Mathf.Max(0.0001f, data._tileSize);
            for (int i = 0; i < overlapRegions.Count; i++)
            {
                var overlap = overlapRegions[i];
                RoomData roomA = data._rooms[overlap._roomIndexA];
                RoomData roomB = data._rooms[overlap._roomIndexB];
                if (roomA == null || roomB == null)
                    continue;

                pairMessages.Add($"- {roomA._roomName} / {roomB._roomName}");
                totalOverlapArea += overlap._rect.width * overlap._rect.height;
            }

            int overlappedTileCount = Mathf.RoundToInt(totalOverlapArea / (tileSize * tileSize));

            var messageBuilder = new StringBuilder();
            messageBuilder.AppendLine("저장은 완료되었습니다.");
            messageBuilder.AppendLine();
            messageBuilder.AppendLine($"겹치는 타일 영역이 {overlappedTileCount}칸 남아 있습니다.");
            if (pairMessages.Count > 0)
            {
                messageBuilder.AppendLine();
                messageBuilder.AppendLine("겹치는 방 조합:");
                foreach (string pairMessage in pairMessages)
                    messageBuilder.AppendLine(pairMessage);
            }

            EditorUtility.DisplayDialog("저장 완료 후 경고", messageBuilder.ToString().TrimEnd(), "확인");
        }

        private void BakeRoomEvents(WorldMapData data)
        {
            if (!WorldMapStageContext.IsActive)
                return;

            if (data == null || data._rooms == null || data._rooms.Length == 0)
                return;

            bool anyChanged = false;

            Undo.RecordObject(data, "Bake Room Events");

            for (int i = 0; i < data._rooms.Length; i++)
            {
                var room = data._rooms[i];
                if (room == null)
                    continue;

                Vector3[] bakedRespawnPoints = BakeRespawnPointsFromRoomPrefab(room._roomPrefab);

                // Keep serialized data stable (never null).
                bakedRespawnPoints ??= Array.Empty<Vector3>();

                if (!AreSame(room._respawnPoints, bakedRespawnPoints))
                {
                    room._respawnPoints = bakedRespawnPoints;
                    anyChanged = true;
                }
            }

            if (anyChanged)
                MarkWorldMapDataDirty();
        }

        private static bool AreSame(Vector3[] a, Vector3[] b)
        {
            if (ReferenceEquals(a, b))
                return true;

            if (a == null || b == null)
                return false;

            if (a.Length != b.Length)
                return false;

            for (int i = 0; i < a.Length; i++)
            {
                if (a[i] != b[i])
                    return false;
            }

            return true;
        }

        private static Vector3[] BakeRespawnPointsFromRoomPrefab(GameObject roomPrefab)
        {
            if (roomPrefab == null)
                return Array.Empty<Vector3>();

            string prefabPath = AssetDatabase.GetAssetPath(roomPrefab);
            if (string.IsNullOrEmpty(prefabPath))
                return Array.Empty<Vector3>();

            GameObject prefabRoot = null;
            try
            {
                prefabRoot = PrefabUtility.LoadPrefabContents(prefabPath);
                if (prefabRoot == null)
                    return Array.Empty<Vector3>();

                var eventLayer = FindChildRecursive(prefabRoot.transform, "EventLayer");
                if (eventLayer == null)
                    return Array.Empty<Vector3>();

                var tilemaps = eventLayer.GetComponentsInChildren<Tilemap>(includeInactive: true);
                if (tilemaps == null || tilemaps.Length == 0)
                    return Array.Empty<Vector3>();

                var respawnPoints = new List<(Vector3Int cell, Vector3 localPos)>();

                for (int t = 0; t < tilemaps.Length; t++)
                {
                    var tilemap = tilemaps[t];
                    if (tilemap == null)
                        continue;

                    if (tilemap.GetUsedTilesCount() == 0)
                        continue;

                    // Shrink scan bounds to used area (still requires null checks, but far fewer).
                    tilemap.CompressBounds();

                    var grid = tilemap.layoutGrid;
                    Vector3 cellSize = grid != null ? grid.cellSize : Vector3.one;

                    BoundsInt bounds = tilemap.cellBounds;
                    if (bounds.size.x <= 0 || bounds.size.y <= 0 || bounds.size.z <= 0)
                        continue;

                    var tiles = tilemap.GetTilesBlock(bounds);
                    if (tiles == null || tiles.Length == 0)
                        continue;

                    int sizeX = bounds.size.x;
                    int sizeY = bounds.size.y;
                    int sizeZ = bounds.size.z;

                    for (int z = 0; z < sizeZ; z++)
                    {
                        for (int y = 0; y < sizeY; y++)
                        {
                            for (int x = 0; x < sizeX; x++)
                            {
                                int index = x + (y * sizeX) + (z * sizeX * sizeY);
                                if (index < 0 || index >= tiles.Length)
                                    continue;

                                if (tiles[index] is not EventTile eventTile)
                                    continue;

                                Vector3Int cellPos = new Vector3Int(bounds.xMin + x, bounds.yMin + y, bounds.zMin + z);

                                switch (eventTile.EventType)
                                {
                                    case RoomEventType.RespawnPoint:
                                    {
                                        // Tilemap pivot is bottom-left; RespawnPoint should be at bottom-center of the tile.
                                        Vector3 localCellOrigin = tilemap.CellToLocal(cellPos);
                                        Vector3 localPosInTilemap = localCellOrigin + new Vector3(cellSize.x * 0.5f, 0f, 0f);

                                        Vector3 world = tilemap.transform.TransformPoint(localPosInTilemap);
                                        Vector3 localInRoom = prefabRoot.transform.InverseTransformPoint(world);
                                        respawnPoints.Add((cellPos, localInRoom));
                                        break;
                                    }
                                    default:
                                        // Not baked yet.
                                        break;
                                }
                            }
                        }
                    }
                }

                if (respawnPoints.Count == 0)
                    return Array.Empty<Vector3>();

                // Stable ordering: low-to-high Y, then low-to-high X.
                respawnPoints.Sort((a, b) =>
                {
                    int byY = a.cell.y.CompareTo(b.cell.y);
                    if (byY != 0) return byY;
                    int byX = a.cell.x.CompareTo(b.cell.x);
                    if (byX != 0) return byX;
                    return a.cell.z.CompareTo(b.cell.z);
                });

                var result = new Vector3[respawnPoints.Count];
                for (int i = 0; i < respawnPoints.Count; i++)
                    result[i] = respawnPoints[i].localPos;
                return result;
            }
            finally
            {
                if (prefabRoot != null)
                    PrefabUtility.UnloadPrefabContents(prefabRoot);
            }
        }

        private static RoomData FindRoomById(WorldMapData data, int roomId)
        {
            if (data == null || data._rooms == null)
                return null;

            for (int i = 0; i < data._rooms.Length; i++)
            {
                var r = data._rooms[i];
                if (r != null && r._roomId == roomId)
                    return r;
            }

            return null;
        }

        // ─────────────────── Edit Camera ───────────────────

        /// <summary>
        /// 편집 씬에 CinemachineCamera를 생성하고, 기존 라이브 카메라의 Lens 설정을 복사.
        /// Priority를 매우 높게 설정하여 이 카메라가 Game 뷰에서 live 되도록 함.
        /// </summary>
        private void CreateEditCamera()
        {
            if (_editCameraObj != null)
                return;

            _editCameraObj = new GameObject("[WorldMapEdit] Camera");
            if (_editScene.IsValid())
                SceneManager.MoveGameObjectToScene(_editCameraObj, _editScene);

            _editCamera = _editCameraObj.AddComponent<CinemachineCamera>();

            // 기존 라이브 CinemachineCamera 에서 Lens 설정 복사
            CinemachineCamera sourceCamera = FindLiveCinemachineCamera();
            if (sourceCamera != null)
            {
                _editCamera.Lens = sourceCamera.Lens;
            }
            else
            {
                // 소스가 없으면 기본 직교 설정
                var lens = _editCamera.Lens;
                lens.OrthographicSize = 5f;
                lens.ModeOverride = LensSettings.OverrideModes.Orthographic;
                _editCamera.Lens = lens;
            }

            // 최상위 우선순위로 설정
            _editCamera.Priority.Value = 1000;

            // Follow/LookAt 없음 — 위치는 수동 제어
            _editCamera.Follow = null;

            _editCameraObj.hideFlags = HideFlags.DontSaveInBuild;
            _editCameraObj.transform.position = new Vector3(0f,0f,-10f);
        }

        private void DestroyEditCamera()
        {
            if (_editCameraObj != null)
            {
                UnityEngine.Object.DestroyImmediate(_editCameraObj);
                _editCameraObj = null;
                _editCamera = null;
            }
        }

        /// <summary>
        /// 씬에서 현재 라이브 중인 CinemachineCamera 를 찾아 반환.
        /// edit scene 의 카메라는 제외.
        /// </summary>
        private CinemachineCamera FindLiveCinemachineCamera()
        {
            // 태그 기반 검색 (프로젝트 규칙: "GameCamera" 태그)
            var gameCamObj = GameObject.FindGameObjectWithTag("GameCamera");
            if (gameCamObj != null)
            {
                var cam = gameCamObj.GetComponent<CinemachineCamera>();
                if (cam != null)
                    return cam;
            }

            // 태그 없으면 Brain 의 ActiveVirtualCamera 에서 시도
            var mainCam = Camera.main;
            if (mainCam != null)
            {
                var brain = mainCam.GetComponent<CinemachineBrain>();
                if (brain != null && brain.ActiveVirtualCamera is CinemachineCamera activeCam)
                    return activeCam;
            }

            return null;
        }

        /// <summary>
        /// 카메라 경계 표시 모드일 때 edit camera 를 마우스 위치(룸 바운드 클램프)로 이동.
        /// WorldMapToolDrawer 에서 호출.
        /// </summary>
        internal void UpdateEditCameraPosition(Vector3 worldPos)
        {
            if (_editCamera == null || _editCameraObj == null)
                return;

            // Z 는 카메라 기본 깊이 유지
            worldPos.z = _editCameraObj.transform.position.z;
            _editCameraObj.transform.position = worldPos;
        }
    }
}
