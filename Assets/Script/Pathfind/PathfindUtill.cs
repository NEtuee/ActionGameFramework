using UnityEngine;
using System;
using System.Collections.Generic;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;
using Unity.Mathematics;


#if UNITY_EDITOR
using UnityEditor;
#endif

namespace GameFramework
{
    public static class PathfindUtill
    {
        private const float kEpsilon = 0.0001f;
        private const float kRateQuantize = 0.0005f;
        private static readonly Collider2D[] _airNavOverlapResults = new Collider2D[32];
    #if UNITY_EDITOR
        private static readonly Vector3 kAirNavBakeWorldOffset = new Vector3(100000f, 100000f, 0f);
    #endif

        private struct NodeKey : IEquatable<NodeKey>
        {
            public readonly short GroundIndex;
            public readonly int RateQ;

            public NodeKey(short groundIndex, float rate)
            {
                GroundIndex = groundIndex;
                RateQ = Mathf.RoundToInt(rate / kRateQuantize);
            }

            public bool Equals(NodeKey other) => GroundIndex == other.GroundIndex && RateQ == other.RateQ;
            public override bool Equals(object obj) => obj is NodeKey other && Equals(other);
            public override int GetHashCode() => (GroundIndex * 397) ^ RateQ;
        }

        public static void BakeWorldNav(WorldMapData worldMapData)
        {
            foreach(var roomData in worldMapData._rooms)
            {
                BakeRoomNav(worldMapData, roomData);
            }
        }

        public static void BakeWorldNav(WorldMapData worldMapData, float maxConnectHorizontalTiles, float maxConnectVerticalTiles)
        {
            foreach (var roomData in worldMapData._rooms)
            {
                BakeRoomNav(worldMapData, roomData, maxConnectHorizontalTiles, maxConnectVerticalTiles);
            }
        }

        public static void BakeWorldNav(WorldMapData worldMapData, float maxConnectHorizontalTiles, float maxConnectVerticalTiles, float airCellSize, int airChunkCellCount, LayerMask airBakeLayerMask)
        {
            if (worldMapData == null || worldMapData._rooms == null)
                return;

            float resolvedAirCellSize = Mathf.Max(0.01f, airCellSize);
            int resolvedAirChunkCellCount = Mathf.Max(1, airChunkCellCount);

            foreach (var roomData in worldMapData._rooms)
            {
                BakeRoomNav(worldMapData, roomData, maxConnectHorizontalTiles, maxConnectVerticalTiles, resolvedAirCellSize, resolvedAirChunkCellCount, airBakeLayerMask);
            }
        }

        public static void BakeRoomNav(WorldMapData worldMapData, RoomData roomData)
        {
            BakeRoomNav(worldMapData, roomData, 5f, 5f);
        }

        public static void BakeRoomNav(WorldMapData worldMapData, RoomData roomData, float maxConnectHorizontalTiles, float maxConnectVerticalTiles)
        {
            Tilemap terrain = roomData._roomPrefab.transform.Find("WallLayer").GetComponentInChildren<Tilemap>();
            if (terrain == null)
            {
                DebugUtill.Assert(false, "RoomPrefab에 Tilemap이 없습니다.");
                return;
            }

            Tilemap platform = roomData._roomPrefab.transform.Find("PlatformLayer").GetComponentInChildren<Tilemap>();
            if (platform == null)
            {
                DebugUtill.Assert(false, "RoomPrefab에 Tilemap이 없습니다.");
                return;
            }

            List<NavGroundSegment> groundSegments = new List<NavGroundSegment>();

            float tileSize = worldMapData._tileSize;

            float maxHorizontal = Mathf.Max(0f, maxConnectHorizontalTiles) * tileSize;
            float maxVertical = Mathf.Max(0f, maxConnectVerticalTiles) * tileSize;


            BoundsInt roomBounds = GetRoomLocalTileBounds(worldMapData, roomData);

            AppendGroundSegmentsFromTilemap(terrain, tileSize, roomBounds, groundSegments);
            AppendGroundSegmentsFromTilemap(platform, tileSize, roomBounds, groundSegments);

            roomData._navBakeData._groundSegments = groundSegments.ToArray();

            // Ground connection bake
            var connections = new List<NavGroundConnection>();
            CreateGroundConnection(terrain, platform, tileSize, in groundSegments, connections, maxHorizontal, maxVertical);
            roomData._navBakeData._jumpEdges = connections.ToArray();


            BakeNavGraph(roomData);
        }

        public static void BakeRoomNav(WorldMapData worldMapData, RoomData roomData, float maxConnectHorizontalTiles, float maxConnectVerticalTiles, float airCellSize, int airChunkCellCount, LayerMask airBakeLayerMask)
        {
            BakeRoomNav(worldMapData, roomData, maxConnectHorizontalTiles, maxConnectVerticalTiles);
            BakeAirNav(roomData, airCellSize, airChunkCellCount, airBakeLayerMask);
        }

        private static void BakeNavGraph(RoomData roomData)
        {
            var nav = roomData._navBakeData;
            if (nav._groundSegments == null) return;

            var nodesLocal = new List<NavGraphNode>();
            
            // To emulate EnsureNode logic and grouping, we first collect all unique points.
            // Using a Dictionary to deduplicate.
            var uniquePoints = new Dictionary<NodeKey, NavGraphNode>();

            void AddPoint(short groundIndex, float rate)
            {
                var key = new NodeKey(groundIndex, rate);
                if (!uniquePoints.ContainsKey(key))
                {
                    float r = key.RateQ * kRateQuantize;
                    Vector2 pos = Vector2.zero;
                    if (groundIndex >= 0 && groundIndex < nav._groundSegments.Length)
                    {
                        var seg = nav._groundSegments[groundIndex];
                        pos = Vector2.Lerp(seg._start, seg._end, Mathf.Clamp01(r));
                    }
                    
                    uniquePoints.Add(key, new NavGraphNode
                    {
                        _groundIndex = groundIndex,
                        _rate = r,
                        _pos = pos,
                        _edgeStartIndex = -1,
                        _edgeCount = 0
                    });
                }
            }

            if (nav._jumpEdges != null)
            {
                foreach (var c in nav._jumpEdges)
                {
                    if (c._fromGroundIndex < 0 || c._toGroundIndex < 0) continue;
                    AddPoint(c._fromGroundIndex, c._fromRate);
                    AddPoint(c._toGroundIndex, c._toRate);
                }
            }

            // Now put them into a list and sort
            var sortedNodes = new List<NavGraphNode>(uniquePoints.Count);
            var ranges = new NavNodeSegmentRange[nav._groundSegments.Length];

            // 1. Group by segment
            var nodesBySegment = new Dictionary<short, List<NavGraphNode>>();
            foreach(var kv in uniquePoints)
            {
                short seg = kv.Key.GroundIndex;
                if(!nodesBySegment.TryGetValue(seg, out var list))
                {
                    list = new List<NavGraphNode>();
                    nodesBySegment[seg] = list;
                }
                list.Add(kv.Value);
            }

            // 2. Sort and Flatten
            for (short s = 0; s < nav._groundSegments.Length; ++s)
            {
                if (nodesBySegment.TryGetValue(s, out var list))
                {
                    list.Sort((a, b) => a._rate.CompareTo(b._rate));

                    int startIdx = sortedNodes.Count;
                    sortedNodes.AddRange(list);
                    ranges[s] = new NavNodeSegmentRange { _startIndex = startIdx, _count = list.Count };
                }
                else
                {
                    ranges[s] = new NavNodeSegmentRange { _startIndex = -1, _count = 0 };
                }
            }

            // 3. Build Adjacency
            var finalAdjacency = new List<List<NavGraphEdge>>(sortedNodes.Count);
            for (int i = 0; i < sortedNodes.Count; ++i) finalAdjacency.Add(new List<NavGraphEdge>());

            // Helper to match node by key using ranges (since we sorted them)
            int FindNodeIdx(short groundIndex, float rate)
            {
                if (groundIndex < 0 || groundIndex >= ranges.Length) return -1;
                var range = ranges[groundIndex];
                if (range._count == 0) return -1;
                
                int rateQ = Mathf.RoundToInt(rate / kRateQuantize);
                
                // Since it's sorted, we can binary search or linear.
                // Linear is fine for small count.
                for (int i = 0; i < range._count; ++i)
                {
                    int idx = range._startIndex + i;
                    int nodeQ = Mathf.RoundToInt(sortedNodes[idx]._rate / kRateQuantize);
                    if (nodeQ == rateQ) return idx;
                }
                return -1;
            }

            // Walk Edges
            for (int s = 0; s < nav._groundSegments.Length; ++s)
            {
                var range = ranges[s];
                if (range._count < 2) continue;

                for (int i = 0; i < range._count - 1; ++i)
                {
                    int u = range._startIndex + i;
                    int v = range._startIndex + i + 1;

                    float cost = Mathf.Abs(sortedNodes[v]._pos.x - sortedNodes[u]._pos.x);
                    // if cost too small?
                    if (cost > kEpsilon)
                    {
                        finalAdjacency[u].Add(new NavGraphEdge { _toNodeIndex = v, _cost = cost, _type = NavPathStepType.Walk, _direction = 0 });
                        finalAdjacency[v].Add(new NavGraphEdge { _toNodeIndex = u, _cost = cost, _type = NavPathStepType.Walk, _direction = 0 });
                    }
                }
            }

            // Jump Edges
            if (nav._jumpEdges != null)
            {
                foreach (var c in nav._jumpEdges)
                {
                    int u = FindNodeIdx(c._fromGroundIndex, c._fromRate);
                    int v = FindNodeIdx(c._toGroundIndex, c._toRate);

                    if (u >= 0 && v >= 0)
                    {
                        float cost = Vector2.Distance(sortedNodes[u]._pos, sortedNodes[v]._pos);
                        int dir = Mathf.Sign(sortedNodes[v]._pos.x - sortedNodes[u]._pos.x) >= 0f ? 1 : -1;

                        finalAdjacency[u].Add(new NavGraphEdge { _toNodeIndex = v, _cost = cost, _type = NavPathStepType.Connection, _direction = dir });
                        finalAdjacency[v].Add(new NavGraphEdge { _toNodeIndex = u, _cost = cost, _type = NavPathStepType.Connection, _direction = -dir });
                    }
                }
            }

            // 4. Flatten Edges and Update Nodes
            var allEdges = new List<NavGraphEdge>();
            for (int i = 0; i < sortedNodes.Count; ++i)
            {
                var node = sortedNodes[i];
                node._edgeStartIndex = allEdges.Count;
                node._edgeCount = finalAdjacency[i].Count;
                sortedNodes[i] = node;

                allEdges.AddRange(finalAdjacency[i]);
            }

            roomData._navBakeData._nodes = sortedNodes.ToArray();
            roomData._navBakeData._edges = allEdges.ToArray();
            roomData._navBakeData._nodeRanges = ranges;
        }

        private static void GetMinMaxX(in NavGroundSegment seg, out float minX, out float maxX)
        {
            minX = seg._minX;
            maxX = seg._maxX;
        }

        private static float GetY(in NavGroundSegment seg)
        {
            return seg._y;
        }

        private static bool TryGetClosestPointsOnHorizontalSegments(
            in NavGroundSegment a,
            in NavGroundSegment b,
            out Vector2 aPoint,
            out Vector2 bPoint,
            out float distance)
        {
            GetMinMaxX(a, out float aMinX, out float aMaxX);
            GetMinMaxX(b, out float bMinX, out float bMaxX);

            float aLen = aMaxX - aMinX;
            float bLen = bMaxX - bMinX;
            if (aLen <= kEpsilon || bLen <= kEpsilon)
            {
                aPoint = default;
                bPoint = default;
                distance = float.MaxValue;
                return false;
            }

            float ay = GetY(a);
            float by = GetY(b);

            float overlapMin = Mathf.Max(aMinX, bMinX);
            float overlapMax = Mathf.Min(aMaxX, bMaxX);

            if (overlapMax - overlapMin > kEpsilon)
            {
                float x = (overlapMin + overlapMax) * 0.5f;
                aPoint = new Vector2(x, ay);
                bPoint = new Vector2(x, by);
                distance = Mathf.Abs(by - ay);
                return true;
            }

            if (aMaxX <= bMinX)
            {
                aPoint = new Vector2(aMaxX, ay);
                bPoint = new Vector2(bMinX, by);
            }
            else
            {
                aPoint = new Vector2(aMinX, ay);
                bPoint = new Vector2(bMaxX, by);
            }

            distance = Vector2.Distance(aPoint, bPoint);
            return true;
        }

        private static float GetRateOnSegment(in NavGroundSegment seg, float x)
        {
            GetMinMaxX(seg, out float minX, out float maxX);
            float len = maxX - minX;
            if (len <= kEpsilon)
                return 0f;
            return Mathf.Clamp01((x - minX) / len);
        }

        private static float GetPaddedXOnSegment(in NavGroundSegment seg, float desiredX, float padding)
        {
            GetMinMaxX(seg, out float minX, out float maxX);
            float paddedMin = minX + Mathf.Max(0f, padding);
            float paddedMax = maxX - Mathf.Max(0f, padding);

            // 구간이 너무 짧아서 padding을 적용할 수 없으면 중앙으로
            if (paddedMax < paddedMin)
                return (minX + maxX) * 0.5f;

            return Mathf.Clamp(desiredX, paddedMin, paddedMax);
        }

        private static bool HasBlockingTileOnLine(Tilemap tilemap, float tileSize, Vector2 from, Vector2 to)
        {
            if (tilemap == null)
                return false;

            float dist = Vector2.Distance(from, to);
            if (dist <= kEpsilon)
                return false;

            // endpoints가 속한 셀은 제외(from/to 자체)
            int ignoreAX = Mathf.FloorToInt(from.x / tileSize);
            int ignoreAY = Mathf.FloorToInt((from.y - kEpsilon) / tileSize);
            int ignoreBX = Mathf.FloorToInt(to.x / tileSize);
            int ignoreBY = Mathf.FloorToInt((to.y - kEpsilon) / tileSize);

            float step = Mathf.Max(tileSize * 0.25f, 0.01f);
            int steps = Mathf.Clamp(Mathf.CeilToInt(dist / step), 4, 512);

            int lastX = int.MinValue;
            int lastY = int.MinValue;

            // from/to를 제외한 중간만 검사
            for (int s = 1; s < steps; s++)
            {
                float t = (float)s / steps;
                Vector2 p = Vector2.Lerp(from, to, t);

                int cellX = Mathf.FloorToInt(p.x / tileSize);
                int cellY = Mathf.FloorToInt((p.y - kEpsilon) / tileSize);

                // 같은 셀 중복 검사 방지
                if (cellX == lastX && cellY == lastY)
                    continue;
                lastX = cellX;
                lastY = cellY;

                if ((cellX == ignoreAX && cellY == ignoreAY) || (cellX == ignoreBX && cellY == ignoreBY))
                    continue;

                if (tilemap.GetTile(new Vector3Int(cellX, cellY, 0)) != null)
                    return true;
            }

            return false;
        }

        private static bool HasBlockingTileOnLine(Tilemap tilemapA, Tilemap tilemapB, float tileSize, Vector2 from, Vector2 to)
        {
            if (HasBlockingTileOnLine(tilemapA, tileSize, from, to))
                return true;

            if (HasBlockingTileOnLine(tilemapB, tileSize, from, to))
                return true;

            return false;
        }

        private static void CreateGroundConnection(
            Tilemap terrainTilemap,
            Tilemap platformTilemap,
            float tileSize,
            in List<NavGroundSegment> groundSegments,
            List<NavGroundConnection> jumpEdges,
            float maxConnectHorizontal,
            float maxConnectVertical)
        {
            if (terrainTilemap == null && platformTilemap == null)
                return;

            if (groundSegments == null || groundSegments.Count == 0)
                return;

            const float kConnectionPointPadding = 0.1f;

            int count = Mathf.Min(groundSegments.Count, short.MaxValue);
            for (int i = 0; i < count; i++)
            {
                for (int j = i + 1; j < count; j++)
                {
                    var fromSeg = groundSegments[i];
                    var toSeg = groundSegments[j];

                    if (!TryGetClosestPointsOnHorizontalSegments(in fromSeg, in toSeg, out var aPoint, out var bPoint, out float dist))
                        continue;

                    float dx = Mathf.Abs(aPoint.x - bPoint.x);
                    float dy = Mathf.Abs(aPoint.y - bPoint.y);
                    if (dx > maxConnectHorizontal + kEpsilon || dy > maxConnectVertical + kEpsilon)
                        continue;

                    // tilemap 셀 참조 안정성을 위해, connection 점을 segment 안쪽으로 약간 밀어준다.
                    aPoint.x = GetPaddedXOnSegment(in fromSeg, aPoint.x, kConnectionPointPadding);
                    bPoint.x = GetPaddedXOnSegment(in toSeg, bPoint.x, kConnectionPointPadding);

                    // 수평 연결만 타일 막힘 검사 (위가 막혀 있어도 점프 연결 허용)
                    if (Mathf.Abs(aPoint.y - bPoint.y) <= kEpsilon)
                    {
                        if (HasBlockingTileOnLine(terrainTilemap, platformTilemap, tileSize, aPoint, bPoint))
                            continue;
                    }

                    float fromRate = GetRateOnSegment(in fromSeg, aPoint.x);
                    float toRate = GetRateOnSegment(in toSeg, bPoint.x);

                    jumpEdges.Add(new NavGroundConnection
                    {
                        _fromGroundIndex = (short)i,
                        _toGroundIndex = (short)j,
                        _fromRate = fromRate,
                        _toRate = toRate,
                    });
                }
            }
        }

        private static BoundsInt GetRoomLocalTileBounds(WorldMapData worldMapData, RoomData roomData)
        {
            // RoomData._bound is in world coordinates. Convert to room-local by subtracting pivot.
            Vector3 pivot = roomData.GetRoomPosition();
            float tile = Mathf.Max(0.0001f, worldMapData._tileSize);

            float localMinX = roomData._bound.Min.x - pivot.x;
            float localMinY = roomData._bound.Min.y - pivot.y;
            float localMaxX = roomData._bound.Max.x - pivot.x;
            float localMaxY = roomData._bound.Max.y - pivot.y;

            int xMin = Mathf.FloorToInt(localMinX / tile);
            int yMin = Mathf.FloorToInt(localMinY / tile);
            int xMax = Mathf.CeilToInt(localMaxX / tile);
            int yMax = Mathf.CeilToInt(localMaxY / tile);

            return new BoundsInt(xMin, yMin, 0, Mathf.Max(1, xMax - xMin), Mathf.Max(1, yMax - yMin), 1);
        }

        private static void AppendGroundSegmentsFromTilemap(Tilemap tilemap, float tileSize, BoundsInt bounds, List<NavGroundSegment> groundSegments)
        {
            if (tilemap == null)
                return;

            BoundsInt useBounds = bounds;

            // 특정 셀(x,y)에 타일이 있고 그 위(y+1)가 비어있으면 "바닥"으로 취급
            for (int y = useBounds.yMin; y < useBounds.yMax - 1; y++)
            {
                int startX = -1;
                for (int x = useBounds.xMin; x < useBounds.xMax; x++)
                {
                    bool validGround = false;
                    if (tilemap.GetTile(new Vector3Int(x, y, 0)) != null)
                    {
                        if (tilemap.GetTile(new Vector3Int(x, y + 1, 0)) == null)
                        {
                            validGround = true;
                            if (startX == -1)
                                startX = x;
                        }
                    }

                    if (!validGround)
                    {
                        if (startX != -1)
                        {
                            float yPlane = (y + 1) * tileSize;
                            Vector2 s = new Vector2(startX * tileSize, yPlane);
                            Vector2 e = new Vector2(x * tileSize, yPlane);
                            var segment = new NavGroundSegment
                            {
                                _start = s,
                                _end = e,
                                _minX = Mathf.Min(s.x, e.x),
                                _maxX = Mathf.Max(s.x, e.x),
                                _y = yPlane
                            };
                            groundSegments.Add(segment);
                            startX = -1;
                        }
                    }
                }

                if (startX != -1)
                {
                    float yPlane = (y + 1) * tileSize;
                    Vector2 s = new Vector2(startX * tileSize, yPlane);
                    Vector2 e = new Vector2(useBounds.xMax * tileSize, yPlane);
                    var segment = new NavGroundSegment
                    {
                        _start = s,
                        _end = e,
                        _minX = Mathf.Min(s.x, e.x),
                        _maxX = Mathf.Max(s.x, e.x),
                        _y = yPlane
                    };
                    groundSegments.Add(segment);
                }
            }
        }

        private static void AppendGroundSegmentsFromTilemap(Tilemap tilemap, float tileSize, List<NavGroundSegment> groundSegments)
        {
            if (tilemap == null)
                return;

            tilemap.CompressBounds();
            AppendGroundSegmentsFromTilemap(tilemap, tileSize, tilemap.cellBounds, groundSegments);
        }

        private static void BakeAirNav(RoomData roomData, float cellSize, int chunkCellCount, LayerMask airBakeLayerMask)
        {
            if (roomData == null)
                return;

            roomData._navBakeData._airNavBakeData = default;

            if (roomData._roomPrefab == null)
                return;

            cellSize = Mathf.Max(0.01f, cellSize);
            chunkCellCount = Mathf.Max(1, chunkCellCount);

#if UNITY_EDITOR
            List<Vector2> outlineLocal = GetRoomOutlineLocalPoints(roomData);
            if (outlineLocal == null || outlineLocal.Count < 3)
                return;

            Rect localBounds = GetPolygonBounds(outlineLocal);
            if (localBounds.width <= kEpsilon || localBounds.height <= kEpsilon)
                return;

            string prefabPath = AssetDatabase.GetAssetPath(roomData._roomPrefab);
            if (string.IsNullOrEmpty(prefabPath))
            {
                DebugUtill.Assert(false, $"Room prefab asset path를 찾을 수 없습니다. [Room: {roomData._roomName}]");
                return;
            }

            GameObject prefabRoot = null;
            try
            {
                prefabRoot = PrefabUtility.LoadPrefabContents(prefabPath);
                if (prefabRoot == null)
                {
                    DebugUtill.Assert(false, $"Room prefab contents를 로드하지 못했습니다. [Room: {roomData._roomName}]");
                    return;
                }

                prefabRoot.transform.position = kAirNavBakeWorldOffset;
                prefabRoot.transform.rotation = Quaternion.identity;
                Physics2D.SyncTransforms();

                roomData._navBakeData._airNavBakeData = BuildAirNavBakeData(roomData, prefabRoot, outlineLocal, localBounds, cellSize, chunkCellCount, airBakeLayerMask);
            }
            finally
            {
                if (prefabRoot != null)
                    PrefabUtility.UnloadPrefabContents(prefabRoot);
            }
#endif
        }

#if UNITY_EDITOR
        private static RoomAirNavBakeData BuildAirNavBakeData(
            RoomData roomData,
            GameObject prefabRoot,
            List<Vector2> outlineLocal,
            Rect localBounds,
            float cellSize,
            int chunkCellCount,
            LayerMask airBakeLayerMask)
        {
            int cellCountX = Mathf.Max(1, Mathf.CeilToInt(localBounds.width / cellSize));
            int cellCountY = Mathf.Max(1, Mathf.CeilToInt(localBounds.height / cellSize));
            int chunkCountX = Mathf.CeilToInt((float)cellCountX / chunkCellCount);
            int chunkCountY = Mathf.CeilToInt((float)cellCountY / chunkCellCount);
            int chunkBitCount = chunkCellCount * chunkCellCount;

            AirNavChunkBakeData[] chunks = new AirNavChunkBakeData[chunkCountX * chunkCountY];
            List<byte> mixedChunkBits = new List<byte>();
            bool[] chunkBlockedFlags = new bool[chunkBitCount];
            float[] cellGroundDistances = new float[cellCountX * cellCountY];
            Array.Fill(cellGroundDistances, -1f);

            ContactFilter2D contactFilter = new ContactFilter2D();
            contactFilter.useTriggers = false;
            contactFilter.useLayerMask = true;
            contactFilter.SetLayerMask(airBakeLayerMask);

            Vector2 origin = new Vector2(localBounds.xMin, localBounds.yMin);
            Vector2 cellQuerySize = new Vector2(cellSize, cellSize);

            for (int chunkY = 0; chunkY < chunkCountY; chunkY++)
            {
                for (int chunkX = 0; chunkX < chunkCountX; chunkX++)
                {
                    AirNavChunkBakeData chunkBakeData = new AirNavChunkBakeData
                    {
                        _chunkX = chunkX,
                        _chunkY = chunkY,
                        _state = AirNavChunkState.Outside,
                        _occupancyBitStartIndex = 0,
                        _occupancyBitCount = 0,
                    };

                    int startCellX = chunkX * chunkCellCount;
                    int startCellY = chunkY * chunkCellCount;
                    int widthCellCount = Mathf.Min(chunkCellCount, cellCountX - startCellX);
                    int heightCellCount = Mathf.Min(chunkCellCount, cellCountY - startCellY);
                    Rect localChunkRect = new Rect(
                        origin.x + startCellX * cellSize,
                        origin.y + startCellY * cellSize,
                        widthCellCount * cellSize,
                        heightCellCount * cellSize);

                    AirNavRectRelation rectRelation = GetRectPolygonRelation(outlineLocal, localChunkRect);
                    if (rectRelation == AirNavRectRelation.Outside)
                    {
                        chunks[chunkY * chunkCountX + chunkX] = chunkBakeData;
                        continue;
                    }

                    bool chunkBlocked = IsAirNavBoundsBlocked(prefabRoot, contactFilter, localChunkRect.center, localChunkRect.size);
                    if (rectRelation == AirNavRectRelation.Inside && chunkBlocked == false)
                    {
                        chunkBakeData._state = AirNavChunkState.Free;
                        FillChunkGroundDistances(roomData, origin, cellSize, startCellX, startCellY, widthCellCount, heightCellCount, cellCountX, cellGroundDistances);
                        chunks[chunkY * chunkCountX + chunkX] = chunkBakeData;
                        continue;
                    }

                    Array.Clear(chunkBlockedFlags, 0, chunkBlockedFlags.Length);

                    bool hasInsideCell = false;
                    bool hasOutsideCell = false;
                    bool hasBlockedCell = false;

                    for (int localY = 0; localY < chunkCellCount; localY++)
                    {
                        for (int localX = 0; localX < chunkCellCount; localX++)
                        {
                            int bitIndex = localY * chunkCellCount + localX;
                            int cellX = startCellX + localX;
                            int cellY = startCellY + localY;

                            bool blocked = true;
                            bool isInside = false;

                            if (cellX < cellCountX && cellY < cellCountY)
                            {
                                Vector2 localCellCenter = origin + new Vector2((cellX + 0.5f) * cellSize, (cellY + 0.5f) * cellSize);
                                isInside = IsCellInsideRoom(outlineLocal, localCellCenter, cellSize);

                                int cellIndex = cellY * cellCountX + cellX;
                                if (isInside)
                                    cellGroundDistances[cellIndex] = ComputeAirCellGroundDistance(roomData, localCellCenter);

                                if (isInside)
                                    blocked = IsAirNavBoundsBlocked(prefabRoot, contactFilter, localCellCenter, cellQuerySize);
                            }

                            chunkBlockedFlags[bitIndex] = blocked;

                            if (isInside)
                            {
                                hasInsideCell = true;
                                if (blocked)
                                    hasBlockedCell = true;
                            }
                            else
                            {
                                hasOutsideCell = true;
                            }
                        }
                    }

                    if (hasInsideCell == false)
                    {
                        chunkBakeData._state = AirNavChunkState.Outside;
                    }
                    else if (hasOutsideCell == false && hasBlockedCell == false)
                    {
                        chunkBakeData._state = AirNavChunkState.Free;
                    }
                    else
                    {
                        chunkBakeData._state = AirNavChunkState.Mixed;
                        chunkBakeData._occupancyBitStartIndex = mixedChunkBits.Count * 8;
                        chunkBakeData._occupancyBitCount = chunkBitCount;
                        AppendChunkOccupancyBits(mixedChunkBits, chunkBlockedFlags, chunkBitCount);
                    }

                    chunks[chunkY * chunkCountX + chunkX] = chunkBakeData;
                }
            }

            return new RoomAirNavBakeData
            {
                _isBaked = true,
                _origin = origin,
                _cellSize = cellSize,
                _cellCountX = cellCountX,
                _cellCountY = cellCountY,
                _chunkCellCountX = chunkCellCount,
                _chunkCellCountY = chunkCellCount,
                _chunkCountX = chunkCountX,
                _chunkCountY = chunkCountY,
                _bakedAgentRadius = cellSize * 0.5f,
                _bakedAgentHeight = cellSize,
                _chunks = chunks,
                _mixedChunkOccupancyBits = mixedChunkBits.ToArray(),
                _cellGroundDistances = cellGroundDistances,
            };
        }

        private static void FillChunkGroundDistances(
            RoomData roomData,
            Vector2 origin,
            float cellSize,
            int startCellX,
            int startCellY,
            int widthCellCount,
            int heightCellCount,
            int totalCellCountX,
            float[] cellGroundDistances)
        {
            for (int localY = 0; localY < heightCellCount; localY++)
            {
                for (int localX = 0; localX < widthCellCount; localX++)
                {
                    int cellX = startCellX + localX;
                    int cellY = startCellY + localY;
                    int cellIndex = cellY * totalCellCountX + cellX;
                    Vector2 localCellCenter = origin + new Vector2((cellX + 0.5f) * cellSize, (cellY + 0.5f) * cellSize);
                    cellGroundDistances[cellIndex] = ComputeAirCellGroundDistance(roomData, localCellCenter);
                }
            }
        }

        private static float ComputeAirCellGroundDistance(RoomData roomData, Vector2 localCellCenter)
        {
            if (roomData == null || roomData._navBakeData._groundSegments == null)
                return -1f;

            NavGroundSegment[] groundSegments = roomData._navBakeData._groundSegments;
            float bestDistance = float.PositiveInfinity;

            for (int i = 0; i < groundSegments.Length; i++)
            {
                NavGroundSegment segment = groundSegments[i];
                if (localCellCenter.x < segment._minX || localCellCenter.x > segment._maxX)
                    continue;

                float distance = localCellCenter.y - segment._y;
                if (distance < 0f || distance >= bestDistance)
                    continue;

                bestDistance = distance;
            }

            return float.IsPositiveInfinity(bestDistance) ? -1f : bestDistance;
        }

        private static void AppendChunkOccupancyBits(List<byte> destination, bool[] blockedFlags, int bitCount)
        {
            int byteCount = (bitCount + 7) / 8;
            int byteStartIndex = destination.Count;

            for (int i = 0; i < byteCount; i++)
            {
                destination.Add(0);
            }

            for (int bitIndex = 0; bitIndex < bitCount; bitIndex++)
            {
                if (blockedFlags[bitIndex] == false)
                    continue;

                int byteIndex = byteStartIndex + (bitIndex / 8);
                int bitOffset = bitIndex % 8;
                destination[byteIndex] = (byte)(destination[byteIndex] | (1 << bitOffset));
            }
        }

        private static bool IsAirNavBoundsBlocked(GameObject prefabRoot, ContactFilter2D contactFilter, Vector2 localCenter, Vector2 querySize)
        {
            Vector2 worldCenter = (Vector2)kAirNavBakeWorldOffset + localCenter;

            Scene scene = prefabRoot != null ? prefabRoot.scene : default;
            PhysicsScene2D physicsScene2D = scene.IsValid() ? scene.GetPhysicsScene2D() : Physics2D.defaultPhysicsScene;
            int hitCount = physicsScene2D.IsValid()
                ? physicsScene2D.OverlapBox(worldCenter, querySize, 0f, contactFilter, _airNavOverlapResults)
                : Physics2D.OverlapBox(worldCenter, querySize, 0f, contactFilter, _airNavOverlapResults);

            for (int i = 0; i < hitCount; i++)
            {
                Collider2D collider = _airNavOverlapResults[i];
                if (IsAirNavBlockingCollider(prefabRoot, collider))
                    return true;
            }

            return false;
        }

        private static bool IsAirNavBlockingCollider(GameObject prefabRoot, Collider2D collider)
        {
            if (collider == null || collider.isTrigger)
                return false;

            if (prefabRoot != null && collider.transform == prefabRoot.transform)
                return false;

            return true;
        }

        private enum AirNavRectRelation
        {
            Outside,
            Intersecting,
            Inside,
        }
#endif

        private static List<Vector2> GetRoomOutlineLocalPoints(RoomData roomData)
        {
            if (roomData == null)
                return null;

            if (roomData._outlineVertices != null && roomData._outlineVertices.Count >= 3)
                return new List<Vector2>(roomData._outlineVertices);

            Vector3 pivot = roomData.GetRoomPosition();
            return new List<Vector2>
            {
                new Vector2(roomData._bound.Min.x - pivot.x, roomData._bound.Min.y - pivot.y),
                new Vector2(roomData._bound.Max.x - pivot.x, roomData._bound.Min.y - pivot.y),
                new Vector2(roomData._bound.Max.x - pivot.x, roomData._bound.Max.y - pivot.y),
                new Vector2(roomData._bound.Min.x - pivot.x, roomData._bound.Max.y - pivot.y),
            };
        }

        private static Rect GetPolygonBounds(List<Vector2> polygon)
        {
            if (polygon == null || polygon.Count == 0)
                return default;

            float minX = float.PositiveInfinity;
            float minY = float.PositiveInfinity;
            float maxX = float.NegativeInfinity;
            float maxY = float.NegativeInfinity;

            for (int i = 0; i < polygon.Count; i++)
            {
                Vector2 point = polygon[i];
                if (point.x < minX) minX = point.x;
                if (point.y < minY) minY = point.y;
                if (point.x > maxX) maxX = point.x;
                if (point.y > maxY) maxY = point.y;
            }

            return Rect.MinMaxRect(minX, minY, maxX, maxY);
        }

        private static bool IsCellInsideRoom(List<Vector2> outlineLocal, Vector2 localCellCenter, float cellSize)
        {
            float halfExtent = cellSize * 0.5f;
            Vector2[] corners =
            {
                localCellCenter + new Vector2(-halfExtent, -halfExtent),
                localCellCenter + new Vector2(halfExtent, -halfExtent),
                localCellCenter + new Vector2(halfExtent, halfExtent),
                localCellCenter + new Vector2(-halfExtent, halfExtent),
            };

            for (int i = 0; i < corners.Length; i++)
            {
                if (IsPointInsidePolygonInclusive(outlineLocal, corners[i]) == false)
                    return false;
            }

            return true;
        }

        private static AirNavRectRelation GetRectPolygonRelation(IReadOnlyList<Vector2> polygon, Rect rect)
        {
            Vector2 bl = new Vector2(rect.xMin, rect.yMin);
            Vector2 br = new Vector2(rect.xMax, rect.yMin);
            Vector2 tr = new Vector2(rect.xMax, rect.yMax);
            Vector2 tl = new Vector2(rect.xMin, rect.yMax);

            bool blInside = IsPointInsidePolygonInclusive(polygon, bl);
            bool brInside = IsPointInsidePolygonInclusive(polygon, br);
            bool trInside = IsPointInsidePolygonInclusive(polygon, tr);
            bool tlInside = IsPointInsidePolygonInclusive(polygon, tl);

            if (blInside && brInside && trInside && tlInside)
                return AirNavRectRelation.Inside;

            if (blInside || brInside || trInside || tlInside)
                return AirNavRectRelation.Intersecting;

            for (int i = 0; i < polygon.Count; i++)
            {
                if (rect.Contains(polygon[i]))
                    return AirNavRectRelation.Intersecting;
            }

            Vector2[] rectVertices = { bl, br, tr, tl };
            int lastIndex = polygon.Count - 1;
            for (int i = 0, j = lastIndex; i < polygon.Count; j = i++)
            {
                Vector2 segA = polygon[j];
                Vector2 segB = polygon[i];

                for (int edge = 0; edge < 4; edge++)
                {
                    Vector2 rectA = rectVertices[edge];
                    Vector2 rectB = rectVertices[(edge + 1) % 4];
                    if (DoSegmentsIntersect(segA, segB, rectA, rectB))
                        return AirNavRectRelation.Intersecting;
                }
            }

            return AirNavRectRelation.Outside;
        }

        private static bool IsPointInsidePolygonInclusive(IReadOnlyList<Vector2> polygon, Vector2 point)
        {
            if (polygon == null || polygon.Count < 3)
                return false;

            if (IsPointOnPolygonEdge(polygon, point, kEpsilon * 4f))
                return true;

            bool inside = false;
            int lastIndex = polygon.Count - 1;
            for (int i = 0, j = lastIndex; i < polygon.Count; j = i++)
            {
                Vector2 a = polygon[i];
                Vector2 b = polygon[j];

                bool intersect = ((a.y > point.y) != (b.y > point.y)) &&
                    (point.x < (b.x - a.x) * (point.y - a.y) / Mathf.Max(kEpsilon, b.y - a.y) + a.x);

                if (intersect)
                    inside = !inside;
            }

            return inside;
        }

        private static bool IsPointOnPolygonEdge(IReadOnlyList<Vector2> polygon, Vector2 point, float epsilon)
        {
            int lastIndex = polygon.Count - 1;
            for (int i = 0, j = lastIndex; i < polygon.Count; j = i++)
            {
                if (IsPointOnSegment(polygon[j], polygon[i], point, epsilon))
                    return true;
            }

            return false;
        }

        private static bool IsPointOnSegment(Vector2 start, Vector2 end, Vector2 point, float epsilon)
        {
            Vector2 seg = end - start;
            Vector2 toPoint = point - start;
            float cross = seg.x * toPoint.y - seg.y * toPoint.x;
            if (Mathf.Abs(cross) > epsilon)
                return false;

            float dot = Vector2.Dot(toPoint, seg);
            if (dot < -epsilon)
                return false;

            float segLengthSqr = seg.sqrMagnitude;
            if (dot - segLengthSqr > epsilon)
                return false;

            return true;
        }

        private static bool DoSegmentsIntersect(Vector2 a1, Vector2 a2, Vector2 b1, Vector2 b2)
        {
            float o1 = Cross(a2 - a1, b1 - a1);
            float o2 = Cross(a2 - a1, b2 - a1);
            float o3 = Cross(b2 - b1, a1 - b1);
            float o4 = Cross(b2 - b1, a2 - b1);

            if ((o1 > kEpsilon && o2 < -kEpsilon || o1 < -kEpsilon && o2 > kEpsilon) &&
                (o3 > kEpsilon && o4 < -kEpsilon || o3 < -kEpsilon && o4 > kEpsilon))
                return true;

            if (Mathf.Abs(o1) <= kEpsilon && IsPointOnSegment(a1, a2, b1, kEpsilon))
                return true;
            if (Mathf.Abs(o2) <= kEpsilon && IsPointOnSegment(a1, a2, b2, kEpsilon))
                return true;
            if (Mathf.Abs(o3) <= kEpsilon && IsPointOnSegment(b1, b2, a1, kEpsilon))
                return true;
            if (Mathf.Abs(o4) <= kEpsilon && IsPointOnSegment(b1, b2, a2, kEpsilon))
                return true;

            return false;
        }

        private static float Cross(Vector2 a, Vector2 b)
        {
            return a.x * b.y - a.y * b.x;
        }

    }
}