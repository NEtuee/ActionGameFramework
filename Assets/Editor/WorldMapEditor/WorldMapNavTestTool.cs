using UnityEditor;
using UnityEditor.EditorTools;
using UnityEngine;
using GameFramework;

namespace GameFramework.EditorTools
{
    [EditorTool("World Map Nav Test Tool")]
    public class WorldMapNavTestTool : EditorTool
    {
        private const string kTargetActiveSceneName = "EditorScene";

        private static bool _hasStart;
        private static bool _hasEnd;
        private static int _roomId = -1;
        private static Vector2 _startLocal;
        private static Vector2 _endLocal;

        private static int _lastRoomId = -1;
        private static Vector2 _lastStartLocal;
        private static Vector2 _lastEndLocal;
        private static float _lastSpeed;
        private static float _lastMaxJumpHeight;
        private static float _lastGravity;
        private static WorldMapNavTestMode _lastMode = WorldMapNavTestMode.Ground;
        private static readonly System.Collections.Generic.List<NavMotionSegment> _segmentCache = new System.Collections.Generic.List<NavMotionSegment>();
        private static readonly System.Collections.Generic.List<NavGraphNode> _nodeCache = new System.Collections.Generic.List<NavGraphNode>();
        private static readonly System.Collections.Generic.List<Vector2> _airPointCache = new System.Collections.Generic.List<Vector2>();
        private static ActorID _debugActorId = ActorID.Invalid;

        public override GUIContent toolbarIcon => new GUIContent("NavTest", "World Map Nav Test Tool");

        public override bool IsAvailable()
        {
            if (!WorldMapToolContext.IsOverlayVisible)
                return false;

            return WorldMapStageContext.IsActive || Application.isPlaying;
        }

        public override void OnToolGUI(EditorWindow window)
        {
            if (window is not SceneView)
                return;

            if (!IsAvailable())
            {
                Tools.current = Tool.Move;
                return;
            }

            RoomData room = null;
            if (Application.isPlaying)
            {
                var gm = GameMaster.Instance;
                room = gm != null ? gm._worldMapManager?._currentRoomData : null;
                if (room == null)
                    return;
            }
            else
            {
                var data = WorldMapToolContext.CurrentData;
                if (data == null || data._rooms == null || data._rooms.Length == 0)
                    return;

                if (!WorldMapToolContext.TryGetSelectedRoom(out room) || room == null)
                    return;
            }

            HandleInput(room);
            DrawStartEndHandles(room);

            TryRebuildPath(room);
        }

        private void HandleInput(RoomData room)
        {
            var e = Event.current;
            if (e == null)
                return;

            if (e.alt)
                return;

            if (e.type == EventType.MouseDown && e.button == 0)
            {
                Vector3 world = GuiToWorldOnZPlane(e.mousePosition, 0f);
                Vector2 local = WorldToRoomLocal(room, world);

                if (e.shift)
                {
                    _endLocal = local;
                    _hasEnd = true;
                }
                else
                {
                    _startLocal = local;
                    _hasStart = true;
                }

                _roomId = room._roomId;
                e.Use();
                SceneView.RepaintAll();
            }
            else if (e.type == EventType.MouseDown && e.button == 1)
            {
                ClearDebug();
                e.Use();
                SceneView.RepaintAll();
            }
        }

        private void DrawStartEndHandles(RoomData room)
        {
            Vector3 pivot = room.GetRoomPosition();

            if (_hasStart)
            {
                Vector3 p = pivot + (Vector3)_startLocal;
                Handles.color = new Color(0.2f, 0.9f, 0.2f, 0.9f);
                Handles.DrawSolidDisc(p, Vector3.forward, 0.12f);
                Handles.Label(p + Vector3.up * 0.2f, "Start");
            }

            if (_hasEnd)
            {
                Vector3 p = pivot + (Vector3)_endLocal;
                Handles.color = new Color(1f, 0.3f, 0.3f, 0.9f);
                Handles.DrawSolidDisc(p, Vector3.forward, 0.12f);
                Handles.Label(p + Vector3.up * 0.2f, "End");
            }
        }

        private void TryRebuildPath(RoomData room)
        {
            if (!_hasStart || !_hasEnd)
                return;

            if (room._roomId != _roomId)
                return;

            float speed = Mathf.Max(0.01f, WorldMapNavTestContext.MoveSpeed);
            float maxJumpHeight = Mathf.Max(0f, WorldMapNavTestContext.MaxJumpHeight);
            float gravity = Mathf.Abs(WorldMapNavTestContext.Gravity);
            WorldMapNavTestMode mode = WorldMapNavTestContext.Mode;

            bool changed = _lastRoomId != _roomId
                || (_lastStartLocal != _startLocal)
                || (_lastEndLocal != _endLocal)
                || Mathf.Abs(_lastSpeed - speed) > 0.0001f
                || Mathf.Abs(_lastMaxJumpHeight - maxJumpHeight) > 0.0001f
                || Mathf.Abs(_lastGravity - gravity) > 0.0001f
                || _lastMode != mode;

            if (!changed)
                return;

            long memStart = System.GC.GetTotalMemory(false);
            var sw = System.Diagnostics.Stopwatch.StartNew();
            int count = 0;

            if (mode == WorldMapNavTestMode.Air)
            {
                AirNavRuntimeData runtimeData = null;
                if (Application.isPlaying)
                    runtimeData = GameMaster.Instance?._worldMapManager?.GetAirNavRuntimeData(room);
                else
                    runtimeData = AirNavRuntimeData.Build(in room._navBakeData._airNavBakeData);

                int pointCount = NavPathfind.TryFindAirPathNonAlloc(in room._navBakeData._airNavBakeData, runtimeData, _startLocal, _endLocal, -1f, _airPointCache);
                if (pointCount > 0)
                {
                    NavPathfind.BuildAirMotionSegments(_airPointCache, speed, _segmentCache);
                    count = _segmentCache.Count;
                }
            }
            else
            {
                int nodeCount = NavPathfind.TryFindPathNodesNonAlloc(in room._navBakeData, _startLocal, _endLocal, _nodeCache);
                if (nodeCount > 0)
                {
                    NavPathfind.BuildMotionSegmentsFromNodes(in room._navBakeData, _nodeCache, speed, speed, maxJumpHeight, gravity, 1f, _segmentCache);
                    count = _segmentCache.Count;
                }
            }
            
            bool success = count > 0;
            sw.Stop();
            long memDiff = System.GC.GetTotalMemory(false) - memStart;

            Debug.Log($"Pathfinding calc time: {sw.Elapsed.TotalMilliseconds:F4} ms, Alloc: {memDiff} bytes (Mode={mode}, Success={success}, Segments={count})");

            if (success)
            {
                NavPathDebug.SetDebugPath(room._roomId, _segmentCache);

                if (Application.isPlaying)
                    TrySpawnAndRunAI(room, _startLocal, _endLocal, speed);
            }
            else
            {
                NavPathDebug.Clear();
            }

            _lastRoomId = _roomId;
            _lastStartLocal = _startLocal;
            _lastEndLocal = _endLocal;
            _lastSpeed = speed;
            _lastMaxJumpHeight = maxJumpHeight;
            _lastGravity = gravity;
            _lastMode = mode;
        }

        private static Vector2 WorldToRoomLocal(RoomData room, Vector3 world)
        {
            Vector3 pivot = room.GetRoomPosition();
            Vector3 local = world - pivot;
            return new Vector2(local.x, local.y);
        }

        private static Vector3 GuiToWorldOnZPlane(Vector2 guiPos, float z)
        {
            Ray ray = HandleUtility.GUIPointToWorldRay(guiPos);

            float dz = ray.direction.z;
            if (Mathf.Abs(dz) < 1e-6f)
                return new Vector3(ray.origin.x, ray.origin.y, z);

            float t = (z - ray.origin.z) / dz;
            return ray.origin + ray.direction * t;
        }

        internal static void ClearDebug()
        {
            _hasStart = false;
            _hasEnd = false;
            _roomId = -1;
            NavPathDebug.Clear();

            if (Application.isPlaying)
            {
                var gm = GameMaster.Instance;
                if (gm != null && gm._actorManager != null)
                    gm._actorManager.ReleaseActorById(_debugActorId);
            }

            _debugActorId = ActorID.Invalid;

            _lastRoomId = -1;
            _lastStartLocal = default;
            _lastEndLocal = default;
            _lastSpeed = 0f;
            _lastMaxJumpHeight = 0f;
            _lastGravity = 0f;
            _lastMode = WorldMapNavTestMode.Ground;
        }

        private static void TrySpawnAndRunAI(RoomData room, Vector2 startLocal, Vector2 endLocal, float moveSpeed)
        {
            string characterName = WorldMapNavTestContext.SelectedCharacterName;
            if (string.IsNullOrWhiteSpace(characterName))
                return;

            var gm = GameMaster.Instance;
            if (gm == null || gm._actorManager == null || gm._worldMapManager == null)
                return;

            CharacterInfo characterInfo = gm._characterInfoData != null ? gm._characterInfoData.FindCharacterInfo(characterName) : null;
            if (characterInfo == null)
                return;

            ActorNavigationType requiredNavigationType = WorldMapNavTestContext.RequiredNavigationType;
            if (characterInfo._navigationType != requiredNavigationType)
                return;

            var currentRoom = gm._worldMapManager._currentRoomData;
            if (currentRoom == null || currentRoom._roomId != room._roomId)
                return;

            if (_debugActorId.IsValid())
            {
                gm._actorManager.ReleaseActorById(_debugActorId);
                _debugActorId = ActorID.Invalid;
            }

            Vector3 pivot = room.GetRoomPosition();
            Vector3 startWorld = pivot + (Vector3)startLocal;
            Vector3 endWorld = pivot + (Vector3)endLocal;

            var actor = gm._actorManager.CreateCharacterActor(characterName, room._roomId, startWorld, ActorID.Invalid);
            if (actor == null)
                return;

            _debugActorId = actor._actorId;

            var ai = actor.GetActorComponent<AIActorComponent>();
            if (ai == null)
                return;

            ai.FindPath(endWorld, moveSpeed);
        }
    }
}
