using System.Collections.Generic;
using UnityEngine;

namespace GameFramework
{
    public static class NavPathDebug
    {
        private static int _roomId = -1;
        private static List<NavMotionSegment> _segments;

        public static void SetDebugPath(int roomId, List<NavMotionSegment> segments)
        {
            _roomId = roomId;
            _segments = segments;
        }

        public static void Clear()
        {
            _roomId = -1;
            _segments = null;
        }

        public static bool TryGetDebugPath(out int roomId, out List<NavMotionSegment> segments)
        {
            roomId = _roomId;
            segments = _segments;
            return segments != null && segments.Count > 0 && roomId >= 0;
        }

        public static void DrawGizmos(RoomData room)
        {
            if (room == null)
                return;

            if (!TryGetDebugPath(out int roomId, out var segments))
                return;

            if (roomId != room._roomId)
                return;

            Vector3 pivot = room.GetRoomPosition();

            Gizmos.color = new Color(0.2f, 1f, 0.8f, 0.9f);
            for (int i = 0; i < segments.Count; i++)
            {
                var seg = segments[i];
                Vector3 from = pivot + (Vector3)seg._from;
                Vector3 to = pivot + (Vector3)seg._to;
                from.z = 0f;
                to.z = 0f;
                Gizmos.DrawLine(from, to);
            }
        }
    }
}
