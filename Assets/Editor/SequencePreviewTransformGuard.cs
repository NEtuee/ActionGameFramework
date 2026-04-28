using System;
using System.Collections.Generic;
using UnityEditor;
using GameFramework.SequencerEditor;

namespace GameFramework
{
    internal static class SequencePreviewTransformGuard
    {
        private static readonly HashSet<SequenceAsset> s_activeSequenceAssets = new HashSet<SequenceAsset>();

        internal static bool IsActive(SequenceAsset sequenceAsset)
        {
            return sequenceAsset != null && s_activeSequenceAssets.Contains(sequenceAsset);
        }

        internal static void BeginPreview(SequenceAsset sequenceAsset)
        {
            if (sequenceAsset == null)
                return;
            if (s_activeSequenceAssets.Contains(sequenceAsset))
                return;

            SequenceBindingDefaultStateEditorUtility.CaptureCurrentDefaults(sequenceAsset);
            s_activeSequenceAssets.Add(sequenceAsset);
        }

        internal static void RestorePreviewTransforms(SequenceAsset sequenceAsset)
        {
            if (sequenceAsset == null)
                return;
            if (s_activeSequenceAssets.Contains(sequenceAsset) == false)
                return;

            SequenceBindingDefaultStateEditorUtility.RestoreCurrentDefaults(sequenceAsset);
        }

        internal static void EndPreview(SequenceAsset sequenceAsset)
        {
            if (sequenceAsset == null)
                return;
            if (s_activeSequenceAssets.Contains(sequenceAsset) == false)
                return;

            SequenceBindingDefaultStateEditorUtility.RestoreCurrentDefaults(sequenceAsset);
            s_activeSequenceAssets.Remove(sequenceAsset);
        }
    }
}