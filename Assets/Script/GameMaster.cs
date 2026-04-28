using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace GameFramework
{
    public enum GameMode
    {
        Editor,
        Play,
    }

    public class GameMaster : SingletonMonoBehaviour<GameMaster>
    {
        public static bool IsQuitting { get; private set; } = false;
        public GameMode _currentGameMode = GameMode.Editor;

        [Header("Actor Manager")]
        [SerializeField] public GameObject _actorPrefab;
        [SerializeField] public Material _characterMaterial;

        [Header("Camera Manager")]
        [SerializeField] public CinemachineImpulseManager.ImpulseEvent _impulseEvent;

        [Header("Data")]
        [SerializeField] public CharacterInfoData _characterInfoData;
        [SerializeField] public AllyInfoData _allyInfoData;
        [SerializeField] public SkillInfoData _skillInfoData;
        [SerializeField] public BuffInfoData _buffInfoData;
        [SerializeField] public ItemInfoData _itemInfoData;
        [SerializeField] public CraftRecipeData _craftRecipeData;
        [SerializeField] public ItemDropTableData _itemDropTableData;
        [SerializeField] public ItemSlotData _itemSlotData;
        [SerializeField] public EquipmentSlotProfileData _equipmentSlotProfileData;
        [SerializeField] public InputActionAsset _inputAction;
        [SerializeField] public CameraImpulseData _cameraImpulseData;
        [SerializeField] public PhysicsMaterialData _physicsMaterialData;
        [SerializeField] public EffectInfoData _effectInfoData;
        [SerializeField] public InteractionData _interactionData;
        [SerializeField] public GimmickPrefabData _gimmickPrefabData;


        [Header("Debug")]
        [SerializeField] public Transform _playerSpawnPosition;

        [Header("UI")]
        [SerializeField] private Image _fadeImage;
        [SerializeField] private RectTransform _hpRoot;
        [SerializeField] private Image _hpHeartPrefab;
        [SerializeField] private Image _sanityBar;
        [SerializeField] private RectTransform _skillCooltimeRoot;
        [SerializeField] private InventoryPopupView _inventoryPopupView;
        [SerializeField] private UIPopupMessageView _popupMessageView;
        [SerializeField] private UITextPresentationView _textPresentationView;

        public GlobalTimer _globalTimer { get; private set; } = null;
        public ActorManager _actorManager { get; private set; } = null;
        public CameraManager _cameraManager { get; private set; } = null;
        public AudioManager _audioManager { get; private set; } = null;
        public EffectManager _effectManager { get; private set; } = null;
        public WorldMapManager _worldMapManager { get; private set; } = null;
        public UIManager _uiManager { get; private set; } = null;
        public SequencerManager _sequencerManager { get; private set; } = null;

        public ActorBase _playerActor { get; set; } = null;


#if UNITY_EDITOR
        [Header("Editor")]
        public CinemachineCamera _editorCamera;
        public int _stopUpdateRef = 0;
        public bool _isStopUpdate = false;
#endif

        private void InitializeGameMode()
        {
#if UNITY_EDITOR

#endif
        }

        protected override void Awake()
        {
            base.Awake();
            InitializeGameMode();

            _globalTimer = new GlobalTimer();
            _actorManager = new ActorManager();
            _cameraManager = new CameraManager();
            _audioManager = new AudioManager();
            _worldMapManager = new WorldMapManager();
            _effectManager = new EffectManager();
            _uiManager = new UIManager();
            _sequencerManager = new SequencerManager();

            _actorManager.Initialize(_actorPrefab, _characterMaterial);
            _cameraManager.Initialize();
            _audioManager.Initialize(transform);
            _worldMapManager.Initialize();
            _effectManager.Initialize(_effectInfoData);
            _uiManager.Initialize(_fadeImage, _hpRoot, _hpHeartPrefab, _sanityBar, _inventoryPopupView, _popupMessageView, _skillCooltimeRoot, _textPresentationView);
            _sequencerManager.Initialize();
        }

        private void Start()
        {
            if(_playerSpawnPosition != null)
            {
                var actor = GameMaster.Instance._actorManager.CreateCharacterActor("Horan", -1, _playerSpawnPosition.position, ActorID.Invalid);
                SetPlayerActor(actor);
            }
            
        }

        private void Update()
        {
#if UNITY_EDITOR
            if (Input.GetKeyDown(KeyCode.R))
            {
                _actorManager.ReleaseAllActorsWithoutInputControl_DEV();
            }

            if (Input.GetKeyDown(KeyCode.I))
            {
                ToggleInventoryUI();
            }

            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Space))
            {
                _uiManager?.AdvanceNarrative();
            }

            if (Input.GetKeyDown(KeyCode.Escape))
            {
                _uiManager?.CancelNarrative();
            }

            if(_currentGameMode == GameMode.Editor)
            {
                EditorCameraControl();
            }
#endif

            if(_stopUpdateRef > 0)
                return;

            float deltaTime = Time.unscaledDeltaTime;
            _globalTimer.OnUpdateTimer(deltaTime);

            deltaTime = _globalTimer.ScaledDeltaTime;

            _sequencerManager.OnUpdateFrame(deltaTime, _globalTimer.UnscaledDeltaTime);
            _actorManager.OnUpdateFrame(deltaTime);
            _audioManager.OnUpdateFrame(deltaTime);
            _effectManager.OnUpdateFrame(deltaTime);
            _cameraManager.OnUpdateFrame(deltaTime);
            _uiManager.OnUpdateFrame(_globalTimer.UnscaledDeltaTime);

            _worldMapManager.UpdateRoomTransitionRequest();
        }

        private void OnApplicationQuit()
        {
            IsQuitting = true;
        }

        private void OnDestroy()
        {
            _audioManager?.ReleaseAll();
            _sequencerManager?.StopAll();
            IsQuitting = true;
        }

        public void SetPlayerActor(ActorBase actor)
        {
            _playerActor = actor;
            _playerActor._controlType = ActorControlType.Input;
            
            _playerActor.GetActorComponent<InputActorComponent>().SetInputActionAsset(_inputAction);
    
            _cameraManager.SetFollowTarget(_playerActor.transform);
            _uiManager.SetUITarget(_playerActor);
        }

        public bool ToggleInventoryUI()
        {
            return _uiManager != null && _uiManager.ToggleInventory(_playerActor);
        }

#if (UNITY_EDITOR)
        public void OnDrawGizmos()
        {
            if (Application.isPlaying)
            {
                Vector3 position = Camera.current.transform.position;
                position.z = 0f;
                _actorManager?.DrawDebugGizmos(position);
                NavPathDebug.DrawGizmos(_worldMapManager?._currentRoomData);
            }
        }

        public void ActiveEditorCameraControl(Vector3 position)
        {
            if (_editorCamera == null)
                return;

            _editorCamera.transform.position = position;

            if(_editorCamera.Priority <= 0)
            {
                _stopUpdateRef++;
                _editorCamera.Priority = 10;
            }
        }

        public void DeactiveEditorCameraControl()
        {
            if(_editorCamera.Priority > 0)
            {
                _stopUpdateRef = Mathf.Max(0, _stopUpdateRef - 1);
                _editorCamera.Priority = -10;
            }
        }

        public void ActiveStopUpdate()
        {
            if(_isStopUpdate == false)
            {
                _isStopUpdate = true;
                _stopUpdateRef++;
            }
        }

        public void DeactiveStopUpdate()
        {
            if(_isStopUpdate)
            {
                _isStopUpdate = false;
                _stopUpdateRef = Mathf.Max(0, _stopUpdateRef - 1);
            }
        }

        public void SetEditorCameraSize(float size)
        {
            if (_editorCamera != null)
            {
                _editorCamera.Lens.OrthographicSize = size;
            }
        }

        private void EditorCameraControl()
        {
            if (_editorCamera == null)
                return;

            float orthoSize = _editorCamera.Lens.OrthographicSize;
            float baseOrthoSize = 10f;
            float baseMoveSpeed = 20f;
            float moveSpeed = baseMoveSpeed * (orthoSize / baseOrthoSize);
            moveSpeed = Mathf.Clamp(moveSpeed, 2f, 200f);
            float zoomSpeed = 100f;

            Vector3 moveDirection = Vector3.zero;

            if (Keyboard.current.wKey.isPressed)
                moveDirection += Vector3.up;
            if (Keyboard.current.sKey.isPressed)
                moveDirection += Vector3.down;
            if (Keyboard.current.aKey.isPressed)
                moveDirection += Vector3.left;
            if (Keyboard.current.dKey.isPressed)
                moveDirection += Vector3.right;

            _editorCamera.transform.position += moveDirection.normalized * moveSpeed * Time.deltaTime;

            float scrollValue = Mouse.current.scroll.y.ReadValue();
            if (scrollValue != 0f)
            {
                _editorCamera.Lens.OrthographicSize -= scrollValue * zoomSpeed * Time.deltaTime;
                _editorCamera.Lens.OrthographicSize = Mathf.Clamp(_editorCamera.Lens.OrthographicSize, 5f, 100f);
            }
        }
#endif
    }
}