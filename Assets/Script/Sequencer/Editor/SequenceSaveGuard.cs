using System.Linq;
using UnityEditor;
using GameFramework.EditorTools;

namespace GameFramework.SequencerEditor
{
    internal sealed class SequenceSaveGuard : AssetModificationProcessor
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

            if (!SequenceStageContext.IsActive)
                return;
            if (_saving || SequenceSceneEditor.IsSaving || WorldMapSceneEditor.IsSaving)
                return;

            if (EditorApplication.isUpdating)
            {
                QueueDeferredSave();
                return;
            }

            _saving = true;
            try
            {
                SequenceStageContext.Save();
            }
            finally
            {
                _saving = false;
            }
        }

        private static string[] OnWillSaveAssets(string[] paths)
        {
            if (!SequenceStageContext.IsActive)
                return paths;

            string sequenceEditPath = SequenceStageContext.EditScene.IsValid() && !string.IsNullOrEmpty(SequenceStageContext.EditScene.path)
                ? SequenceStageContext.EditScene.path
                : null;
            string worldMapEditPath = WorldMapStageContext.IsActive && WorldMapStageContext.EditScene.IsValid() && !string.IsNullOrEmpty(WorldMapStageContext.EditScene.path)
                ? WorldMapStageContext.EditScene.path
                : null;

            bool containsSequenceEditScenePath = !string.IsNullOrEmpty(sequenceEditPath) && paths != null && paths.Contains(sequenceEditPath);
            bool containsWorldMapEditScenePath = !string.IsNullOrEmpty(worldMapEditPath) && paths != null && paths.Contains(worldMapEditPath);

            if (containsSequenceEditScenePath)
                paths = paths.Where(path => path != sequenceEditPath).ToArray();
            if (containsWorldMapEditScenePath)
                paths = paths.Where(path => path != worldMapEditPath).ToArray();

            if (containsSequenceEditScenePath == false && containsWorldMapEditScenePath == false)
                return paths;
            if (_saving || _queued || SequenceSceneEditor.IsSaving || WorldMapSceneEditor.IsSaving)
                return paths;

            QueueDeferredSave();
            return paths;
        }
    }
}