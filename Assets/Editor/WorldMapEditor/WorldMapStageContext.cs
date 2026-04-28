using UnityEditor;
using UnityEditor.EditorTools;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using GameFramework;
using GameFramework.SequencerEditor;
using System;
using System.Collections.Generic;
using System.IO;

namespace GameFramework.EditorTools
{
    [InitializeOnLoad]
    internal static class WorldMapStageContext
    {
        internal static bool IsActive => _editor != null && _editScene.IsValid() && _editScene.isLoaded;
        internal static event Action Changed;

        private static WorldMapSceneEditor _editor;
        private static Scene _editScene;
        private static Scene _previousActiveScene;

        // Scenes whose root objects we locked while editing.
        private static readonly List<Scene> _lockedScenes = new List<Scene>();

        internal static WorldMapSceneEditor CurrentStage => _editor;
        internal static Scene EditScene => _editScene;

        private const string kEditSceneFolder = "Assets/_LocalOnly";
        private const string kEditSceneAsset = "Assets/_LocalOnly/WorldMapEdit.unity";

        static WorldMapStageContext()
        {
            // 도메인 리로드 직후 (플레이 모드 진입/종료 등) 고아 편집 씬 정리
            EditorApplication.delayCall += OnDomainReloadRecovery;

            // 플레이 모드 진입/종료 시 편집 씬 강제 종료
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;

            // 편집 씬이 외부에서 닫히거나 언로드될 때 감지 
            EditorSceneManager.sceneClosing += OnSceneClosing;
            EditorSceneManager.sceneClosed += OnSceneClosed;

            // 잠긴 씬이 저장될 때 HideFlags 가 디스크에 기록되지 않도록
            EditorSceneManager.sceneSaving += OnSceneSaving;
            EditorSceneManager.sceneSaved += OnSceneSaved;
        }

        private static void OnDomainReloadRecovery()
        {
            // 도메인 리로드 후 static 필드는 null이 되지만,
            // 편집용 additive 씬이 아직 남아있을 수 있음.
            // 이 불일치를 감지하여 고아 씬을 정리.
            if (_editor != null)
                return;

            CleanupOrphanEditScenes();
        }

        [MenuItem("Tools/WorldMap/Open WorldMap Editor")]
        private static void OpenFromMenu()
        {
            var data = WorldMapToolContext.CurrentData;
            if (data == null)
            {
                Debug.LogWarning("[WorldMapStageContext] WorldMapToolContext.CurrentData is null. Select a WorldMapData first.");
                return;
            }

            Open(data);
        }

        internal static void Open(WorldMapData data)
        {
            DebugUtill.Assert(data != null, "WorldMapStageContext.Open - 월드맵 데이터가 null입니다. 먼저 데이터를 선택해주세요.");
            if (data == null) return;
            if (WorldMapToolContext.IsSelectionLocked && WorldMapToolContext.LockedWorldMapData != null && data != WorldMapToolContext.LockedWorldMapData)
                return;

            if (_editor != null)
            {
                _editor.SetData(data);
                return;
            }

            // Remember the current active scene so we can restore it on close.
            _previousActiveScene = SceneManager.GetActiveScene();

            // Assets/_LocalOnly 에 실제 씬 파일을 사용하여
            // Hierarchy 포커스 시 Ctrl+S → "Save Scene As" 다이얼로그를 원천 차단.
            EnsureEditSceneAssetExists();
            _editScene = EditorSceneManager.OpenScene(kEditSceneAsset, OpenSceneMode.Additive);

            // 혹시 이전 세션에서 오브젝트가 남아있을 수 있으므로 완전히 비우고 저장.
            PurgeAndSaveEditScene(_editScene);

            // Set the edit scene as active so that new objects (tile painting, etc.) go here.
            SceneManager.SetActiveScene(_editScene);

            // Lock other scenes to prevent accidental edits.
            LockOtherScenes();

            // Register selection guard.
            Selection.selectionChanged += OnSelectionChanged;

            _editor = new WorldMapSceneEditor();
            _editor.Init(_editScene, data);

            if (SequenceStageContext.IsActive)
                SequenceStageContext.RestoreEditSceneAsActive();

            Changed?.Invoke();
        }

        internal static void Close()
        {
            if (_editor == null) return;

            Selection.selectionChanged -= OnSelectionChanged;

            _editor.Cleanup();
            _editor = null;

            // Unlock other scenes.
            UnlockOtherScenes();

            // 편집 씬 내부를 비우고 저장한 뒤 닫음 — 디스크에 잔여 오브젝트가 남지 않도록.
            if (_editScene.IsValid() && _editScene.isLoaded)
            {
                PurgeAndSaveEditScene(_editScene);

                // Restore previous active scene before closing the edit scene.
                if (_previousActiveScene.IsValid() && _previousActiveScene.isLoaded)
                    SceneManager.SetActiveScene(_previousActiveScene);

                EditorSceneManager.CloseScene(_editScene, true);
            }
            _editScene = default;
            _previousActiveScene = default;

            Changed?.Invoke();
        }

        internal static void Save()
        {
            _editor?.SaveNow();
        }

        internal static void NotifyEditorClosed(WorldMapSceneEditor editor)
        {
            if (_editor != editor)
                return;

            // Go through the formal Close path.
            Close();
        }

        // ─────────────────────────── Scene Locking ───────────────────────────

        private static void LockOtherScenes()
        {
            _lockedScenes.Clear();

            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var scene = SceneManager.GetSceneAt(i);
                if (!scene.IsValid() || !scene.isLoaded)
                    continue;
                if (scene == _editScene)
                    continue;
                if (SequenceStageContext.IsActive && scene == SequenceStageContext.EditScene)
                    continue;

                _lockedScenes.Add(scene);
                SetSceneObjectsNotEditable(scene, true);
            }
        }

        private static void UnlockOtherScenes()
        {
            foreach (var scene in _lockedScenes)
            {
                if (!scene.IsValid() || !scene.isLoaded)
                    continue;

                SetSceneObjectsNotEditable(scene, false);
            }
            _lockedScenes.Clear();
        }

        private static void SetSceneObjectsNotEditable(Scene scene, bool notEditable)
        {
            var roots = scene.GetRootGameObjects();
            if (roots == null) return;

            for (int i = 0; i < roots.Length; i++)
            {
                if (roots[i] == null) continue;
                SetNotEditableRecursive(roots[i].transform, notEditable);
            }
        }

        private static void SetNotEditableRecursive(Transform root, bool notEditable)
        {
            if (root == null) return;

            var go = root.gameObject;
            if (notEditable)
                go.hideFlags |= HideFlags.NotEditable;
            else
                go.hideFlags &= ~HideFlags.NotEditable;

            for (int i = 0; i < root.childCount; i++)
                SetNotEditableRecursive(root.GetChild(i), notEditable);
        }

        // ─────────────────────────── Selection Guard ───────────────────────────

        private static void OnSelectionChanged()
        {
            if (!IsActive) return;
            if (SequenceStageContext.IsActive) return;

            var selected = Selection.activeGameObject;
            if (selected == null) return;

            // Only block selection of scene objects that live outside the edit scene.
            if (selected.scene.IsValid() && selected.scene != _editScene)
            {
                Selection.activeGameObject = null;
                return;
            }

            if (selected.scene == _editScene && ToolManager.activeToolType == typeof(WorldMapBoundsTool))
                Selection.activeGameObject = null;
        }

        // ─────────────────── Exception Handling / Force Close ───────────────────

        private static void OnPlayModeStateChanged(PlayModeStateChange state)
        {
            if (SequenceStageContext.IsActive)
                return;

            HandlePlayModeStateChangeInternal(state);
        }

        internal static void HandlePlayModeStateChangeFromHigherPriorityStage(PlayModeStateChange state)
        {
            HandlePlayModeStateChangeInternal(state);
        }

        private static void HandlePlayModeStateChangeInternal(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.ExitingEditMode)
            {
                if (_editor == null)
                    return;

                // 저장되지 않은 변경이 있으면 저장 여부를 묻고, "취소"시 플레이 진입 자체를 중단
                if (_editor.HasUnsavedChanges())
                {
                    int choice = EditorUtility.DisplayDialogComplex(
                        "저장되지 않은 변경사항",
                        "월드맵 편집 중 저장되지 않은 변경사항이 있습니다.\n플레이 모드에 진입하면 편집이 종료됩니다.",
                        "저장 후 플레이",
                        "취소",
                        "저장하지 않고 플레이");

                    if (choice == 1) // 취소
                    {
                        EditorApplication.isPlaying = false;
                        return;
                    }

                    if (choice == 0) // 저장 후 플레이
                    {
                        _editor.SaveNow();
                    }

                    if (choice == 2) // 저장하지 않고 플레이 → 변경사항 되돌림
                    {
                        _editor.RevertUnsavedChanges();
                    }
                }

                Debug.LogWarning("[WorldMapStageContext] 플레이 모드 진입으로 월드맵 편집을 종료합니다.");
                ForceClose();
            }
            else if (state == PlayModeStateChange.EnteredEditMode)
            {
                // 플레이 모드 종료 후 고아 씬이 남아있을 수 있음
                CleanupOrphanEditScenes();
            }
        }

        private static void OnSceneClosing(UnityEngine.SceneManagement.Scene scene, bool removingScene)
        {
            // 편집 씬이 외부에서 닫히려 할 때 (다른 씬 열기 등)
            if (_editor != null && _editScene.IsValid() && scene == _editScene)
            {
                Debug.LogWarning("[WorldMapStageContext] 편집 씬이 외부에서 닫히고 있습니다. 편집을 강제 종료합니다.");
                ForceCloseWithoutSceneClose();
            }
        }

        private static void OnSceneClosed(UnityEngine.SceneManagement.Scene scene)
        {
            // 편집 씬이 이미 닫힌 후 정리
            if (_editor != null && !_editScene.IsValid())
            {
                ForceCloseWithoutSceneClose();
            }
        }

        // ─────────────── Scene Save 시 HideFlags 보호 ───────────────

        private static void OnSceneSaving(UnityEngine.SceneManagement.Scene scene, string path)
        {
            if (!IsActive)
                return;

            // 잠긴 씬이 저장되기 직전에 NotEditable 플래그를 제거하여
            // HideFlags 가 .unity 파일에 기록되지 않도록 한다.
            if (_lockedScenes.Contains(scene))
                SetSceneObjectsNotEditable(scene, false);
        }

        private static void OnSceneSaved(UnityEngine.SceneManagement.Scene scene)
        {
            if (!IsActive)
                return;

            // 저장 완료 후 다시 잠금 복원
            if (_lockedScenes.Contains(scene))
                SetSceneObjectsNotEditable(scene, true);
        }

        /// <summary>
        /// EditorApplication.update에서 호출 — 편집 씬이 예기치 않게 사라졌는지 확인.
        /// WorldMapSceneEditor.OnEditorUpdate에서도 데이터 null 체크를 하지만,
        /// 씬 자체가 사라지는 경우는 여기서 감지.
        /// </summary>
        internal static void ValidateEditSceneIntegrity()
        {
            if (_editor == null)
                return;

            // 편집 씬이 더 이상 유효하지 않거나 로드되지 않은 상태
            if (!_editScene.IsValid() || !_editScene.isLoaded)
            {
                Debug.LogWarning("[WorldMapStageContext] 편집 씬이 유효하지 않습니다. 편집을 강제 종료합니다.");
                ForceCloseWithoutSceneClose();
            }
        }

        /// <summary>
        /// 편집 종료 — additive scene도 함께 닫음.
        /// </summary>
        private static void ForceClose()
        {
            if (_editor == null) return;

            Selection.selectionChanged -= OnSelectionChanged;

            // Cleanup 없이 콜백만 해제 (다이얼로그 없이 즉시 종료)
            _editor.ForceCleanup();
            _editor = null;

            UnlockOtherScenes();

            if (_editScene.IsValid() && _editScene.isLoaded)
            {
                PurgeAndSaveEditScene(_editScene);

                if (_previousActiveScene.IsValid() && _previousActiveScene.isLoaded)
                    SceneManager.SetActiveScene(_previousActiveScene);

                EditorSceneManager.CloseScene(_editScene, true);
            }

            _editScene = default;
            _previousActiveScene = default;

            Changed?.Invoke();
        }

        /// <summary>
        /// 편집 종료 — scene은 이미 닫혔거나 닫히는 중이므로 CloseScene 호출 생략.
        /// </summary>
        private static void ForceCloseWithoutSceneClose()
        {
            if (_editor == null) return;

            Selection.selectionChanged -= OnSelectionChanged;

            _editor.ForceCleanup();
            _editor = null;

            UnlockOtherScenes();

            if (_previousActiveScene.IsValid() && _previousActiveScene.isLoaded)
                SceneManager.SetActiveScene(_previousActiveScene);

            _editScene = default;
            _previousActiveScene = default;

            Changed?.Invoke();
        }

        private static void CleanupOrphanEditScenes()
        {
            for (int i = SceneManager.sceneCount - 1; i >= 0; i--)
            {
                var scene = SceneManager.GetSceneAt(i);
                if (!scene.IsValid()) continue;

                // 이름 또는 경로로 edit scene 식별
                bool isEditScene = scene.name == WorldMapSceneEditor.kEditSceneName
                    || scene.path == kEditSceneAsset;

                if (isEditScene)
                {
                    Debug.LogWarning("[WorldMapStageContext] 고아 편집 씬이 감지되었습니다. 정리합니다.");
                    PurgeAndSaveEditScene(scene);
                    EditorSceneManager.CloseScene(scene, true);
                }
            }

            // 도메인 리로드 등으로 _lockedScenes 가 유실된 경우에도
            // 모든 열린 씬의 NotEditable 플래그를 제거하여 잔여 잠금 방지.
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var scene = SceneManager.GetSceneAt(i);
                if (scene.IsValid() && scene.isLoaded)
                    SetSceneObjectsNotEditable(scene, false);
            }
        }

        // ─────────────────── Edit Scene Asset Helpers ───────────────────

        /// <summary>
        /// Assets/_LocalOnly/WorldMapEdit.unity 파일이 없으면 빈 씬을 생성.
        /// </summary>
        private static void EnsureEditSceneAssetExists()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(kEditSceneAsset) != null)
                return;

            // 폴더 생성
            string fullDir = Path.Combine(Application.dataPath, "_LocalOnly");
            if (!Directory.Exists(fullDir))
            {
                Directory.CreateDirectory(fullDir);
                AssetDatabase.Refresh();
            }

            // 빈 씬을 만들어 저장
            var tempScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            EditorSceneManager.SaveScene(tempScene, kEditSceneAsset);
            EditorSceneManager.CloseScene(tempScene, true);
        }

        /// <summary>
        /// 씬 내부의 모든 루트 오브젝트를 제거하고 즉시 저장.
        /// 이전 세션이나 의도치 않은 저장으로 잔여 오브젝트가 남는 것을 방지.
        /// </summary>
        internal static void PurgeAndSaveEditScene(Scene scene)
        {
            if (!scene.IsValid() || !scene.isLoaded)
                return;

            var roots = scene.GetRootGameObjects();
            for (int i = roots.Length - 1; i >= 0; i--)
            {
                if (roots[i] != null)
                    UnityEngine.Object.DestroyImmediate(roots[i]);
            }

            // 씬 파일 경로가 있으면 빈 상태로 덮어쓰기
            if (!string.IsNullOrEmpty(scene.path))
                EditorSceneManager.SaveScene(scene, scene.path);
        }
    }
}
