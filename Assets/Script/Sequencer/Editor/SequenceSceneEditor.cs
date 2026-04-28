using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using System.Collections.Generic;

namespace GameFramework.SequencerEditor
{
    internal sealed class SequenceSceneEditor
    {
        internal const string kEditSceneName = "[SequenceEdit]";

        private SequenceAsset _sequenceAsset = null;
        private Scene _editScene;
        private GameObject _ownedPrefabInstance = null;
        private bool _suppressAutoParent = false;
        private readonly List<string> _removedCharacterSpawnIds = new List<string>();
        private int _suppressCharacterSpawnDeleteSyncCount;

        internal Scene EditScene => _editScene;
        internal SequenceAsset SequenceAsset => _sequenceAsset;
        internal GameObject OwnedPrefabInstance => _ownedPrefabInstance;
        internal static bool IsSaving { get; private set; }

        internal void RefreshCharacterSpawnPreviews()
        {
            if (_ownedPrefabInstance == null || _sequenceAsset == null)
                return;

            SyncCharacterSpawnPreviewObjects(_sequenceAsset._characterSpawns, _ownedPrefabInstance.transform);
            SceneView.RepaintAll();
        }

        internal void Init(Scene editScene, SequenceAsset sequenceAsset)
        {
            _editScene = editScene;

            SceneView.duringSceneGui += OnSceneGUI;
            ObjectChangeEvents.changesPublished += OnObjectChanges;
            Undo.postprocessModifications += OnPostprocessModifications;
            Undo.undoRedoPerformed += OnUndoRedoPerformed;
            EditorApplication.update += OnEditorUpdate;
            EditorApplication.hierarchyChanged += OnHierarchyChanged;

            LoadSequence(sequenceAsset);
            SceneView.RepaintAll();
        }

        internal void SetSequence(SequenceAsset sequenceAsset)
        {
            if (_sequenceAsset == sequenceAsset)
                return;

            if (_sequenceAsset != null && _sequenceAsset != sequenceAsset)
                PromptSaveIfDirtyBeforeSequenceSwitch(sequenceAsset);

            LoadSequence(sequenceAsset);
            SceneView.RepaintAll();
        }

        internal void Cleanup()
        {
            SceneView.duringSceneGui -= OnSceneGUI;
            ObjectChangeEvents.changesPublished -= OnObjectChanges;
            Undo.postprocessModifications -= OnPostprocessModifications;
            Undo.undoRedoPerformed -= OnUndoRedoPerformed;
            EditorApplication.update -= OnEditorUpdate;
            EditorApplication.hierarchyChanged -= OnHierarchyChanged;

            PromptSaveIfDirtyOnClose();
            SequencePreviewTransformGuard.EndPreview(_sequenceAsset);
            DestroyLoadedSequenceInstance();
            _sequenceAsset = null;
        }

        internal void ForceCleanup()
        {
            SceneView.duringSceneGui -= OnSceneGUI;
            ObjectChangeEvents.changesPublished -= OnObjectChanges;
            Undo.postprocessModifications -= OnPostprocessModifications;
            Undo.undoRedoPerformed -= OnUndoRedoPerformed;
            EditorApplication.update -= OnEditorUpdate;
            EditorApplication.hierarchyChanged -= OnHierarchyChanged;

            SequencePreviewTransformGuard.EndPreview(_sequenceAsset);
            DestroyLoadedSequenceInstance();
            _sequenceAsset = null;
        }

        internal bool HasUnsavedChanges()
        {
            if (_sequenceAsset != null && EditorUtility.IsDirty(_sequenceAsset))
                return true;
            if (_editScene.IsValid() && _editScene.isDirty)
                return true;

            return false;
        }

        internal void RevertUnsavedChanges()
        {
            if (_sequenceAsset == null)
                return;

            string sequenceAssetPath = AssetDatabase.GetAssetPath(_sequenceAsset);
            if (string.IsNullOrWhiteSpace(sequenceAssetPath) == false)
            {
                Undo.ClearUndo(_sequenceAsset);
                AssetDatabase.ImportAsset(sequenceAssetPath, ImportAssetOptions.ForceUpdate);
            }

            GameObject ownedPrefab = _sequenceAsset != null ? _sequenceAsset.OwnedPrefab : null;
            string ownedPrefabPath = ownedPrefab != null ? AssetDatabase.GetAssetPath(ownedPrefab) : string.Empty;
            if (string.IsNullOrWhiteSpace(ownedPrefabPath) == false)
                AssetDatabase.ImportAsset(ownedPrefabPath, ImportAssetOptions.ForceUpdate);

            LoadSequence(_sequenceAsset);
        }

        internal void SaveNow()
        {
            if (IsSaving)
                return;
            if (_sequenceAsset == null)
                return;

            IsSaving = true;
            try
            {
                SequencePreviewTransformGuard.RestorePreviewTransforms(_sequenceAsset);
                SequenceCompanionPrefabUtility.EnsureCompanionPrefab(_sequenceAsset);
                EnsureLoadedSequenceInstance();
                if (_ownedPrefabInstance == null)
                    return;

                GameObject ownedPrefab = _sequenceAsset.OwnedPrefab;
                string prefabPath = ownedPrefab != null ? AssetDatabase.GetAssetPath(ownedPrefab) : string.Empty;
                if (string.IsNullOrWhiteSpace(prefabPath))
                {
                    EditorUtility.DisplayDialog("저장 실패", "SequencePrefab 경로를 찾을 수 없습니다.", "확인");
                    return;
                }

                ClearCharacterSpawnPreviews();

                Vector3 previousPosition = _ownedPrefabInstance.transform.position;
                _ownedPrefabInstance.transform.position = Vector3.zero;
                _ownedPrefabInstance.name = SequenceCompanionPrefabUtility.GetOwnedPrefabRootName(_sequenceAsset);

                GameObject savedPrefab = PrefabUtility.SaveAsPrefabAssetAndConnect(_ownedPrefabInstance, prefabPath, InteractionMode.UserAction);
                if (savedPrefab == null)
                {
                    _ownedPrefabInstance.transform.position = previousPosition;
                    EditorUtility.DisplayDialog("저장 실패", "SequencePrefab 저장에 실패했습니다.", "확인");
                    return;
                }

                UnpackOwnedPrefabRootOnly(_ownedPrefabInstance, InteractionMode.UserAction);
                _ownedPrefabInstance.name = GetOwnedPrefabEditInstanceName(_sequenceAsset);
                _ownedPrefabInstance.transform.position = previousPosition;
                _sequenceAsset._ownedPrefab = savedPrefab;

                EditorUtility.SetDirty(_sequenceAsset);
                AssetDatabase.SaveAssets();
                UpdateOwnedPrefabEditPlacement();
                SyncCharacterSpawnPreviews();
                SequenceEditorWindow.RefreshPausedPreviewWindows(_sequenceAsset);
            }
            finally
            {
                IsSaving = false;
            }
        }

        private void OnEditorUpdate()
        {
            if (!SequenceStageContext.IsActive)
                return;

            SequenceStageContext.ValidateEditSceneIntegrity();

            if (_sequenceAsset == null)
            {
                EditorApplication.delayCall += SequenceStageContext.Close;
                return;
            }

            SyncDeletedCharacterBindingEntries();
            UpdateOwnedPrefabEditPlacement();

            if (SequencePreviewTransformGuard.IsActive(_sequenceAsset))
                return;

            SyncCharacterSpawnPreviewPositions();
        }

        private void OnHierarchyChanged()
        {
            if (!SequenceStageContext.IsActive)
                return;
            if (_sequenceAsset == null)
                return;
            if (IsSaving)
                return;
            if (_suppressCharacterSpawnDeleteSyncCount > 0)
                return;

            SyncDeletedCharacterSpawnEntries();
        }

        private UndoPropertyModification[] OnPostprocessModifications(UndoPropertyModification[] modifications)
        {
            if (!SequenceStageContext.IsActive)
                return modifications;
            if (_sequenceAsset == null)
                return modifications;
            if (modifications == null || modifications.Length == 0)
                return modifications;

            for (int i = 0; i < modifications.Length; i++)
            {
                UndoPropertyModification modification = modifications[i];
                Object target = modification.currentValue?.target != null ? modification.currentValue.target : modification.previousValue?.target;
                if (IsObjectPartOfLoadedSequenceInstance(target))
                {
                    MarkSequenceDirty();
                    break;
                }
            }

            return modifications;
        }

        private void OnUndoRedoPerformed()
        {
            if (!SequenceStageContext.IsActive)
                return;
            if (_sequenceAsset == null)
                return;
            if (HasUnsavedChanges() == false)
                return;

            MarkSequenceDirty();
        }

        private void MarkSequenceDirty()
        {
            if (_sequenceAsset != null)
                EditorUtility.SetDirty(_sequenceAsset);
            if (_editScene.IsValid())
                EditorSceneManager.MarkSceneDirty(_editScene);
        }

        private void LoadSequence(SequenceAsset sequenceAsset)
        {
            DestroyLoadedSequenceInstance();

            _sequenceAsset = sequenceAsset;
            if (_sequenceAsset == null)
                return;

            SequenceCompanionPrefabUtility.EnsureCompanionPrefab(_sequenceAsset);
            EnsureLoadedSequenceInstance();
        }

        private void EnsureLoadedSequenceInstance()
        {
            if (_ownedPrefabInstance != null)
                return;
            if (_sequenceAsset == null)
                return;

            SequenceCompanionPrefabUtility.EnsureCompanionPrefab(_sequenceAsset);

            GameObject ownedPrefab = _sequenceAsset.OwnedPrefab;
            if (ownedPrefab == null)
                return;

            _ownedPrefabInstance = PrefabUtility.InstantiatePrefab(ownedPrefab, _editScene) as GameObject;
            if (_ownedPrefabInstance == null)
                return;

            UnpackOwnedPrefabRootOnly(_ownedPrefabInstance, InteractionMode.AutomatedAction);
            _ownedPrefabInstance.name = GetOwnedPrefabEditInstanceName(_sequenceAsset);
            UpdateOwnedPrefabEditPlacement();
            _ownedPrefabInstance.SetActive(true);
            SyncCharacterSpawnPreviews();
        }

        private void UpdateOwnedPrefabEditPlacement()
        {
            if (_ownedPrefabInstance == null)
                return;

            _ownedPrefabInstance.transform.position = ResolveEditRootPosition();
        }

        private Vector3 ResolveEditRootPosition()
        {
            if (_sequenceAsset == null)
                return Vector3.zero;
            if (_sequenceAsset._sequenceType != SequenceType.Room)
                return Vector3.zero;
            if (_sequenceAsset._worldMapData == null || _sequenceAsset._worldMapData._rooms == null)
                return Vector3.zero;

            RoomData[] rooms = _sequenceAsset._worldMapData._rooms;
            for (int i = 0; i < rooms.Length; i++)
            {
                RoomData room = rooms[i];
                if (room == null)
                    continue;
                if (room._roomId != _sequenceAsset._roomId)
                    continue;

                return room.GetRoomPosition();
            }

            return Vector3.zero;
        }

        private void DestroyLoadedSequenceInstance()
        {
            ClearCharacterSpawnPreviews();
            if (_ownedPrefabInstance != null)
                Object.DestroyImmediate(_ownedPrefabInstance);

            _ownedPrefabInstance = null;
        }

        private void SyncCharacterSpawnPreviews()
        {
            if (_ownedPrefabInstance == null || _sequenceAsset == null)
                return;

            SyncCharacterSpawnPreviewObjects(_sequenceAsset.CharacterSpawns, _ownedPrefabInstance.transform);
        }

        private void SyncCharacterSpawnPreviewPositions()
        {
            if (_ownedPrefabInstance == null || _sequenceAsset == null)
                return;

            if (CharacterSpawnEditorUtility.SyncEntriesFromPreview(_sequenceAsset.CharacterSpawns, _ownedPrefabInstance.transform, SyncCharacterSpawnPreviewObjects))
                MarkSequenceDirty();
        }

        private void ClearCharacterSpawnPreviews()
        {
            if (_ownedPrefabInstance == null)
                return;

            CharacterSpawnPreviewUtility.DestroyPreviewRoot(_ownedPrefabInstance.transform);
        }

        internal bool TryAddCharacterSpawn(string characterKey, Vector3 worldPosition)
        {
            EnsureLoadedSequenceInstance();
            if (_ownedPrefabInstance == null || _sequenceAsset == null)
                return false;

            CharacterSpawnEntry spawnEntry = CharacterSpawnEditorUtility.CreateEntryFromWorldPosition(characterKey, worldPosition, _ownedPrefabInstance.transform);

            Undo.RecordObject(_sequenceAsset, "Add Character Spawn");
            CharacterSpawnBindingEditorUtility.EnsureSequenceCharacterBinding(_sequenceAsset, spawnEntry);
            _sequenceAsset._characterSpawns = CharacterSpawnEditorUtility.AppendEntry(_sequenceAsset._characterSpawns, spawnEntry);

            SyncCharacterSpawnPreviewObjects(_sequenceAsset._characterSpawns, _ownedPrefabInstance.transform);
            MarkSequenceDirty();
            return true;
        }

        private void SyncDeletedCharacterSpawnEntries()
        {
            if (_ownedPrefabInstance == null || _sequenceAsset == null)
                return;

            CharacterSpawnEntry[] previousEntries = _sequenceAsset._characterSpawns;
            CharacterSpawnEntry[] spawnEntries = previousEntries;
            if (CharacterSpawnEditorUtility.TryRemoveDeletedEntries(ref spawnEntries, _ownedPrefabInstance.transform, _removedCharacterSpawnIds, SyncCharacterSpawnPreviewObjects) == false)
                return;

            ApplyCharacterSpawnDeletion("Delete Character Spawn", spawnEntries, previousEntries, _removedCharacterSpawnIds, removeBindingTracks: true);
        }

        private void SyncDeletedCharacterBindingEntries()
        {
            if (_ownedPrefabInstance == null || _sequenceAsset == null)
                return;

            CharacterSpawnEntry[] spawnEntries = _sequenceAsset._characterSpawns;
            if (CharacterSpawnBindingEditorUtility.TryRemoveSequenceEntriesWithoutBindingTrack(_sequenceAsset, ref spawnEntries) == false)
                return;

            ApplyCharacterSpawnDeletion("Delete Character Spawn By Binding Track", spawnEntries);
        }

        private void ApplyCharacterSpawnDeletion(string undoName, CharacterSpawnEntry[] spawnEntries, CharacterSpawnEntry[] previousEntries = null, List<string> removedSpawnIds = null, bool removeBindingTracks = false)
        {
            Undo.RecordObject(_sequenceAsset, undoName);
            if (removeBindingTracks)
                CharacterSpawnBindingEditorUtility.TryRemoveSequenceBindingTracksForRemovedSpawns(_sequenceAsset, previousEntries, removedSpawnIds);

            _sequenceAsset._characterSpawns = spawnEntries;
            SyncCharacterSpawnPreviewObjects(_sequenceAsset._characterSpawns, _ownedPrefabInstance.transform);
            MarkSequenceDirty();
            CharacterSpawnBindingEditorUtility.RepaintSequenceEditors(_sequenceAsset);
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

        private static void UnpackOwnedPrefabRootOnly(GameObject instance, InteractionMode interactionMode)
        {
            if (instance == null)
                return;

            GameObject outermostRoot = PrefabUtility.GetOutermostPrefabInstanceRoot(instance);
            if (outermostRoot == null)
                return;

            PrefabUtility.UnpackPrefabInstance(outermostRoot, PrefabUnpackMode.OutermostRoot, interactionMode);
        }

        private void OnObjectChanges(ref ObjectChangeEventStream stream)
        {
            if (!SequenceStageContext.IsActive)
                return;
            if (_sequenceAsset == null)
                return;
            if (_suppressAutoParent)
                return;

            EnsureLoadedSequenceInstance();
            if (_ownedPrefabInstance == null)
                return;

            for (int i = 0; i < stream.length; i++)
            {
                ObjectChangeKind kind = stream.GetEventType(i);
                if (kind != ObjectChangeKind.CreateGameObjectHierarchy)
                    continue;

                stream.GetCreateGameObjectHierarchyEvent(i, out CreateGameObjectHierarchyEventArgs changeEvent);

                GameObject gameObject = EditorUtility.EntityIdToObject(changeEvent.instanceId) as GameObject;
                if (gameObject == null)
                    continue;
                if (gameObject == _ownedPrefabInstance)
                    continue;

                if (_editScene.IsValid() && gameObject.scene != _editScene)
                {
                    _suppressAutoParent = true;
                    try
                    {
                        Undo.MoveGameObjectToScene(gameObject, _editScene, "Move To Sequence Edit Scene");
                    }
                    finally
                    {
                        _suppressAutoParent = false;
                    }
                }

                if (gameObject.transform.IsChildOf(_ownedPrefabInstance.transform))
                    continue;

                _suppressAutoParent = true;
                try
                {
                    Undo.SetTransformParent(gameObject.transform, _ownedPrefabInstance.transform, "Move Under Sequence Root");
                }
                finally
                {
                    _suppressAutoParent = false;
                }

                SequenceStageContext.NotifyOwnedObjectCreated(gameObject);
            }
        }

        private bool IsObjectPartOfLoadedSequenceInstance(Object target)
        {
            if (target == null || _ownedPrefabInstance == null)
                return false;

            GameObject gameObject = null;
            if (target is GameObject ownedGameObject)
                gameObject = ownedGameObject;
            else if (target is Component component)
                gameObject = component.gameObject;

            if (gameObject == null)
                return false;
            if (!_editScene.IsValid() || gameObject.scene != _editScene)
                return false;

            return gameObject == _ownedPrefabInstance || gameObject.transform.IsChildOf(_ownedPrefabInstance.transform);
        }

        private void OnSceneGUI(SceneView view)
        {
            if (!SequenceStageContext.IsActive)
                return;

            HandleInput();
        }

        private void HandleInput()
        {
            Event currentEvent = Event.current;
            if (currentEvent == null)
                return;

            if (currentEvent.type == EventType.KeyDown && currentEvent.control && !currentEvent.alt && !currentEvent.shift && currentEvent.keyCode == KeyCode.S)
            {
                SequenceStageContext.Save();
                currentEvent.Use();
                return;
            }

            if (currentEvent.type == EventType.ValidateCommand || currentEvent.type == EventType.ExecuteCommand)
            {
                if (currentEvent.commandName == "Save" || currentEvent.commandName == "SaveProject" || currentEvent.commandName == "SaveScene")
                {
                    if (currentEvent.type == EventType.ExecuteCommand)
                        SequenceStageContext.Save();
                    currentEvent.Use();
                }
            }
        }

        private void PromptSaveIfDirtyOnClose()
        {
            if (HasUnsavedChanges() == false)
                return;

            bool shouldSave = EditorUtility.DisplayDialog(
                "저장되지 않은 변경사항",
                "저장되지 않은 변경사항이 있습니다. 저장할까요?\n\n저장하지 않고 편집을 종료하면 의도치 않은 오류가 발생할 수 있습니다.",
                "저장",
                "저장 안 함");

            if (shouldSave)
                SaveNow();
            else
                RevertUnsavedChanges();
        }

        private void PromptSaveIfDirtyBeforeSequenceSwitch(SequenceAsset nextSequenceAsset)
        {
            if (!SequenceStageContext.IsActive)
                return;
            if (_sequenceAsset == null || _sequenceAsset == nextSequenceAsset)
                return;
            if (HasUnsavedChanges() == false)
                return;

            bool shouldSave = EditorUtility.DisplayDialog(
                "저장되지 않은 변경사항",
                "저장되지 않은 변경사항이 있습니다. 저장할까요?\n\n저장하지 않고 시퀀스를 전환하면 의도치 않은 오류가 발생할 수 있습니다.",
                "저장",
                "저장 안 함");

            if (shouldSave)
                SaveNow();
            else
                RevertUnsavedChanges();
        }

        private static string GetOwnedPrefabEditInstanceName(SequenceAsset sequenceAsset)
        {
            string sequenceName = sequenceAsset != null ? sequenceAsset.name : "Sequence";
            return $"[SequenceEdit] {sequenceName}";
        }
    }
}