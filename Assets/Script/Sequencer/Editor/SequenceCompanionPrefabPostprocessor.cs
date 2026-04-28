using UnityEditor;

namespace GameFramework.SequencerEditor
{
    internal sealed class SequenceCompanionPrefabPostprocessor : AssetPostprocessor
    {
        private static void OnPostprocessAllAssets(
            string[] importedAssets,
            string[] deletedAssets,
            string[] movedAssets,
            string[] movedFromAssetPaths)
        {
            SequenceCompanionPrefabUtility.SyncImportedOrMovedSequenceAssets(importedAssets, movedAssets, movedFromAssetPaths);
        }
    }
}