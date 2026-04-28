using UnityEngine;
using System;
using Unity.Mathematics.Geometry;
using System.Collections.Generic;

namespace GameFramework
{
    [Serializable]
    public struct RoomSequenceReference
    {
        public SequenceAsset _sequenceAsset;
    }

    [Serializable]
    public class RoomData
    {
        public string _roomName;
        public int _roomId;
        public GameObject _roomPrefab;
        public RoomSequenceReference[] _roomSequences = Array.Empty<RoomSequenceReference>();
        public CharacterSpawnEntry[] _characterSpawns = Array.Empty<CharacterSpawnEntry>();
        public Vector3 _pivot;
        public MinMaxAABB _bound;
        public List<Vector2> _outlineVertices = new List<Vector2>();
        public List<RoomNeighborLink> _neighbors = new List<RoomNeighborLink>();

        public RoomNavBakeData _navBakeData;

        public Vector3[] _respawnPoints = null;

        public Vector3 GetRoomPosition()
        {
            return _pivot;
        }

        private bool IsIncomingLink(in RoomNeighborLink link)
        {
            return link._toRoomId == _roomId;
        }

        public bool IsinBoundary(Vector3 position)
        {
            return _bound.Contains(position);
        }

        private static Vector2 GetDirection(RoomBoundary boundary)
        {
            switch (boundary)
            {
                case RoomBoundary.Left:
                    return Vector2.left;
                case RoomBoundary.Right:
                    return Vector2.right;
                case RoomBoundary.Down:
                    return Vector2.down;
                case RoomBoundary.Up:
                    return Vector2.up;
                default:
                    return Vector2.zero;
            }
        }

        public bool FindRespawnPoint(Vector3 roomPivot, Vector3 targetPosition, out Vector3 respawnPoint)
        {
            respawnPoint = Vector3.zero;
            if (_respawnPoints == null || _respawnPoints.Length == 0)
                return false;
                
            float minDistSqr = float.MaxValue;
            foreach (var point in _respawnPoints)
            {
                Vector3 worldPoint = roomPivot + point;
                float distSqr = (worldPoint - targetPosition).sqrMagnitude;
                if (distSqr < minDistSqr)
                {
                    minDistSqr = distSqr;
                    respawnPoint = worldPoint;
                }
            }

            return true;
        }

        public bool TryGetIncomingLinkPoint(in RoomNeighborLink link, float t, float offset, out Vector2 point)
        {
            point = default;

            if (!IsIncomingLink(link))
                return false;

            t = Mathf.Clamp01(t);

            float along = Mathf.Lerp(link._sharedMin, link._sharedMax, t);

            switch (link._boundary)
            {
                case RoomBoundary.Left:
                    point = new Vector2(link._plane, along);
                    break;

                case RoomBoundary.Right:
                    point = new Vector2(link._plane, along);
                    break;

                case RoomBoundary.Down:
                    point = new Vector2(along, link._plane);
                    break;

                case RoomBoundary.Up:
                    point = new Vector2(along, link._plane);
                    break;

                default:
                    return false;
            }

            Vector2 dir = GetDirection(link._boundary);
            point += dir * offset;
            return true;
        }

        public bool TryCrossNeighborLink (Vector2 from, Vector2 to, out RoomNeighborLink link, out float t)
        {
            const float kEpsilon = 0.0001f;
            link = default;
            t = 0f;

            for(int i = 0; i < _neighbors.Count; i++)
            {
                var neighborLink = _neighbors[i];
                if (TryCrossNeighborLink(from, to, neighborLink, kEpsilon, out float hitT, out Vector2 hitPoint))
                {
                    link = neighborLink;
                    t = hitT;
                    return true;
                }
            }

            return false;
        }

        private bool TryCrossNeighborLink(Vector2 from, Vector2 to, in RoomNeighborLink link, float epsilon, out float edgeRatio, out Vector2 hitPoint)
        {
            edgeRatio = 0f;
            hitPoint = default;

            const float kDirEps = 0.0000001f;
            Vector2 d = to - from;

            float plane = link._plane;
            float along;

            switch (link._boundary)
            {
                case RoomBoundary.Left:
                case RoomBoundary.Right:
                {
                    if (Mathf.Abs(d.x) <= kDirEps)
                        return false;

                    float t = (plane - from.x) / d.x;
                    if (t < 0f || t > 1f)
                        return false;

                    along = from.y + d.y * t;
                    if (along < link._sharedMin - epsilon || along > link._sharedMax + epsilon)
                        return false;

                    if (link._boundary == RoomBoundary.Left)
                    {
                        if (to.x >= plane - epsilon)
                            return false;
                    }
                    else
                    {
                        if (to.x <= plane + epsilon)
                            return false;
                    }
                    
                    edgeRatio = Mathf.InverseLerp(link._sharedMin, link._sharedMax, along);
                    hitPoint = new Vector2(plane, along);
                }
                return true;
                case RoomBoundary.Down:
                case RoomBoundary.Up:
                {
                    if (Mathf.Abs(d.y) <= kDirEps)
                        return false;

                    float t = (plane - from.y) / d.y;
                    if (t < 0f || t > 1f)
                        return false;

                    along = from.x + d.x * t;
                    if (along < link._sharedMin - epsilon || along > link._sharedMax + epsilon)
                        return false;

                    if (link._boundary == RoomBoundary.Down)
                    {
                        if (to.y >= plane - epsilon)
                            return false;
                    }
                    else
                    {
                        if (to.y <= plane + epsilon)
                            return false;
                    }

                    edgeRatio = Mathf.InverseLerp(link._sharedMin, link._sharedMax, along);
                    hitPoint = new Vector2(along, plane);
                }
                return true;
                default:
                    return false;
            }
        }
    }
}