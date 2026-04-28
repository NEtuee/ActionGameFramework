using UnityEngine;
using UnityEngine.Tilemaps;

namespace GameFramework
{
    public static class TilemapHelper
    {
        public static Vector3Int WorldToCell(Tilemap tilemap, Vector3 worldPosition)
        {
            if (tilemap == null)
                return default;

            return tilemap.WorldToCell(worldPosition);
        }

        public static bool TryGetTile(Tilemap tilemap, Vector3Int cell, out TileBase tile)
        {
            tile = null;
            if (tilemap == null)
                return false;

            tile = tilemap.GetTile(cell);
            return tile != null;
        }

        public static bool TryGetGroundTile(Tilemap tilemap, Vector3 worldPosition, out GroundTile groundTile, out Vector3Int cell)
        {
            groundTile = null;
            cell = default;

            if (tilemap == null)
                return false;

            cell = tilemap.WorldToCell(worldPosition);
            var tile = tilemap.GetTile(cell);
            groundTile = tile as GroundTile;
            return groundTile != null;
        }

        public static bool TryGetGroundTile(Tilemap tilemap, Vector3Int cell, out GroundTile groundTile)
        {
            groundTile = null;
            if (tilemap == null)
                return false;

            groundTile = tilemap.GetTile(cell) as GroundTile;
            return groundTile != null;
        }

        public static bool TryGetPhysicsMaterialKey(Tilemap tilemap, Vector3 worldPosition, out string physicsMaterialKey)
        {
            physicsMaterialKey = null;
            var cell = tilemap.WorldToCell(worldPosition);
            if(TryGetTile(tilemap, cell, out var tile) == false)
                return false;

            if(tile is GroundTile groundTile)
                physicsMaterialKey = groundTile.PhysicsMaterialKey;
            else
                physicsMaterialKey = PhysicsMaterialData._defaultMaterialKey;
            
            return !string.IsNullOrEmpty(physicsMaterialKey);
        }

        public static bool TryGetPhysicsMaterialKey(Tilemap tilemap, Vector3Int cell, out string physicsMaterialKey)
        {
            physicsMaterialKey = null;
            if (!TryGetGroundTile(tilemap, cell, out var tile))
                return false;

            physicsMaterialKey = tile.PhysicsMaterialKey;
            return !string.IsNullOrEmpty(physicsMaterialKey);
        }

        public static bool TryGetPhysicsMaterial(string physicsMaterialKey, out PhysicsMaterialData.PhysicsMaterial material)
        {
            material = null;
            if (string.IsNullOrEmpty(physicsMaterialKey))
                return false;

            return GameMaster.Instance._physicsMaterialData.TryGetMaterial(physicsMaterialKey, out material);
        }

        public static bool TryGetPhysicsMaterial(Tilemap tilemap, Vector3 worldPosition, out PhysicsMaterialData.PhysicsMaterial material)
        {
            material = null;
            if (!TryGetPhysicsMaterialKey(tilemap, worldPosition, out var key))
                return false;

            return TryGetPhysicsMaterial(key, out material);
        }

        public static bool TryGetPhysicsMaterial(Tilemap tilemap, Vector3Int cell, out PhysicsMaterialData.PhysicsMaterial material)
        {
            material = null;
            if (!TryGetPhysicsMaterialKey(tilemap, cell, out var key))
                return false;

            return TryGetPhysicsMaterial(key, out material);
        }

        public static float GetFrictionOrDefault(Tilemap tilemap, Vector3 worldPosition, float defaultFriction)
        {
            if (TryGetPhysicsMaterial(tilemap, worldPosition, out var mat) && mat != null)
                return mat.Friction;

            return defaultFriction;
        }
    }
}
