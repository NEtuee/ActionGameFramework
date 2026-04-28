using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

namespace GameFramework.EditorTools
{
    public class WorldMapNavBakeOptionsWindow : EditorWindow
    {
        private const float kDefaultMaxHorizontalTiles = 5f;
        private const float kDefaultMaxVerticalTiles = 5f;
        private const float kDefaultAirCellSize = 0.5f;
        private const int kDefaultAirChunkCellCount = 16;

        private WorldMapData _data;
        private float _maxHorizontalTiles = kDefaultMaxHorizontalTiles;
        private float _maxVerticalTiles = kDefaultMaxVerticalTiles;
        private float _airCellSize = kDefaultAirCellSize;
        private int _airChunkCellCount = kDefaultAirChunkCellCount;
        private LayerMask _airBakeLayerMask = 0;

        public static void Open(WorldMapData data)
        {
            if (data == null)
                return;

            var window = GetWindow<WorldMapNavBakeOptionsWindow>(true, "네비 베이크 옵션", true);
            window._data = data;
            window._airBakeLayerMask = GetDefaultAirBakeLayerMask();
            window.minSize = new Vector2(320f, 220f);
            window.maxSize = new Vector2(640f, 360f);
            window.ShowUtility();
        }

        private void OnGUI()
        {
            if (_data == null)
            {
                EditorGUILayout.HelpBox("WorldMapData가 없습니다.", MessageType.Warning);
                return;
            }

            EditorGUILayout.LabelField("베이크 옵션", EditorStyles.boldLabel);
            using (new EditorGUILayout.VerticalScope("box"))
            {
                EditorGUILayout.LabelField("지상 네비", EditorStyles.miniBoldLabel);
                _maxHorizontalTiles = EditorGUILayout.FloatField("최대 가로 연결 (타일)", _maxHorizontalTiles);
                _maxVerticalTiles = EditorGUILayout.FloatField("최대 세로 연결 (타일)", _maxVerticalTiles);

                GUILayout.Space(4f);
                EditorGUILayout.LabelField("공중 네비", EditorStyles.miniBoldLabel);
                _airCellSize = EditorGUILayout.FloatField("셀 크기", _airCellSize);
                _airChunkCellCount = EditorGUILayout.IntField("청크 셀 개수", _airChunkCellCount);
                _airBakeLayerMask = DrawLayerMaskField("충돌 레이어", _airBakeLayerMask);
            }

            GUILayout.Space(6);

            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.FlexibleSpace();

                if (GUILayout.Button("베이크", GUILayout.Width(120f)))
                {
                    float maxH = Mathf.Max(0f, _maxHorizontalTiles);
                    float maxV = Mathf.Max(0f, _maxVerticalTiles);
                    float airCellSize = Mathf.Max(0.01f, _airCellSize);
                    int airChunkCellCount = Mathf.Max(1, _airChunkCellCount);

                    PathfindUtill.BakeWorldNav(_data, maxH, maxV, airCellSize, airChunkCellCount, _airBakeLayerMask);
                    EditorUtility.SetDirty(_data);
                    Close();
                }
            }
        }

        private static LayerMask GetDefaultAirBakeLayerMask()
        {
            int layerMask = 0;
            TryAddLayer(ref layerMask, "Terrain");
            TryAddLayer(ref layerMask, "Platform");
            return layerMask;
        }

        private static void TryAddLayer(ref int layerMask, string layerName)
        {
            int layer = LayerMask.NameToLayer(layerName);
            if (layer >= 0)
                layerMask |= 1 << layer;
        }

        private static LayerMask DrawLayerMaskField(string label, LayerMask layerMask)
        {
            string[] layerNames = InternalEditorUtility.layers;
            int concatenatedMask = 0;

            for (int i = 0; i < layerNames.Length; i++)
            {
                int layer = LayerMask.NameToLayer(layerNames[i]);
                if (layer < 0)
                    continue;

                if ((layerMask.value & (1 << layer)) != 0)
                    concatenatedMask |= 1 << i;
            }

            concatenatedMask = EditorGUILayout.MaskField(label, concatenatedMask, layerNames);

            int resolvedMask = 0;
            for (int i = 0; i < layerNames.Length; i++)
            {
                if ((concatenatedMask & (1 << i)) == 0)
                    continue;

                int layer = LayerMask.NameToLayer(layerNames[i]);
                if (layer < 0)
                    continue;

                resolvedMask |= 1 << layer;
            }

            return resolvedMask;
        }
    }
}
