using System.Collections.Generic;
using System;
using UnityEngine;

using TileCoord = UnityEngine.Vector2Int;
using TileList = System.Collections.Generic.List<UnityEngine.Vector2Int>;
using UnityEngine.Rendering;

namespace GameFramework
{
    public class SpatialTile
    {
        public TileCoord coord;
        public HashSet<ActorID> actorIds = new HashSet<ActorID>(4);

        public void Clear()
        {
            actorIds.Clear();
        }
    }

    // 메모리 성능 문제 가능성
    public class SpatialActorGrid
    {
        private const float kTileSize = 5f;
        private const float kInvTileSize = 1f / kTileSize;

        private Dictionary<TileCoord, SpatialTile> _activeTiles = new Dictionary<TileCoord, SpatialTile>();
        private Dictionary<ActorID, TileList> _actorToTiles = new Dictionary<ActorID, TileList>();

        private Stack<SpatialTile> _tilePool = new Stack<SpatialTile>(4);
        private Stack<TileList> _tileListPool = new Stack<TileList>(16);

        private TileList _tempCoords = new TileList(9);
        private List<ActorBase> _tempActors = new List<ActorBase>(4);

        private TileCoord WorldToTileCoord(Vector2 position)
        {
            int x = Mathf.FloorToInt(position.x * kInvTileSize);
            int y = Mathf.FloorToInt(position.y * kInvTileSize);
            return new TileCoord(x, y);
        }

        private void GetTileAll(Vector2 position, Vector2 rect, List<TileCoord> results)
        {
            results.Clear();

            if (rect.sqrMagnitude <= float.Epsilon)
            {
                results.Add(WorldToTileCoord(position));
                return;
            }

            Vector2 min = position - rect * 0.5f;
            Vector2 max = position + rect * 0.5f;

            TileCoord minTile = WorldToTileCoord(min);
            TileCoord maxTile = WorldToTileCoord(max);

            for (int x = minTile.x; x <= maxTile.x; x++)
            {
                for (int y = minTile.y; y <= maxTile.y; y++)
                {
                    results.Add(new TileCoord(x, y));
                }
            }
        }

        /// <summary>
        /// startCenter에서 endCenter까지 이동 경로를 따라 rectSize 크기의 사각형이
        /// 실제로 겹치는 타일만 수집합니다. 각 타일 열(X)에서 경로의 t 파라미터 범위를
        /// 해석적으로 계산하여 정확한 Y 범위를 구합니다.
        /// 반복 샘플링이나 HashSet 없이 출력 타일 수에 비례하는 비용만 발생합니다.
        /// </summary>
        private void GetTileAlongSweptRect(Vector2 startCenter, Vector2 endCenter, Vector2 rectSize, List<TileCoord> results)
        {
            results.Clear();

            Vector2 halfRect = rectSize * 0.5f;

            // 전체 X 타일 범위
            float minWorldX = Mathf.Min(startCenter.x, endCenter.x) - halfRect.x;
            float maxWorldX = Mathf.Max(startCenter.x, endCenter.x) + halfRect.x;
            int minTileX = Mathf.FloorToInt(minWorldX * kInvTileSize);
            int maxTileX = Mathf.FloorToInt(maxWorldX * kInvTileSize);

            float dx = endCenter.x - startCenter.x;
            float dy = endCenter.y - startCenter.y;

            for (int tx = minTileX; tx <= maxTileX; tx++)
            {
                float tileLeft = tx * kTileSize;
                float tileRight = tileLeft + kTileSize;

                // 이 타일 열과 swept rect의 X가 겹치는 t 구간 [tMin, tMax] 계산
                float tMin = 0f;
                float tMax = 1f;

                if (Mathf.Abs(dx) > 1e-6f)
                {
                    // center.x + halfRect.x >= tileLeft  =>  t >= (tileLeft - start.x - halfRect.x) / dx
                    // center.x - halfRect.x <= tileRight  =>  t <= (tileRight - start.x + halfRect.x) / dx
                    float t0 = (tileLeft - startCenter.x - halfRect.x) / dx;
                    float t1 = (tileRight - startCenter.x + halfRect.x) / dx;
                    if (t0 > t1) { float tmp = t0; t0 = t1; t1 = tmp; }
                    tMin = Mathf.Max(tMin, t0);
                    tMax = Mathf.Min(tMax, t1);
                }
                // dx ≈ 0: x가 일정하므로 이미 X 범위 안에 있음

                if (tMin > tMax)
                    continue;

                // t 구간 내 center.y의 최소/최대 → rect 높이만큼 확장하여 Y 타일 범위 계산
                float y0 = startCenter.y + tMin * dy;
                float y1 = startCenter.y + tMax * dy;
                float minY = Mathf.Min(y0, y1) - halfRect.y;
                float maxY = Mathf.Max(y0, y1) + halfRect.y;

                int minTileY = Mathf.FloorToInt(minY * kInvTileSize);
                int maxTileY = Mathf.FloorToInt(maxY * kInvTileSize);

                for (int ty = minTileY; ty <= maxTileY; ty++)
                {
                    results.Add(new TileCoord(tx, ty));
                }
            }
        }

        private SpatialTile GetTileFromPool(TileCoord coord)
        {
            SpatialTile tile;
            if (_tilePool.Count > 0)
            {
                tile = _tilePool.Pop();
                tile.Clear();
            }
            else
            {
                tile = new SpatialTile();
            }

            tile.coord = coord;
            return tile;
        }

        private TileList GetTileListFromPool()
        {
            TileList tileList;
            if (_tileListPool.Count > 0)
            {
                tileList = _tileListPool.Pop();
                tileList.Clear();
            }
            else
            {
                tileList = new TileList();
            }

            return tileList;
        }

        private void ReturnTileToPool(SpatialTile tile)
        {
            tile.Clear();
            _tilePool.Push(tile);
        }

        private void ReturnTileListToPool(TileList tileList)
        {
            tileList.Clear();
            _tileListPool.Push(tileList);
        }

        private static bool IsSearchableActor(ActorBase actor)
        {
            if (actor == null || actor.gameObject.activeInHierarchy == false || actor._released)
                return false;

            return actor.IsDead() == false;
        }

        public void UpdateActor(ActorID actorId, Vector2 position, Vector2 rect)
        {
            RemoveActor(actorId);
            GetTileAll(position, rect, _tempCoords);

            if (!_actorToTiles.TryGetValue(actorId, out var tileList))
            {
                tileList = GetTileListFromPool();
                _actorToTiles[actorId] = tileList;
            }

            tileList.Clear();
            ListExtension.AddRangeLight<TileCoord>(tileList, _tempCoords);

            foreach (var coord in _tempCoords)
            {
                if (!_activeTiles.TryGetValue(coord, out var tile))
                {
                    tile = GetTileFromPool(coord);
                    _activeTiles[coord] = tile;
                }

                tile.actorIds.Add(actorId);
            }
        }

        public void RemoveActor(ActorID actorId)
        {
            if (!_actorToTiles.TryGetValue(actorId, out var tiles))
                return;

            foreach (var coord in tiles)
            {
                if (_activeTiles.TryGetValue(coord, out var tile))
                {
                    tile.actorIds.Remove(actorId);

                    if (tile.actorIds.Count == 0)
                    {
                        _activeTiles.Remove(coord);
                        ReturnTileToPool(tile);
                    }
                }
            }

            _actorToTiles.Remove(actorId);
            ReturnTileListToPool(tiles);
        }

        public List<ActorBase> GetActorsInRange(Vector2 center, float range)
        {
            _tempActors.Clear();

            GetTileAll(center, Vector2.one * range * 2f, _tempCoords);

            foreach (var coord in _tempCoords)
            {
                if (_activeTiles.TryGetValue(coord, out var tile))
                {
                    foreach (var actorId in tile.actorIds)
                    {
                        ActorBase actor = GameMaster.Instance._actorManager.GetActorById(actorId);
                        if (IsSearchableActor(actor) == false)
                            continue;

                        if (_tempActors.Contains(actor))
                            continue;

                        float distance = Vector2.Distance(center, actor._transform.position);
                        if (distance > range)
                            continue;

                        _tempActors.Add(actor);
                    }
                }
            }

            return _tempActors;
        }

        public List<ActorBase> GetActorsInRect(Vector2 center, Vector2 size)
        {
            _tempActors.Clear();

            GetTileAll(center, size, _tempCoords);

            foreach (var coord in _tempCoords)
            {
                if (_activeTiles.TryGetValue(coord, out var tile) == false)
                    continue;

                foreach (var actorId in tile.actorIds)
                {
                    ActorBase actor = GameMaster.Instance._actorManager.GetActorById(actorId);
                    if (IsSearchableActor(actor) == false)
                        continue;

                    if (_tempActors.Contains(actor))
                        continue;

                    if (actor._actorType == ActorType.Character)
                    {
                        CharacterActorComponent character = actor.GetActorComponent<CharacterActorComponent>();
                        if(character._isIgnoreCollision)
                            continue;
                            
                        if (character.IsActorInRect(center, size) == false)
                            continue;
                    }
                    else if(actor._actorType == ActorType.Gimmick)
                    {
                        GimmickActor gimmick = actor as GimmickActor;
                        if(gimmick._hitCollider != null)
                        {
                            if (!gimmick._hitCollider.enabled)
                                continue;

                            Vector2 scale = (Vector2)gimmick._transform.lossyScale;
                            Vector2 gimmickCenter = (Vector2)gimmick._transform.position + gimmick._hitCollider.offset * scale;
                            Vector2 gimmickSize = gimmick._hitCollider.bounds.size * scale;

                            Vector2 halfQuery = size * 0.5f;
                            Vector2 halfGimmick = gimmickSize * 0.5f;

                            Vector2 queryMin = center - halfQuery;
                            Vector2 queryMax = center + halfQuery;
                            Vector2 gimmickMin = gimmickCenter - halfGimmick;
                            Vector2 gimmickMax = gimmickCenter + halfGimmick;

                            if (queryMax.x < gimmickMin.x || queryMin.x > gimmickMax.x ||
                                queryMax.y < gimmickMin.y || queryMin.y > gimmickMax.y)
                                continue;
                        }
                        else
                        {
                            Vector2 half = size * 0.5f;
                            Vector2 min = center - half;
                            Vector2 max = center + half;
                            Vector2 p = (Vector2)actor._transform.position;

                            if (p.x < min.x || p.x > max.x || p.y < min.y || p.y > max.y)
                                continue;
                        }
                    }

                    _tempActors.Add(actor);
                }
            }

            return _tempActors;
        }

        /// <summary>
        /// startCenter에서 endCenter까지의 이동 경로를 따라 rectSize 범위 내 액터를 반환합니다.
        /// broad phase에서 경로 기반 타일만 수집하므로 먼 거리 sweep에서도 안전합니다.
        /// filterCenter/filterSize는 후보 액터에 대한 세밀한 AABB 필터에 사용됩니다.
        /// </summary>
        public List<ActorBase> GetActorsInSweptRect(Vector2 startCenter, Vector2 endCenter, Vector2 rectSize, Vector2 filterCenter, Vector2 filterSize)
        {
            _tempActors.Clear();

            GetTileAlongSweptRect(startCenter, endCenter, rectSize, _tempCoords);

            foreach (var coord in _tempCoords)
            {
                if (_activeTiles.TryGetValue(coord, out var tile) == false)
                    continue;

                foreach (var actorId in tile.actorIds)
                {
                    ActorBase actor = GameMaster.Instance._actorManager.GetActorById(actorId);
                    if (IsSearchableActor(actor) == false)
                        continue;

                    if (_tempActors.Contains(actor))
                        continue;

                    if (actor._actorType == ActorType.Character)
                    {
                        CharacterActorComponent character = actor.GetActorComponent<CharacterActorComponent>();
                        if(character._isIgnoreCollision)
                            continue;
                            
                        if (character.IsActorInRect(filterCenter, filterSize) == false)
                            continue;
                    }
                    else if(actor._actorType == ActorType.Gimmick)
                    {
                        GimmickActor gimmick = actor as GimmickActor;
                        if(gimmick._hitCollider != null)
                        {
                            if (!gimmick._hitCollider.enabled)
                                continue;

                            Vector2 scale = (Vector2)gimmick._transform.lossyScale;
                            Vector2 gimmickCenter = (Vector2)gimmick._transform.position + gimmick._hitCollider.offset * scale;
                            Vector2 gimmickSize = gimmick._hitCollider.bounds.size * scale;

                            Vector2 halfQuery = filterSize * 0.5f;
                            Vector2 halfGimmick = gimmickSize * 0.5f;

                            Vector2 queryMin = filterCenter - halfQuery;
                            Vector2 queryMax = filterCenter + halfQuery;
                            Vector2 gimmickMin = gimmickCenter - halfGimmick;
                            Vector2 gimmickMax = gimmickCenter + halfGimmick;

                            if (queryMax.x < gimmickMin.x || queryMin.x > gimmickMax.x ||
                                queryMax.y < gimmickMin.y || queryMin.y > gimmickMax.y)
                                continue;
                        }
                        else
                        {
                            Vector2 half = filterSize * 0.5f;
                            Vector2 min = filterCenter - half;
                            Vector2 max = filterCenter + half;
                            Vector2 p = (Vector2)actor._transform.position;

                            if (p.x < min.x || p.x > max.x || p.y < min.y || p.y > max.y)
                                continue;
                        }
                    }

                    _tempActors.Add(actor);
                }
            }

            return _tempActors;
        }

#if UNITY_EDITOR
        public void DrawDebugGizmos(Vector3 cameraPosition, float viewDistance = 50f)
        {
            int minX = Mathf.FloorToInt((cameraPosition.x - viewDistance) * kInvTileSize);
            int maxX = Mathf.FloorToInt((cameraPosition.x + viewDistance) * kInvTileSize);
            int minY = Mathf.FloorToInt((cameraPosition.y - viewDistance) * kInvTileSize);
            int maxY = Mathf.FloorToInt((cameraPosition.y + viewDistance) * kInvTileSize);

            Gizmos.color = new Color(0.5f, 0.5f, 0.5f, 0.3f);

            for (int x = minX; x <= maxX + 1; x++)
            {
                float worldX = x * kTileSize;
                Vector3 start = new Vector3(worldX, minY * kTileSize);
                Vector3 end = new Vector3(worldX, (maxY + 1) * kTileSize);
                Gizmos.DrawLine(start, end);
            }

            for (int y = minY; y <= maxY + 1; y++)
            {
                float worldY = y * kTileSize;
                Vector3 start = new Vector3(minX * kTileSize, worldY);
                Vector3 end = new Vector3((maxX + 1) * kTileSize, worldY);
                Gizmos.DrawLine(start, end);
            }

            Gizmos.color = new Color(1f, 0f, 0f, 0.3f);

            foreach (var kvp in _activeTiles)
            {
                TileCoord coord = kvp.Key;
                SpatialTile tile = kvp.Value;

                float worldX = coord.x * kTileSize;
                float worldY = coord.y * kTileSize;
                float distSqr = (new Vector3(worldX + kTileSize * 0.5f, worldY + kTileSize * 0.5f) - cameraPosition).sqrMagnitude;
                if (distSqr > viewDistance * viewDistance)
                    continue;

                Vector3 center = new Vector3(worldX + kTileSize * 0.5f, worldY + kTileSize * 0.5f, 0.1f);
                Vector3 size = new Vector3(kTileSize, kTileSize, 0.1f);
                Gizmos.DrawCube(center, size);

                Gizmos.color = new Color(1f, 0f, 0f, 0.8f);
                Vector3 bottomLeft = new Vector3(worldX, worldY, 0.15f);
                Vector3 bottomRight = new Vector3(worldX + kTileSize, worldY, 0.15f);
                Vector3 topLeft = new Vector3(worldX, worldY + kTileSize, 0.15f);
                Vector3 topRight = new Vector3(worldX + kTileSize, worldY + kTileSize, 0.15f);

                Gizmos.DrawLine(bottomLeft, bottomRight);
                Gizmos.DrawLine(bottomRight, topRight);
                Gizmos.DrawLine(topRight, topLeft);
                Gizmos.DrawLine(topLeft, bottomLeft);

                Gizmos.color = new Color(1f, 0f, 0f, 0.3f);
            }
        }

#endif
    }
}