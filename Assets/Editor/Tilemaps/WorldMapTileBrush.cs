#if UNITY_EDITOR
using System;
using UnityEditor.Tilemaps;
using UnityEngine;
using UnityEngine.Tilemaps;
using GameFramework.EditorTools;
using Unity.Mathematics.Geometry;

namespace GameFramework
{
    [CustomGridBrush(false, false, true, "World Map Tile Brush")]
    public sealed class WorldMapTileBrush : GridBrush
    {
        public override void Paint(GridLayout gridLayout, GameObject brushTarget, Vector3Int position)
        {
            if (brushTarget == null)
                return;

            var tilemap = brushTarget.GetComponent<Tilemap>();
            if (tilemap == null)
                return;

            if (!ValidateBrushTargetForAllCells(brushTarget, out string error))
            {
                SafeAssert(error);
                return;
            }

            if (!ValidateTileWithinRoomBounds(gridLayout, position))
                return;

            base.Paint(gridLayout, brushTarget, position);
        }

        public override void BoxFill(GridLayout gridLayout, GameObject brushTarget, BoundsInt position)
        {
            if (brushTarget == null)
                return;

            var tilemap = brushTarget.GetComponent<Tilemap>();
            if (tilemap == null)
                return;

            // BoxFill uses the brush pivot cell as the repeated tile.
            if (!ValidateBrushTargetForPivotCell(brushTarget, out string pivotError))
            {
                SafeAssert(pivotError);
                return;
            }

            if (!ValidateBoxFillWithinRoomBounds(gridLayout, position))
                return;

            base.BoxFill(gridLayout, brushTarget, position);
        }

        public override void FloodFill(GridLayout gridLayout, GameObject brushTarget, Vector3Int position)
        {
            if (brushTarget == null)
                return;

            // FloodFill uses the brush pivot cell as the source tile.
            if (!ValidateBrushTargetForPivotCell(brushTarget, out string pivotError))
            {
                SafeAssert(pivotError);
                return;
            }

            base.FloodFill(gridLayout, brushTarget, position);
        }

        private bool ValidateBrushTargetForAllCells(GameObject brushTarget, out string error)
        {
            error = null;

            for (int i = 0; i < cells.Length; i++)
            {
                var cellTile = cells[i].tile;
                if (cellTile == null)
                    continue;

                if (cellTile is EventTile eventTile)
                {
                    if (!IsAllowedTargetForEventTile(brushTarget, eventTile, out error))
                        return false;
                }
                else
                {
                    // Any non-Event tile can only be painted on Platform/Terrain tilemaps.
                    if (!IsAllowedTargetForNonEventTile(brushTarget, out error))
                        return false;
                }
            }

            return true;
        }

        private bool ValidateBrushTargetForPivotCell(GameObject brushTarget, out string error)
        {
            error = null;

            // NOTE:
            // In some Unity versions, GridBrush cells do not expose per-cell positions publicly.
            // BoxFill/FloodFill paint the brush's pivot cell, but we can't reliably locate it here.
            // We conservatively validate the first cell (works for single-tile brushes, which is the common usage).
            if (cells == null || cells.Length == 0)
                return true;

            var tile = cells[0].tile;
            if (tile == null)
                return true;

            if (tile is EventTile eventTile)
                return IsAllowedTargetForEventTile(brushTarget, eventTile, out error);

            // Any non-Event tile can only be painted on Platform/Terrain tilemaps.
            return IsAllowedTargetForNonEventTile(brushTarget, out error);
        }

        private static bool IsAllowedTargetForEventTile(GameObject brushTarget, EventTile tile, out string error)
        {
            error = null;

            string requiredTag = tile.AllowedTilemapTag;
            if (string.IsNullOrWhiteSpace(requiredTag))
                return true;

            try
            {
                if (brushTarget.CompareTag(requiredTag))
                    return true;

                error = $"이 타일(EventTile)은 Tag='{requiredTag}'인 Tilemap에만 배치할 수 있습니다. 대상: '{brushTarget.name}' (Tag='{brushTarget.tag}')";
                return false;
            }
            catch (Exception)
            {
                error = $"EventTile의 AllowedTilemapTag('{requiredTag}')가 유효한 Tag가 아닙니다. (Project Settings > Tags and Layers에서 Tag를 생성하세요)";
                return false;
            }
        }

        private static bool IsAllowedTargetForNonEventTile(GameObject brushTarget, out string error)
        {
            error = null;

            int platformLayer = LayerMask.NameToLayer("Platform");
            int terrainLayer = LayerMask.NameToLayer("Terrain");

            if (platformLayer < 0 || terrainLayer < 0)
            {
                error = "GroundTile 배치 제한을 위해 Layer 'Platform'과 'Terrain'이 필요합니다. (Project Settings > Tags and Layers에서 생성하세요)";
                return false;
            }

            int targetLayer = brushTarget.layer;
            if (targetLayer == platformLayer || targetLayer == terrainLayer)
                return true;

            error = $"이 타일은 Layer='Platform' 또는 'Terrain'인 Tilemap에만 배치할 수 있습니다. 대상: '{brushTarget.name}' (Layer='{LayerMask.LayerToName(targetLayer)}')";
            return false;
        }

        private static void SafeAssert(string message)
        {
            try
            {
                DebugUtill.Assert(false, message);
            }
            catch
            {
                
            }
        }

        private static bool ValidateTileWithinRoomBounds(GridLayout gridLayout, Vector3Int position)
        {
            if (!WorldMapToolContext.ValidateTileBounds)
                return true;

            if (!WorldMapStageContext.IsActive)
                return true;

            if (!WorldMapToolContext.TryGetSelectedRoom(out var room))
                return true;

            // Use CellToWorld for both corners to avoid cellSize local-vs-world mismatch.
            Vector3 cellMin = gridLayout.CellToWorld(position);
            Vector3 cellMax = gridLayout.CellToWorld(position + Vector3Int.one);

            MinMaxAABB bound = room._bound;
            float eps = 0.01f;

            // Check if the cell is completely outside the bound.
            bool outOfBounds = cellMax.x <= bound.Min.x + eps || cellMin.x >= bound.Max.x - eps ||
                               cellMax.y <= bound.Min.y + eps || cellMin.y >= bound.Max.y - eps;

            if (outOfBounds)
            {
                if (WorldMapToolContext.ShowBoundsAssert)
                    SafeAssert($"타일 위치 ({position.x}, {position.y})가 선택된 방 '{room._roomName}'의 경계 밖입니다.");

                if (WorldMapToolContext.CancelTileOutOfBounds)
                    return false;
            }

            return true;
        }

        private static bool ValidateBoxFillWithinRoomBounds(GridLayout gridLayout, BoundsInt bounds)
        {
            if (!WorldMapToolContext.ValidateTileBounds)
                return true;

            if (!WorldMapStageContext.IsActive)
                return true;

            if (!WorldMapToolContext.TryGetSelectedRoom(out var room))
                return true;

            MinMaxAABB roomBound = room._bound;
            float eps = 0.01f;

            Vector3 minWorld = gridLayout.CellToWorld(bounds.min);
            Vector3 maxWorld = gridLayout.CellToWorld(bounds.max);

            // Check if the fill area extends outside the room bound.
            bool outOfBounds = minWorld.x < roomBound.Min.x - eps || maxWorld.x > roomBound.Max.x + eps ||
                               minWorld.y < roomBound.Min.y - eps || maxWorld.y > roomBound.Max.y + eps;

            if (outOfBounds)
            {
                if (WorldMapToolContext.ShowBoundsAssert)
                    SafeAssert($"BoxFill 영역이 선택된 방 '{room._roomName}'의 경계 밖을 포함합니다.");

                if (WorldMapToolContext.CancelTileOutOfBounds)
                    return false;
            }

            return true;
        }
    }
}
#endif
