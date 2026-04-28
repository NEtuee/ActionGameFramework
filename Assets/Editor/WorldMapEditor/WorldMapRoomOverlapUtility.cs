using System.Collections.Generic;
using Unity.Mathematics;
using Unity.Mathematics.Geometry;
using UnityEngine;
using GameFramework;

namespace GameFramework.EditorTools
{
    internal readonly struct WorldMapRoomOverlapRegion
    {
        internal readonly Rect _rect;
        internal readonly int _roomIndexA;
        internal readonly int _roomIndexB;

        internal WorldMapRoomOverlapRegion(Rect rect, int roomIndexA, int roomIndexB)
        {
            _rect = rect;
            _roomIndexA = roomIndexA;
            _roomIndexB = roomIndexB;
        }
    }

    internal static class WorldMapRoomOverlapUtility
    {
        private readonly struct TileSpan
        {
            internal readonly int _minColumn;
            internal readonly int _maxColumn;

            internal TileSpan(int minColumn, int maxColumn)
            {
                _minColumn = minColumn;
                _maxColumn = maxColumn;
            }
        }

        private sealed class ActiveRegion
        {
            internal readonly int _roomIndexA;
            internal readonly int _roomIndexB;
            internal readonly int _minColumn;
            internal readonly int _maxColumn;
            internal int _minRow;
            internal int _maxRow;

            internal ActiveRegion(int roomIndexA, int roomIndexB, int minColumn, int maxColumn, int row)
            {
                _roomIndexA = roomIndexA;
                _roomIndexB = roomIndexB;
                _minColumn = minColumn;
                _maxColumn = maxColumn;
                _minRow = row;
                _maxRow = row;
            }

            internal Rect ToRect(float tileSize)
            {
                return new Rect(
                    _minColumn * tileSize,
                    _minRow * tileSize,
                    (_maxColumn - _minColumn + 1) * tileSize,
                    (_maxRow - _minRow + 1) * tileSize);
            }
        }

        internal static void CollectOverlapRegions(WorldMapData data, List<WorldMapRoomOverlapRegion> results)
        {
            results.Clear();

            if (data == null || data._rooms == null || data._rooms.Length < 2)
                return;

            float tileSize = Mathf.Max(0.0001f, data._tileSize);
            float overlapEps = tileSize * 0.01f;

            for (int i = 0; i < data._rooms.Length - 1; i++)
            {
                var roomA = data._rooms[i];
                if (roomA == null)
                    continue;

                var outlineA = GetRoomOutlineWorldPoints(roomA);
                if (outlineA == null || outlineA.Count < 3)
                    continue;

                var boundsA = GetOutlineBounds(outlineA);

                for (int j = i + 1; j < data._rooms.Length; j++)
                {
                    var roomB = data._rooms[j];
                    if (roomB == null)
                        continue;

                    var outlineB = GetRoomOutlineWorldPoints(roomB);
                    if (outlineB == null || outlineB.Count < 3)
                        continue;

                    var boundsB = GetOutlineBounds(outlineB);
                    if (!BoundsOverlap(boundsA, boundsB, overlapEps))
                        continue;

                    CollectPairOverlapRegions(outlineA, boundsA, outlineB, boundsB, tileSize, i, j, results);
                }
            }
        }

        private static void CollectPairOverlapRegions(
            List<Vector2> outlineA,
            MinMaxAABB boundsA,
            List<Vector2> outlineB,
            MinMaxAABB boundsB,
            float tileSize,
            int roomIndexA,
            int roomIndexB,
            List<WorldMapRoomOverlapRegion> results)
        {
            float minX = Mathf.Max(boundsA.Min.x, boundsB.Min.x);
            float minY = Mathf.Max(boundsA.Min.y, boundsB.Min.y);
            float maxX = Mathf.Min(boundsA.Max.x, boundsB.Max.x);
            float maxY = Mathf.Min(boundsA.Max.y, boundsB.Max.y);

            if (maxX <= minX || maxY <= minY)
                return;

            int minCellX = Mathf.FloorToInt(minX / tileSize);
            int minCellY = Mathf.FloorToInt(minY / tileSize);
            int maxCellX = Mathf.CeilToInt(maxX / tileSize) - 1;
            int maxCellY = Mathf.CeilToInt(maxY / tileSize) - 1;

            var activeRegions = new Dictionary<(int, int), ActiveRegion>();
            var nextActiveRegions = new Dictionary<(int, int), ActiveRegion>();
            var spansA = new List<TileSpan>();
            var spansB = new List<TileSpan>();
            var overlapSpans = new List<TileSpan>();

            for (int y = minCellY; y <= maxCellY; y++)
            {
                float centerY = (y + 0.5f) * tileSize;

                CollectRowTileSpans(outlineA, centerY, tileSize, minCellX, maxCellX, spansA);
                if (spansA.Count == 0)
                {
                    FlushActiveRegions(activeRegions, tileSize, results);
                    continue;
                }

                CollectRowTileSpans(outlineB, centerY, tileSize, minCellX, maxCellX, spansB);
                if (spansB.Count == 0)
                {
                    FlushActiveRegions(activeRegions, tileSize, results);
                    continue;
                }

                IntersectTileSpans(spansA, spansB, overlapSpans);
                if (overlapSpans.Count == 0)
                {
                    FlushActiveRegions(activeRegions, tileSize, results);
                    continue;
                }

                nextActiveRegions.Clear();
                for (int i = 0; i < overlapSpans.Count; i++)
                {
                    TileSpan span = overlapSpans[i];
                    var key = (span._minColumn, span._maxColumn);
                    if (activeRegions.TryGetValue(key, out ActiveRegion activeRegion))
                    {
                        activeRegion._maxRow = y;
                        nextActiveRegions.Add(key, activeRegion);
                        activeRegions.Remove(key);
                        continue;
                    }

                    nextActiveRegions.Add(key, new ActiveRegion(roomIndexA, roomIndexB, span._minColumn, span._maxColumn, y));
                }

                FlushActiveRegions(activeRegions, tileSize, results);

                var temp = activeRegions;
                activeRegions = nextActiveRegions;
                nextActiveRegions = temp;
            }

            FlushActiveRegions(activeRegions, tileSize, results);
        }

        private static void CollectRowTileSpans(List<Vector2> polygon, float centerY, float tileSize, int minCellX, int maxCellX, List<TileSpan> results)
        {
            results.Clear();

            if (polygon == null || polygon.Count < 3)
                return;

            var intersections = new List<float>();
            for (int i = 0; i < polygon.Count; i++)
            {
                Vector2 a = polygon[i];
                Vector2 b = polygon[(i + 1) % polygon.Count];

                bool crosses = (a.y <= centerY && b.y > centerY) || (b.y <= centerY && a.y > centerY);
                if (!crosses)
                    continue;

                float t = (centerY - a.y) / (b.y - a.y);
                intersections.Add(Mathf.Lerp(a.x, b.x, t));
            }

            if (intersections.Count < 2)
                return;

            intersections.Sort();
            const float eps = 1e-5f;

            for (int i = 0; i + 1 < intersections.Count; i += 2)
            {
                float spanMinX = intersections[i];
                float spanMaxX = intersections[i + 1];
                if (spanMaxX - spanMinX <= eps)
                    continue;

                int minColumn = Mathf.Max(minCellX, Mathf.CeilToInt(spanMinX / tileSize - 0.5f + eps));
                int maxColumn = Mathf.Min(maxCellX, Mathf.FloorToInt(spanMaxX / tileSize - 0.5f - eps));
                if (maxColumn < minColumn)
                    continue;

                AddOrExtendSpan(results, minColumn, maxColumn);
            }
        }

        private static void IntersectTileSpans(List<TileSpan> a, List<TileSpan> b, List<TileSpan> results)
        {
            results.Clear();

            int indexA = 0;
            int indexB = 0;
            while (indexA < a.Count && indexB < b.Count)
            {
                TileSpan spanA = a[indexA];
                TileSpan spanB = b[indexB];

                int minColumn = Mathf.Max(spanA._minColumn, spanB._minColumn);
                int maxColumn = Mathf.Min(spanA._maxColumn, spanB._maxColumn);
                if (minColumn <= maxColumn)
                    AddOrExtendSpan(results, minColumn, maxColumn);

                if (spanA._maxColumn < spanB._maxColumn)
                    indexA++;
                else
                    indexB++;
            }
        }

        private static void AddOrExtendSpan(List<TileSpan> spans, int minColumn, int maxColumn)
        {
            if (spans.Count > 0)
            {
                TileSpan last = spans[spans.Count - 1];
                if (minColumn <= last._maxColumn + 1)
                {
                    spans[spans.Count - 1] = new TileSpan(last._minColumn, Mathf.Max(last._maxColumn, maxColumn));
                    return;
                }
            }

            spans.Add(new TileSpan(minColumn, maxColumn));
        }

        private static void FlushActiveRegions(Dictionary<(int, int), ActiveRegion> activeRegions, float tileSize, List<WorldMapRoomOverlapRegion> results)
        {
            foreach (ActiveRegion activeRegion in activeRegions.Values)
                results.Add(new WorldMapRoomOverlapRegion(activeRegion.ToRect(tileSize), activeRegion._roomIndexA, activeRegion._roomIndexB));

            activeRegions.Clear();
        }

        private static bool BoundsOverlap(in MinMaxAABB a, in MinMaxAABB b, float eps)
        {
            return (a.Max.x > b.Min.x + eps) && (a.Min.x + eps < b.Max.x) &&
                   (a.Max.y > b.Min.y + eps) && (a.Min.y + eps < b.Max.y);
        }

        private static MinMaxAABB GetOutlineBounds(List<Vector2> outline)
        {
            float minX = float.PositiveInfinity;
            float minY = float.PositiveInfinity;
            float maxX = float.NegativeInfinity;
            float maxY = float.NegativeInfinity;

            for (int i = 0; i < outline.Count; i++)
            {
                Vector2 point = outline[i];
                if (point.x < minX) minX = point.x;
                if (point.y < minY) minY = point.y;
                if (point.x > maxX) maxX = point.x;
                if (point.y > maxY) maxY = point.y;
            }

            return new MinMaxAABB(new float3(minX, minY, 0f), new float3(maxX, maxY, 0f));
        }

        private static List<Vector2> GetRoomOutlineWorldPoints(RoomData room)
        {
            if (room == null)
                return null;

            if (room._outlineVertices != null && room._outlineVertices.Count >= 3)
            {
                bool isLocal = IsOutlineLikelyLocal(room._outlineVertices, room._bound, room.GetRoomPosition());
                Vector2 pivot = room.GetRoomPosition();
                var world = new List<Vector2>(room._outlineVertices.Count);

                for (int i = 0; i < room._outlineVertices.Count; i++)
                {
                    Vector2 point = room._outlineVertices[i];
                    world.Add(isLocal ? point + pivot : point);
                }

                return world;
            }

            return new List<Vector2>
            {
                new Vector2(room._bound.Min.x, room._bound.Min.y),
                new Vector2(room._bound.Max.x, room._bound.Min.y),
                new Vector2(room._bound.Max.x, room._bound.Max.y),
                new Vector2(room._bound.Min.x, room._bound.Max.y)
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
                Vector2 point = outline[i];
                if (point.x < minX) minX = point.x;
                if (point.y < minY) minY = point.y;
                if (point.x > maxX) maxX = point.x;
                if (point.y > maxY) maxY = point.y;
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

            return fitsLocal || !fitsWorld;
        }

        private static bool IsPointInPolygonStrict(List<Vector2> polygon, Vector2 point)
        {
            if (IsPointOnPolygonEdge(polygon, point))
                return false;

            bool inside = false;
            int count = polygon.Count;
            for (int i = 0, j = count - 1; i < count; j = i++)
            {
                Vector2 current = polygon[i];
                Vector2 previous = polygon[j];
                bool intersect = ((current.y > point.y) != (previous.y > point.y)) &&
                                 (point.x < (previous.x - current.x) * (point.y - current.y) / (previous.y - current.y + Mathf.Epsilon) + current.x);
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

        private static bool IsPointOnSegment(Vector2 point, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float abSqr = ab.sqrMagnitude;
            if (abSqr <= 1e-10f)
                return (point - a).sqrMagnitude <= 1e-8f;

            float t = Vector2.Dot(point - a, ab) / abSqr;
            if (t < 0f || t > 1f)
                return false;

            Vector2 closest = a + ab * t;
            float distToSegmentSqr = (point - closest).sqrMagnitude;
            float segmentLength = Mathf.Sqrt(abSqr);
            float eps = 1e-4f * Mathf.Max(1f, segmentLength);
            return distToSegmentSqr <= eps * eps;
        }
    }
}