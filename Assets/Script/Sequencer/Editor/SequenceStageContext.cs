using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using GameFramework.EditorTools;

namespace GameFramework.SequencerEditor
{
    [InitializeOnLoad]
    internal static class SequenceStageContext
    {
        private const string kEditSceneFolder = "Assets/_LocalOnly";
        private const string kEditSceneAsset = "Assets/_LocalOnly/SequenceEdit.unity";

        internal static bool IsActive => _editor != null && _editScene.IsValid() && _editScene.isLoaded;
        internal static event Action Changed;
        internal static event Action<GameObject> OwnedObjectCreated;

        private static SequenceSceneEditor _editor;
        private static Scene _editScene;
        private static Scene _previousActiveScene;

        internal static SequenceSceneEditor CurrentStage => _editor;
        internal static Scene EditScene => _editScene;

        static SequenceStageContext()
        {
            EditorApplication.delayCall += OnDomainReloadRecovery;
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
            EditorSceneManager.sceneClosing += OnSceneClosing;
            EditorSceneManager.sceneClosed += OnSceneClosed;
        }

        internal static void Open(SequenceAsset sequenceAsset)
        {
            if (sequenceAsset == null)
            {
                Close();
                return;
            }

            if (_editor != null)
            {
                _editor.SetSequence(sequenceAsset);
                if (_editScene.IsValid() && _editScene.isLoaded)
                    SceneManager.SetActiveScene(_editScene);
                return;
            }

            _previousActiveScene = SceneManager.GetActiveScene();

            EnsureEditSceneAssetExists();
            _editScene = EditorSceneManager.OpenScene(kEditSceneAsset, OpenSceneMode.Additive);
            PurgeAndSaveEditScene(_editScene);
            SceneManager.SetActiveScene(_editScene);

            Selection.selectionChanged += OnSelectionChanged;

            _editor = new SequenceSceneEditor();
            _editor.Init(_editScene, sequenceAsset);

            Changed?.Invoke();
        }

        internal static void Close()
        {
            if (_editor == null)
                return;

            Selection.selectionChanged -= OnSelectionChanged;

            _editor.Cleanup();
            _editor = null;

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

        internal static void Save()
        {
            _editor?.SaveNow();
            if (WorldMapStageContext.IsActive)
                WorldMapStageContext.Save();
        }

        internal static void RestoreEditSceneAsActive()
        {
            if (_editScene.IsValid() && _editScene.isLoaded)
                SceneManager.SetActiveScene(_editScene);
        }

        internal static void NotifyOwnedObjectCreated(GameObject targetObject)
        {
            if (targetObject == null)
                return;

            OwnedObjectCreated?.Invoke(targetObject);
        }

        internal static void ValidateEditSceneIntegrity()
        {
            if (_editor == null)
                return;

            if (!_editScene.IsValid() || !_editScene.isLoaded)
            {
                Debug.LogWarning("[SequenceStageContext] 편집 씬이 유효하지 않습니다. 편집을 강제 종료합니다.");
                ForceCloseWithoutSceneClose();
            }
        }

        private static void OnDomainReloadRecovery()
        {
            if (_editor != null)
                return;

            CleanupOrphanEditScenes();
        }

        private static void OnSelectionChanged()
        {
            if (!IsActive)
                return;

            GameObject selected = Selection.activeGameObject;
            if (selected == null)
                return;
            if (selected.scene == _editScene)
                return;
            if (WorldMapStageContext.IsActive && selected.scene == WorldMapStageContext.EditScene)
                return;

            if (selected.scene.IsValid())
                Selection.activeGameObject = null;
        }

        private static void OnPlayModeStateChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.ExitingEditMode)
            {
                if (_editor == null)
                    return;

                if (_editor.HasUnsavedChanges())
                {
                    int choice = EditorUtility.DisplayDialogComplex(
                        "저장되지 않은 변경사항",
                        "시퀀스 편집 중 저장되지 않은 변경사항이 있습니다.\n플레이 모드에 진입하면 편집이 종료됩니다.",
                        "저장 후 플레이",
                        "취소",
                        "저장하지 않고 플레이");

                    if (choice == 1)
                    {
                        EditorApplication.isPlaying = false;
                        return;
                    }

                    if (choice == 0)
                        _editor.SaveNow();

                    if (choice == 2)
                        _editor.RevertUnsavedChanges();
                }

                Debug.LogWarning("[SequenceStageContext] 플레이 모드 진입으로 시퀀스 편집을 종료합니다.");
                ForceClose();

                if (WorldMapStageContext.IsActive)
                    WorldMapStageContext.HandlePlayModeStateChangeFromHigherPriorityStage(state);

                return;
            }

            if (state == PlayModeStateChange.EnteredEditMode)
            {
                CleanupOrphanEditScenes();

                if (WorldMapStageContext.IsActive)
                    WorldMapStageContext.HandlePlayModeStateChangeFromHigherPriorityStage(state);
            }
        }

        private static void OnSceneClosing(Scene scene, bool removingScene)
        {
            if (_editor != null && _editScene.IsValid() && scene == _editScene)
            {
                Debug.LogWarning("[SequenceStageContext] 편집 씬이 외부에서 닫히고 있습니다. 편집을 강제 종료합니다.");
                ForceCloseWithoutSceneClose();
            }
        }

        private static void OnSceneClosed(Scene scene)
        {
            if (_editor != null && !_editScene.IsValid())
                ForceCloseWithoutSceneClose();
        }

        private static void ForceClose()
        {
            if (_editor == null)
                return;

            Selection.selectionChanged -= OnSelectionChanged;

            _editor.ForceCleanup();
            _editor = null;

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

        private static void ForceCloseWithoutSceneClose()
        {
            if (_editor == null)
                return;

            Selection.selectionChanged -= OnSelectionChanged;

            _editor.ForceCleanup();
            _editor = null;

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
                Scene scene = SceneManager.GetSceneAt(i);
                if (!scene.IsValid())
                    continue;

                bool isEditScene = scene.name == SequenceSceneEditor.kEditSceneName || scene.path == kEditSceneAsset;
                if (!isEditScene)
                    continue;

                Debug.LogWarning("[SequenceStageContext] 고아 편집 씬이 감지되었습니다. 정리합니다.");
                PurgeAndSaveEditScene(scene);
                EditorSceneManager.CloseScene(scene, true);
            }
        }

        private static void EnsureEditSceneAssetExists()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(kEditSceneAsset) != null)
                return;

            string fullDir = Path.Combine(Application.dataPath, "_LocalOnly");
            if (!Directory.Exists(fullDir))
            {
                Directory.CreateDirectory(fullDir);
                AssetDatabase.Refresh();
            }

            Scene tempScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            EditorSceneManager.SaveScene(tempScene, kEditSceneAsset);
            EditorSceneManager.CloseScene(tempScene, true);
        }

        internal static void PurgeAndSaveEditScene(Scene scene)
        {
            if (!scene.IsValid() || !scene.isLoaded)
                return;

            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = roots.Length - 1; i >= 0; i--)
            {
                if (roots[i] != null)
                    UnityEngine.Object.DestroyImmediate(roots[i]);
            }

            if (!string.IsNullOrEmpty(scene.path))
                EditorSceneManager.SaveScene(scene, scene.path);
        }
    }
}