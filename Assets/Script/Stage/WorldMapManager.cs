using System.Collections.Generic;
using GameFramework;
using Unity.Cinemachine;
using Unity.Mathematics.Geometry;
using UnityEngine;
using UnityEngine.Tilemaps;


public class WorldMapManager
{
    private sealed class RoomSequenceOwnedRuntime
    {
        public SequenceAsset _sequenceAsset;
        public GameObject _instance;
        public SequenceBindingSource _bindingSource;
        public SequenceBindingSet _bindings;
        public readonly List<ActorID> _spawnedActorIds = new List<ActorID>();
    }

    private enum WorldState
    {
        Play,
        Respawn,
        RespawnEnd,
        LevelEnd,
        LevelStart,
    }

    private enum FadeState
    {
        None,
        FadingOut,
        WaitingAfterFadeOut,
        FadingIn,
    }

    private delegate void WorldStateUpdateHandler();

    private struct RespawnRequest
    {
        public bool _requested;
        public ActorBase _actor;
        public Vector3 _respawnPoint;
    }

    private struct FadeContext
    {
        public float _fadeOutDuration;
        public float _fadeOutHoldSeconds;
        public float _fadeOutHoldRemainingSeconds;
        public float _fadeInDuration;
        public EasingType _easingType;
        public FadeState _state;
    }

    struct RoomTransitionRequest
    {
        public bool _requested;
        public Vector3 _from;
        public Vector3 _to;
    }

    struct LevelTransitionRequest
    {
        public bool _requested;
        public int _nextRoomId;
        public Vector2 _spawnPoint;
        public Vector2 _crossDirection;
    }

    public int _currentRoomId {get{return _currentRoomData?._roomId ?? -1;}}
    public RoomData _currentRoomData {get; private set;} = null;
    public SequenceBindingSet _currentRoomSequenceBindings { get; private set; } = null;
    public WorldMapData CurrentWorldMapData => _currentWorldMapData;
    public float _tileSize { get { return _currentWorldMapData != null ? _currentWorldMapData._tileSize : 1f; } }

    public bool IsLevelEnding()
    {
        return _worldState == WorldState.LevelEnd;
    }

    public bool IsLevelStarting()
    {
        return _worldState == WorldState.LevelStart;
    }

    private GameObject[] _ropeAnchors;
    private WorldMapData _currentWorldMapData;
    private GameObject _currentRoomInstance;
    private SequenceBindingSource _currentRoomSequenceBindingSource;
    private List<Tilemap> _currentRoomTilemap = new List<Tilemap>();
    private AirNavRuntimeData _airNavRuntimeData;
    private int _airNavRuntimeRoomId = -1;
    private readonly Dictionary<SequenceAsset, RoomSequenceOwnedRuntime> _currentRoomSequenceOwnedRuntimeByAsset = new Dictionary<SequenceAsset, RoomSequenceOwnedRuntime>();
    
    private RoomTransitionRequest _roomTransitionRequest;
    private LevelTransitionRequest _levelTransitionRequest;
    private RespawnRequest _respawnRequest;
    private FadeContext _fadeContext;
    private WorldState _worldState = WorldState.Play;
    private Dictionary<WorldState, WorldStateUpdateHandler> _worldStateUpdateHandlers = new Dictionary<WorldState, WorldStateUpdateHandler>();
    

#if UNITY_EDITOR
    private CinemachineCamera _editorCamera;

    private struct EditorWorldRoomInfo
    {
        public RoomData _roomData;
        public GameObject _roomDecoInstance;
        public GameObject _roomInstance;
    }

    private List<EditorWorldRoomInfo> _editorWorldRoomList = new List<EditorWorldRoomInfo>();
#endif


    public void RunWorld(WorldMapData worldMapData)
    {
        _currentWorldMapData = worldMapData;
        ClearAirNavRuntimeData();
#if UNITY_EDITOR
        CreateRoomInstanceAllEditor(worldMapData);
#endif
    }

    public AirNavRuntimeData GetAirNavRuntimeData(RoomData roomData)
    {
        if (roomData == null)
            return null;

        return EnsureAirNavRuntimeDataBuilt(roomData, false);
    }

    public void RefreshAirNavRuntimeData(RoomData roomData)
    {
        if (roomData == null)
            return;

        EnsureAirNavRuntimeDataBuilt(roomData, true);
    }

    private AirNavRuntimeData EnsureAirNavRuntimeDataBuilt(RoomData roomData, bool forceRebuild)
    {
        if (roomData == null)
            return null;

        if (forceRebuild == false && _airNavRuntimeData != null && _airNavRuntimeRoomId == roomData._roomId)
            return _airNavRuntimeData;

        _airNavRuntimeData = AirNavRuntimeData.Build(in roomData._navBakeData._airNavBakeData);
        _airNavRuntimeRoomId = roomData._roomId;
        return _airNavRuntimeData;
    }

    private void ClearAirNavRuntimeData()
    {
        _airNavRuntimeData = null;
        _airNavRuntimeRoomId = -1;
    }

    public void RequestRoomTransition(Vector3 from, Vector3 to)
    {
        _roomTransitionRequest = new RoomTransitionRequest()
        {
            _requested = true,
            _from = from,
            _to = to,
        };
    }

    public bool RequestRespawnActor(ActorBase actor, Vector3 actorPosition, float fadeOutDuration = 0.15f, float fadeOutHoldSeconds = 0.2f, float fadeInDuration = 0.15f, EasingType easingType = EasingType.Linear)
    {
        if (_respawnRequest._requested)
            return false;

        if (actor == null)
            return false;

        if (FindRespawnPointInCurrentRoom(actorPosition, out Vector3 respawnPoint) == false)
            return false;

        _respawnRequest = new RespawnRequest
        {
            _requested = true,
            _actor = actor,
            _respawnPoint = respawnPoint,
        };

        _fadeContext = new FadeContext
        {
            _fadeOutDuration = Mathf.Max(0f, fadeOutDuration),
            _fadeOutHoldSeconds = Mathf.Max(0f, fadeOutHoldSeconds),
            _fadeOutHoldRemainingSeconds = 0f,
            _fadeInDuration = Mathf.Max(0f, fadeInDuration),
            _easingType = easingType,
            _state = FadeState.FadingOut,
        };

        _worldState = WorldState.Respawn;

        GameMaster.Instance?._uiManager?.FadeOut(_fadeContext._fadeOutDuration, _fadeContext._easingType);
        return true;
    }

    public bool RequestRespawnActor(ActorBase actor, float fadeOutDuration = 0.15f, float fadeOutHoldSeconds = 0.2f, float fadeInDuration = 0.15f, EasingType easingType = EasingType.Linear)
    {
        if (actor == null)
            return false;

        return RequestRespawnActor(actor, actor._transform.position, fadeOutDuration, fadeOutHoldSeconds, fadeInDuration, easingType);
    }

    public void UpdateRoomTransitionRequest()
    {
        UpdateWorldState();
    }

    private void UpdateWorldState()
    {
        if (_worldStateUpdateHandlers.Count == 0)
            BuildWorldStateUpdateHandlers();

        if (_worldStateUpdateHandlers.TryGetValue(_worldState, out var updateHandler) == false)
            return;

        updateHandler?.Invoke();
    }

    private void BuildWorldStateUpdateHandlers()
    {
        _worldStateUpdateHandlers.Clear();
        _worldStateUpdateHandlers.Add(WorldState.Play, UpdateWorldStatePlay);
        _worldStateUpdateHandlers.Add(WorldState.Respawn, UpdateWorldStateRespawn);
        _worldStateUpdateHandlers.Add(WorldState.RespawnEnd, UpdateWorldStateRespawnEnd);
        _worldStateUpdateHandlers.Add(WorldState.LevelEnd, UpdateWorldStateLevelEnd);
        _worldStateUpdateHandlers.Add(WorldState.LevelStart, UpdateWorldStateLevelStart);
    }

    private void UpdateWorldStatePlay()
    {
        if(_roomTransitionRequest._requested == false || _currentWorldMapData == null || _currentRoomData == null)
            return;
        _roomTransitionRequest._requested = false;

        ActorBase playerActor = GameMaster.Instance._playerActor;
        if(playerActor == null || playerActor.GetActorComponent<StatusActorComponent>().isDead())
            return;

        if(_currentRoomData.TryCrossNeighborLink(_roomTransitionRequest._from, _roomTransitionRequest._to, out RoomNeighborLink link, out float t) == false)
            return;

        RoomData nextRoomData = _currentWorldMapData.FindRoomDataById(link._toRoomId);
        if(nextRoomData == null)
        {
            DebugUtill.Assert(false, "이런 경우가 있나?");
            return;
        }

        if(nextRoomData.TryGetIncomingLinkPoint(link, t, _currentWorldMapData._tileSize, out Vector2 spawnPoint) == false)
            return;

        if (link._boundary == RoomBoundary.Left || link._boundary == RoomBoundary.Right)
        {
            const float kSkinWidth = 0.015f;
            spawnPoint.y = link._sharedMin + kSkinWidth;
        }

        Vector2 crossDir = (Vector2)(_roomTransitionRequest._to - _roomTransitionRequest._from);
        crossDir.y = 0f;
        crossDir.Normalize();;

        _levelTransitionRequest = new LevelTransitionRequest
        {
            _requested = true,
            _nextRoomId = nextRoomData._roomId,
            _spawnPoint = spawnPoint,
            _crossDirection = crossDir,
        };

        _fadeContext = new FadeContext
        {
            _fadeOutDuration = 0.2f,
            _fadeOutHoldSeconds = 0.2f,
            _fadeOutHoldRemainingSeconds = 0f,
            _fadeInDuration = 0.2f,
            _easingType = EasingType.Linear,
            _state = FadeState.FadingOut,
        };

        playerActor.PushControlOverride(ActorControlType.AI, ActorControlOverridePriority.WorldMapTransition);
        if (crossDir.sqrMagnitude > 0.0001f)
            playerActor.GetActorComponent<CharacterActorComponent>()?.SetCharacterDirection(crossDir);

        _worldState = WorldState.LevelEnd;
        GameMaster.Instance?._uiManager?.FadeOut(_fadeContext._fadeOutDuration, _fadeContext._easingType);

        if (link._boundary == RoomBoundary.Left || link._boundary == RoomBoundary.Right)
        {
            var character = playerActor.GetActorComponent<CharacterActorComponent>();
            character?._characterPhysicsController.SetTransitionFloor(link._sharedMin);
        }
    }

    public bool IsInRoomBoundary(Vector3 position)
    {
        if (_currentRoomData == null)
            return false;

        return _currentRoomData.IsinBoundary(position);
    }

    private void UpdateWorldStateRespawn()
    {
        if (_respawnRequest._requested == false)
        {
            _worldState = WorldState.Play;
            return;
        }

        if (_respawnRequest._actor == null)
        {
            CompleteRespawnFlow();
            return;
        }

        var uiManager = GameMaster.Instance?._uiManager;

        if (uiManager == null)
        {
            TeleportToRespawnPoint();
            CompleteRespawnFlow();
            return;
        }

        UpdateFadeState(uiManager);

        if (IsFadeOutCompleted() == false)
            return;

        TeleportToRespawnPoint();

        uiManager.FadeIn(_fadeContext._fadeInDuration, _fadeContext._easingType);
        _fadeContext._state = FadeState.FadingIn;
        _worldState = WorldState.RespawnEnd;
    }

    private void UpdateWorldStateRespawnEnd()
    {
        if (_respawnRequest._requested == false)
        {
            _worldState = WorldState.Play;
            return;
        }

        var uiManager = GameMaster.Instance?._uiManager;

        if (uiManager == null)
        {
            CompleteRespawnFlow();
            return;
        }

        UpdateFadeState(uiManager);

        if (_fadeContext._state != FadeState.None)
            return;

        CompleteRespawnFlow();
    }

    private void UpdateWorldStateLevelEnd()
    {
        if (_levelTransitionRequest._requested == false)
        {
            _worldState = WorldState.Play;
            return;
        }

        var uiManager = GameMaster.Instance?._uiManager;

        if (uiManager == null)
        {
            ExecuteLevelTransition();
            CompleteLevelTransitionFlow();
            return;
        }

        UpdateFadeState(uiManager);

        if (IsFadeOutCompleted() == false)
            return;

        ExecuteLevelTransition();

        uiManager.FadeIn(_fadeContext._fadeInDuration, _fadeContext._easingType);
        _fadeContext._state = FadeState.FadingIn;
        _worldState = WorldState.LevelStart;
    }

    private void UpdateWorldStateLevelStart()
    {
        if (_levelTransitionRequest._requested == false)
        {
            _worldState = WorldState.Play;
            return;
        }

        var uiManager = GameMaster.Instance?._uiManager;

        if (uiManager == null)
        {
            CompleteLevelTransitionFlow();
            return;
        }

        UpdateFadeState(uiManager);

        if (_fadeContext._state != FadeState.None)
            return;

        CompleteLevelTransitionFlow();
    }

    private void UpdateFadeState(UIManager uiManager)
    {
        switch (_fadeContext._state)
        {
            case FadeState.FadingOut:
                {
                    if (uiManager.IsFading)
                        return;

                    if (uiManager.CurrentFadeAlpha < 0.999f)
                        return;

                    _fadeContext._fadeOutHoldRemainingSeconds = _fadeContext._fadeOutHoldSeconds;
                    _fadeContext._state = FadeState.WaitingAfterFadeOut;
                    return;
                }
            case FadeState.WaitingAfterFadeOut:
                {
                    if (_fadeContext._fadeOutHoldRemainingSeconds > 0f)
                    {
                        _fadeContext._fadeOutHoldRemainingSeconds -= Time.unscaledDeltaTime;
                        if (_fadeContext._fadeOutHoldRemainingSeconds > 0f)
                            return;
                    }

                    return;
                }
            case FadeState.FadingIn:
                {
                    if (uiManager.IsFading)
                        return;

                    if (uiManager.CurrentFadeAlpha > 0.001f)
                        return;

                    _fadeContext._state = FadeState.None;
                    return;
                }
        }
    }

    private bool IsFadeOutCompleted()
    {
        return _fadeContext._state == FadeState.WaitingAfterFadeOut && _fadeContext._fadeOutHoldRemainingSeconds <= 0f;
    }

    private void TeleportToRespawnPoint()
    {
        _respawnRequest._actor.TeleportActor(_respawnRequest._respawnPoint);

        var character = _respawnRequest._actor.GetActorComponent<CharacterActorComponent>();
        if (character != null)
            character.SetAction(MathEx.ComputeHash("Respawn"));

        GameMaster.Instance?._cameraManager?.SetCameraPosition(_respawnRequest._respawnPoint);
    }

    private void ExecuteLevelTransition()
    {
        ActorBase playerActor = GameMaster.Instance._playerActor;
        if (playerActor == null)
            return;

        var character = playerActor.GetActorComponent<CharacterActorComponent>();
        character?._characterPhysicsController.ClearTransitionFloor();

        ActiveRoom(_levelTransitionRequest._nextRoomId);

        playerActor.TeleportActor(_levelTransitionRequest._spawnPoint);
        playerActor.PopControlOverride(ActorControlOverridePriority.WorldMapTransition);
        playerActor._actorRoomId = _currentRoomId;
        GameMaster.Instance._cameraManager.SetCameraPosition(_levelTransitionRequest._spawnPoint);
        GameMaster.Instance._cameraManager.IgnoreCameraMovementOnce();
    }

    private void CompleteRespawnFlow()
    {
        _respawnRequest = default;
        _fadeContext = default;
        _worldState = WorldState.Play;
    }

    private void CompleteLevelTransitionFlow()
    {
        _levelTransitionRequest = default;
        _fadeContext = default;
        _worldState = WorldState.Play;
    }

    public RoomData ActiveRoom(int roomId)
    {
        if(_currentWorldMapData == null)
        {
            DebugUtill.Assert(false, "WorldMapManager.ActiveRoom - 현재 월드맵이 설정되지 않았습니다.");
            return null;
        }

        RoomData roomData = _currentWorldMapData.FindRoomDataById(roomId);
        if(roomData == null)
        {
            DebugUtill.Assert(false, $"WorldMapManager.ActiveRoom - Room 데이터를 찾을 수 없습니다. [RoomId: {roomId}]");
            return null;
        }

        if(_currentRoomData != null)
            GameMaster.Instance._actorManager.ReleaseActorsInRoom(_currentRoomData._roomId);

        ClearCurrentRoom();

        _currentRoomData = roomData;
        EnsureAirNavRuntimeDataBuilt(_currentRoomData, true);
        _currentRoomInstance = GameObject.Instantiate(roomData._roomPrefab);
        _currentRoomInstance.transform.position = roomData.GetRoomPosition();
        _currentRoomInstance.transform.Find("Deco")?.gameObject.SetActive(true);
        _currentRoomSequenceBindingSource = _currentRoomInstance.GetComponentInChildren<SequenceBindingSource>(true);
        _currentRoomSequenceBindings = BuildBaseRoomSequenceBindings(roomData, _currentRoomInstance, _currentRoomSequenceBindingSource);
        PreloadRoomSequenceOwnedPrefabs(roomData);

        _currentRoomTilemap.Clear();
        for(int i = 0;  i < _currentRoomInstance.transform.childCount; i++)
        {
            if(_currentRoomInstance.transform.GetChild(i).TryGetComponent<Tilemap>(out var tilemap))
                _currentRoomTilemap.Add(tilemap);
        } 

        GameMaster.Instance._cameraManager.SetCameraBoundCollider(_currentRoomInstance.GetComponent<Collider2D>());
        PlayRoomSequences(roomData, _currentRoomSequenceBindings);

        return roomData;
    }

    public bool FindRespawnPointInCurrentRoom(Vector3 targetPosition, out Vector3 respawnPoint)
    {
        respawnPoint = Vector3.zero;
        if (_currentRoomData == null)
            return false;

        return _currentRoomData.FindRespawnPoint(_currentRoomInstance.transform.position, targetPosition, out respawnPoint);
    }

    public float GetTileFriction(Vector3 position, out bool hasAnyTile)
    {
        hasAnyTile = false;
        foreach (var tilemap in _currentRoomTilemap)
        {
            if(hasAnyTile == false)
                hasAnyTile = tilemap.HasTile(tilemap.WorldToCell(position));

            if(TilemapHelper.TryGetPhysicsMaterial(tilemap, position, out PhysicsMaterialData.PhysicsMaterial physicsMaterial))
                return physicsMaterial.Friction;
        }

        return hasAnyTile ? 1f : 0f;
    }

    public float GetTileBounce(Vector3 position, out bool hasAnyTile)
    {
        hasAnyTile = false;
        foreach (var tilemap in _currentRoomTilemap)
        {
            if (hasAnyTile == false)
                hasAnyTile = tilemap.HasTile(tilemap.WorldToCell(position));

            if (TilemapHelper.TryGetPhysicsMaterial(tilemap, position, out PhysicsMaterialData.PhysicsMaterial physicsMaterial))
                return physicsMaterial.Bounce;
        }

        return 0f;
    }

    private SequenceBindingSet BuildBaseRoomSequenceBindings(RoomData roomData, GameObject roomInstance, SequenceBindingSource bindingSource)
    {
        SequenceBindingSet bindingSet = new SequenceBindingSet();
        if (roomInstance != null)
            bindingSet.SetBinding(SequenceBindingKeys.kRoomRoot, roomInstance);
        if (roomData != null)
            bindingSet.SetBinding(SequenceBindingKeys.kRoomData, roomData);

        bindingSource?.BuildBindingSet(bindingSet);
        if (roomData != null && roomInstance != null)
            CharacterSpawnRuntimeUtility.SpawnCharacters(roomData._characterSpawns, roomData._roomId, roomInstance.transform, bindingSet);

        return bindingSet;
    }

    public SequenceBindingSet BuildPlaybackRoomSequenceBindings(SequenceAsset sequenceAsset, int roomId, object roomContext = null, SequenceBindingSet baseRoomBindings = null)
    {
        SequenceBindingSet resolvedBindings = new SequenceBindingSet();
        if (baseRoomBindings != null)
            baseRoomBindings.CopyTo(resolvedBindings);
        if (_currentRoomData == null || _currentRoomInstance == null)
            return resolvedBindings;
        if (_currentRoomData._roomId != roomId)
            return resolvedBindings;
        if (baseRoomBindings == null && _currentRoomSequenceBindings != null)
            _currentRoomSequenceBindings.CopyTo(resolvedBindings);
        if (sequenceAsset == null)
            return resolvedBindings;

        RoomSequenceOwnedRuntime ownedRuntime = GetOrCreateRoomSequenceOwnedRuntime(sequenceAsset);
        if (ownedRuntime == null || ownedRuntime._bindings == null)
            return resolvedBindings;

        ownedRuntime._bindings.CopyTo(resolvedBindings);
        return resolvedBindings;
    }

    private void PreloadRoomSequenceOwnedPrefabs(RoomData roomData)
    {
        if (roomData == null || roomData._roomSequences == null || roomData._roomSequences.Length == 0)
            return;

        for (int i = 0; i < roomData._roomSequences.Length; i++)
        {
            RoomSequenceReference sequenceReference = roomData._roomSequences[i];
            SequenceAsset sequenceAsset = sequenceReference._sequenceAsset;
            if (sequenceAsset == null)
                continue;
            if (sequenceAsset._ownedPrefab == null)
                continue;
            if (sequenceAsset._ownedPrefabLoadMode != SequenceOwnedPrefabLoadMode.Preload)
                continue;

            GetOrCreateRoomSequenceOwnedRuntime(sequenceAsset);
        }
    }

    private RoomSequenceOwnedRuntime GetOrCreateRoomSequenceOwnedRuntime(SequenceAsset sequenceAsset)
    {
        if (sequenceAsset == null)
            return null;
        if (sequenceAsset._ownedPrefab == null)
            return null;
        if (_currentRoomData == null || _currentRoomInstance == null)
            return null;

        if (_currentRoomSequenceOwnedRuntimeByAsset.TryGetValue(sequenceAsset, out RoomSequenceOwnedRuntime ownedRuntime))
        {
            if (ownedRuntime != null && ownedRuntime._instance != null)
                return ownedRuntime;

            _currentRoomSequenceOwnedRuntimeByAsset.Remove(sequenceAsset);
        }

        GameObject instance = GameObject.Instantiate(sequenceAsset._ownedPrefab, _currentRoomInstance.transform);
        instance.name = sequenceAsset._ownedPrefab.name;
        instance.transform.localPosition = Vector3.zero;
        instance.transform.localRotation = Quaternion.identity;
        instance.transform.localScale = Vector3.one;

        ownedRuntime = new RoomSequenceOwnedRuntime
        {
            _sequenceAsset = sequenceAsset,
            _instance = instance,
            _bindingSource = instance.GetComponentInChildren<SequenceBindingSource>(true),
            _bindings = new SequenceBindingSet(),
        };

        ownedRuntime._bindingSource?.BuildBindingSet(ownedRuntime._bindings);
        CharacterSpawnRuntimeUtility.SpawnCharacters(sequenceAsset.CharacterSpawns, _currentRoomData._roomId, instance.transform, ownedRuntime._bindings, ownedRuntime._spawnedActorIds);
        _currentRoomSequenceOwnedRuntimeByAsset[sequenceAsset] = ownedRuntime;
        return ownedRuntime;
    }

    private void ReleaseCurrentRoomSequenceOwnedRuntime()
    {
        if (_currentRoomSequenceOwnedRuntimeByAsset.Count == 0)
            return;

        foreach (KeyValuePair<SequenceAsset, RoomSequenceOwnedRuntime> runtimePair in _currentRoomSequenceOwnedRuntimeByAsset)
        {
            RoomSequenceOwnedRuntime ownedRuntime = runtimePair.Value;
            if (ownedRuntime != null)
                CharacterSpawnRuntimeUtility.ReleaseSpawnedActors(ownedRuntime._spawnedActorIds);

            if (ownedRuntime == null || ownedRuntime._instance == null)
                continue;

            GameObject.Destroy(ownedRuntime._instance);
        }

        _currentRoomSequenceOwnedRuntimeByAsset.Clear();
    }

    private void PlayRoomSequences(RoomData roomData, SequenceBindingSet roomBindings)
    {
        if (roomData == null || roomData._roomSequences == null || roomData._roomSequences.Length == 0)
            return;

        SequencerManager sequencerManager = GameMaster.Instance?._sequencerManager;
        if (sequencerManager == null)
            return;

        for (int i = 0; i < roomData._roomSequences.Length; i++)
        {
            RoomSequenceReference sequenceReference = roomData._roomSequences[i];
            if (sequenceReference._sequenceAsset == null)
                continue;

            sequencerManager.PlayRoomSequence(
                sequenceReference._sequenceAsset,
                roomData._roomId,
                roomData,
                roomBindings: null);
        }
    }

    public void ClearCurrentRoom()
    {
        if (_currentRoomData != null)
            GameMaster.Instance?._sequencerManager?.StopRoomSequences(_currentRoomData._roomId);

        ClearAirNavRuntimeData();

        if (_currentRoomInstance != null)
        {
            GameObject.Destroy(_currentRoomInstance);
            _currentRoomInstance = null;

            _currentRoomTilemap.Clear();
        }

        ReleaseCurrentRoomSequenceOwnedRuntime();

        _currentRoomSequenceBindingSource = null;
        _currentRoomSequenceBindings = null;
    }

    public void Initialize()
    {
        _ropeAnchors = GameObject.FindGameObjectsWithTag("RopeAnchor");
        ClearAirNavRuntimeData();

        _respawnRequest = default;
        _levelTransitionRequest = default;
        _fadeContext = default;
        _worldState = WorldState.Play;
        BuildWorldStateUpdateHandlers();

    }

    public Transform GetNearestRopeAnchor(Vector3 position, float maxSearchDistance)
    {
        Transform nearestAnchor = null;
        float nearestDistanceSqr = float.MaxValue;

        foreach (var anchor in _ropeAnchors)
        {
            float distanceSqr = (anchor.transform.position - position).sqrMagnitude;
            if( distanceSqr > maxSearchDistance * maxSearchDistance)
                continue;

            if (distanceSqr < nearestDistanceSqr)
            {
                nearestDistanceSqr = distanceSqr;
                nearestAnchor = anchor.transform;
            }
        }

        return nearestAnchor;
    }

#if UNITY_EDITOR

    public int GetRoomIdEditor(Vector3 position)
    {
        for (int i = 0; i < _editorWorldRoomList.Count; i++)
        {
            var roomInfo = _editorWorldRoomList[i];
            MinMaxAABB aabb = roomInfo._roomData._bound;

            if ( aabb.Contains(position))
                return roomInfo._roomData._roomId;
        }

        return -1;
    }

    public void ShowAllRoomEditor()
    {
        foreach (var roomInfo in _editorWorldRoomList)
        {
            if (roomInfo._roomDecoInstance != null)
            {
                roomInfo._roomInstance.SetActive(true);
                roomInfo._roomDecoInstance.SetActive(false);
            }
        }
    }

    public void HideAllRoomEditor()
    {
        foreach (var roomInfo in _editorWorldRoomList)
        {
            if (roomInfo._roomInstance != null)
                roomInfo._roomInstance.SetActive(false);
        }
    }

    private void DestroyAllRoomEditor()
    {
        foreach (var roomInfo in _editorWorldRoomList)
        {
            if (roomInfo._roomInstance != null)
                GameObject.Destroy(roomInfo._roomInstance);
        }

        _editorWorldRoomList.Clear();
    }

    private void CreateRoomInstanceAllEditor(WorldMapData worldMapData)
    {
        DestroyAllRoomEditor();

        foreach (var roomData in worldMapData._rooms)
        {
            EnsureAirNavRuntimeDataBuilt(roomData, true);

            GameObject roomInstance = GameObject.Instantiate(roomData._roomPrefab);
            roomInstance.name = roomData._roomName;
            roomInstance.transform.position = roomData.GetRoomPosition();

            EditorWorldRoomInfo roomInfo = new EditorWorldRoomInfo();
            roomInfo._roomData = roomData;
            roomInfo._roomInstance = roomInstance;
            roomInfo._roomDecoInstance = roomInstance.transform.Find("Deco")?.gameObject;
            roomInfo._roomDecoInstance.SetActive(false);

            _editorWorldRoomList.Add(roomInfo);
        }
    }
#endif

    public Transform GetNearestRopeAnchor(Vector3 position, Vector2 facingDirection, float maxSearchDistance, float forwardDotThreshold = 0f)
    {
        if (_ropeAnchors == null || _ropeAnchors.Length == 0)
            return null;

        float maxDistSqr = maxSearchDistance * maxSearchDistance;

        Transform nearestAny = null;
        float nearestAnyDistSqr = float.MaxValue;

        Transform nearestForward = null;
        float nearestForwardDistSqr = float.MaxValue;

        Vector2 facing = facingDirection.sqrMagnitude > 0.0001f ? facingDirection.normalized : Vector2.right;
        Vector2 origin2 = new Vector2(position.x, position.y);

        foreach (var anchor in _ropeAnchors)
        {
            if (anchor == null)
                continue;

            Vector3 anchorPos3 = anchor.transform.position;
            Vector2 anchorPos2 = new Vector2(anchorPos3.x, anchorPos3.y);
            Vector2 to = anchorPos2 - origin2;
            float distSqr = to.sqrMagnitude;

            if (distSqr > maxDistSqr)
                continue;

            if (distSqr < nearestAnyDistSqr)
            {
                nearestAnyDistSqr = distSqr;
                nearestAny = anchor.transform;
            }

            if (distSqr > 0.000001f)
            {
                float dot = Vector2.Dot(facing, to.normalized);
                if (dot > forwardDotThreshold && distSqr < nearestForwardDistSqr)
                {
                    nearestForwardDistSqr = distSqr;
                    nearestForward = anchor.transform;
                }
            }
        }

        return nearestForward != null ? nearestForward : nearestAny;
    }
}
