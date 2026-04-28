using UnityEditor;
using UnityEditor.EditorTools;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Unity.Mathematics;
using Unity.Mathematics.Geometry;
using GameFramework;

namespace GameFramework.EditorTools
{
    [EditorTool("World Map Create Room Tool")]
    public class WorldMapCreateRoomTool : EditorTool
    {
        private const string kTargetActiveSceneName = "EditorScene";

        private bool _isDragging;
        private Vector3 _dragStartWorld;
        private Vector3 _dragCurrentWorld;

        public override GUIContent toolbarIcon => new GUIContent("+Room", "World Map Create Room Tool");

        public override bool IsAvailable()
        {
            return WorldMapToolContext.IsOverlayVisible && WorldMapStageContext.IsActive;
        }

        public override void OnToolGUI(EditorWindow window)
        {
            if (window is not SceneView)
                return;

            if (!IsAvailable())
            {
                SetMoveTool();
                return;
            }

            var data = WorldMapToolContext.CurrentData;
            if (data == null)
                return;

            Event e = Event.current;
            if (e == null)
                return;

            if (e.type == EventType.Layout)
                HandleUtility.AddDefaultControl(GUIUtility.GetControlID(FocusType.Passive));

            if (e.type == EventType.MouseDown && e.button != 0)
            {
                SetMoveTool();
                return;
            }

            if (e.type == EventType.MouseDown && e.button == 0)
            {
                _isDragging = true;
                _dragStartWorld = GuiToWorldOnZPlane(e.mousePosition, 0f);
                _dragCurrentWorld = _dragStartWorld;
                e.Use();
                SceneView.RepaintAll();
                return;
            }

            if (_isDragging && e.type == EventType.MouseDrag && e.button == 0)
            {
                _dragCurrentWorld = GuiToWorldOnZPlane(e.mousePosition, 0f);
                e.Use();
                SceneView.RepaintAll();
                return;
            }

            if (_isDragging && e.type == EventType.MouseUp && e.button == 0)
            {
                _dragCurrentWorld = GuiToWorldOnZPlane(e.mousePosition, 0f);
                _isDragging = false;

                TryCreateRoom(data, _dragStartWorld, _dragCurrentWorld);

                SetMoveTool();
                e.Use();
                SceneView.RepaintAll();
                return;
            }

            if (_isDragging && e.type == EventType.Repaint)
            {
                DrawPreview(data, _dragStartWorld, _dragCurrentWorld);
            }
        }

        private void TryCreateRoom(WorldMapData data, Vector3 a, Vector3 b)
        {
            NormalizeDragRect(data, a, b, out Vector3 min, out Vector3 max);

            var candidate = new MinMaxAABB(
                new float3(min.x, min.y, 0f),
                new float3(max.x, max.y, 0f)
            );

            if (WorldMapToolContext.OverlapsStrict2D(data, -1, candidate))
            {
                DebugUtill.Assert(false, "WorldMapCreateRoomTool - Room 데이터가 겹칩니다!");
                return;
            }

            int newRoomId = GetNextRoomId(data);
            string roomName = WorldMapRoomPrefabUtility.GetAvailableRoomName(data, newRoomId);

            var prefab = WorldMapRoomPrefabUtility.CreateRoomPrefabAsset(roomName, out string prefabErr);
            if (prefab == null)
            {
                DebugUtill.Assert(false, $"WorldMapCreateRoomTool - RoomPrefab 생성 실패: {prefabErr}");
                return;
            }

            var newRoom = new RoomData
            {
                _roomId = newRoomId,
                _roomName = roomName,
                _roomPrefab = prefab,
                _pivot = new Vector3(min.x, min.y, 0f),
                _bound = candidate,
            };

            Undo.RecordObject(data, "Create Room");

            int oldLen = data._rooms != null ? data._rooms.Length : 0;
            var newArr = new RoomData[oldLen + 1];
            if (oldLen > 0)
                System.Array.Copy(data._rooms, newArr, oldLen);
            newArr[oldLen] = newRoom;
            data._rooms = newArr;

            EditorUtility.SetDirty(data);

            WorldMapToolContext.SelectedRoomIndex = oldLen;
            WorldMapToolContext.NotifyChanged();
            WorldMapToolContext.NotifyBoundsChanged();
        }

        private static int GetNextRoomId(WorldMapData data)
        {
            int max = 0;
            if (data._rooms != null)
            {
                for (int i = 0; i < data._rooms.Length; i++)
                {
                    var r = data._rooms[i];
                    if (r == null) continue;
                    if (r._roomId > max)
                        max = r._roomId;
                }
            }
            return max + 1;
        }

        private static void DrawPreview(WorldMapData data, Vector3 a, Vector3 b)
        {
            NormalizeDragRect(data, a, b, out Vector3 min, out Vector3 max);

            Vector3 size = max - min;
            Vector3 center = (min + max) * 0.5f;
            size.z = 0.01f;

            Handles.color = new Color(0.2f, 1f, 0.2f, 1f);
            Handles.DrawWireCube(center, size);

            // Label: size (n x m) in tiles + bottom-left position.
            float tile = Mathf.Max(0.0001f, data._tileSize);
            float w = Mathf.Max(0f, max.x - min.x);
            float h = Mathf.Max(0f, max.y - min.y);

            int n = Mathf.Max(1, Mathf.RoundToInt(w / tile));
            int m = Mathf.Max(1, Mathf.RoundToInt(h / tile));

            var style = new GUIStyle(EditorStyles.boldLabel);
            style.normal.textColor = Color.white;

            Vector3 labelPos = new Vector3(min.x, max.y, 0f) + new Vector3(0f, tile * 0.25f, 0f);
            Handles.Label(labelPos, $"{n} x {m}\n({min.x:F2}, {min.y:F2})", style);
        }

        private static void NormalizeDragRect(WorldMapData data, Vector3 a, Vector3 b, out Vector3 min, out Vector3 max)
        {
            min = Vector3.Min(a, b);
            max = Vector3.Max(a, b);
            min.z = 0f;
            max.z = 0f;

            float tile = Mathf.Max(0.0001f, data._tileSize);
            min.x = Snap(min.x, tile);
            min.y = Snap(min.y, tile);
            max.x = Snap(max.x, tile);
            max.y = Snap(max.y, tile);

            if (max.x < min.x) (min.x, max.x) = (max.x, min.x);
            if (max.y < min.y) (min.y, max.y) = (max.y, min.y);

            float minSize = tile;
            if (max.x - min.x < minSize) max.x = min.x + minSize;
            if (max.y - min.y < minSize) max.y = min.y + minSize;
        }

        private static float Snap(float v, float tile)
        {
            return Mathf.Round(v / tile) * tile;
        }

        private static Vector3 GuiToWorldOnZPlane(Vector2 guiPos, float z)
        {
            Ray ray = HandleUtility.GUIPointToWorldRay(guiPos);

            float dz = ray.direction.z;
            if (Mathf.Abs(dz) < 1e-6f)
                return new Vector3(ray.origin.x, ray.origin.y, z);

            float t = (z - ray.origin.z) / dz;
            return ray.origin + ray.direction * t;
        }

        private static void SetMoveTool()
        {
            Tools.current = Tool.Move;
        }
    }
}
