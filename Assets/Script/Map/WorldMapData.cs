using System;
using System.Collections.Generic;
using Unity.Mathematics.Geometry;
using UnityEngine;
using Unity.Mathematics;
using UnityEngine.Tilemaps;

namespace GameFramework
{
    [CreateAssetMenu(fileName = "WorldMapData", menuName = "Scriptable Objects/WorldMapData")]
    public class WorldMapData : ScriptableObject
    {
        public string _worldName = "New World";
        public float _tileSize = 1f;

        public RoomData[] _rooms = new RoomData[0];

#if UNITY_EDITOR
        [Serializable]
        public class EditorVirtualGroundLine
        {
            public string _id;
            public int _roomId;
            public Vector2 _start;
            public Vector2 _end;

            public bool _syncChildLocalZToLocalY = true;

            public bool _syncSortingOrderToY = true;
            public int _sortingOrderOffset = 0;
            public float _sortingOrderScale = 10f;
            public int _sortingOrderMin = short.MinValue;
            public int _sortingOrderMax = short.MaxValue;

            public GameObject _managedObject;
            public string _managedObjectGlobalId;
        }

        public List<EditorVirtualGroundLine> _editorVirtualGroundLines = new List<EditorVirtualGroundLine>();
#endif

        private static bool OverlapsStrict2D(in MinMaxAABB a, in MinMaxAABB b)
        {
            return (a.Max.x > b.Min.x) && (a.Min.x < b.Max.x) &&
                   (a.Max.y > b.Min.y) && (a.Min.y < b.Max.y);
        }

        private void GetAdjacencyParams(out float edgeEpsilon, out float maxPenetration, out float minOverlap)
        {
            edgeEpsilon = Mathf.Max(0.0001f, _tileSize * 0.001f);
            maxPenetration = edgeEpsilon;
            minOverlap = Mathf.Max(0.0001f, _tileSize * 0.25f);
        }

        private static void EnsureNeighborList(RoomData room)
        {
            if (room == null)
                return;

            if (room._neighbors == null)
                room._neighbors = new List<RoomNeighborLink>();
        }

        public void BuildAdjacencyGraph()
        {
            if (_rooms == null)
            {
                return;
            }

            GetAdjacencyParams(out float edgeEpsilon, out float maxPenetration, out float minOverlap);

            for (int i = 0; i < _rooms.Length; i++)
            {
                var r = _rooms[i];
                if (r == null)
                    continue;

                EnsureNeighborList(r);
                r._neighbors.Clear();
            }

            for (int i = 0; i < _rooms.Length; i++)
            {
                var a = _rooms[i];
                if (a == null)
                    continue;

                for (int j = i + 1; j < _rooms.Length; j++)
                {
                    var b = _rooms[j];
                    if (b == null)
                        continue;

                    AddAdjacencyIfAny(a, b, edgeEpsilon, maxPenetration, minOverlap, _tileSize);
                    AddAdjacencyIfAny(b, a, edgeEpsilon, maxPenetration, minOverlap, _tileSize);
                }
            }
        }

        public void UpdateAdjacencyForRoom(int changedRoomId)
        {
            if (_rooms == null || _rooms.Length == 0)
                return;

            var changed = FindRoomDataById(changedRoomId);
            if (changed == null)
                return;

            GetAdjacencyParams(out float edgeEpsilon, out float maxPenetration, out float minOverlap);

            EnsureNeighborList(changed);
            changed._neighbors.Clear();

            for (int i = 0; i < _rooms.Length; i++)
            {
                var other = _rooms[i];
                if (other == null || other._roomId == changedRoomId)
                    continue;

                AddAdjacencyIfAny(changed, other, edgeEpsilon, maxPenetration, minOverlap, _tileSize);
            }

            for (int i = 0; i < _rooms.Length; i++)
            {
                var other = _rooms[i];
                if (other == null || other._roomId == changedRoomId)
                    continue;

                EnsureNeighborList(other);

                other._neighbors.RemoveAll(n => n._toRoomId == changedRoomId);

                AddAdjacencyIfAny(other, changed, edgeEpsilon, maxPenetration, minOverlap, _tileSize);
            }
        }

        private static void AddAdjacencyIfAny(
            RoomData a,
            RoomData b,
            float edgeEpsilon,
            float maxPenetration,
            float minOverlap,
            float tileSize)
        {
            EnsureNeighborList(a);

            var aOutline = GetRoomOutlineWorldPoints(a);
            var bOutline = GetRoomOutlineWorldPoints(b);
            if (aOutline == null || bOutline == null || aOutline.Count < 3 || bOutline.Count < 3)
                return;

            MinMaxAABB A = GetOutlineBounds(aOutline);
            MinMaxAABB B = GetOutlineBounds(bOutline);
            Vector2 aCenter = new Vector2((A.Min.x + A.Max.x) * 0.5f, (A.Min.y + A.Max.y) * 0.5f);
            Vector2 bCenter = new Vector2((B.Min.x + B.Max.x) * 0.5f, (B.Min.y + B.Max.y) * 0.5f);

            GetRoomBlockingTilemaps(a._roomPrefab, out Tilemap wallA, out Tilemap platformA);
            GetRoomBlockingTilemaps(b._roomPrefab, out Tilemap wallB, out Tilemap platformB);
            Vector2 pivotA = new Vector2(a.GetRoomPosition().x, a.GetRoomPosition().y);
            Vector2 pivotB = new Vector2(b.GetRoomPosition().x, b.GetRoomPosition().y);
            bool hasTilemaps = wallA != null || platformA != null || wallB != null || platformB != null;

            var aVertical = new List<AxisEdge>();
            var aHorizontal = new List<AxisEdge>();
            var bVertical = new List<AxisEdge>();
            var bHorizontal = new List<AxisEdge>();

            ExtractAxisAlignedEdges(aOutline, edgeEpsilon, aVertical, aHorizontal);
            ExtractAxisAlignedEdges(bOutline, edgeEpsilon, bVertical, bHorizontal);

            if (aVertical.Count == 0 || aHorizontal.Count == 0 || bVertical.Count == 0 || bHorizontal.Count == 0)
            {
                float sharedYMin = Mathf.Max(A.Min.y, B.Min.y);
                float sharedYMax = Mathf.Min(A.Max.y, B.Max.y);
                TryAdd(RoomBoundary.Right, A.Max.x, B.Min.x - A.Max.x, sharedYMin, sharedYMax);
                TryAdd(RoomBoundary.Left, A.Min.x, A.Min.x - B.Max.x, sharedYMin, sharedYMax);

                float sharedXMin = Mathf.Max(A.Min.x, B.Min.x);
                float sharedXMax = Mathf.Min(A.Max.x, B.Max.x);
                TryAdd(RoomBoundary.Up, A.Max.y, B.Min.y - A.Max.y, sharedXMin, sharedXMax);
                TryAdd(RoomBoundary.Down, A.Min.y, A.Min.y - B.Max.y, sharedXMin, sharedXMax);
                return;
            }

            void TryAdd(RoomBoundary boundary, float plane, float sep, float sharedMin, float sharedMax)
            {
                if (sep > edgeEpsilon || sep < -maxPenetration)
                    return;

                if (sharedMax - sharedMin <= minOverlap)
                    return;

                if (hasTilemaps)
                {
                    bool isVertical = boundary == RoomBoundary.Left || boundary == RoomBoundary.Right;
                    var openIntervals = CollectOpenIntervals(
                        wallA, platformA, pivotA,
                        wallB, platformB, pivotB,
                        isVertical, boundary, plane, sharedMin, sharedMax, tileSize);

                    foreach (var (oMin, oMax) in openIntervals)
                    {
                        if (oMax - oMin <= minOverlap)
                            continue;

                        a._neighbors.Add(new RoomNeighborLink
                        {
                            _toRoomId = b._roomId,
                            _boundary = boundary,
                            _plane = plane,
                            _sharedMin = oMin,
                            _sharedMax = oMax,
                        });
                    }
                }
                else
                {
                    a._neighbors.Add(new RoomNeighborLink
                    {
                        _toRoomId = b._roomId,
                        _boundary = boundary,
                        _plane = plane,
                        _sharedMin = sharedMin,
                        _sharedMax = sharedMax,
                    });
                }
            }

            for (int i = 0; i < aVertical.Count; i++)
            {
                var ae = aVertical[i];
                for (int j = 0; j < bVertical.Count; j++)
                {
                    var be = bVertical[j];
                    float sharedMin = Mathf.Max(ae.min, be.min);
                    float sharedMax = Mathf.Min(ae.max, be.max);
                    if (sharedMax - sharedMin <= minOverlap)
                        continue;

                    if (bCenter.x > aCenter.x)
                    {
                        float sep = be.coord - ae.coord;
                        TryAdd(RoomBoundary.Right, ae.coord, sep, sharedMin, sharedMax);
                    }
                    else if (bCenter.x < aCenter.x)
                    {
                        float sep = ae.coord - be.coord;
                        TryAdd(RoomBoundary.Left, ae.coord, sep, sharedMin, sharedMax);
                    }
                }
            }

            for (int i = 0; i < aHorizontal.Count; i++)
            {
                var ae = aHorizontal[i];
                for (int j = 0; j < bHorizontal.Count; j++)
                {
                    var be = bHorizontal[j];
                    float sharedMin = Mathf.Max(ae.min, be.min);
                    float sharedMax = Mathf.Min(ae.max, be.max);
                    if (sharedMax - sharedMin <= minOverlap)
                        continue;

                    if (bCenter.y > aCenter.y)
                    {
                        float sep = be.coord - ae.coord;
                        TryAdd(RoomBoundary.Up, ae.coord, sep, sharedMin, sharedMax);
                    }
                    else if (bCenter.y < aCenter.y)
                    {
                        float sep = ae.coord - be.coord;
                        TryAdd(RoomBoundary.Down, ae.coord, sep, sharedMin, sharedMax);
                    }
                }
            }
        }

        private struct AxisEdge
        {
            public float coord;
            public float min;
            public float max;
        }

        private static void GetRoomBlockingTilemaps(GameObject prefab, out Tilemap wall, out Tilemap platform)
        {
            wall = null;
            platform = null;
            if (prefab == null)
                return;

            var wallLayer = prefab.transform.Find("WallLayer");
            if (wallLayer != null)
                wall = wallLayer.GetComponentInChildren<Tilemap>();

            var platformLayer = prefab.transform.Find("PlatformLayer");
            if (platformLayer != null)
                platform = platformLayer.GetComponentInChildren<Tilemap>();
        }

        private static bool HasBlockingTile(Tilemap wall, Tilemap platform, int cellX, int cellY)
        {
            var pos = new Vector3Int(cellX, cellY, 0);
            if (wall != null && wall.HasTile(pos)) return true;
            if (platform != null && platform.HasTile(pos)) return true;
            return false;
        }

        private static List<(float min, float max)> CollectOpenIntervals(
            Tilemap wallA, Tilemap platformA, Vector2 pivotA,
            Tilemap wallB, Tilemap platformB, Vector2 pivotB,
            bool isVertical,
            RoomBoundary boundary,
            float worldPerp,
            float worldAlongMin,
            float worldAlongMax,
            float tileSize)
        {
            const float kCellEps = 0.0001f;
            var result = new List<(float, float)>();

            if (tileSize <= 0f || worldAlongMax <= worldAlongMin)
                return result;

            bool aIsOuter = boundary == RoomBoundary.Right || boundary == RoomBoundary.Up;
            int aOffset = aIsOuter ? -1 : 0;
            int bOffset = aIsOuter ?  0 : -1;

            float localPerpA = worldPerp - (isVertical ? pivotA.x : pivotA.y);
            float localPerpB = worldPerp - (isVertical ? pivotB.x : pivotB.y);
            int cellPerpA = Mathf.FloorToInt(localPerpA / tileSize) + aOffset;
            int cellPerpB = Mathf.FloorToInt(localPerpB / tileSize) + bOffset;

            int cellStart = Mathf.FloorToInt(worldAlongMin / tileSize);
            int cellEnd   = Mathf.FloorToInt((worldAlongMax - kCellEps) / tileSize);

            float? openStart = null;

            for (int c = cellStart; c <= cellEnd; c++)
            {
                float worldAlongCenter = (c + 0.5f) * tileSize;
                bool blocked;

                if (isVertical)
                {
                    float localYA = worldAlongCenter - pivotA.y;
                    float localYB = worldAlongCenter - pivotB.y;
                    int cellYA = Mathf.FloorToInt((localYA - kCellEps) / tileSize);
                    int cellYB = Mathf.FloorToInt((localYB - kCellEps) / tileSize);
                    blocked = HasBlockingTile(wallA, platformA, cellPerpA, cellYA)
                           || HasBlockingTile(wallB, platformB, cellPerpB, cellYB);
                }
                else
                {
                    float localXA = worldAlongCenter - pivotA.x;
                    float localXB = worldAlongCenter - pivotB.x;
                    int cellXA = Mathf.FloorToInt(localXA / tileSize);
                    int cellXB = Mathf.FloorToInt(localXB / tileSize);
                    blocked = HasBlockingTile(wallA, platformA, cellXA, cellPerpA)
                           || HasBlockingTile(wallB, platformB, cellXB, cellPerpB);
                }

                float slotWorldMin = Mathf.Max(c * tileSize,        worldAlongMin);
                float slotWorldMax = Mathf.Min((c + 1) * tileSize,  worldAlongMax);

                if (!blocked)
                {
                    if (!openStart.HasValue)
                        openStart = slotWorldMin;
                }
                else
                {
                    if (openStart.HasValue)
                    {
                        result.Add((openStart.Value, slotWorldMin));
                        openStart = null;
                    }
                }
            }

            if (openStart.HasValue)
                result.Add((openStart.Value, worldAlongMax));

            return result;
        }

        private static void ExtractAxisAlignedEdges(List<Vector2> outline, float eps, List<AxisEdge> vertical, List<AxisEdge> horizontal)
        {
            vertical.Clear();
            horizontal.Clear();

            if (outline == null || outline.Count < 2)
                return;

            int count = outline.Count;
            for (int i = 0; i < count; i++)
            {
                Vector2 a = outline[i];
                Vector2 b = outline[(i + 1) % count];
                float dx = b.x - a.x;
                float dy = b.y - a.y;

                if (Mathf.Abs(dx) <= eps)
                {
                    float min = Mathf.Min(a.y, b.y);
                    float max = Mathf.Max(a.y, b.y);
                    if (max - min > eps)
                        vertical.Add(new AxisEdge { coord = a.x, min = min, max = max });
                }
                else if (Mathf.Abs(dy) <= eps)
                {
                    float min = Mathf.Min(a.x, b.x);
                    float max = Mathf.Max(a.x, b.x);
                    if (max - min > eps)
                        horizontal.Add(new AxisEdge { coord = a.y, min = min, max = max });
                }
            }
        }

        private static List<Vector2> GetRoomOutlineWorldPoints(RoomData room)
        {
            if (room == null)
                return null;

            if (room._outlineVertices != null && room._outlineVertices.Count >= 3)
            {
                var world = new List<Vector2>(room._outlineVertices.Count);
                Vector2 pivot = new Vector2(room.GetRoomPosition().x, room.GetRoomPosition().y);
                for (int i = 0; i < room._outlineVertices.Count; i++)
                    world.Add(room._outlineVertices[i] + pivot);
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

        public IReadOnlyList<RoomNeighborLink> GetNeighbors(int fromRoomId)
        {
            var room = FindRoomDataById(fromRoomId);
            if (room == null || room._neighbors == null)
                return Array.Empty<RoomNeighborLink>();

            return room._neighbors;
        }

        public bool TryGetNeighborByBoundary(int fromRoomId, RoomBoundary boundary, float crossingCoord, out RoomNeighborLink best)
        {
            best = default;
            var list = GetNeighbors(fromRoomId);
            if (list == null || list.Count == 0)
                return false;

            bool found = false;
            float bestScore = float.MaxValue;

            for (int i = 0; i < list.Count; i++)
            {
                var link = list[i];
                if (link._boundary != boundary)
                    continue;

                float clamped = Mathf.Clamp(crossingCoord, link._sharedMin, link._sharedMax);
                float score = Mathf.Abs(crossingCoord - clamped);

                if (!found || score < bestScore)
                {
                    found = true;
                    bestScore = score;
                    best = link;

                    if (score <= 0f)
                        break;
                }
            }

            return found;
        }

        [ContextMenu("Rebuild Adjacency Graph")]
        private void RebuildAdjacencyGraph_ContextMenu()
        {
            BuildAdjacencyGraph();
        }

        public RoomData FindRoomDataById(int roomId)
        {
            if (_rooms == null)
                return null;

            for (int i = 0; i < _rooms.Length; i++)
            {
                var room = _rooms[i];
                if (room != null && room._roomId == roomId)
                    return room;
            }

            return null;
        }

        public bool IsValid()
        {
            if (_tileSize <= 0f)
                return false;

            if (_rooms == null || _rooms.Length == 0)
                return false;

            for (int i = 0; i < _rooms.Length; i++)
            {
                if (_rooms[i] == null)
                    return false;

                for (int j = i + 1; j < _rooms.Length; j++)
                {
                    if (OverlapsStrict2D(_rooms[i]._bound, _rooms[j]._bound))
                    {
                        DebugUtill.Assert(false,
                            $"WorldMapData.IsValid - Room 데이터가 겹칩니다! [Room1: {_rooms[i]._roomName}, Room2: {_rooms[j]._roomName}]");
                        return false;
                    }
                }
            }

            return true;
        }

    }
}