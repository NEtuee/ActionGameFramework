using System;
using System.Collections.Generic;
using UnityEngine;

namespace GameFramework
{
    public enum NavPathStepType
    {
        Walk,
        Connection,
    }

    [Serializable]
    public struct NavGroundSegmentPosition
    {
        public short _groundIndex;
        public float _rate;

        public Vector2 GetPosition(in RoomNavBakeData nav)
        {
            if (nav._groundSegments == null || _groundIndex < 0 || _groundIndex >= nav._groundSegments.Length)
                return Vector2.zero;

            var seg = nav._groundSegments[_groundIndex];
            return Vector2.Lerp(seg._start, seg._end, Mathf.Clamp01(_rate));
        }
    }

    [Serializable]
    public struct NavMotionSegment
    {
        public NavPathStepType _type;
        public Vector2 _from;
        public Vector2 _to;

        public Vector2 _initialVelocity;
        public float _duration;
        public float _gravity;
        public float _apexHeight;

        public bool _hasRanges;
        public float _takeoffRangeMinX;
        public float _takeoffRangeMaxX;
        public float _landingRangeMinX;
        public float _landingRangeMaxX;
    }

    public static class NavPathfind
    {
        private const float kEpsilon = 0.0001f;
        private const int kAirCostStraight = 10;
        private const int kAirCostDiagonal = 14;
        private const int kAirCorridorChunkPadding = 1;
        private const int kAirNearGroundPenalty = 24;
        private const int kAirLowAltitudePenaltyPerCell = 8;

        // --- Cache Buffers ---
        // Unity MainThread assumption for static caches.
        // If multithreading support is needed, use [ThreadStatic] or object pools.
        private static int[] _cameFromCache;
        private static float[] _gScoreCache;
        private static int[] _nodeSearchIdCache;
        private static int _currentSearchId = 0;
        private static readonly MinHeap _heapCache = new MinHeap(1024);

        private static int[] _airCameFromCache;
        private static int[] _airGScoreCache;
        private static int[] _airOpenSearchIdCache;
        private static int[] _airClosedSearchIdCache;
        private static int _currentAirSearchId = 0;
        private static int[] _airChunkCameFromCache;
        private static int[] _airChunkGScoreCache;
        private static int[] _airChunkOpenSearchIdCache;
        private static int[] _airChunkClosedSearchIdCache;
        private static int[] _airCorridorChunkSearchIdCache;
        private static int _currentAirChunkSearchId = 0;
        private static int _currentAirCorridorSearchId = 0;
        private static readonly AirMinHeap _airHeapCache = new AirMinHeap(1024);
        private static readonly int[] _airNeighborOffsetX = { -1, 0, 1, -1, 1, -1, 0, 1 };
        private static readonly int[] _airNeighborOffsetY = { -1, -1, -1, 0, 0, 1, 1, 1 };
        private static readonly int[] _airNeighborStepCost = { kAirCostDiagonal, kAirCostStraight, kAirCostDiagonal, kAirCostStraight, kAirCostStraight, kAirCostDiagonal, kAirCostStraight, kAirCostDiagonal };
        private static readonly int[] _airChunkNeighborOffsetX = { -1, 0, 1, -1, 1, -1, 0, 1 };
        private static readonly int[] _airChunkNeighborOffsetY = { -1, -1, -1, 0, 0, 1, 1, 1 };
        private static readonly int[] _airChunkNeighborStepCost = { kAirCostDiagonal, kAirCostStraight, kAirCostDiagonal, kAirCostStraight, kAirCostStraight, kAirCostDiagonal, kAirCostStraight, kAirCostDiagonal };
        
        // Intermediate caches for building motion segments
        private static readonly List<NavGraphNode> _pathNodeCache = new List<NavGraphNode>(256); // Internal bake path
        private static readonly List<NavMotionSegment> _jumpsCache = new List<NavMotionSegment>(64);
        private static readonly List<bool> _consecutiveCache = new List<bool>(64);
        private static readonly List<int> _airCellPathCache = new List<int>(256);
        private static readonly List<Vector2> _airPointCache = new List<Vector2>(256);
        private static readonly List<int> _airChunkPathCache = new List<int>(64);

        private sealed class MinHeap
        {
            private struct Item
            {
                public int node;
                public float f;
                public float g;
            }

            private Item[] _items;
            private int _count;

            public int Count => _count;

            public MinHeap(int capacity)
            {
                _items = new Item[capacity];
                _count = 0;
            }

            public void Clear()
            {
                _count = 0;
            }

            public void Push(int node, float f, float g)
            {
                if (_count >= _items.Length)
                {
                    Resize(_count * 2);
                }

                _items[_count] = new Item { node = node, f = f, g = g };
                SiftUp(_count);
                _count++;
            }

            public int Pop(out float f, out float g)
            {
                if (_count == 0)
                {
                    f = 0; g = 0;
                    return -1;
                }

                var root = _items[0];
                f = root.f;
                g = root.g;

                _count--;
                _items[0] = _items[_count];
                
                if (_count > 0)
                    SiftDown(0);

                return root.node;
            }

            private void Resize(int newSize)
            {
                var newItems = new Item[newSize];
                Array.Copy(_items, newItems, _count);
                _items = newItems;
            }

            private void SiftUp(int idx)
            {
                while (idx > 0)
                {
                    int parent = (idx - 1) / 2;
                    if (Less(idx, parent))
                    {
                        var tmp = _items[idx];
                        _items[idx] = _items[parent];
                        _items[parent] = tmp;
                        idx = parent;
                    }
                    else
                    {
                        break;
                    }
                }
            }

            private void SiftDown(int idx)
            {
                int count = _count;
                while (true)
                {
                    int left = idx * 2 + 1;
                    if (left >= count)
                        break;

                    int right = left + 1;
                    int best = left;
                    if (right < count && Less(right, left))
                        best = right;

                    if (Less(best, idx))
                    {
                        var tmp = _items[idx];
                        _items[idx] = _items[best];
                        _items[best] = tmp;
                        idx = best;
                    }
                    else
                    {
                        break;
                    }
                }
            }

            private bool Less(int a, int b)
            {
                float fa = _items[a].f;
                float fb = _items[b].f;
                if (fa < fb) return true;
                if (fa > fb) return false;
                return _items[a].g < _items[b].g;
            }
        }

        private sealed class AirMinHeap
        {
            private struct Item
            {
                public int _node;
                public int _f;
                public int _g;
            }

            private Item[] _items;
            private int _count;

            public int Count => _count;

            public AirMinHeap(int capacity)
            {
                _items = new Item[capacity];
                _count = 0;
            }

            public void Clear()
            {
                _count = 0;
            }

            public void Push(int node, int f, int g)
            {
                if (_count >= _items.Length)
                    Resize(_count * 2);

                _items[_count] = new Item { _node = node, _f = f, _g = g };
                SiftUp(_count);
                _count++;
            }

            public int Pop(out int g)
            {
                if (_count == 0)
                {
                    g = 0;
                    return -1;
                }

                Item root = _items[0];
                g = root._g;

                _count--;
                _items[0] = _items[_count];
                if (_count > 0)
                    SiftDown(0);

                return root._node;
            }

            private void Resize(int newSize)
            {
                Item[] newItems = new Item[newSize];
                Array.Copy(_items, newItems, _count);
                _items = newItems;
            }

            private void SiftUp(int index)
            {
                while (index > 0)
                {
                    int parent = (index - 1) / 2;
                    if (Less(index, parent) == false)
                        break;

                    Item temp = _items[index];
                    _items[index] = _items[parent];
                    _items[parent] = temp;
                    index = parent;
                }
            }

            private void SiftDown(int index)
            {
                while (true)
                {
                    int left = index * 2 + 1;
                    if (left >= _count)
                        break;

                    int right = left + 1;
                    int best = left;
                    if (right < _count && Less(right, left))
                        best = right;

                    if (Less(best, index) == false)
                        break;

                    Item temp = _items[index];
                    _items[index] = _items[best];
                    _items[best] = temp;
                    index = best;
                }
            }

            private bool Less(int a, int b)
            {
                int fa = _items[a]._f;
                int fb = _items[b]._f;
                if (fa < fb)
                    return true;
                if (fa > fb)
                    return false;

                return _items[a]._g < _items[b]._g;
            }
        }

        public static bool TrySnapToNearestGround(in RoomNavBakeData nav, Vector2 position, out NavGroundSegmentPosition snapped)
        {
            snapped = default;
            if (!IsValidNav(in nav))
                return false;

            float bestDistSqr = float.MaxValue;
            short bestIdx = -1;
            float bestRate = 0f;

            for (short i = 0; i < nav._groundSegments.Length; i++)
            {
                var seg = nav._groundSegments[i];
                
                // Y-axis Pruning (Using Baked Cache)
                float dy = seg._y - position.y;
                float distY = dy * dy;
                if (distY >= bestDistSqr) continue;

                float minX = seg._minX;
                float maxX = seg._maxX;

                float x = Mathf.Clamp(position.x, minX, maxX);
                float len = maxX - minX;
                if (len <= kEpsilon)
                    continue;

                float rate = (x - minX) / len;
                float dx = x - position.x;
                float d2 = dx * dx + distY;

                if (d2 < bestDistSqr)
                {
                    bestDistSqr = d2;
                    bestIdx = i;
                    bestRate = rate;
                }
            }

            if (bestIdx < 0)
                return false;

            snapped = new NavGroundSegmentPosition { _groundIndex = bestIdx, _rate = Mathf.Clamp01(bestRate) };
            return true;
        }



        public static int TryFindPathNodesNonAlloc(
            in RoomNavBakeData nav,
            Vector2 fromPosition,
            Vector2 toPosition,
            List<NavGraphNode> results)
        {
            if (results.Count > 0)
                results.Clear();

            if (!TrySnapToNearestGround(in nav, fromPosition, out var from))
                return 0;
            if (!TrySnapToNearestGround(in nav, toPosition, out var to))
                return 0;

            if (nav._nodes == null || nav._edges == null)
                return 0;

            if (!TryFindNodePathInternal(in nav, from, to))
                return 0;

            // _pathNodeCache is now stored in Start -> Goal order inside TryAStarBaked
            results.AddRange(_pathNodeCache);
            return results.Count;
        }

        public static int TryFindAirPathNonAlloc(
            in RoomAirNavBakeData nav,
            AirNavRuntimeData runtimeData,
            Vector2 fromPosition,
            Vector2 toPosition,
            float preferredGroundDistance,
            List<Vector2> results)
        {
            if (results.Count > 0)
                results.Clear();

            if (runtimeData == null)
                return 0;

            return TryFindAirPathInternal(in nav, runtimeData, fromPosition, toPosition, preferredGroundDistance, results);
        }

        private static int TryFindAirPathInternal(
            in RoomAirNavBakeData nav,
            AirNavRuntimeData runtimeData,
            Vector2 fromPosition,
            Vector2 toPosition,
            float preferredGroundDistance,
            List<Vector2> results)
        {
            if (IsValidAirNav(in nav, runtimeData) == false)
                return 0;

            if (TryResolveAirEndpoints(in nav, runtimeData, fromPosition, toPosition, preferredGroundDistance, out int startCellX, out int startCellY, out int goalCellX, out int goalCellY) == false)
                return 0;

            if (startCellX == goalCellX && startCellY == goalCellY)
            {
                results.Add(fromPosition);
                results.Add(toPosition);
                return results.Count;
            }

            int corridorSearchId = 0;
            if (TryBuildAirChunkCorridor(in nav, startCellX, startCellY, goalCellX, goalCellY, out corridorSearchId) == false)
                corridorSearchId = 0;

            if (TryAStarAir(in nav, runtimeData, startCellX, startCellY, goalCellX, goalCellY, corridorSearchId, preferredGroundDistance) == false)
            {
                if (corridorSearchId == 0 || TryAStarAir(in nav, runtimeData, startCellX, startCellY, goalCellX, goalCellY, 0, preferredGroundDistance) == false)
                    return 0;
            }

            BuildAirPointPath(in nav, fromPosition, toPosition, results);
            return results.Count;
        }



        private static bool TryFindNodePathInternal(
            in RoomNavBakeData nav,
            in NavGroundSegmentPosition from,
            in NavGroundSegmentPosition to)
        {
            if (!IsValidNav(in nav)) return false;
            // Assumes _pathNodeCache is managed inside TryAStarBaked
            if (!IsValidGroundIndex(in nav, from._groundIndex) || !IsValidGroundIndex(in nav, to._groundIndex))
                return false;

            return TryAStarBaked(in nav, from, to);
        }

        private static bool IsValidNav(in RoomNavBakeData nav)
        {
            return nav._groundSegments != null && nav._groundSegments.Length > 0;
        }

        private static bool IsValidAirNav(in RoomAirNavBakeData nav, AirNavRuntimeData runtimeData)
        {
            return nav.IsValid &&
                runtimeData != null &&
                runtimeData.IsValid &&
                runtimeData._walkableCells.Length == nav.CellCount;
        }

        private static bool IsValidGroundIndex(in RoomNavBakeData nav, short index)
        {
            return index >= 0 && index < nav._groundSegments.Length;
        }

        private static float Distance(in Vector2 a, in Vector2 b)
        {
            float dx = a.x - b.x;
            float dy = a.y - b.y;
            return Mathf.Sqrt(dx * dx + dy * dy);
        }

        private static void EnsureSearchCacheSize(int requiredCount)
        {
            if (_cameFromCache != null && _cameFromCache.Length >= requiredCount)
                return;

            int newSize = Mathf.NextPowerOfTwo(Mathf.Max(256, requiredCount));
            _cameFromCache = new int[newSize];
            _gScoreCache = new float[newSize];
            _nodeSearchIdCache = new int[newSize];
        }

        private static void EnsureAirSearchCacheSize(int requiredCount)
        {
            if (_airCameFromCache != null && _airCameFromCache.Length >= requiredCount)
                return;

            int newSize = Mathf.NextPowerOfTwo(Mathf.Max(256, requiredCount));
            _airCameFromCache = new int[newSize];
            _airGScoreCache = new int[newSize];
            _airOpenSearchIdCache = new int[newSize];
            _airClosedSearchIdCache = new int[newSize];
        }

        private static void EnsureAirChunkSearchCacheSize(int requiredCount)
        {
            if (_airChunkCameFromCache != null && _airChunkCameFromCache.Length >= requiredCount)
                return;

            int newSize = Mathf.NextPowerOfTwo(Mathf.Max(64, requiredCount));
            _airChunkCameFromCache = new int[newSize];
            _airChunkGScoreCache = new int[newSize];
            _airChunkOpenSearchIdCache = new int[newSize];
            _airChunkClosedSearchIdCache = new int[newSize];
            _airCorridorChunkSearchIdCache = new int[newSize];
        }

        private static bool TryAStarBaked(
             in RoomNavBakeData nav,
             in NavGroundSegmentPosition start,
             in NavGroundSegmentPosition goal)
        {
            Vector2 startPos = start.GetPosition(in nav);
            Vector2 goalPos = goal.GetPosition(in nav);
            
            int nodeCount = nav._nodes.Length;
            
            // Reallocate cache if small
            EnsureSearchCacheSize(nodeCount);

            int[] cameFrom = _cameFromCache;
            float[] gScore = _gScoreCache;
            int[] searchIds = _nodeSearchIdCache;

            // Lazy Init
            _currentSearchId++;
            if (_currentSearchId == int.MaxValue)
            {
                 _currentSearchId = 1;
                 Array.Clear(searchIds, 0, searchIds.Length);
            }
            int curId = _currentSearchId;

            var open = _heapCache;
            open.Clear();

            float goalMinG = float.MaxValue;
            int goalCameFromIter = -2;
            if (start._groundIndex == goal._groundIndex)
            {
                float d = Distance(startPos, goalPos);
                goalMinG = d;
                goalCameFromIter = -1;
            }

            GetNeighborsOnSegment(in nav, start._groundIndex, start._rate, out int startL, out int startR);
            
            if (startL >= 0)
            {
                float d = Distance(startPos, nav._nodes[startL]._pos);
                gScore[startL] = d;
                cameFrom[startL] = -1;
                searchIds[startL] = curId;
                float f = d + Distance(nav._nodes[startL]._pos, goalPos);
                open.Push(startL, f, d);
            }

            if (startR >= 0)
            {
                float d = Distance(startPos, nav._nodes[startR]._pos);
                // Heuristic: Euclidean Distance
                gScore[startR] = d;
                cameFrom[startR] = -1;
                searchIds[startR] = curId;
                float f = d + Distance(nav._nodes[startR]._pos, goalPos);
                open.Push(startR, f, d);
            }

            // Optimization: Cache goal pos
            float gx = goalPos.x;
            float gy = goalPos.y;

            while (open.Count > 0)
            {
                int current = open.Pop(out float f, out float g);

                if (g > gScore[current]) 
                    continue;

                if (g >= goalMinG) 
                    continue;
                
                var currentNode = nav._nodes[current];

                if (currentNode._groundIndex == goal._groundIndex)
                {
                    float distToGoal = Distance(currentNode._pos, goalPos);
                    float newGoalG = g + distToGoal;
                    if (newGoalG < goalMinG)
                    {
                        goalMinG = newGoalG;
                        goalCameFromIter = current;
                    }
                }

                int edgeStart = currentNode._edgeStartIndex;
                int edgeCount = currentNode._edgeCount;
                for (int i = 0; i < edgeCount; i++)
                {
                    var edge = nav._edges[edgeStart + i];
                    int neighbor = edge._toNodeIndex;
                    float newG = g + edge._cost;

                    bool nVisited = searchIds[neighbor] == curId;
                    if (!nVisited || newG < gScore[neighbor])
                    {
                        gScore[neighbor] = newG;
                        cameFrom[neighbor] = current;
                        searchIds[neighbor] = curId;
                        
                        // Inline Distance to avoid vector struct checks
                        Vector2 np = nav._nodes[neighbor]._pos;
                        float dx = gx - np.x;
                        float dy = gy - np.y;
                        float h = (float)System.Math.Sqrt(dx*dx + dy*dy);
                        
                        open.Push(neighbor, newG + h, newG);
                    }
                }
            }

            if (goalCameFromIter == -2 && goalMinG == float.MaxValue)
                return false;

            // Reconstruct Path in _pathNodeCache
            // Order: Goal -> ... -> Start
            _pathNodeCache.Clear();
            List<NavGraphNode> path = _pathNodeCache;

            var goalNode = new NavGraphNode { _groundIndex = goal._groundIndex, _rate = goal._rate, _pos = goalPos };
            path.Add(goalNode);

            int curr = goalCameFromIter;
            if (curr != -1)
            {
                while (curr != -1 && curr != -2)
                {
                    path.Add(nav._nodes[curr]);
                    curr = cameFrom[curr];
                }
            }

            var startNode = new NavGraphNode { _groundIndex = start._groundIndex, _rate = start._rate, _pos = startPos };
            path.Add(startNode);
            //Reorder to Start -> Goal
            path.Reverse();

            // Don't reverse! Iterate backwards in BuildMotionSegments
            return true;
        }

        private static bool TryResolveAirEndpoints(
            in RoomAirNavBakeData nav,
            AirNavRuntimeData runtimeData,
            Vector2 fromPosition,
            Vector2 toPosition,
            float preferredGroundDistance,
            out int startCellX,
            out int startCellY,
            out int goalCellX,
            out int goalCellY)
        {
            startCellX = -1;
            startCellY = -1;
            goalCellX = -1;
            goalCellY = -1;

            if (TryFindNearestAirCell(in nav, runtimeData, fromPosition, preferredGroundDistance, out startCellX, out startCellY) == false)
                return false;

            if (TryFindNearestAirCell(in nav, runtimeData, toPosition, preferredGroundDistance, out goalCellX, out goalCellY) == false)
                return false;

            int startRegionId = runtimeData.GetRegionId(nav.GetCellIndex(startCellX, startCellY));
            int goalRegionId = runtimeData.GetRegionId(nav.GetCellIndex(goalCellX, goalCellY));
            if (startRegionId < 0 || startRegionId != goalRegionId)
                return false;

            return true;
        }

        private static bool TryFindNearestAirCell(in RoomAirNavBakeData nav, AirNavRuntimeData runtimeData, Vector2 localPosition, float preferredGroundDistance, out int bestCellX, out int bestCellY)
        {
            bestCellX = -1;
            bestCellY = -1;

            if (IsValidAirNav(in nav, runtimeData) == false)
                return false;

            int originCellX;
            int originCellY;
            if (nav.TryGetCellCoord(localPosition, out originCellX, out originCellY))
            {
                if (IsAirCellWalkable(in nav, runtimeData, originCellX, originCellY) && IsAirCellPreferredAltitude(in nav, originCellX, originCellY, preferredGroundDistance))
                {
                    bestCellX = originCellX;
                    bestCellY = originCellY;
                    return true;
                }
            }
            else
            {
                originCellX = Mathf.Clamp(Mathf.FloorToInt((localPosition.x - nav._origin.x) / nav._cellSize), 0, nav._cellCountX - 1);
                originCellY = Mathf.Clamp(Mathf.FloorToInt((localPosition.y - nav._origin.y) / nav._cellSize), 0, nav._cellCountY - 1);
            }

            int maxRadius = Mathf.Max(nav._cellCountX, nav._cellCountY);
            int fallbackCellX = -1;
            int fallbackCellY = -1;
            float fallbackDistanceSqr = float.MaxValue;
            float bestDistanceSqr = float.MaxValue;

            for (int radius = 1; radius < maxRadius; radius++)
            {
                bool foundPreferred = false;
                int minX = Mathf.Max(0, originCellX - radius);
                int maxX = Mathf.Min(nav._cellCountX - 1, originCellX + radius);
                int minY = Mathf.Max(0, originCellY - radius);
                int maxY = Mathf.Min(nav._cellCountY - 1, originCellY + radius);

                for (int y = minY; y <= maxY; y++)
                {
                    for (int x = minX; x <= maxX; x++)
                    {
                        bool isBorder = x == minX || x == maxX || y == minY || y == maxY;
                        if (isBorder == false)
                            continue;

                        if (IsAirCellWalkable(in nav, runtimeData, x, y) == false)
                            continue;

                        Vector2 cellCenter = nav.GetCellCenter(x, y);
                        float distanceSqr = (cellCenter - localPosition).sqrMagnitude;

                        if (distanceSqr < fallbackDistanceSqr)
                        {
                            fallbackDistanceSqr = distanceSqr;
                            fallbackCellX = x;
                            fallbackCellY = y;
                        }

                        if (IsAirCellPreferredAltitude(in nav, x, y, preferredGroundDistance) == false || distanceSqr >= bestDistanceSqr)
                            continue;

                        bestDistanceSqr = distanceSqr;
                        bestCellX = x;
                        bestCellY = y;
                        foundPreferred = true;
                    }
                }

                if (foundPreferred)
                    return true;
            }

            bestCellX = fallbackCellX;
            bestCellY = fallbackCellY;
            if (bestCellX >= 0 && bestCellY >= 0)
                return true;

            return false;
        }

        private static bool TryBuildAirChunkCorridor(in RoomAirNavBakeData nav, int startCellX, int startCellY, int goalCellX, int goalCellY, out int corridorSearchId)
        {
            corridorSearchId = 0;

            int chunkCount = nav._chunkCountX * nav._chunkCountY;
            if (chunkCount <= 0)
                return false;

            EnsureAirChunkSearchCacheSize(chunkCount);

            nav.GetChunkCoordFromCell(startCellX, startCellY, out int startChunkX, out int startChunkY);
            nav.GetChunkCoordFromCell(goalCellX, goalCellY, out int goalChunkX, out int goalChunkY);

            int startChunkIndex = nav.GetChunkIndex(startChunkX, startChunkY);
            int goalChunkIndex = nav.GetChunkIndex(goalChunkX, goalChunkY);
            if (startChunkIndex < 0 || goalChunkIndex < 0)
                return false;

            if (IsAirChunkTraversable(in nav, startChunkIndex) == false || IsAirChunkTraversable(in nav, goalChunkIndex) == false)
                return false;

            int[] cameFrom = _airChunkCameFromCache;
            int[] gScore = _airChunkGScoreCache;
            int[] openSearchIds = _airChunkOpenSearchIdCache;
            int[] closedSearchIds = _airChunkClosedSearchIdCache;

            _currentAirChunkSearchId++;
            if (_currentAirChunkSearchId == int.MaxValue)
            {
                _currentAirChunkSearchId = 1;
                Array.Clear(openSearchIds, 0, openSearchIds.Length);
                Array.Clear(closedSearchIds, 0, closedSearchIds.Length);
            }

            int searchId = _currentAirChunkSearchId;
            AirMinHeap open = _airHeapCache;
            open.Clear();

            gScore[startChunkIndex] = 0;
            cameFrom[startChunkIndex] = -1;
            openSearchIds[startChunkIndex] = searchId;
            open.Push(startChunkIndex, GetAirHeuristic(startChunkX, startChunkY, goalChunkX, goalChunkY), 0);

            int goalReachedIndex = -1;
            while (open.Count > 0)
            {
                int current = open.Pop(out int currentG);
                if (current < 0)
                    break;

                if (currentG > gScore[current])
                    continue;

                if (closedSearchIds[current] == searchId)
                    continue;

                closedSearchIds[current] = searchId;
                if (current == goalChunkIndex)
                {
                    goalReachedIndex = current;
                    break;
                }

                nav.GetChunkCoord(current, out int currentChunkX, out int currentChunkY);
                for (int i = 0; i < _airChunkNeighborOffsetX.Length; i++)
                {
                    int neighborChunkX = currentChunkX + _airChunkNeighborOffsetX[i];
                    int neighborChunkY = currentChunkY + _airChunkNeighborOffsetY[i];
                    if (nav.IsChunkInBounds(neighborChunkX, neighborChunkY) == false)
                        continue;

                    int neighborChunkIndex = nav.GetChunkIndex(neighborChunkX, neighborChunkY);
                    if (IsAirChunkTraversable(in nav, neighborChunkIndex) == false || closedSearchIds[neighborChunkIndex] == searchId)
                        continue;

                    if (_airChunkNeighborOffsetX[i] != 0 && _airChunkNeighborOffsetY[i] != 0)
                    {
                        int horizontalChunkIndex = nav.GetChunkIndex(neighborChunkX, currentChunkY);
                        int verticalChunkIndex = nav.GetChunkIndex(currentChunkX, neighborChunkY);
                        if (IsAirChunkTraversable(in nav, horizontalChunkIndex) == false || IsAirChunkTraversable(in nav, verticalChunkIndex) == false)
                            continue;
                    }

                    int tentativeG = gScore[current] + _airChunkNeighborStepCost[i];
                    bool isOpen = openSearchIds[neighborChunkIndex] == searchId;
                    if (isOpen && tentativeG >= gScore[neighborChunkIndex])
                        continue;

                    gScore[neighborChunkIndex] = tentativeG;
                    cameFrom[neighborChunkIndex] = current;
                    openSearchIds[neighborChunkIndex] = searchId;
                    int heuristic = GetAirHeuristic(neighborChunkX, neighborChunkY, goalChunkX, goalChunkY);
                    open.Push(neighborChunkIndex, tentativeG + heuristic, tentativeG);
                }
            }

            if (goalReachedIndex < 0)
                return false;

            _currentAirCorridorSearchId++;
            if (_currentAirCorridorSearchId == int.MaxValue)
            {
                _currentAirCorridorSearchId = 1;
                Array.Clear(_airCorridorChunkSearchIdCache, 0, _airCorridorChunkSearchIdCache.Length);
            }

            corridorSearchId = _currentAirCorridorSearchId;
            BuildAirChunkCorridorFlags(in nav, goalReachedIndex, cameFrom, _airCorridorChunkSearchIdCache, corridorSearchId);
            return true;
        }

        private static void BuildAirChunkCorridorFlags(in RoomAirNavBakeData nav, int goalChunkIndex, int[] cameFrom, int[] corridorChunkFlags, int corridorSearchId)
        {
            _airChunkPathCache.Clear();

            int current = goalChunkIndex;
            while (current >= 0)
            {
                _airChunkPathCache.Add(current);
                current = cameFrom[current];
            }

            for (int i = 0; i < _airChunkPathCache.Count; i++)
            {
                int chunkIndex = _airChunkPathCache[i];
                nav.GetChunkCoord(chunkIndex, out int chunkX, out int chunkY);

                int minChunkX = Mathf.Max(0, chunkX - kAirCorridorChunkPadding);
                int maxChunkX = Mathf.Min(nav._chunkCountX - 1, chunkX + kAirCorridorChunkPadding);
                int minChunkY = Mathf.Max(0, chunkY - kAirCorridorChunkPadding);
                int maxChunkY = Mathf.Min(nav._chunkCountY - 1, chunkY + kAirCorridorChunkPadding);

                for (int y = minChunkY; y <= maxChunkY; y++)
                {
                    for (int x = minChunkX; x <= maxChunkX; x++)
                    {
                        int expandedChunkIndex = nav.GetChunkIndex(x, y);
                        if (expandedChunkIndex < 0)
                            continue;

                        corridorChunkFlags[expandedChunkIndex] = corridorSearchId;
                    }
                }
            }
        }

        private static bool IsAirChunkTraversable(in RoomAirNavBakeData nav, int chunkIndex)
        {
            if (chunkIndex < 0 || nav._chunks == null || chunkIndex >= nav._chunks.Length)
                return false;

            AirNavChunkState state = nav._chunks[chunkIndex]._state;
            return state == AirNavChunkState.Free || state == AirNavChunkState.Mixed;
        }

        private static bool TryAStarAir(in RoomAirNavBakeData nav, AirNavRuntimeData runtimeData, int startCellX, int startCellY, int goalCellX, int goalCellY, int corridorSearchId, float preferredGroundDistance)
        {
            if (IsValidAirNav(in nav, runtimeData) == false)
                return false;

            EnsureAirSearchCacheSize(nav.CellCount);

            int width = nav._cellCountX;
            int[] cameFrom = _airCameFromCache;
            int[] gScore = _airGScoreCache;
            int[] openSearchIds = _airOpenSearchIdCache;
            int[] closedSearchIds = _airClosedSearchIdCache;
            byte[] walkableCells = runtimeData._walkableCells;

            _currentAirSearchId++;
            if (_currentAirSearchId == int.MaxValue)
            {
                _currentAirSearchId = 1;
                Array.Clear(openSearchIds, 0, openSearchIds.Length);
                Array.Clear(closedSearchIds, 0, closedSearchIds.Length);
            }

            int curId = _currentAirSearchId;
            int startIndex = nav.GetCellIndex(startCellX, startCellY);
            int goalIndex = nav.GetCellIndex(goalCellX, goalCellY);

            AirMinHeap open = _airHeapCache;
            open.Clear();

            gScore[startIndex] = 0;
            cameFrom[startIndex] = -1;
            openSearchIds[startIndex] = curId;
            open.Push(startIndex, GetAirHeuristic(startCellX, startCellY, goalCellX, goalCellY), 0);

            while (open.Count > 0)
            {
                int current = open.Pop(out int currentG);
                if (current < 0)
                    break;

                if (currentG > gScore[current])
                    continue;

                if (closedSearchIds[current] == curId)
                    continue;

                closedSearchIds[current] = curId;
                if (current == goalIndex)
                {
                    ReconstructAirCellPath(goalIndex, cameFrom);
                    return true;
                }

                nav.GetCellCoord(current, out int currentCellX, out int currentCellY);

                for (int i = 0; i < _airNeighborOffsetX.Length; i++)
                {
                    int offsetX = _airNeighborOffsetX[i];
                    int offsetY = _airNeighborOffsetY[i];
                    int neighborX = currentCellX + offsetX;
                    int neighborY = currentCellY + offsetY;
                    if (nav.IsInBounds(neighborX, neighborY) == false)
                        continue;

                    if (IsAirCellInsideCorridor(in nav, neighborX, neighborY, corridorSearchId) == false)
                        continue;

                    int neighborIndex = nav.GetCellIndex(neighborX, neighborY);
                    if (walkableCells[neighborIndex] == 0 || closedSearchIds[neighborIndex] == curId)
                        continue;

                    if (offsetX != 0 && offsetY != 0)
                    {
                        int horizontalIndex = nav.GetCellIndex(neighborX, currentCellY);
                        int verticalIndex = nav.GetCellIndex(currentCellX, neighborY);
                        if (walkableCells[horizontalIndex] == 0 || walkableCells[verticalIndex] == 0)
                            continue;
                    }

                    int tentativeG = gScore[current] + _airNeighborStepCost[i] + GetAirGroundDistancePenalty(in nav, neighborX, neighborY, preferredGroundDistance);
                    bool isOpen = openSearchIds[neighborIndex] == curId;
                    if (isOpen && tentativeG >= gScore[neighborIndex])
                        continue;

                    gScore[neighborIndex] = tentativeG;
                    cameFrom[neighborIndex] = current;
                    openSearchIds[neighborIndex] = curId;
                    int heuristic = GetAirHeuristic(neighborX, neighborY, goalCellX, goalCellY);
                    open.Push(neighborIndex, tentativeG + heuristic, tentativeG);
                }
            }

            return false;
        }

        private static bool IsAirCellInsideCorridor(in RoomAirNavBakeData nav, int cellX, int cellY, int corridorSearchId)
        {
            if (corridorSearchId == 0)
                return true;

            nav.GetChunkCoordFromCell(cellX, cellY, out int chunkX, out int chunkY);
            int chunkIndex = nav.GetChunkIndex(chunkX, chunkY);
            if (chunkIndex < 0 || _airCorridorChunkSearchIdCache == null || chunkIndex >= _airCorridorChunkSearchIdCache.Length)
                return false;

            return _airCorridorChunkSearchIdCache[chunkIndex] == corridorSearchId;
        }

        private static void ReconstructAirCellPath(int goalIndex, int[] cameFrom)
        {
            _airCellPathCache.Clear();

            int current = goalIndex;
            while (current >= 0)
            {
                _airCellPathCache.Add(current);
                current = cameFrom[current];
            }

            _airCellPathCache.Reverse();
        }

        private static void BuildAirPointPath(in RoomAirNavBakeData nav, Vector2 fromPosition, Vector2 toPosition, List<Vector2> results)
        {
            _airPointCache.Clear();
            _airPointCache.Add(fromPosition);

            int rawCount = _airCellPathCache.Count;
            if (rawCount == 0)
                return;

            if (rawCount == 1)
            {
                _airPointCache.Add(toPosition);
                results.AddRange(_airPointCache);
                return;
            }

            int prevX = 0;
            int prevY = 0;
            int currentDirX = int.MinValue;
            int currentDirY = int.MinValue;

            for (int i = 0; i < rawCount; i++)
            {
                nav.GetCellCoord(_airCellPathCache[i], out int cellX, out int cellY);
                if (i == 0)
                {
                    prevX = cellX;
                    prevY = cellY;
                    continue;
                }

                int dirX = cellX - prevX;
                int dirY = cellY - prevY;
                if (dirX != 0)
                    dirX = dirX > 0 ? 1 : -1;
                if (dirY != 0)
                    dirY = dirY > 0 ? 1 : -1;

                if (i == 1)
                {
                    currentDirX = dirX;
                    currentDirY = dirY;
                }
                else if (dirX != currentDirX || dirY != currentDirY)
                {
                    _airPointCache.Add(nav.GetCellCenter(prevX, prevY));
                    currentDirX = dirX;
                    currentDirY = dirY;
                }

                prevX = cellX;
                prevY = cellY;
            }

            _airPointCache.Add(toPosition);
            results.AddRange(_airPointCache);
        }

        private static bool IsAirCellWalkable(in RoomAirNavBakeData nav, AirNavRuntimeData runtimeData, int cellX, int cellY)
        {
            if (nav.IsInBounds(cellX, cellY) == false)
                return false;

            return runtimeData.IsWalkable(nav.GetCellIndex(cellX, cellY));
        }

        private static bool IsAirCellPreferredAltitude(in RoomAirNavBakeData nav, int cellX, int cellY, float preferredGroundDistance)
        {
            if (nav.TryGetCellGroundDistance(cellX, cellY, out float groundDistance) == false)
                return true;

            if (groundDistance < 0f)
                return true;

            return groundDistance >= GetAirPreferredGroundDistance(in nav, preferredGroundDistance);
        }

        private static int GetAirGroundDistancePenalty(in RoomAirNavBakeData nav, int cellX, int cellY, float preferredGroundDistance)
        {
            if (nav.TryGetCellGroundDistance(cellX, cellY, out float groundDistance) == false || groundDistance < 0f)
                return 0;

            float minimumDistance = GetAirPreferredGroundDistance(in nav, preferredGroundDistance);
            if (groundDistance >= minimumDistance)
                return 0;

            float deficit = minimumDistance - groundDistance;
            int steps = Mathf.CeilToInt(deficit / Mathf.Max(0.01f, nav._cellSize));
            return kAirNearGroundPenalty + (steps * kAirLowAltitudePenaltyPerCell);
        }

        private static float GetAirPreferredGroundDistance(in RoomAirNavBakeData nav, float preferredGroundDistance)
        {
            if (preferredGroundDistance > 0f)
                return preferredGroundDistance;

            float agentHeight = Mathf.Max(nav._bakedAgentHeight, nav._cellSize);
            return Mathf.Max(agentHeight * 1.5f, nav._cellSize * 2f);
        }

        private static int GetAirHeuristic(int fromCellX, int fromCellY, int toCellX, int toCellY)
        {
            int dx = Mathf.Abs(toCellX - fromCellX);
            int dy = Mathf.Abs(toCellY - fromCellY);
            int diagonal = Mathf.Min(dx, dy);
            int straight = Mathf.Max(dx, dy) - diagonal;
            return kAirCostDiagonal * diagonal + kAirCostStraight * straight;
        }

        private static void GetNeighborsOnSegment(in RoomNavBakeData nav, short groundIndex, float rate, out int left, out int right)
        {
            left = -1;
            right = -1;
            if (groundIndex < 0 || groundIndex >= nav._nodeRanges.Length) return;

            var range = nav._nodeRanges[groundIndex];
            if (range._count == 0) return;

            int low = 0;
            int high = range._count - 1;
            int resultIdx = -1;
            while (low <= high)
            {
                int mid = low + (high - low) / 2;
                if (nav._nodes[range._startIndex + mid]._rate >= rate)
                {
                    resultIdx = mid;
                    high = mid - 1;
                }
                else
                {
                    low = mid + 1;
                }
            }
            
            if (resultIdx != -1)
            {
                right = range._startIndex + resultIdx;
                if (resultIdx > 0)
                    left = range._startIndex + resultIdx - 1;
                else
                    left = -1;
            }
            else
            {
                right = -1;
                if (range._count > 0)
                    left = range._startIndex + range._count - 1;
                else
                    left = -1;
            }
        }
        public static void BuildMotionSegmentsFromNodes(
            in RoomNavBakeData nav,
            List<NavGraphNode> pathNodes,
            float walkSpeed,
            float jumpSpeed,
            float maxJumpHeight,
            float gravity,
            float tileSize,
            List<NavMotionSegment> results)
        {
            results.Clear();

            if (pathNodes == null || pathNodes.Count < 2)
                return;

            // pathNodes is Start -> Goal order
            
            Vector2 goalPos = pathNodes[pathNodes.Count - 1]._pos;
            Vector2 startPos = pathNodes[0]._pos;

            _jumpsCache.Clear();
            _consecutiveCache.Clear();
            var jumps = _jumpsCache;
            var consecutiveFromPrev = _consecutiveCache;

            NavMotionSegment prevJump = default;
            bool prevWasConnection = false;

            int firstConnIdx = -1;
            int lastConnIdx = -1;

            // First pass: identify indices in generated sequence
            int stepIndex = 0;
            for (int i = 0; i < pathNodes.Count - 1; i++)
            {
                var cur = pathNodes[i];
                var next = pathNodes[i + 1];
                if (cur._groundIndex != next._groundIndex) // Connection
                {
                    if (firstConnIdx < 0) firstConnIdx = stepIndex;
                    lastConnIdx = stepIndex;
                }
                stepIndex++;
            }

            stepIndex = 0;
            for (int i = 0; i < pathNodes.Count - 1; i++)
            {
                var curr = pathNodes[i];
                var next = pathNodes[i + 1];
                
                bool isConnection = (curr._groundIndex != next._groundIndex);
                if (!isConnection)
                {
                    prevWasConnection = false;
                    stepIndex++;
                    continue;
                }

                var from = new NavGroundSegmentPosition { _groundIndex = curr._groundIndex, _rate = curr._rate };
                var to = new NavGroundSegmentPosition { _groundIndex = next._groundIndex, _rate = next._rate };

                int preferredDir = Mathf.Abs(goalPos.x - curr._pos.x) > kEpsilon
                    ? (goalPos.x > curr._pos.x ? 1 : -1)
                    : 0;

                var jump = BuildJumpSegment(
                    in nav, in from, in to,
                    curr._pos, next._pos,
                    jumpSpeed, maxJumpHeight, gravity, preferredDir, tileSize,
                    out float tMin, out float tMax, out float lMin, out float lMax);

                {
                    float overlapMin = Mathf.Max(prevJump._landingRangeMinX, tMin);
                    float overlapMax = Mathf.Min(prevJump._landingRangeMaxX, tMax);

                    if (overlapMin <= overlapMax + kEpsilon)
                    {
                        float checkDir = preferredDir;
                        float prevDX = prevJump._to.x - prevJump._from.x;
                        if (Mathf.Abs(prevDX) > kEpsilon)
                            checkDir = Mathf.Sign(prevDX);
                        else
                        {
                            float curDX = jump._to.x - jump._from.x;
                            if (Mathf.Abs(curDX) > kEpsilon)
                                checkDir = Mathf.Sign(curDX);
                        }

                        bool doCorrection = true;
                        if (Mathf.Abs(checkDir) > kEpsilon)
                        {
                            float dist = (prevJump._to.x - jump._from.x) * checkDir;
                            if (dist < -kEpsilon)
                                doCorrection = false;
                        }

                        if (doCorrection)
                        {
                            float commonX = Mathf.Clamp(prevJump._to.x, overlapMin, overlapMax);
                            float commonY = jump._from.y;

                            if (Mathf.Abs(prevJump._to.x - commonX) > kEpsilon)
                            {
                                int prevIdx = jumps.Count - 1;
                                var pJump = jumps[prevIdx];
                                RecomputeJump(ref pJump, pJump._from.x, pJump._from.y, commonX, commonY, jumpSpeed, maxJumpHeight, gravity);
                                jumps[prevIdx] = pJump;
                                prevJump = pJump;
                            }

                            RecomputeJump(ref jump, commonX, commonY, jump._to.x, jump._to.y, jumpSpeed, maxJumpHeight, gravity);
                        }
                        else
                        {
                            prevWasConnection = false;
                        }
                    }
                    else
                    {
                        prevWasConnection = false;
                    }
                }

                // if (stepIndex == firstConnIdx)
                // {
                //     if (startPos.x >= tMin - kEpsilon && startPos.x <= tMax + kEpsilon)
                //     {
                //         float dir = Mathf.Sign(jump._to.x - jump._from.x);
                //         if (Mathf.Abs(dir) <= kEpsilon) dir = preferredDir != 0 ? preferredDir : 1f;
                //         RecomputeJump(ref jump, startPos.x, jump._from.y, jump._to.x, jump._to.y, jumpSpeed, maxJumpHeight, gravity);
                //     }
                // }

                if (stepIndex == lastConnIdx)
                {
                    bool doSnap = true;
                    float checkDir = preferredDir;
                    float curDX = jump._to.x - jump._from.x;
                    if (Mathf.Abs(curDX) > kEpsilon)
                        checkDir = Mathf.Sign(curDX);

                    if (Mathf.Abs(checkDir) > kEpsilon)
                    {
                        float dist = (jump._to.x - goalPos.x) * checkDir;
                        if (dist < -kEpsilon)
                            doSnap = false;
                    }

                    if (doSnap)
                        RecomputeJump(ref jump, jump._from.x, jump._from.y, goalPos.x, goalPos.y, jumpSpeed, maxJumpHeight, gravity);
                }

                jumps.Add(jump);
                consecutiveFromPrev.Add(prevWasConnection);
                prevJump = jump;
                prevWasConnection = true;
                stepIndex++;
            }

            int jumpIdx = 0;
            Vector2 currentPos = startPos;

            // Second pass: build segments
            for (int i = 0; i < pathNodes.Count - 1; i++)
            {
                var curr = pathNodes[i];
                var next = pathNodes[i + 1];

                bool isConnection = (curr._groundIndex != next._groundIndex);

                if (isConnection)
                {
                    NavMotionSegment jump = jumps[jumpIdx];
                    bool isConsecutive = consecutiveFromPrev[jumpIdx];
                    jumpIdx++;

                    if (!isConsecutive)
                    {
                        float dir = Mathf.Sign(jump._to.x - jump._from.x);
                        if (Mathf.Abs(dir) <= kEpsilon)
                            dir = Mathf.Sign(jump._to.x - currentPos.x);

                        float backDist = (jump._from.x - currentPos.x) * dir;
                        if (backDist < -kEpsilon)
                        {
                            RecomputeJump(ref jump, currentPos.x, currentPos.y, jump._to.x, jump._to.y, jumpSpeed, maxJumpHeight, gravity);
                            jumps[jumpIdx - 1] = jump;
                        }

                        AddWalk(currentPos, jump._from, walkSpeed, results);
                    }
                    
                    results.Add(jump);
                    currentPos = jump._to;
                }
            }

            AddWalk(currentPos, goalPos, walkSpeed, results);
        }

        public static void BuildAirMotionSegments(
            IReadOnlyList<Vector2> pathPoints,
            float moveSpeed,
            List<NavMotionSegment> results)
        {
            results.Clear();

            if (pathPoints == null || pathPoints.Count < 2)
                return;

            float resolvedMoveSpeed = Mathf.Max(0.01f, moveSpeed);
            for (int i = 0; i < pathPoints.Count - 1; i++)
            {
                AddAirMove(pathPoints[i], pathPoints[i + 1], resolvedMoveSpeed, results);
            }
        }

        private static void RecomputeJump(ref NavMotionSegment jump, float takeoffX, float takeoffY, float landingX, float landingY, float moveSpeed, float maxJumpHeight, float gravity)
        {
            ComputeJumpKinematics(takeoffX, takeoffY, landingX, landingY, moveSpeed, maxJumpHeight, gravity,
                out float duration, out float vx, out float vy, out float apexHeight);

            jump._from = new Vector2(takeoffX, takeoffY);
            jump._to = new Vector2(landingX, landingY);
            jump._initialVelocity = new Vector2(vx, vy);
            jump._duration = duration;
            jump._apexHeight = apexHeight;
        }

        private static void AddWalk(Vector2 p1, Vector2 p2, float moveSpeed, List<NavMotionSegment> segments)
        {
            float dist = Mathf.Abs(p2.x - p1.x);
            if (dist > kEpsilon)
            {
                int dir = Math.Sign(p2.x - p1.x);
                segments.Add(new NavMotionSegment
                {
                    _type = NavPathStepType.Walk,
                    _from = p1,
                    _to = p2,
                    _initialVelocity = new Vector2(dir * moveSpeed, 0),
                    _duration = dist / moveSpeed,
                    _gravity = 0
                });
            }
        }

        private static void AddAirMove(Vector2 from, Vector2 to, float moveSpeed, List<NavMotionSegment> segments)
        {
            float distance = Vector2.Distance(from, to);
            if (distance <= kEpsilon)
                return;

            Vector2 velocity = (to - from).normalized * moveSpeed;
            segments.Add(new NavMotionSegment
            {
                _type = NavPathStepType.Walk,
                _from = from,
                _to = to,
                _initialVelocity = velocity,
                _duration = distance / moveSpeed,
                _gravity = 0f,
                _apexHeight = 0f,
                _hasRanges = false,
            });
        }

        private static NavMotionSegment BuildJumpSegment(
            in RoomNavBakeData nav,
            in NavGroundSegmentPosition from,
            in NavGroundSegmentPosition to,
            Vector2 fromPos,
            Vector2 toPos,
            float moveSpeed,
            float maxJumpHeight,
            float gravity,
            int preferredDir,
            float tileSize,
            out float takeoffRangeMin,
            out float takeoffRangeMax,
            out float landingRangeMin,
            out float landingRangeMax)
        {
            var fromSeg = nav._groundSegments[from._groundIndex];
            var toSeg = nav._groundSegments[to._groundIndex];

            // Use baked cache directly
            float fromMinX = fromSeg._minX;
            float fromMaxX = fromSeg._maxX;
            float toMinX = toSeg._minX;
            float toMaxX = toSeg._maxX;

            float allowedJumpDist = Mathf.Max(0f, moveSpeed);

            float takeoffMin, takeoffMax, landingMin, landingMax;
            float takeoffX, landingX;

            // Check Horizontal Overlap
            float overlapMin = Mathf.Max(fromMinX, toMinX);
            float overlapMax = Mathf.Min(fromMaxX, toMaxX);
            
            // "Touching" (overlap length approx 0) is not overlapping. 
            // Only consider overlapping if the overlap interval is strictly positive and wider than epsilon.
            bool isOverlapping = (overlapMax - overlapMin) > kEpsilon;

            if (isOverlapping)
            {
                // Rule 1: Vertical Jump (or minimal shift within overlap)
                takeoffMin = overlapMin;
                takeoffMax = overlapMax;
                landingMin = overlapMin;
                landingMax = overlapMax;

                // Rule 4: Closer to current position/direction
                takeoffX = Mathf.Clamp(fromPos.x, takeoffMin, takeoffMax);
                landingX = takeoffX; 
            }
            else
            {
                // Rule 2 & 3: Gap Jump
                
                // If From is Left of To (Gap is Positive X)
                bool isTargetRight = (fromMaxX <= toMinX + kEpsilon);
                // If From is Right of To (Gap is Negative X)
                bool isTargetLeft = (fromMinX >= toMaxX - kEpsilon);

                // Use preferredDir or relative position as tie-breaker if logic fails (should not if disjoint)
                if (!isTargetRight && !isTargetLeft)
                {
                     if (Mathf.Abs(toMinX - fromMaxX) < Mathf.Abs(toMaxX - fromMinX)) isTargetRight = true;
                     else isTargetLeft = true;
                }

                if (isTargetRight)
                {
                    // Target is Right
                    // Rule 2: Landing is closest point on To -> toMinX
                    landingMin = toMinX;
                    landingMax = toMinX;
                    landingX = toMinX;
                    
                    // Rule 3: Takeoff Range
                    // From [Landing - MaxDist] to [Landing] (clamped to FromSeg)
                    // We need closest points to landing, so the range is [Max(fromMin, L-dist), fromMax]
                    
                    float limitFar = landingX - allowedJumpDist; 
                    
                    takeoffMin = Mathf.Max(fromMinX, limitFar);
                    takeoffMax = fromMaxX;

                    // Touching case: shift start back by 1 tile
                    if (Mathf.Abs(fromMaxX - toMinX) < kEpsilon)
                        takeoffMax = Mathf.Max(fromMinX, fromMaxX - tileSize);

                    if (takeoffMin > takeoffMax) takeoffMin = takeoffMax; 
                    
                    takeoffX = Mathf.Clamp(fromPos.x, takeoffMin, takeoffMax);
                }
                else
                {
                    // Target is Left
                    // Rule 2: Landing is closest point on To -> toMaxX
                    landingMin = toMaxX;
                    landingMax = toMaxX;
                    landingX = toMaxX;
                    
                    // Rule 3: Takeoff Range
                    // From [Landing] to [Landing + MaxDist] (clamped to FromSeg)
                    float limitFar = landingX + allowedJumpDist;
                    
                    takeoffMin = fromMinX;

                    // Touching case: shift start back by 1 tile
                    if (Mathf.Abs(fromMinX - toMaxX) < kEpsilon)
                        takeoffMin = Mathf.Min(fromMaxX, fromMinX + tileSize);
                    
                    takeoffMax = Mathf.Min(fromMaxX, limitFar);
                    if (takeoffMin > takeoffMax) takeoffMax = takeoffMin;
                    
                    takeoffX = Mathf.Clamp(fromPos.x, takeoffMin, takeoffMax);
                }
            }

            takeoffRangeMin = takeoffMin;
            takeoffRangeMax = takeoffMax;
            landingRangeMin = landingMin;
            landingRangeMax = landingMax;

            float takeoffY = fromPos.y;
            float landingY = toPos.y;

            ComputeJumpKinematics(takeoffX, takeoffY, landingX, landingY, moveSpeed, maxJumpHeight, gravity,
                out float duration, out float vx, out float vy, out float apexHeight);

            return new NavMotionSegment
            {
                _type = NavPathStepType.Connection,
                _from = new Vector2(takeoffX, takeoffY),
                _to = new Vector2(landingX, landingY),
                _initialVelocity = new Vector2(vx, vy),
                _duration = duration,
                _gravity = gravity,
                _apexHeight = apexHeight,
                _hasRanges = true,
                _takeoffRangeMinX = takeoffRangeMin,
                _takeoffRangeMaxX = takeoffRangeMax,
                _landingRangeMinX = landingRangeMin,
                _landingRangeMaxX = landingRangeMax,
            };
        }

        private static void ComputeJumpKinematics(
            float takeoffX,
            float takeoffY,
            float landingX,
            float landingY,
            float moveSpeed,
            float maxJumpHeight,
            float gravity,
            out float duration,
            out float vx,
            out float vy,
            out float apexHeight)
        {
            float dx = landingX - takeoffX;
            float dy = landingY - takeoffY;
            float airDist = Mathf.Abs(dx);

            float effectiveSpeed = Mathf.Min(moveSpeed, Mathf.Max(0.01f, airDist));
            duration = Mathf.Max(0.01f, airDist / effectiveSpeed);

            if (airDist < kEpsilon)
            {
                duration = 0.5f;
                if (gravity > kEpsilon)
                    duration = Mathf.Sqrt(2 * Mathf.Abs(dy) / gravity);
            }

            vy = (dy + 0.5f * gravity * duration * duration) / duration;

            float dir = Mathf.Sign(dx);
            if (Mathf.Abs(dx) < kEpsilon)
                dir = 0;

            vx = dir * effectiveSpeed;
            apexHeight = takeoffY + (vy * vy) / (2f * gravity);

            if (maxJumpHeight > 0f)
            {
                float limitApexY = takeoffY + maxJumpHeight;
                if (apexHeight > limitApexY)
                {
                    float minFeasible = Mathf.Max(takeoffY, landingY) + 0.01f;
                    float clampedApex = Mathf.Max(limitApexY, minFeasible);

                    float h0 = clampedApex - takeoffY;
                    float h1 = clampedApex - landingY;
                    if (h0 < 0) h0 = 0;
                    if (h1 < 0) h1 = 0;

                    float t_new = Mathf.Sqrt(2 * h0 / gravity) + Mathf.Sqrt(2 * h1 / gravity);
                    float v_x_new = airDist / t_new;

                    if (v_x_new <= moveSpeed + 0.001f)
                    {
                        duration = t_new;
                        vx = (Mathf.Abs(dx) < kEpsilon) ? 0 : dir * v_x_new;
                        vy = (dy + 0.5f * gravity * duration * duration) / duration;
                        apexHeight = clampedApex;
                    }
                }
            }
        }
    }
}
