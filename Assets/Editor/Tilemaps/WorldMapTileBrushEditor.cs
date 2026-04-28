#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.Tilemaps;

namespace GameFramework
{
    [CustomEditor(typeof(WorldMapTileBrush))]
    public sealed class WorldMapTileBrushEditor : GridBrushEditor
    {
    }
}
#endif
