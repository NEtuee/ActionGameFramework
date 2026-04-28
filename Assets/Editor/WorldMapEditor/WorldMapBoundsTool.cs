using UnityEditor;
using UnityEditor.EditorTools;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Unity.Mathematics;
using Unity.Mathematics.Geometry;
using GameFramework;
using System.Collections.Generic;

namespace GameFramework.EditorTools
{
    [EditorTool("World Map Bounds Tool")]
    public class WorldMapBoundsTool : EditorTool
    {
        private const string kTargetActiveSceneName = "EditorScene";

        private bool _isDraggingBounds;
        private int _dragRoomIndex = -1;
        private int _dragControlId;
        private Vector3 _dragStartWorld;
        private MinMaxAABB _dragStartBound;
        private Vector3 _dragStartPivot;

        private bool _isDrawingBox;
        private int _boxRoomIndex = -1;
        private Vector3 _boxStartWorld;
        private Vector3 _boxCurrentWorld;
        private bool _boxSubtract;

        public override GUIContent toolbarIcon => new GUIContent("MapBounds", "World Map Bounds Tool");

        public override void OnActivated()
        {
            ClearEditSceneSelection();
        }

        public override bool IsAvailable()
        {
            return WorldMapToolContext.IsOverlayVisible && WorldMapStageContext.IsActive;
        }

        public override void OnToolGUI(EditorWindow window)
        {
            if (window is not SceneView) return;

            if(IsAvailable() == false)
            {
                Tools.current = Tool.Move;
                return;
            }

            var data = WorldMapToolContext.CurrentData;
            if (data == null || data._rooms == null || data._rooms.Length == 0)
                return;

            HandleClickSelectAndDragMove(data);

            if (_isDrawingBox && Event.current != null && Event.current.type == EventType.Repaint)
                DrawBoxPreview(data, _boxStartWorld, _boxCurrentWorld);
        }

        private void HandleClickSelectAndDragMove(WorldMapData data)
        {
            var e = Event.current;
            if (e == null)
                return;

            // Do not interfere with scene navigation.
            if (e.alt)
                return;

            _dragControlId = GUIUtility.GetControlID(FocusType.Passive);

            // Select room on click.
            if (e.type == EventType.MouseDown && e.button == 0)
            {
                Vector3 world = GuiToWorldOnZPlane(e.mousePosition, 0f);
                int selectIndex = FindRoomIndexAtPoint(data, world, strict: false);
                if (selectIndex >= 0)
                {
                    if (WorldMapToolContext.IsRoomSelectionAllowed(data, selectIndex) == false)
                        return;

                    if (WorldMapToolContext.SelectedRoomIndex != selectIndex)
                    {
                        WorldMapToolContext.SelectedRoomIndex = selectIndex;
                        SceneView.RepaintAll();
                    }
                }

                int moveIndex = FindRoomIndexAtPoint(data, world, strict: true);
                if (moveIndex >= 0)
                {
                    // Start drag-move only when clicked inside polygon interior.
                    _isDraggingBounds = true;
                    _dragRoomIndex = moveIndex;
                    _dragStartWorld = world;
                    _dragStartBound = data._rooms[moveIndex]._bound;
                    _dragStartPivot = data._rooms[moveIndex]._pivot != Vector3.zero
                        ? data._rooms[moveIndex]._pivot
                        : new Vector3(_dragStartBound.Min.x, _dragStartBound.Min.y, 0f);

                    Undo.RecordObject(data, "Move Room Bounds");

                    GUIUtility.hotControl = _dragControlId;
                    e.Use();
                    return;
                }

                // Start box-drag for selected room when clicking empty area.
                int selectedIdx = Mathf.Clamp(WorldMapToolContext.SelectedRoomIndex, 0, data._rooms.Length - 1);
                if (selectedIdx >= 0 && selectedIdx < data._rooms.Length && data._rooms[selectedIdx] != null)
                {
                    _isDrawingBox = true;
                    _boxRoomIndex = selectedIdx;
                    _boxStartWorld = world;
                    _boxCurrentWorld = world;
                    _boxSubtract = e.shift;
                    GUIUtility.hotControl = _dragControlId;
                    e.Use();
                    SceneView.RepaintAll();
                    return;
                }

                return;
            }

            if (_isDraggingBounds && GUIUtility.hotControl == _dragControlId)
            {
                if (e.type == EventType.MouseDrag && e.button == 0)
                {
                    if (_dragRoomIndex < 0 || data._rooms == null || _dragRoomIndex >= data._rooms.Length)
                        return;

                    var r = data._rooms[_dragRoomIndex];
                    if (r == null)
                        return;

                    Vector3 world = GuiToWorldOnZPlane(e.mousePosition, 0f);
                    Vector3 rawDelta = world - _dragStartWorld;

                    float tile = Mathf.Max(0.0001f, data._tileSize);
                    Vector3 startMin = new Vector3(_dragStartBound.Min.x, _dragStartBound.Min.y, 0f);
                    Vector3 startMax = new Vector3(_dragStartBound.Max.x, _dragStartBound.Max.y, 0f);
                    Vector3 startSize = startMax - startMin;

                    // Snap the resulting min position to tile grid, not just the delta.
                    // This ensures the room always lands on tile-aligned coordinates.
                    Vector3 newMin;
                    newMin.x = Snap(startMin.x + rawDelta.x, tile);
                    newMin.y = Snap(startMin.y + rawDelta.y, tile);
                    newMin.z = 0f;
                    Vector3 newMax = newMin + startSize;

                    Vector3 appliedDelta = newMin - startMin;

                    var next = new MinMaxAABB(
                        new float3(newMin.x, newMin.y, 0f),
                        new float3(newMax.x, newMax.y, 0f));

                    r._bound = next;
                    r._pivot = _dragStartPivot + appliedDelta;

                    WorldMapToolContext.NotifyBoundsChanged();
                    EditorUtility.SetDirty(data);
                    SceneView.RepaintAll();

                    e.Use();
                    return;
                }

                if (e.type == EventType.MouseUp && e.button == 0)
                {
                    _isDraggingBounds = false;
                    _dragRoomIndex = -1;
                    GUIUtility.hotControl = 0;
                    e.Use();
                }
            }

            if (_isDrawingBox && GUIUtility.hotControl == _dragControlId)
            {
                if (e.type == EventType.MouseDrag && e.button == 0)
                {
                    _boxCurrentWorld = GuiToWorldOnZPlane(e.mousePosition, 0f);
                    e.Use();
                    SceneView.RepaintAll();
                    return;
                }

                if (e.type == EventType.MouseUp && e.button == 0)
                {
                    _boxCurrentWorld = GuiToWorldOnZPlane(e.mousePosition, 0f);
                    _isDrawingBox = false;
                    int targetIndex = _boxRoomIndex;
                    _boxRoomIndex = -1;

                    TryApplyBoxToRoom(data, targetIndex, _boxStartWorld, _boxCurrentWorld, _boxSubtract);

                    GUIUtility.hotControl = 0;
                    e.Use();
                    SceneView.RepaintAll();
                }
            }
        }

        private static void ClearEditSceneSelection()
        {
            var selected = Selection.activeGameObject;
            if (selected == null)
                return;

            var editScene = WorldMapStageContext.EditScene;
            if (!editScene.IsValid())
                return;

            if (selected.scene == editScene)
                Selection.activeGameObject = null;
        }

        

        private static float Snap(float v, float tile)
        {
            return Mathf.Round(v / tile) * tile;
        }

        private static float SnapWithOffset(float v, float tile, float offset)
        {
            return Mathf.Round((v - offset) / tile) * tile + offset;
        }

        private static float GetCenterSnapOffset(float size, float tile)
        {
            int tileCount = Mathf.RoundToInt(size / tile);
            bool isOdd = (tileCount & 1) == 1;
            return isOdd ? (tile * 0.5f) : 0f;
        }

        private static (Vector3 center, Vector3 size) ToCenterSize(in MinMaxAABB aabb)
        {
            Vector3 min = new Vector3(aabb.Min.x, aabb.Min.y, 0f);
            Vector3 max = new Vector3(aabb.Max.x, aabb.Max.y, 0f);
            Vector3 size = max - min;
            Vector3 center = (min + max) * 0.5f;
            return (center, size);
        }

        private static int FindRoomIndexAtPoint(WorldMapData data, in Vector3 world, bool strict)
        {
            if (data == null || data._rooms == null)
                return -1;

            for (int i = 0; i < data._rooms.Length; i++)
            {
                var r = data._rooms[i];
                if (r == null)
                    continue;

                if (Contains2D(r, world, strict))
                    return i;
            }

            return -1;
        }

        private static bool Contains2D(RoomData room, in Vector3 world, bool strict)
        {
            if (room == null)
                return false;

            if (room._outlineVertices != null && room._outlineVertices.Count >= 3)
            {
                var worldOutline = GetRoomOutlineWorldPoints(room);
                return strict
                    ? IsPointInPolygonStrict(worldOutline, new Vector2(world.x, world.y))
                    : IsPointInPolygon(worldOutline, new Vector2(world.x, world.y));
            }

            return world.x >= room._bound.Min.x && world.x <= room._bound.Max.x &&
                   world.y >= room._bound.Min.y && world.y <= room._bound.Max.y;
        }

        private static void DrawBoxPreview(WorldMapData data, Vector3 a, Vector3 b)
        {
            NormalizeDragRect(data, a, b, out Vector3 min, out Vector3 max);

            Vector3 size = max - min;
            Vector3 center = (min + max) * 0.5f;
            size.z = 0.01f;

            Handles.color = new Color(0.2f, 1f, 0.2f, 1f);
            Handles.DrawWireCube(center, size);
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

        private static void TryApplyBoxToRoom(WorldMapData data, int roomIndex, Vector3 start, Vector3 end, bool subtract)
        {
            if (data == null || data._rooms == null)
                return;

            if (roomIndex < 0 || roomIndex >= data._rooms.Length)
                return;

            var room = data._rooms[roomIndex];
            if (room == null)
                return;

            NormalizeDragRect(data, start, end, out Vector3 min, out Vector3 max);

            var subject = GetRoomOutlineWorldPoints(room);
            if (subject == null || subject.Count < 3)
                return;

            var boxRect = new Rect(min.x, min.y, max.x - min.x, max.y - min.y);
            if (!TryBuildOutlineWithBox(subject, boxRect, subtract, data._tileSize, out var newOutline))
                return;

            Undo.RecordObject(data, "Edit Room Outline");

            var newBound = ComputeBounds(newOutline);
            room._bound = newBound;

            if (room._outlineVertices == null)
                room._outlineVertices = new List<Vector2>();
            room._outlineVertices.Clear();
            room._outlineVertices.AddRange(ToLocalOutline(newOutline, room.GetRoomPosition()));
            WorldMapToolContext.NotifyBoundsChanged();
            EditorUtility.SetDirty(data);
        }

        private static bool TryBuildOutlineWithBox(List<Vector2> outline, Rect box, bool subtract, float tileSize, out List<Vector2> result)
        {
            result = null;
            if (outline == null || outline.Count < 3)
                return false;

            float tile = Mathf.Max(0.0001f, tileSize);

            MinMaxAABB outlineBounds = GetOutlineBounds(outline);
            float minX = Mathf.Min(outlineBounds.Min.x, box.xMin);
            float minY = Mathf.Min(outlineBounds.Min.y, box.yMin);
            float maxX = Mathf.Max(outlineBounds.Max.x, box.xMax);
            float maxY = Mathf.Max(outlineBounds.Max.y, box.yMax);

            int width = Mathf.Max(1, Mathf.RoundToInt((maxX - minX) / tile));
            int height = Mathf.Max(1, Mathf.RoundToInt((maxY - minY) / tile));

            bool[,] filled = new bool[width, height];
            bool overlap = DoesRectTouchOrOverlapPolygon(outline, box, tile * 0.001f);
            int filledCount = 0;

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    float cx = minX + (x + 0.5f) * tile;
                    float cy = minY + (y + 0.5f) * tile;
                    Vector2 p = new Vector2(cx, cy);

                    bool insideOutline = IsPointInPolygonStrict(outline, p);
                    bool insideBox = RectContainsInclusive(box, p, tile * 0.001f);

                    bool inside = insideOutline;
                    if (subtract)
                    {
                        if (insideBox)
                            inside = false;
                    }
                    else
                    {
                        if (insideBox)
                            inside = true;
                    }

                    filled[x, y] = inside;
                    if (inside)
                        filledCount++;
                }
            }

            if (!overlap)
                return false;

            if (filledCount == 0)
                return false;

            result = BuildOutlineFromGrid(filled, new Vector2(minX, minY), tile);
            if (result == null || result.Count < 3)
                return false;

            result = SimplifyCollinear(result);
            return result.Count >= 3;
        }

        private static List<Vector2> BuildOutlineFromGrid(bool[,] filled, Vector2 origin, float tile)
        {
            int width = filled.GetLength(0);
            int height = filled.GetLength(1);

            // Use integer grid-vertex indices as dictionary keys instead of float Vector2
            // to avoid floating-point precision issues when tileSize != 1.
            // Grid vertex (ix, iy) maps to world position (origin + ix * tile, origin + iy * tile).
            var edges = new Dictionary<(int, int), List<(int, int)>>();

            void AddEdge((int, int) a, (int, int) b)
            {
                if (!edges.TryGetValue(a, out var list))
                {
                    list = new List<(int, int)>();
                    edges[a] = list;
                }
                list.Add(b);
            }

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    if (!filled[x, y])
                        continue;

                    // Cell (x, y) vertex indices:
                    // bottom-left: (x, y),   bottom-right: (x+1, y)
                    // top-left:    (x, y+1), top-right:    (x+1, y+1)
                    bool leftEmpty = x == 0 || !filled[x - 1, y];
                    bool rightEmpty = x == width - 1 || !filled[x + 1, y];
                    bool bottomEmpty = y == 0 || !filled[x, y - 1];
                    bool topEmpty = y == height - 1 || !filled[x, y + 1];

                    if (leftEmpty)
                        AddEdge((x, y), (x, y + 1));
                    if (topEmpty)
                        AddEdge((x, y + 1), (x + 1, y + 1));
                    if (rightEmpty)
                        AddEdge((x + 1, y + 1), (x + 1, y));
                    if (bottomEmpty)
                        AddEdge((x + 1, y), (x, y));
                }
            }

            var loops = new List<List<Vector2>>();

            while (edges.Count > 0)
            {
                var enumerator = edges.GetEnumerator();
                if (!enumerator.MoveNext())
                    break;

                (int, int) start = enumerator.Current.Key;
                (int, int) current = start;
                var loop = new List<(int, int)> { start };

                while (true)
                {
                    if (!edges.TryGetValue(current, out var nextList) || nextList.Count == 0)
                        break;

                    (int, int) next = nextList[nextList.Count - 1];
                    nextList.RemoveAt(nextList.Count - 1);
                    if (nextList.Count == 0)
                        edges.Remove(current);

                    if (next == start)
                        break;

                    loop.Add(next);
                    current = next;
                }

                if (loop.Count >= 3)
                {
                    // Convert integer grid-vertex indices to world coordinates.
                    var worldLoop = new List<Vector2>(loop.Count);
                    for (int i = 0; i < loop.Count; i++)
                        worldLoop.Add(new Vector2(origin.x + loop[i].Item1 * tile, origin.y + loop[i].Item2 * tile));
                    loops.Add(worldLoop);
                }
            }

            if (loops.Count == 0)
                return null;

            List<Vector2> best = null;
            float bestArea = float.NegativeInfinity;
            for (int i = 0; i < loops.Count; i++)
            {
                float area = Mathf.Abs(PolygonArea(loops[i]));
                if (area > bestArea)
                {
                    bestArea = area;
                    best = loops[i];
                }
            }

            return best;
        }

        private static bool DoesRectTouchOrOverlapPolygon(List<Vector2> polygon, Rect rect, float eps)
        {
            if (polygon == null || polygon.Count < 3)
                return false;

            // Any polygon vertex inside or on rect.
            for (int i = 0; i < polygon.Count; i++)
            {
                if (RectContainsInclusive(rect, polygon[i], eps))
                    return true;
            }

            // Any rect corner inside or on polygon.
            var corners = new Vector2[]
            {
                new Vector2(rect.xMin, rect.yMin),
                new Vector2(rect.xMax, rect.yMin),
                new Vector2(rect.xMax, rect.yMax),
                new Vector2(rect.xMin, rect.yMax)
            };

            for (int i = 0; i < corners.Length; i++)
            {
                if (IsPointInPolygonStrict(polygon, corners[i]) || IsPointOnPolygonEdge(polygon, corners[i]))
                    return true;
            }

            // Any edge intersection or touch between polygon and rect edges.
            int count = polygon.Count;
            for (int i = 0; i < count; i++)
            {
                Vector2 a = polygon[i];
                Vector2 b = polygon[(i + 1) % count];

                if (SegmentIntersectsRectInclusive(a, b, rect, eps))
                    return true;
            }

            return false;
        }

        private static bool RectContainsInclusive(Rect rect, Vector2 p, float eps)
        {
            return p.x >= rect.xMin - eps && p.x <= rect.xMax + eps &&
                   p.y >= rect.yMin - eps && p.y <= rect.yMax + eps;
        }

        private static bool SegmentIntersectsRectInclusive(Vector2 a, Vector2 b, Rect rect, float eps)
        {
            // Early out if either endpoint is inside/on rect.
            if (RectContainsInclusive(rect, a, eps) || RectContainsInclusive(rect, b, eps))
                return true;

            Vector2 r1 = new Vector2(rect.xMin, rect.yMin);
            Vector2 r2 = new Vector2(rect.xMax, rect.yMin);
            Vector2 r3 = new Vector2(rect.xMax, rect.yMax);
            Vector2 r4 = new Vector2(rect.xMin, rect.yMax);

            return SegmentsIntersectInclusive(a, b, r1, r2, eps) ||
                   SegmentsIntersectInclusive(a, b, r2, r3, eps) ||
                   SegmentsIntersectInclusive(a, b, r3, r4, eps) ||
                   SegmentsIntersectInclusive(a, b, r4, r1, eps);
        }

        private static bool SegmentsIntersectInclusive(Vector2 a1, Vector2 a2, Vector2 b1, Vector2 b2, float eps)
        {
            float d1 = Cross(b2 - b1, a1 - b1);
            float d2 = Cross(b2 - b1, a2 - b1);
            float d3 = Cross(a2 - a1, b1 - a1);
            float d4 = Cross(a2 - a1, b2 - a1);

            if (((d1 > eps && d2 < -eps) || (d1 < -eps && d2 > eps)) &&
                ((d3 > eps && d4 < -eps) || (d3 < -eps && d4 > eps)))
                return true;

            if (Mathf.Abs(d1) <= eps && IsPointOnSegment(a1, b1, b2)) return true;
            if (Mathf.Abs(d2) <= eps && IsPointOnSegment(a2, b1, b2)) return true;
            if (Mathf.Abs(d3) <= eps && IsPointOnSegment(b1, a1, a2)) return true;
            if (Mathf.Abs(d4) <= eps && IsPointOnSegment(b2, a1, a2)) return true;

            return false;
        }

        private static float PolygonArea(List<Vector2> polygon)
        {
            float area = 0f;
            for (int i = 0, j = polygon.Count - 1; i < polygon.Count; j = i++)
                area += (polygon[j].x + polygon[i].x) * (polygon[j].y - polygon[i].y);
            return -area * 0.5f;
        }

        private static List<Vector2> SimplifyCollinear(List<Vector2> polygon)
        {
            if (polygon == null || polygon.Count < 3)
                return polygon;

            var result = new List<Vector2>();
            int count = polygon.Count;
            for (int i = 0; i < count; i++)
            {
                Vector2 prev = polygon[(i - 1 + count) % count];
                Vector2 curr = polygon[i];
                Vector2 next = polygon[(i + 1) % count];

                Vector2 a = (curr - prev).normalized;
                Vector2 b = (next - curr).normalized;
                if (Mathf.Abs(Cross(a, b)) < 1e-4f)
                    continue;

                result.Add(curr);
            }

            return result;
        }

        private static List<Vector2> GetTranslatedOutlineOrBoundFromStart(RoomData room, Vector3 startPivot, MinMaxAABB startBound, Vector3 delta)
        {
            if (room == null)
                return new List<Vector2>();

            if (room._outlineVertices != null && room._outlineVertices.Count >= 3)
            {
                bool isLocal = IsOutlineLikelyLocal(room._outlineVertices, startBound, startPivot);
                var world = new List<Vector2>(room._outlineVertices.Count);
                Vector2 delta2 = new Vector2(delta.x, delta.y);
                if (isLocal)
                {
                    Vector2 pivot = (Vector2)startPivot + delta2;
                    for (int i = 0; i < room._outlineVertices.Count; i++)
                        world.Add(room._outlineVertices[i] + pivot);
                }
                else
                {
                    for (int i = 0; i < room._outlineVertices.Count; i++)
                        world.Add(room._outlineVertices[i] + delta2);
                }
                return world;
            }

            return new List<Vector2>
            {
                new Vector2(startBound.Min.x + delta.x, startBound.Min.y + delta.y),
                new Vector2(startBound.Max.x + delta.x, startBound.Min.y + delta.y),
                new Vector2(startBound.Max.x + delta.x, startBound.Max.y + delta.y),
                new Vector2(startBound.Min.x + delta.x, startBound.Max.y + delta.y)
            };
        }

        private static List<Vector2> GetRoomOutlineWorldPoints(RoomData room, Vector3 delta = default)
        {
            if (room == null)
                return null;

            if (room._outlineVertices != null && room._outlineVertices.Count >= 3)
            {
                bool isLocal = IsOutlineLikelyLocal(room._outlineVertices, room._bound, room.GetRoomPosition());
                var world = new List<Vector2>(room._outlineVertices.Count);
                Vector2 delta2 = new Vector2(delta.x, delta.y);
                if (isLocal)
                {
                    Vector2 pivot = (Vector2)room.GetRoomPosition() + delta2;
                    for (int i = 0; i < room._outlineVertices.Count; i++)
                        world.Add(room._outlineVertices[i] + pivot);
                }
                else
                {
                    for (int i = 0; i < room._outlineVertices.Count; i++)
                        world.Add(room._outlineVertices[i] + delta2);
                }
                return world;
            }

            return new List<Vector2>
            {
                new Vector2(room._bound.Min.x + delta.x, room._bound.Min.y + delta.y),
                new Vector2(room._bound.Max.x + delta.x, room._bound.Min.y + delta.y),
                new Vector2(room._bound.Max.x + delta.x, room._bound.Max.y + delta.y),
                new Vector2(room._bound.Min.x + delta.x, room._bound.Max.y + delta.y)
            };
        }

        private static bool IsOutlineLikelyLocal(List<Vector2> outline, MinMaxAABB bound, Vector3 pivot)
        {
            if (outline == null || outline.Count < 3)
                return true;

            float minX = float.PositiveInfinity;
            float minY = float.PositiveInfinity;
            float maxX = float.NegativeInfinity;
            float maxY = float.NegativeInfinity;

            for (int i = 0; i < outline.Count; i++)
            {
                var v = outline[i];
                if (v.x < minX) minX = v.x;
                if (v.y < minY) minY = v.y;
                if (v.x > maxX) maxX = v.x;
                if (v.y > maxY) maxY = v.y;
            }

            float eps = 0.01f;

            float localMinX = bound.Min.x - pivot.x;
            float localMinY = bound.Min.y - pivot.y;
            float localMaxX = bound.Max.x - pivot.x;
            float localMaxY = bound.Max.y - pivot.y;

            bool fitsLocal = minX >= localMinX - eps && minY >= localMinY - eps &&
                             maxX <= localMaxX + eps && maxY <= localMaxY + eps;

            bool fitsWorld = minX >= bound.Min.x - eps && minY >= bound.Min.y - eps &&
                             maxX <= bound.Max.x + eps && maxY <= bound.Max.y + eps;

            if (fitsLocal && !fitsWorld)
                return true;
            if (fitsWorld && !fitsLocal)
                return false;

            // Prefer local to keep pivot-relative outlines stable.
            return fitsLocal || !fitsWorld;
        }

        private static MinMaxAABB ComputeBounds(List<Vector2> outline)
        {
            float minX = float.PositiveInfinity;
            float minY = float.PositiveInfinity;
            float maxX = float.NegativeInfinity;
            float maxY = float.NegativeInfinity;

            for (int i = 0; i < outline.Count; i++)
            {
                var v = outline[i];
                if (v.x < minX) minX = v.x;
                if (v.y < minY) minY = v.y;
                if (v.x > maxX) maxX = v.x;
                if (v.y > maxY) maxY = v.y;
            }

            return new MinMaxAABB(
                new float3(minX, minY, 0f),
                new float3(maxX, maxY, 0f));
        }

        private static List<Vector2> ToLocalOutline(List<Vector2> worldOutline, Vector3 pivot)
        {
            var local = new List<Vector2>(worldOutline.Count);
            Vector2 pivot2 = new Vector2(pivot.x, pivot.y);
            for (int i = 0; i < worldOutline.Count; i++)
                local.Add(worldOutline[i] - pivot2);
            return local;
        }

        private static bool IsPointInPolygon(List<Vector2> polygon, Vector2 point)
        {
            bool inside = false;
            int count = polygon.Count;
            for (int i = 0, j = count - 1; i < count; j = i++)
            {
                Vector2 pi = polygon[i];
                Vector2 pj = polygon[j];

                bool intersect = ((pi.y > point.y) != (pj.y > point.y)) &&
                                 (point.x < (pj.x - pi.x) * (point.y - pi.y) / (pj.y - pi.y + Mathf.Epsilon) + pi.x);
                if (intersect)
                    inside = !inside;
            }
            return inside;
        }

        private static float Cross(Vector2 a, Vector2 b)
        {
            return a.x * b.y - a.y * b.x;
        }

        private static MinMaxAABB GetOutlineBounds(List<Vector2> outline)
        {
            float minX = float.PositiveInfinity;
            float minY = float.PositiveInfinity;
            float maxX = float.NegativeInfinity;
            float maxY = float.NegativeInfinity;

            for (int i = 0; i < outline.Count; i++)
            {
                var v = outline[i];
                if (v.x < minX) minX = v.x;
                if (v.y < minY) minY = v.y;
                if (v.x > maxX) maxX = v.x;
                if (v.y > maxY) maxY = v.y;
            }

            return new MinMaxAABB(
                new float3(minX, minY, 0f),
                new float3(maxX, maxY, 0f));
        }

        private static bool IsPointInPolygonStrict(List<Vector2> polygon, Vector2 point)
        {
            if (IsPointOnPolygonEdge(polygon, point))
                return false;

            bool inside = false;
            int count = polygon.Count;
            for (int i = 0, j = count - 1; i < count; j = i++)
            {
                Vector2 pi = polygon[i];
                Vector2 pj = polygon[j];
                bool intersect = ((pi.y > point.y) != (pj.y > point.y)) &&
                                 (point.x < (pj.x - pi.x) * (point.y - pi.y) / (pj.y - pi.y + Mathf.Epsilon) + pi.x);
                if (intersect)
                    inside = !inside;
            }
            return inside;
        }

        private static bool IsPointOnPolygonEdge(List<Vector2> polygon, Vector2 point)
        {
            int count = polygon.Count;
            for (int i = 0; i < count; i++)
            {
                Vector2 a = polygon[i];
                Vector2 b = polygon[(i + 1) % count];
                if (IsPointOnSegment(point, a, b))
                    return true;
            }
            return false;
        }

        private static bool IsPointOnSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float abSqr = ab.sqrMagnitude;
            if (abSqr <= 1e-10f)
            {
                float distSqr = (p - a).sqrMagnitude;
                return distSqr <= 1e-8f;
            }

            float t = Vector2.Dot(p - a, ab) / abSqr;
            if (t < 0f || t > 1f)
                return false;

            Vector2 closest = a + ab * t;
            float distToSegSqr = (p - closest).sqrMagnitude;
            float segLen = Mathf.Sqrt(abSqr);
            float eps = 1e-4f * Mathf.Max(1f, segLen);
            bool test = distToSegSqr <= eps * eps;
            if(test)
            {
            }
            return test;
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
    }
}
