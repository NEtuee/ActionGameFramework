using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Unity.Mathematics.Geometry;
using GameFramework;
using UnityEngine.Rendering;
using System.Collections.Generic;

namespace GameFramework.EditorTools
{
    internal static class WorldMapToolDrawer
    {
        private const string kTargetActiveSceneName = "EditorScene";
        private static readonly List<WorldMapRoomOverlapRegion> _overlapRegions = new List<WorldMapRoomOverlapRegion>();
        private static readonly HashSet<int> _overlapRoomIndices = new HashSet<int>();

        private static void DrawArrow(Vector3 from, Vector3 to, float thickness, float headLength)
        {
            Handles.DrawAAPolyLine(thickness, from, to);

            Vector3 dir = to - from;
            float len = dir.magnitude;
            if (len <= 0.0001f)
                return;

            dir /= len;

            // 2D(XY) 기준 화살촉
            Vector3 right = new Vector3(-dir.y, dir.x, 0f);

            float headWidth = headLength * 0.3f;
            Vector3 tip = to;
            Vector3 baseCenter = to - dir * headLength;
            Vector3 a = baseCenter + right * headWidth;
            Vector3 b = baseCenter - right * headWidth;

            Handles.DrawAAConvexPolygon(tip, a, b);
        }


        public static void OnAttach()
        {
            SceneView.duringSceneGui += OnSceneGUI;
            SceneView.RepaintAll();
        }

        public static void OnDetach()
        {
            SceneView.duringSceneGui -= OnSceneGUI;
            SceneView.RepaintAll();
        }

        private static void OnSceneGUI(SceneView view)
        {
            if (WorldMapStageContext.IsActive == false)
                return;

            var data = WorldMapToolContext.CurrentData;
            if (data == null || data._rooms == null) 
                return;

            WorldMapRoomOverlapUtility.CollectOverlapRegions(data, _overlapRegions);
            RefreshOverlapRoomIndices();

            //HandleCtrlClickSelectRoom(data);
            DrawRoomBounds(data);
            DrawOverlapAreas(data);
            DrawNavBakeDebug(data);
            DrawNavPathDebug(data);
            DrawCameraBoundsAtMouse(view);
        }

        
        private static void DrawNavBakeDebug(WorldMapData data)
        {
            bool showGroundNav = WorldMapToolContext.ShowGroundNavBake;
            bool showAirNav = WorldMapToolContext.ShowAirNavBake;
            if (showGroundNav == false && showAirNav == false)
                return;
                
            for (int i = 0; i < data._rooms.Length; i++)
            {
                var room = data._rooms[i];
                if (room == null) continue;

                Vector3 pivot = room.GetRoomPosition();

                if (showGroundNav && room._navBakeData._groundSegments != null)
                {
                    foreach(var item in room._navBakeData._groundSegments)
                    {
                        Vector3 a = pivot + new Vector3(item._start.x, item._start.y + 0.1f);
                        Vector3 b = pivot + new Vector3(item._end.x, item._end.y + 0.1f);

                        Handles.color = Color.green;
                        Handles.DrawAAPolyLine(4f, a, b);
                    }

                    if (room._navBakeData._jumpEdges != null && room._navBakeData._jumpEdges.Length > 0)
                    {
                        for (int e = 0; e < room._navBakeData._jumpEdges.Length; e++)
                        {
                            var edge = room._navBakeData._jumpEdges[e];
                            int fromIdx = edge._fromGroundIndex;
                            int toIdx = edge._toGroundIndex;
                            if (fromIdx < 0 || fromIdx >= room._navBakeData._groundSegments.Length)
                                continue;
                            if (toIdx < 0 || toIdx >= room._navBakeData._groundSegments.Length)
                                continue;

                            var fromSeg = room._navBakeData._groundSegments[fromIdx];
                            var toSeg = room._navBakeData._groundSegments[toIdx];

                            Vector3 fromPoint = pivot + (Vector3)(Vector2.Lerp(fromSeg._start, fromSeg._end, Mathf.Clamp01(edge._fromRate)));
                            Vector3 toPoint = pivot + (Vector3)(Vector2.Lerp(toSeg._start, toSeg._end, Mathf.Clamp01(edge._toRate)));

                            fromPoint.y += 0.15f;
                            toPoint.y += 0.15f;

                            Handles.color = new Color(1f, 0.3f, 0.9f, 0.9f);
                            DrawArrow(fromPoint, toPoint, 2f, 0.25f);
                            DrawArrow(toPoint, fromPoint, 2f, 0.25f);
                        }
                    }
                }

                if (showAirNav)
                    DrawAirNavBakeDebug(room, pivot);
            }
        }

        private static void DrawAirNavBakeDebug(RoomData room, Vector3 pivot)
        {
            RoomAirNavBakeData airNav = room._navBakeData._airNavBakeData;
            if (airNav.IsValid == false)
                return;

            var prevZTest = Handles.zTest;
            var prevColor = Handles.color;
            Handles.zTest = CompareFunction.Always;
            Color chunkOutline = new Color(0.15f, 1f, 0.35f, 0.85f);
            Color blockedCellFill = new Color(1f, 0.15f, 0.15f, 0.4f);
            Color blockedCellOutline = new Color(1f, 0.1f, 0.1f, 0.75f);

            try
            {
                for (int chunkY = 0; chunkY < airNav._chunkCountY; chunkY++)
                {
                    for (int chunkX = 0; chunkX < airNav._chunkCountX; chunkX++)
                    {
                        if (airNav.TryGetChunk(chunkX, chunkY, out AirNavChunkBakeData chunk) == false)
                            continue;

                        if (chunk._state == AirNavChunkState.Outside)
                            continue;

                        Rect chunkRect = GetAirNavChunkWorldRect(in airNav, pivot, chunkX, chunkY);
                        Handles.color = chunkOutline;
                        Handles.DrawAAPolyLine(2f, GetRectLoopVertices(chunkRect));

                        if (chunk._state != AirNavChunkState.Mixed)
                            continue;

                        DrawAirNavBlockedCells(in airNav, pivot, chunkX, chunkY, in chunk, blockedCellFill, blockedCellOutline);
                    }
                }
            }
            finally
            {
                Handles.zTest = prevZTest;
                Handles.color = prevColor;
            }
        }

        private static void DrawAirNavBlockedCells(
            in RoomAirNavBakeData airNav,
            Vector3 pivot,
            int chunkX,
            int chunkY,
            in AirNavChunkBakeData chunk,
            Color fillColor,
            Color outlineColor)
        {
            for (int localY = 0; localY < airNav._chunkCellCountY; localY++)
            {
                for (int localX = 0; localX < airNav._chunkCellCountX; localX++)
                {
                    int cellX = chunkX * airNav._chunkCellCountX + localX;
                    int cellY = chunkY * airNav._chunkCellCountY + localY;
                    if (cellX >= airNav._cellCountX || cellY >= airNav._cellCountY)
                        continue;

                    if (airNav.TryGetChunkBlockedCell(in chunk, localX, localY, out bool blocked) == false || blocked == false)
                        continue;

                    Rect cellRect = GetAirNavCellWorldRect(in airNav, pivot, cellX, cellY);
                    Handles.DrawSolidRectangleWithOutline(GetRectVertices(cellRect), fillColor, outlineColor);
                }
            }
        }

        private static Rect GetAirNavChunkWorldRect(in RoomAirNavBakeData airNav, Vector3 pivot, int chunkX, int chunkY)
        {
            int startCellX = chunkX * airNav._chunkCellCountX;
            int startCellY = chunkY * airNav._chunkCellCountY;
            int widthCellCount = Mathf.Min(airNav._chunkCellCountX, airNav._cellCountX - startCellX);
            int heightCellCount = Mathf.Min(airNav._chunkCellCountY, airNav._cellCountY - startCellY);

            Vector2 min = airNav._origin + new Vector2(startCellX * airNav._cellSize, startCellY * airNav._cellSize);
            Vector2 size = new Vector2(widthCellCount * airNav._cellSize, heightCellCount * airNav._cellSize);
            return new Rect(min + (Vector2)pivot, size);
        }

        private static Rect GetAirNavCellWorldRect(in RoomAirNavBakeData airNav, Vector3 pivot, int cellX, int cellY)
        {
            Vector2 min = airNav._origin + new Vector2(cellX * airNav._cellSize, cellY * airNav._cellSize);
            return new Rect(min + (Vector2)pivot, new Vector2(airNav._cellSize, airNav._cellSize));
        }

        private static Vector3[] GetRectVertices(Rect rect)
        {
            return new[]
            {
                new Vector3(rect.xMin, rect.yMin, 0f),
                new Vector3(rect.xMax, rect.yMin, 0f),
                new Vector3(rect.xMax, rect.yMax, 0f),
                new Vector3(rect.xMin, rect.yMax, 0f),
            };
        }

        private static Vector3[] GetRectLoopVertices(Rect rect)
        {
            return new[]
            {
                new Vector3(rect.xMin, rect.yMin, 0f),
                new Vector3(rect.xMax, rect.yMin, 0f),
                new Vector3(rect.xMax, rect.yMax, 0f),
                new Vector3(rect.xMin, rect.yMax, 0f),
                new Vector3(rect.xMin, rect.yMin, 0f),
            };
        }

        private static void DrawNavPathDebug(WorldMapData data)
        {
            if (!NavPathDebug.TryGetDebugPath(out int roomId, out var segments))
                return;

            var room = data.FindRoomDataById(roomId);
            if (room == null)
                return;

            Vector3 pivot = room.GetRoomPosition();

            var prev = Handles.color;

            for (int i = 0; i < segments.Count; i++)
            {
                var seg = segments[i];
                Vector3 a = pivot + (Vector3)seg._from + Vector3.up * 0.2f;
                Vector3 b = pivot + (Vector3)seg._to + Vector3.up * 0.2f;

                if (seg._type == NavPathStepType.Walk)
                {
                    Handles.color = new Color(0.2f, 0.9f, 1f, 0.9f);
                    Handles.DrawAAPolyLine(4f, a, b);
                }
                else
                {
                    Handles.color = new Color(1f, 0.6f, 0.1f, 0.9f);
                    DrawParabola(a, seg._initialVelocity, seg._gravity, seg._duration, 18);

                    if (seg._hasRanges)
                    {
                        float takeoffY = pivot.y + seg._from.y + 0.12f;
                        float landingY = pivot.y + seg._to.y + 0.12f;

                        Vector3 tA = new Vector3(pivot.x + seg._takeoffRangeMinX, takeoffY, 0f);
                        Vector3 tB = new Vector3(pivot.x + seg._takeoffRangeMaxX, takeoffY, 0f);
                        Vector3 lA = new Vector3(pivot.x + seg._landingRangeMinX, landingY, 0f);
                        Vector3 lB = new Vector3(pivot.x + seg._landingRangeMaxX, landingY, 0f);

                        Handles.color = new Color(0.2f, 0.9f, 0.9f, 0.9f);
                        Handles.DrawAAPolyLine(3f, tA, tB);

                        Handles.color = new Color(1f, 0.3f, 0.9f, 0.9f);
                        Handles.DrawAAPolyLine(3f, lA, lB);
                    }
                }
            }

            Handles.color = prev;
        }

        private static void DrawParabola(Vector3 start, Vector2 initialVelocity, float gravity, float duration, int segments)
        {
            if (duration <= 0f || segments < 2)
                return;

            int count = Mathf.Max(2, segments);
            Vector3[] points = new Vector3[count + 1];

            for (int i = 0; i <= count; i++)
            {
                float t = duration * (i / (float)count);
                float x = start.x + initialVelocity.x * t;
                float y = start.y + initialVelocity.y * t - 0.5f * gravity * t * t;
                points[i] = new Vector3(x, y, start.z);
            }

            Handles.DrawAAPolyLine(3f, points);
        }


        private static void DrawRoomBounds(WorldMapData data)
        {
            int selectedIdx = Mathf.Clamp(WorldMapToolContext.SelectedRoomIndex, 0, data._rooms.Length - 1);

            // For neighbor lookups
            var roomById = new Dictionary<int, RoomData>(data._rooms.Length);
            for (int i = 0; i < data._rooms.Length; i++)
            {
                var r = data._rooms[i];
                if (r == null)
                    continue;

                roomById[r._roomId] = r;
            }

            for (int i = 0; i < data._rooms.Length; i++)
            {
                var r = data._rooms[i];
                if (r == null) continue;

                bool misaligned = IsBoundMisaligned(r._bound, data._tileSize);
                bool hasOverlap = _overlapRoomIndices.Contains(i);

                if (hasOverlap)
                    Handles.color = new Color(1f, 0.1f, 0.1f, 1f);
                else if (misaligned)
                    Handles.color = WorldMapToolContext.kMisalignedBoundColor;
                else
                    Handles.color = (i == selectedIdx)
                        ? WorldMapToolContext.kSelectedBoundColor
                        : WorldMapToolContext.kBoundColor;

                if (r._outlineVertices != null && r._outlineVertices.Count >= 3)
                {
                    DrawOutlinePolygon(r._outlineVertices, (Unity.Mathematics.float3)r.GetRoomPosition());
                }
                else
                {
                    var (c, s) = ToCenterSize(r._bound);
                    Handles.DrawWireCube(c, s);
                }

                var (labelCenter, labelSize) = ToCenterSize(r._bound);
                Handles.color = new Color(1f, 1f, 1f, 0.9f);

                if (hasOverlap)
                {
                    var overlapStyle = new GUIStyle(GUI.skin.label)
                    {
                        fontSize = 16,
                        normal = { textColor = new Color(1f, 0.1f, 0.1f, 1f) }
                    };
                    Handles.Label(labelCenter + new Vector3(0f, labelSize.y * 0.5f + 0.2f, 0f), $"{r._roomName} ({r._roomId})", overlapStyle);
                }
                else if (i == selectedIdx)
                {
                    var boldStyle = new GUIStyle(GUI.skin.label)
                    {
                        fontStyle = FontStyle.Bold,
                        fontSize = 16,
                        normal = { textColor = WorldMapToolContext.kSelectedBoundColor }
                    };
                    Handles.Label(labelCenter + new Vector3(0f, labelSize.y * 0.5f + 0.2f, 0f), $"{r._roomName} ({r._roomId})", boldStyle);
                }
                else
                {
                    Handles.Label(labelCenter + new Vector3(0f, labelSize.y * 0.5f + 0.2f, 0f), $"{r._roomName} ({r._roomId})");
                }
            }

            DrawAdjacencyOverlay(data, selectedIdx, roomById);
        }

        private static void DrawOverlapAreas(WorldMapData data)
        {
            if (_overlapRegions.Count == 0)
                return;

            var prevZTest = Handles.zTest;
            var prevColor = Handles.color;
            Handles.zTest = CompareFunction.Always;

            Color fillColor = new Color(1f, 0.15f, 0.15f, 0.32f);
            Color outlineColor = new Color(1f, 0.1f, 0.1f, 0.85f);

            try
            {
                for (int i = 0; i < _overlapRegions.Count; i++)
                {
                    Rect rect = _overlapRegions[i]._rect;
                    Vector3[] vertices =
                    {
                        new Vector3(rect.xMin, rect.yMin, 0f),
                        new Vector3(rect.xMax, rect.yMin, 0f),
                        new Vector3(rect.xMax, rect.yMax, 0f),
                        new Vector3(rect.xMin, rect.yMax, 0f),
                    };

                    Handles.DrawSolidRectangleWithOutline(vertices, fillColor, outlineColor);
                }
            }
            finally
            {
                Handles.zTest = prevZTest;
                Handles.color = prevColor;
            }
        }

        private static void RefreshOverlapRoomIndices()
        {
            _overlapRoomIndices.Clear();

            for (int i = 0; i < _overlapRegions.Count; i++)
            {
                _overlapRoomIndices.Add(_overlapRegions[i]._roomIndexA);
                _overlapRoomIndices.Add(_overlapRegions[i]._roomIndexB);
            }
        }

        private static void DrawAdjacencyOverlay(WorldMapData data, int selectedIdx, Dictionary<int, RoomData> roomById)
        {
            if (data == null || data._rooms == null || data._rooms.Length == 0)
                return;

            int selectedRoomId = -1;
            if (selectedIdx >= 0 && selectedIdx < data._rooms.Length && data._rooms[selectedIdx] != null)
                selectedRoomId = data._rooms[selectedIdx]._roomId;

            var prevZTest = Handles.zTest;
            Handles.zTest = CompareFunction.Always;
            try
            {
                for (int i = 0; i < data._rooms.Length; i++)
                {
                    var r = data._rooms[i];
                    if (r == null || r._neighbors == null || r._neighbors.Count == 0)
                        continue;

                    bool isSelected = r._roomId == selectedRoomId;
                    Color linkColor = isSelected
                        ? new Color(1f, 0.85f, 0.15f, 0.95f)
                        : new Color(0.15f, 1f, 1f, 0.65f);

                    float thickness = isSelected ? 5f : 3f;

                    for (int n = 0; n < r._neighbors.Count; n++)
                    {
                        var link = r._neighbors[n];
                        if (!roomById.TryGetValue(link._toRoomId, out var toRoom) || toRoom == null)
                            continue;

                        Vector3 a;
                        Vector3 b;

                        // Draw a segment directly on the shared boundary on the "from" room side.
                        // Left/Right: x = plane, y = [sharedMin..sharedMax]
                        // Up/Down:   y = plane, x = [sharedMin..sharedMax]
                        const float z = 0f;
                        switch (link._boundary)
                        {
                            case RoomBoundary.Left:
                            case RoomBoundary.Right:
                                a = new Vector3(link._plane, link._sharedMin, z);
                                b = new Vector3(link._plane, link._sharedMax, z);
                                break;

                            case RoomBoundary.Down:
                            case RoomBoundary.Up:
                                a = new Vector3(link._sharedMin, link._plane, z);
                                b = new Vector3(link._sharedMax, link._plane, z);
                                break;

                            default:
                                continue;
                        }

                        Handles.color = linkColor;
                        Handles.DrawAAPolyLine(thickness, a, b);
                    }
                }
            }
            finally
            {
                Handles.zTest = prevZTest;
            }
        }

        private static void DrawOutlinePolygon(List<Vector2> vertices, Unity.Mathematics.float3 boundMin)
        {
            if (vertices == null || vertices.Count < 2)
                return;

            int count = vertices.Count;
            var points = new Vector3[count + 1];
            for (int i = 0; i < count; i++)
                points[i] = new Vector3(vertices[i].x + boundMin.x, vertices[i].y + boundMin.y, 0f);
            points[count] = points[0];

            Handles.DrawAAPolyLine(2.5f, points);
        }

        // private static void HandleCtrlClickSelectRoom(WorldMapData data)
        // {
        //     Event e = Event.current;
        //     if (e == null) return;

        //     if (e.type != EventType.MouseDown || e.button != 0 || !e.control)
        //         return;

        //     Vector3 world = GuiToWorldOnZPlane(e.mousePosition, 0f);

        //     int hitIndex = -1;
        //     for (int i = 0; i < data._rooms.Length; i++)
        //     {
        //         var r = data._rooms[i];
        //         if (r == null) continue;

        //         if (Contains2D(r._bound, world))
        //         {
        //             hitIndex = i;
        //             break;
        //         }
        //     }

        //     if (hitIndex >= 0)
        //     {
        //         WorldMapToolContext.SelectedRoomIndex = hitIndex;
        //         SceneView.RepaintAll();
        //         e.Use();
        //     }
        // }

        private static void DrawCameraBoundsAtMouse(SceneView view)
        {
            if (!WorldMapToolContext.ShowCameraBounds)
                return;

            Event e = Event.current;
            if (e == null)
                return;

            Vector3 mouseWorld = GuiToWorldOnZPlane(e.mousePosition, 0f);

            float orthoSize = 5f;
            float aspect = 16f / 9f;

            Camera mainCam = Camera.main;
            if (mainCam != null && mainCam.orthographic)
            {
                orthoSize = mainCam.orthographicSize;
                aspect = mainCam.aspect;
            }

            float halfH = orthoSize;
            float halfW = orthoSize * aspect;

            // 선택된 Room의 bound 안으로 카메라 중심을 클램프
            bool overflowX = false;
            bool overflowY = false;
            var data = WorldMapToolContext.CurrentData;
            if (data != null && WorldMapToolContext.TryGetSelectedRoom(out var selectedRoom))
            {
                var bound = selectedRoom._bound;
                float roomW = bound.Max.x - bound.Min.x;
                float roomH = bound.Max.y - bound.Min.y;
                float roomCenterX = (bound.Min.x + bound.Max.x) * 0.5f;
                float roomCenterY = (bound.Min.y + bound.Max.y) * 0.5f;

                overflowX = roomW < halfW * 2f;
                overflowY = roomH < halfH * 2f;

                float cx = overflowX ? roomCenterX : Mathf.Clamp(mouseWorld.x, bound.Min.x + halfW, bound.Max.x - halfW);
                float cy = overflowY ? roomCenterY : Mathf.Clamp(mouseWorld.y, bound.Min.y + halfH, bound.Max.y - halfH);
                mouseWorld = new Vector3(cx, cy, 0f);
            }

            var editor = WorldMapStageContext.CurrentStage;
            // 편집 카메라를 클램프된 위치로 이동
            if (editor != null)
                editor.UpdateEditCameraPosition(mouseWorld);

            Vector3 bl = new Vector3(mouseWorld.x - halfW, mouseWorld.y - halfH, 0f);
            Vector3 br = new Vector3(mouseWorld.x + halfW, mouseWorld.y - halfH, 0f);
            Vector3 tr = new Vector3(mouseWorld.x + halfW, mouseWorld.y + halfH, 0f);
            Vector3 tl = new Vector3(mouseWorld.x - halfW, mouseWorld.y + halfH, 0f);

            var prevColor = Handles.color;
            bool overflow = overflowX || overflowY;
            Color boundsColor = overflow ? new Color(1f, 0.2f, 0.2f, 0.85f) : new Color(1f, 1f, 1f, 0.7f);
            Handles.color = boundsColor;
            Handles.DrawAAPolyLine(2f, bl, br, tr, tl, bl);

            // crosshair
            float crossSize = orthoSize * 0.06f;
            Handles.DrawAAPolyLine(1.5f,
                new Vector3(mouseWorld.x - crossSize, mouseWorld.y, 0f),
                new Vector3(mouseWorld.x + crossSize, mouseWorld.y, 0f));
            Handles.DrawAAPolyLine(1.5f,
                new Vector3(mouseWorld.x, mouseWorld.y - crossSize, 0f),
                new Vector3(mouseWorld.x, mouseWorld.y + crossSize, 0f));

            Handles.color = prevColor;

            if (e.type == EventType.MouseMove)
                view.Repaint();
        }

        private static bool Contains2D(in MinMaxAABB aabb, in Vector3 world)
        {
            return world.x >= aabb.Min.x && world.x <= aabb.Max.x &&
                   world.y >= aabb.Min.y && world.y <= aabb.Max.y;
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

        private static (Vector3 center, Vector3 size) ToCenterSize(in MinMaxAABB aabb)
        {
            Vector3 min = new Vector3(aabb.Min.x, aabb.Min.y, 0f);
            Vector3 max = new Vector3(aabb.Max.x, aabb.Max.y, 0f);
            Vector3 size = max - min;
            Vector3 center = (min + max) * 0.5f;
            return (center, size);
        }

        private static bool IsBoundMisaligned(in MinMaxAABB bound, float tileSize)
        {
            float tile = Mathf.Max(0.0001f, tileSize);
            float eps = tile * 0.01f;

            float minXRem = Mathf.Abs(bound.Min.x - Mathf.Round(bound.Min.x / tile) * tile);
            float minYRem = Mathf.Abs(bound.Min.y - Mathf.Round(bound.Min.y / tile) * tile);
            float maxXRem = Mathf.Abs(bound.Max.x - Mathf.Round(bound.Max.x / tile) * tile);
            float maxYRem = Mathf.Abs(bound.Max.y - Mathf.Round(bound.Max.y / tile) * tile);

            return minXRem > eps || minYRem > eps || maxXRem > eps || maxYRem > eps;
        }
    }
}