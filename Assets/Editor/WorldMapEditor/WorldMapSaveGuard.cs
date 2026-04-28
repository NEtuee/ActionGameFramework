using UnityEditor;
using System.Linq;
using GameFramework.SequencerEditor;

namespace GameFramework.EditorTools
{
    /// <summary>
    /// Safety net that prevents Unity from saving the temporary edit scene to disk.
    /// When the world map editor is active, Ctrl+S triggers custom prefab + data save
    /// via HandleInput in WorldMapSceneEditor. This processor catches any save attempts
    /// that bypass the SceneView event system (e.g., File > Save from the menu bar
    /// when SceneView is not focused).
    /// </summary>
    internal class WorldMapSaveGuard : AssetModificationProcessor
    {
        private static bool _saving;
        private static bool _queued;

        private static void QueueDeferredSave()
        {
            if (_queued)
                return;

            _queued = true;
            EditorApplication.delayCall += DeferredSaveTick;
        }

        private static void DeferredSaveTick()
        {
            _queued = false;

            if (!WorldMapStageContext.IsActive)
                return;

            if (_saving || WorldMapSceneEditor.IsSaving)
                return;

            // Asset importing/refresh can span multiple frames. If Unity is still
            // updating, defer again to avoid restricted AssetDatabase operations.
            if (EditorApplication.isUpdating)
            {
                QueueDeferredSave();
                return;
            }

            _saving = true;
            try
            {
                WorldMapStageContext.Save();
            }
            finally
            {
                _saving = false;
            }
        }

        static string[] OnWillSaveAssets(string[] paths)
        {
            if (!WorldMapStageContext.IsActive)
                return paths;

            var editScene = WorldMapStageContext.EditScene;
            string editPath = (editScene.IsValid() && !string.IsNullOrEmpty(editScene.path))
                ? editScene.path
                : null;

            bool containsEditScenePath = !string.IsNullOrEmpty(editPath)
                && paths != null
                && paths.Contains(editPath);

            if (containsEditScenePath)
                paths = paths.Where(p => p != editPath).ToArray();

            if (SequenceStageContext.IsActive)
                return paths;

            // If this save request is unrelated to the edit scene (e.g. user drags a scene
            // object into the Project window to create a prefab), don't trigger SaveNow().
            if (!containsEditScenePath)
                return paths;

            // Re-entrancy guard (SaveNow -> AssetDatabase.SaveAssets -> OnWillSaveAssets).
            if (_saving)
                return paths;

            // If SaveNow() is already running (e.g. triggered by HandleInput),
            // its internal AssetDatabase.SaveAssets() will re-enter here.
            // Skip to avoid duplicate room prefab saves.
            if (WorldMapSceneEditor.IsSaving)
                return paths;

            // Avoid doing heavy asset operations during Unity's save/import pipeline.
            // Defer the custom save to the next editor tick.
            if (_queued)
                return paths;

            QueueDeferredSave();

            // Let other assets (scripts, non-edit scenes, etc.) save normally.
            return paths;
        }
    }
}
