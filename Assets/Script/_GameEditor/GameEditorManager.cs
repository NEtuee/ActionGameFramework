using System;
using System.Collections.Generic;
using System.Threading;
using GameFramework;
using UnityEngine;
using UnityEngine.UI;
using Unity.Cinemachine;
using TMPro;

public class GameEditorManager : MonoBehaviour
{
    public enum EditorMode
    {
        WorldMap,
        Play,
    }

    const string kPlayerCharacterKey = "Horan";

    public EditorMode _currentEditorMode = EditorMode.WorldMap;
    public GameObject _editorUIRoot;
    public GameObject _inGameEditorUIRoot;
    public WorldMapListView _worldMapListView;

    [Header("UI")]
    public Toggle _showCharacterDebugInfoToggle;
    public Toggle _showEnvironmentDebugInfoToggle;
    public Toggle _showInteractionDebugInfoToggle;
    public Toggle _showTargetDebugInfoToggle;
    public TextMeshProUGUI _currentSelectedActorText;

    private ActorBase _currentSelectedActor = null;

    void Awake()
    {
        if(GameMaster.Instance._currentGameMode != GameMode.Editor)
        {
            DebugUtill.Assert(false, "GameEditorManager 는 Editor 모드에서만 사용 가능합니다.");
            gameObject.SetActive(false);
        }

        InitializeEditorMode();
    }

    void Start()
    {
        GameMaster.Instance.ActiveEditorCameraControl(new Vector3(0f, 0f, -10f));

        _worldMapListView.gameObject.SetActive(true);
        _inGameEditorUIRoot.SetActive(false);
        _currentEditorMode = EditorMode.WorldMap;
    }

    void Update()
    {
        UpdateEditorMode();
    }

    private void InitializeEditorMode()
    {
        GameMaster.Instance._editorCamera = GameObject.Find("EditorWorldViewCamera")?.GetComponent<CinemachineCamera>() ?? null;
        DebugUtill.Assert(GameMaster.Instance._editorCamera != null, "Editor모드인데 EditorWorldViewCamera를 찾지 못함.");
        GameMaster.Instance._editorCamera.Priority = 10;
    }

    public void OnShowCharacterDebugInfoToggleChanged()
    {
        if(_currentSelectedActor == null)
            return;

        CharacterActorComponent characterComponent = _currentSelectedActor.GetActorComponent<CharacterActorComponent>();
        if (characterComponent != null)
            characterComponent._showDebugInfo = _showCharacterDebugInfoToggle.isOn;
    }

    public void OnShowEnvironmentDebugInfoToggleChanged()
    {
        if(_currentSelectedActor == null)
            return;

        EnvironmentActorComponent environmentComponent = _currentSelectedActor.GetActorComponent<EnvironmentActorComponent>();
        if (environmentComponent != null)
            environmentComponent._showDebugInfo = _showEnvironmentDebugInfoToggle.isOn;
    }

    public void OnShowInteractionDebugInfoToggleChanged()
    {
        if(_currentSelectedActor == null)
            return;

        InteractionActorComponent interactionComponent = _currentSelectedActor.GetActorComponent<InteractionActorComponent>();
        if (interactionComponent != null)
            interactionComponent._showDebugInfo = _showInteractionDebugInfoToggle.isOn;
    }

    public void OnShowTargetDebugInfoToggleChanged()
    {
        if(_currentSelectedActor == null)
            return;

        TargetActorComponent targetComponent = _currentSelectedActor.GetActorComponent<TargetActorComponent>();
        if (targetComponent != null)
            targetComponent._showDebugInfo = _showTargetDebugInfoToggle.isOn;
    }

    private void SyncInGameEditorUI()
    {
        if(_currentSelectedActor == null)
        {
            _showCharacterDebugInfoToggle.isOn = false;
            _showEnvironmentDebugInfoToggle.isOn = false;
            _showInteractionDebugInfoToggle.isOn = false;
            _showTargetDebugInfoToggle.isOn = false;
            _showCharacterDebugInfoToggle.interactable = false;
            _showEnvironmentDebugInfoToggle.interactable = false;
            _showInteractionDebugInfoToggle.interactable = false;
            _showTargetDebugInfoToggle.interactable = false;
            _currentSelectedActorText.text = "-";
            return;
        }

        CharacterActorComponent characterComponent = _currentSelectedActor.GetActorComponent<CharacterActorComponent>();
        if(characterComponent != null)
        {
            _currentSelectedActorText.text = characterComponent._characterInfo._name;
            _showCharacterDebugInfoToggle.isOn = characterComponent._showDebugInfo;
            _showCharacterDebugInfoToggle.interactable = true;
        }
        else
        {
            _currentSelectedActorText.text = _currentSelectedActor.name;
            _showCharacterDebugInfoToggle.interactable = false;
        }

        EnvironmentActorComponent environmentComponent = _currentSelectedActor.GetActorComponent<EnvironmentActorComponent>();
        if (environmentComponent != null)
        {
            environmentComponent._showDebugInfo = _showEnvironmentDebugInfoToggle.isOn;
            _showEnvironmentDebugInfoToggle.interactable = true;
        }
        else
        {
            _showEnvironmentDebugInfoToggle.interactable = false;
        }

        InteractionActorComponent interactionComponent = _currentSelectedActor.GetActorComponent<InteractionActorComponent>();
        if (interactionComponent != null)
        {
            _showInteractionDebugInfoToggle.isOn = interactionComponent._showDebugInfo;
            _showInteractionDebugInfoToggle.interactable = true;
        }
        else
        {
            _showInteractionDebugInfoToggle.isOn = false;
            _showInteractionDebugInfoToggle.interactable = false;
        }

        TargetActorComponent targetComponent = _currentSelectedActor.GetActorComponent<TargetActorComponent>();
        if (targetComponent != null)
        {
            _showTargetDebugInfoToggle.isOn = targetComponent._showDebugInfo;
            _showTargetDebugInfoToggle.interactable = true;
        }
        else
        {
            _showTargetDebugInfoToggle.isOn = false;
            _showTargetDebugInfoToggle.interactable = false;
        }
    }

    public void UpdateEditorMode()
    {
        switch(_currentEditorMode)
        {
            case EditorMode.WorldMap:
                {
                    if(Input.GetKeyDown(KeyCode.Escape))
                        _worldMapListView.gameObject.SetActive(!_worldMapListView.gameObject.activeSelf);

                    if(_worldMapListView.gameObject.activeSelf == false && Input.GetKeyDown(KeyCode.Mouse0))
                    {
                        Vector3 mousePosition = Camera.main.ScreenToWorldPoint(Input.mousePosition);
                        mousePosition.z = 0f;

                        int roomId = GameMaster.Instance._worldMapManager.GetRoomIdEditor(mousePosition);
                        if(roomId == -1)
                            return;

                        RoomData roomData = GameMaster.Instance._worldMapManager.ActiveRoom(roomId);
                        if(roomData == null)
                            return;

                        GameMaster.Instance._worldMapManager.HideAllRoomEditor();
                        GameMaster.Instance._cameraManager.SetCameraPosition(mousePosition);
                        GameMaster.Instance.DeactiveEditorCameraControl();

                        ActorBase actorBase = GameMaster.Instance._actorManager.CreateCharacterActor(kPlayerCharacterKey, roomId, mousePosition, ActorID.Invalid);
                        GameMaster.Instance.SetPlayerActor(actorBase);

                        _editorUIRoot.SetActive(false);
                        _currentEditorMode = EditorMode.Play;
                    }
                }
                break;
            case EditorMode.Play:
                {
                    if(Input.GetKeyDown(KeyCode.Escape))
                    {
                        GameMaster.Instance._uiManager.Clear();
                        GameMaster.Instance._actorManager.ReleaseAllActors();
                        GameMaster.Instance._worldMapManager.ClearCurrentRoom();
                        GameMaster.Instance._worldMapManager.ShowAllRoomEditor();
                        GameMaster.Instance.DeactiveStopUpdate();
                        GameMaster.Instance.ActiveEditorCameraControl(GameMaster.Instance._cameraManager.GetCameraPosition());

                        _editorUIRoot.SetActive(true);
                        _inGameEditorUIRoot.SetActive(false);
                        _currentEditorMode = EditorMode.WorldMap;
                        _currentSelectedActor = null;
                    }

                    if(Input.GetKeyDown(KeyCode.Tab))
                    {
                        if(GameMaster.Instance._isStopUpdate)
                        {
                            _inGameEditorUIRoot.SetActive(false);
                            GameMaster.Instance.DeactiveStopUpdate();
                        }
                        else
                        {
                            _inGameEditorUIRoot.SetActive(true);
                            GameMaster.Instance.ActiveStopUpdate();
                        }
                    }

                    if (GameMaster.Instance._isStopUpdate && Input.GetKeyDown(KeyCode.Mouse0))
                    {
                        TryPickActorAtMouse();
                    }
                }
                break;
        }
    }

    private void TryPickActorAtMouse()
    {
        if (Camera.main == null)
            return;

        Vector3 mousePosition = Camera.main.ScreenToWorldPoint(Input.mousePosition);
        mousePosition.z = 0f;

        const float kPickSize = 0.5f;
        List<ActorBase> candidates = GameMaster.Instance._actorManager.GetActorsInRect(mousePosition, new Vector2(kPickSize, kPickSize));
        if (candidates == null || candidates.Count == 0)
            return;

        ActorBase picked = null;
        for (int i = 0; i < candidates.Count; i++)
        {
            ActorBase actor = candidates[i];
            if (actor == null)
                continue;

            picked = actor;
            break;
        }

        if (picked == null)
            return;

        _currentSelectedActor = picked;
        SyncInGameEditorUI();
    }
}
