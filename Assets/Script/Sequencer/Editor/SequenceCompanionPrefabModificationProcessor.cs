using UnityEditor;

namespace GameFramework.SequencerEditor
{
    internal sealed class SequenceCompanionPrefabModificationProcessor : AssetModificationProcessor
    {
        private static AssetDeleteResult OnWillDeleteAsset(string assetPath, RemoveAssetOptions options)
        {
            SequenceCompanionPrefabUtility.DeleteCompanionPrefabForSequence(assetPath);
            return AssetDeleteResult.DidNotDelete;
        }
    }
}