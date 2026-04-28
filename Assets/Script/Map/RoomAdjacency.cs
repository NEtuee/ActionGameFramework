using System;
using UnityEngine;

namespace GameFramework
{
    public enum RoomBoundary
    {
        Left,
        Right,
        Down,
        Up,
    }

    [Serializable]
    public struct RoomNeighborLink
    {
        public int _toRoomId;
        public RoomBoundary _boundary;

        // The boundary coordinate in world space:
        // - Left/Right: x value of the shared plane
        // - Up/Down: y value of the shared plane
        public float _plane;

        // Overlap interval on the perpendicular axis in world space:
        // - Left/Right: shared Y range
        // - Up/Down: shared X range
        public float _sharedMin;
        public float _sharedMax;

        public bool Contains(float coord, float epsilon = 0f)
        {
            return coord >= _sharedMin - epsilon && coord <= _sharedMax + epsilon;
        }
    }
}
