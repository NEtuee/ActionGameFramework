using UnityEngine;
using System;
using System.Collections.Generic;

namespace GameFramework
{
    public class NavAgent
    {
        public float _radius;
        public float _height;
    }

    public enum AirNavChunkState : byte
    {
        Unknown = 0,
        Outside = 1,
        Free = 2,
        Mixed = 3,
    }

    [Serializable]
    public struct AirNavChunkBakeData
    {
        public int _chunkX;
        public int _chunkY;
        public AirNavChunkState _state;

        // Mixed chunk payload location in RoomAirNavBakeData._mixedChunkOccupancyBits.
        public int _occupancyBitStartIndex;
        public int _occupancyBitCount;

        public bool HasOccupancyBits => _state == AirNavChunkState.Mixed && _occupancyBitCount > 0;
    }

    [Serializable]
    public struct RoomAirNavBakeData
    {
        public bool _isBaked;

        // Air nav is evaluated in room-local 2D space using a uniform world-space cell size.
        public Vector2 _origin;
        public float _cellSize;

        public int _cellCountX;
        public int _cellCountY;
        public int _chunkCellCountX;
        public int _chunkCellCountY;
        public int _chunkCountX;
        public int _chunkCountY;

        public float _bakedAgentRadius;
        public float _bakedAgentHeight;

        public AirNavChunkBakeData[] _chunks;
        public byte[] _mixedChunkOccupancyBits;
        public float[] _cellGroundDistances;

        public bool IsValid =>
            _isBaked &&
            _cellSize > 0f &&
            _cellCountX > 0 &&
            _cellCountY > 0 &&
            _chunkCellCountX > 0 &&
            _chunkCellCountY > 0 &&
            _chunkCountX > 0 &&
            _chunkCountY > 0 &&
            _chunks != null;

        public int CellCount => _cellCountX * _cellCountY;

        public bool IsInBounds(int cellX, int cellY)
        {
            return cellX >= 0 && cellY >= 0 && cellX < _cellCountX && cellY < _cellCountY;
        }

        public int GetCellIndex(int cellX, int cellY)
        {
            return cellY * _cellCountX + cellX;
        }

        public void GetCellCoord(int cellIndex, out int cellX, out int cellY)
        {
            cellY = cellIndex / _cellCountX;
            cellX = cellIndex - (cellY * _cellCountX);
        }

        public int GetChunkIndex(int chunkX, int chunkY)
        {
            if (chunkX < 0 || chunkY < 0 || chunkX >= _chunkCountX || chunkY >= _chunkCountY)
                return -1;

            return chunkY * _chunkCountX + chunkX;
        }

        public bool IsChunkInBounds(int chunkX, int chunkY)
        {
            return chunkX >= 0 && chunkY >= 0 && chunkX < _chunkCountX && chunkY < _chunkCountY;
        }

        public void GetChunkCoord(int chunkIndex, out int chunkX, out int chunkY)
        {
            chunkY = chunkIndex / _chunkCountX;
            chunkX = chunkIndex - (chunkY * _chunkCountX);
        }

        public void GetChunkCoordFromCell(int cellX, int cellY, out int chunkX, out int chunkY)
        {
            chunkX = cellX / _chunkCellCountX;
            chunkY = cellY / _chunkCellCountY;
        }

        public bool TryGetChunk(int chunkX, int chunkY, out AirNavChunkBakeData chunk)
        {
            int chunkIndex = GetChunkIndex(chunkX, chunkY);
            if (chunkIndex < 0 || _chunks == null || chunkIndex >= _chunks.Length)
            {
                chunk = default;
                return false;
            }

            chunk = _chunks[chunkIndex];
            return true;
        }

        public bool TryGetChunkBlockedCell(in AirNavChunkBakeData chunk, int localCellX, int localCellY, out bool blocked)
        {
            blocked = true;
            if (chunk._state != AirNavChunkState.Mixed)
                return false;

            if (localCellX < 0 || localCellY < 0 || localCellX >= _chunkCellCountX || localCellY >= _chunkCellCountY)
                return false;

            if (_mixedChunkOccupancyBits == null || chunk._occupancyBitCount <= 0)
                return false;

            int localBitIndex = localCellY * _chunkCellCountX + localCellX;
            if (localBitIndex < 0 || localBitIndex >= chunk._occupancyBitCount)
                return false;

            int bitIndex = chunk._occupancyBitStartIndex + localBitIndex;
            int byteIndex = bitIndex / 8;
            int bitOffset = bitIndex % 8;
            if (byteIndex < 0 || byteIndex >= _mixedChunkOccupancyBits.Length)
                return false;

            blocked = (_mixedChunkOccupancyBits[byteIndex] & (1 << bitOffset)) != 0;
            return true;
        }

        public bool TryGetCellCoord(Vector2 localPosition, out int cellX, out int cellY)
        {
            cellX = Mathf.FloorToInt((localPosition.x - _origin.x) / _cellSize);
            cellY = Mathf.FloorToInt((localPosition.y - _origin.y) / _cellSize);

            if (IsInBounds(cellX, cellY) == false)
                return false;

            return true;
        }

        public Vector2 GetCellCenter(int cellX, int cellY)
        {
            return _origin + new Vector2((cellX + 0.5f) * _cellSize, (cellY + 0.5f) * _cellSize);
        }

        public bool TryGetCellBlocked(int cellX, int cellY, out bool blocked)
        {
            blocked = true;

            if (IsInBounds(cellX, cellY) == false)
                return false;

            int chunkX = cellX / _chunkCellCountX;
            int chunkY = cellY / _chunkCellCountY;
            if (TryGetChunk(chunkX, chunkY, out AirNavChunkBakeData chunk) == false)
                return false;

            switch (chunk._state)
            {
                case AirNavChunkState.Free:
                    blocked = false;
                    return true;

                case AirNavChunkState.Outside:
                    blocked = true;
                    return true;

                case AirNavChunkState.Mixed:
                {
                    int localCellX = cellX - (chunkX * _chunkCellCountX);
                    int localCellY = cellY - (chunkY * _chunkCellCountY);
                    return TryGetChunkBlockedCell(in chunk, localCellX, localCellY, out blocked);
                }

                default:
                    blocked = true;
                    return true;
            }
        }

        public bool TryGetCellGroundDistance(int cellX, int cellY, out float groundDistance)
        {
            groundDistance = -1f;

            if (IsInBounds(cellX, cellY) == false)
                return false;

            if (_cellGroundDistances == null || _cellGroundDistances.Length != CellCount)
                return false;

            groundDistance = _cellGroundDistances[GetCellIndex(cellX, cellY)];
            return true;
        }
    }

    public sealed class AirNavRuntimeData
    {
        private const byte kBlockedCell = 0;
        private const byte kWalkableCell = 1;

        public byte[] _walkableCells;
        public int[] _regionIds;
        public int _regionCount;

        public bool IsValid =>
            _walkableCells != null &&
            _regionIds != null &&
            _walkableCells.Length == _regionIds.Length &&
            _walkableCells.Length > 0;

        public bool IsWalkable(int cellIndex)
        {
            if (_walkableCells == null || cellIndex < 0 || cellIndex >= _walkableCells.Length)
                return false;

            return _walkableCells[cellIndex] == kWalkableCell;
        }

        public int GetRegionId(int cellIndex)
        {
            if (_regionIds == null || cellIndex < 0 || cellIndex >= _regionIds.Length)
                return -1;

            return _regionIds[cellIndex];
        }

        public static AirNavRuntimeData Build(in RoomAirNavBakeData nav)
        {
            AirNavRuntimeData runtimeData = new AirNavRuntimeData();
            if (nav.IsValid == false)
                return runtimeData;

            int width = nav._cellCountX;
            int height = nav._cellCountY;
            int cellCount = nav.CellCount;

            runtimeData._walkableCells = BuildWalkableCells(in nav);
            runtimeData._regionIds = new int[cellCount];
            Array.Fill(runtimeData._regionIds, -1);

            int[] floodQueue = new int[Mathf.Max(1, cellCount)];
            runtimeData._regionCount = BuildRegions(in nav, runtimeData._walkableCells, runtimeData._regionIds, floodQueue, width, height);
            return runtimeData;
        }

        private static byte[] BuildWalkableCells(in RoomAirNavBakeData nav)
        {
            byte[] walkableCells = new byte[nav.CellCount];

            for (int y = 0; y < nav._cellCountY; y++)
            {
                for (int x = 0; x < nav._cellCountX; x++)
                {
                    int cellIndex = nav.GetCellIndex(x, y);
                    if (nav.TryGetCellBlocked(x, y, out bool blocked) == false || blocked)
                        continue;

                    walkableCells[cellIndex] = kWalkableCell;
                }
            }

            return walkableCells;
        }

        private static int BuildRegions(in RoomAirNavBakeData nav, byte[] walkableCells, int[] regionIds, int[] floodQueue, int width, int height)
        {
            int regionCount = 0;

            for (int cellIndex = 0; cellIndex < nav.CellCount; cellIndex++)
            {
                if (walkableCells[cellIndex] != kWalkableCell)
                    continue;

                if (regionIds[cellIndex] >= 0)
                    continue;

                FloodFillRegion(in nav, cellIndex, regionCount, width, height, walkableCells, regionIds, floodQueue);
                regionCount++;
            }

            return regionCount;
        }

        private static void FloodFillRegion(in RoomAirNavBakeData nav, int startCellIndex, int regionId, int width, int height, byte[] walkableCells, int[] regionIds, int[] floodQueue)
        {
            int head = 0;
            int tail = 0;

            floodQueue[tail++] = startCellIndex;
            regionIds[startCellIndex] = regionId;

            while (head < tail)
            {
                int currentIndex = floodQueue[head++];
                nav.GetCellCoord(currentIndex, out int currentX, out int currentY);

                for (int offsetY = -1; offsetY <= 1; offsetY++)
                {
                    for (int offsetX = -1; offsetX <= 1; offsetX++)
                    {
                        if (offsetX == 0 && offsetY == 0)
                            continue;

                        int neighborX = currentX + offsetX;
                        int neighborY = currentY + offsetY;
                        if (neighborX < 0 || neighborY < 0 || neighborX >= width || neighborY >= height)
                            continue;

                        int neighborIndex = nav.GetCellIndex(neighborX, neighborY);
                        if (walkableCells[neighborIndex] != kWalkableCell || regionIds[neighborIndex] >= 0)
                            continue;

                        if (offsetX != 0 && offsetY != 0)
                        {
                            int horizontalIndex = nav.GetCellIndex(neighborX, currentY);
                            int verticalIndex = nav.GetCellIndex(currentX, neighborY);
                            if (walkableCells[horizontalIndex] != kWalkableCell || walkableCells[verticalIndex] != kWalkableCell)
                                continue;
                        }

                        regionIds[neighborIndex] = regionId;
                        floodQueue[tail++] = neighborIndex;
                    }
                }
            }
        }
    }

    [Serializable]
    public struct RoomNavBakeData
    {
        public NavGroundSegment[] _groundSegments;
        public NavGroundConnection[] _jumpEdges;

        // Baked Graph Data
        public NavGraphNode[] _nodes;
        public NavGraphEdge[] _edges;
        public NavNodeSegmentRange[] _nodeRanges; // Maps groundIndex -> range in _nodes

        public RoomAirNavBakeData _airNavBakeData;
    }

    [Serializable]
    public struct NavGraphNode
    {
        public short _groundIndex;
        public float _rate;
        public Vector2 _pos;
        
        public int _edgeStartIndex;
        public int _edgeCount;
    }

    [Serializable]
    public struct NavGraphEdge
    {
        public int _toNodeIndex;
        public float _cost;
        public NavPathStepType _type;
        public int _direction;
    }

    [Serializable]
    public struct NavNodeSegmentRange
    {
        public int _startIndex;
        public int _count;

        public bool IsValid => _count > 0;
    }

    [Serializable]
    public struct NavGroundSegment
    {
        public Vector2 _start;
        public Vector2 _end;

        // Baked Cache
        public float _minX;
        public float _maxX;
        public float _y;
    }

    [Serializable]
    public struct NavGroundConnection
    {
        public short _fromGroundIndex;
        public short _toGroundIndex;

        public float _fromRate;
        public float _toRate;
    }
}