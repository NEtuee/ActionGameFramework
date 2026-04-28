using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.EditorTools;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;
using GameFramework;
using GameFramework.SequencerEditor;

namespace GameFramework.EditorTools
{
    internal sealed class WorldMapEditorWindow : EditorWindow
    {
        private const string kNavTestNoneOption = "(선택 안 함)";

        private VisualElement _mainContent;
        private VisualElement _dataRequiredContent;
        private VisualElement _roomSettingsContent;

        private ObjectField _worldMapDataField;
        private TextField _worldMapNameField;

        private Toggle _showGroundNavBakeToggle;
        private Toggle _showAirNavBakeToggle;
        private Toggle _showAllDecoToggle;
        private Toggle _showCameraBoundsToggle;
        private Toggle _validateTileBoundsToggle;
        private Toggle _showBoundsAssertToggle;
        private Toggle _cancelTileOutOfBoundsToggle;
        private FloatField _tileSizeField;
        private TextField _roomNameField;
        private Button _removeRoomButton;
        private Button _addRoomSequenceButton;
        private PopupField<string> _navTestModePopup;
        private PopupField<string> _navTestCharacterPopup;
        private VisualElement _roomSequencesContent;

        private bool _isSubscribed;

        private static readonly List<string> kNavTestModeChoices = new List<string> { "지상", "공중" };

        [MenuItem("Tools/WorldMap/Open WorldMap Control Window")]
        internal static void OpenWindow()
        {
            WorldMapEditorWindow window = GetWindow<WorldMapEditorWindow>();
            window.titleContent = new GUIContent("WorldMap Control");
            window.minSize = new Vector2(360f, 420f);
            window.Show();
        }

        private void OnEnable()
        {
            SubscribeEvents();
            RefreshAll();
        }

        private void OnDisable()
        {
            UnsubscribeEvents();
        }

        private void CreateGUI()
        {
            rootVisualElement.Clear();

            ScrollView scrollView = new ScrollView();
            scrollView.style.flexGrow = 1f;
            scrollView.style.paddingLeft = 8;
            scrollView.style.paddingRight = 8;
            scrollView.style.paddingTop = 6;
            scrollView.style.paddingBottom = 8;
            rootVisualElement.Add(scrollView);

            _mainContent = new VisualElement();
            scrollView.Add(_mainContent);

            BuildHeader();
            BuildWorldSettings();
            BuildNavDebugSettings();
            BuildNavTestSettings();
            BuildRoomSettings();

            RefreshAll();
        }

        private void BuildHeader()
        {
            VisualElement actionsRow = new VisualElement();
            actionsRow.style.flexDirection = FlexDirection.Row;
            actionsRow.style.flexWrap = Wrap.Wrap;
            actionsRow.style.marginBottom = 6;

            Button openCharacterPaletteButton = new Button(CharacterSpawnPaletteWindow.OpenWindow)
            {
                text = "캐릭터 팔레트"
            };
            actionsRow.Add(openCharacterPaletteButton);

            Button bakeNavButton = new Button(() =>
            {
                WorldMapData data = WorldMapToolContext.CurrentData;
                if (data == null)
                {
                    DebugUtill.Assert(false, "월드맵 데이터가 없는 상태에서 네비 베이크를 실행할 수 없습니다.");
                    return;
                }

                WorldMapNavBakeOptionsWindow.Open(data);
            })
            {
                text = "네비 베이크"
            };
            bakeNavButton.style.marginLeft = 4;
            actionsRow.Add(bakeNavButton);

            _mainContent.Add(actionsRow);
        }

        private void BuildWorldSettings()
        {
            _worldMapDataField = new ObjectField("월드맵 데이터")
            {
                objectType = typeof(WorldMapData),
                allowSceneObjects = false
            };
            _worldMapDataField.RegisterValueChangedCallback(evt =>
            {
                WorldMapToolContext.CurrentData = evt.newValue as WorldMapData;
            });
            _mainContent.Add(_worldMapDataField);

            _worldMapNameField = new TextField("월드맵 이름")
            {
                isDelayed = true
            };
            _worldMapNameField.RegisterValueChangedCallback(evt =>
            {
                if (_worldMapNameField == null || !_worldMapNameField.enabledSelf)
                    return;

                WorldMapData data = WorldMapToolContext.CurrentData;
                if (data == null)
                    return;

                string newName = (evt.newValue ?? string.Empty).Trim();
                if (string.IsNullOrWhiteSpace(newName))
                {
                    EditorUtility.DisplayDialog("이름 변경 실패", "월드맵 이름은 비어있을 수 없습니다.", "확인");
                    RefreshWorldMapName();
                    return;
                }

                if (data._worldName == newName)
                    return;

                Undo.RecordObject(data, "Change World Name");
                data._worldName = newName;
                EditorUtility.SetDirty(data);
                RefreshWorldMapName();
            });
            _mainContent.Add(_worldMapNameField);

            _dataRequiredContent = new VisualElement();
            _dataRequiredContent.style.marginTop = 4;
            _mainContent.Add(_dataRequiredContent);

            _tileSizeField = new FloatField("타일 크기")
            {
                isDelayed = true
            };
            _tileSizeField.RegisterValueChangedCallback(evt =>
            {
                WorldMapData data = WorldMapToolContext.CurrentData;
                if (data == null)
                {
                    DebugUtill.Assert(false, "월드맵 데이터가 없는 상태에서 타일 크기를 수정할 수 없습니다.");
                    return;
                }

                float newSize = Mathf.Max(0.0001f, evt.newValue);
                if (Mathf.Approximately(data._tileSize, newSize))
                    return;

                Undo.RecordObject(data, "Change Tile Size");
                data._tileSize = newSize;
                EditorUtility.SetDirty(data);
                WorldMapToolContext.NotifyTileSizeChanged();
            });
            _dataRequiredContent.Add(_tileSizeField);
        }

        private void BuildNavDebugSettings()
        {
            _showGroundNavBakeToggle = new Toggle("지상 네비 표시");
            _showGroundNavBakeToggle.RegisterValueChangedCallback(evt => WorldMapToolContext.ShowGroundNavBake = evt.newValue);
            _dataRequiredContent.Add(_showGroundNavBakeToggle);

            _showAirNavBakeToggle = new Toggle("공중 네비 표시");
            _showAirNavBakeToggle.RegisterValueChangedCallback(evt => WorldMapToolContext.ShowAirNavBake = evt.newValue);
            _dataRequiredContent.Add(_showAirNavBakeToggle);

            _showAllDecoToggle = new Toggle("전체 Deco 표시");
            _showAllDecoToggle.RegisterValueChangedCallback(evt => WorldMapToolContext.ShowAllDeco = evt.newValue);
            _dataRequiredContent.Add(_showAllDecoToggle);

            _showCameraBoundsToggle = new Toggle("카메라 경계 표시");
            _showCameraBoundsToggle.RegisterValueChangedCallback(evt => WorldMapToolContext.ShowCameraBounds = evt.newValue);
            _dataRequiredContent.Add(_showCameraBoundsToggle);

            Foldout boundsValidationFoldout = new Foldout { text = "경계 검증", value = false };
            boundsValidationFoldout.style.marginTop = 4;

            _validateTileBoundsToggle = new Toggle("경계 검증 활성화");
            _validateTileBoundsToggle.RegisterValueChangedCallback(evt => WorldMapToolContext.ValidateTileBounds = evt.newValue);
            boundsValidationFoldout.Add(_validateTileBoundsToggle);

            _showBoundsAssertToggle = new Toggle("Assert 표시");
            _showBoundsAssertToggle.RegisterValueChangedCallback(evt => WorldMapToolContext.ShowBoundsAssert = evt.newValue);
            boundsValidationFoldout.Add(_showBoundsAssertToggle);

            _cancelTileOutOfBoundsToggle = new Toggle("배치 취소");
            _cancelTileOutOfBoundsToggle.RegisterValueChangedCallback(evt => WorldMapToolContext.CancelTileOutOfBounds = evt.newValue);
            boundsValidationFoldout.Add(_cancelTileOutOfBoundsToggle);

            _dataRequiredContent.Add(boundsValidationFoldout);
        }

        private void BuildNavTestSettings()
        {
            Foldout navTestFoldout = new Foldout { text = "네비 테스트", value = false };
            navTestFoldout.style.marginTop = 8;

            VisualElement navTestContent = navTestFoldout.contentContainer;

            VisualElement navTestRow = new VisualElement();
            navTestRow.style.flexDirection = FlexDirection.Row;
            navTestRow.style.marginTop = 3;

            Button navTestToolButton = new Button(() =>
            {
                if (WorldMapToolContext.CurrentData == null)
                {
                    DebugUtill.Assert(false, "월드맵 데이터가 없는 상태에서 네비 테스트 도구를 사용할 수 없습니다.");
                    return;
                }

                ToolManager.SetActiveTool<WorldMapNavTestTool>();
                SceneView.RepaintAll();
            })
            {
                text = "네비 테스트 도구"
            };
            navTestRow.Add(navTestToolButton);

            Button navTestClearButton = new Button(() =>
            {
                WorldMapNavTestTool.ClearDebug();
                SceneView.RepaintAll();
            })
            {
                text = "경로 초기화"
            };
            navTestClearButton.style.marginLeft = 3;
            navTestRow.Add(navTestClearButton);

            navTestContent.Add(navTestRow);

            _navTestModePopup = new PopupField<string>("모드", kNavTestModeChoices, GetNavTestModeIndex());
            _navTestModePopup.RegisterValueChangedCallback(evt =>
            {
                WorldMapNavTestContext.Mode = GetNavTestModeFromLabel(evt.newValue);
                RefreshNavTestControls();
                WorldMapNavTestTool.ClearDebug();
                SceneView.RepaintAll();
            });
            navTestContent.Add(_navTestModePopup);

            List<string> navTestCharacterChoices = GetNavTestCharacterChoices();
            _navTestCharacterPopup = new PopupField<string>("캐릭터", navTestCharacterChoices, GetNavTestCharacterIndex(navTestCharacterChoices));
            _navTestCharacterPopup.RegisterValueChangedCallback(evt =>
            {
                WorldMapNavTestContext.SelectedCharacterName = evt.newValue == kNavTestNoneOption ? string.Empty : evt.newValue;
            });
            navTestContent.Add(_navTestCharacterPopup);

            FloatField moveSpeedField = new FloatField("이동 속도")
            {
                value = WorldMapNavTestContext.MoveSpeed
            };
            moveSpeedField.RegisterValueChangedCallback(evt =>
            {
                WorldMapNavTestContext.MoveSpeed = evt.newValue;
                SceneView.RepaintAll();
            });
            navTestContent.Add(moveSpeedField);

            FloatField maxJumpHeightField = new FloatField("점프 최대 높이")
            {
                value = WorldMapNavTestContext.MaxJumpHeight
            };
            maxJumpHeightField.RegisterValueChangedCallback(evt =>
            {
                WorldMapNavTestContext.MaxJumpHeight = evt.newValue;
                SceneView.RepaintAll();
            });
            navTestContent.Add(maxJumpHeightField);

            FloatField gravityField = new FloatField("중력")
            {
                value = WorldMapNavTestContext.Gravity
            };
            gravityField.RegisterValueChangedCallback(evt =>
            {
                WorldMapNavTestContext.Gravity = evt.newValue;
                SceneView.RepaintAll();
            });
            navTestContent.Add(gravityField);

            _dataRequiredContent.Add(navTestFoldout);
        }

        private void BuildRoomSettings()
        {
            _roomSettingsContent = new VisualElement();
            _roomSettingsContent.style.marginTop = 10;

            VisualElement roomHeaderRow = new VisualElement();
            roomHeaderRow.style.flexDirection = FlexDirection.Row;
            roomHeaderRow.style.justifyContent = Justify.SpaceBetween;
            roomHeaderRow.style.alignItems = Align.Center;

            Label roomLabel = new Label("방 설정");
            roomLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            roomHeaderRow.Add(roomLabel);

            _removeRoomButton = new Button(RemoveSelectedRoom)
            {
                text = "제거",
                tooltip = "선택된 방을 데이터에서 제거합니다. (되돌릴 수 없음)"
            };
            roomHeaderRow.Add(_removeRoomButton);

            _roomSettingsContent.Add(roomHeaderRow);

            Label irreversibleWarningLabel = new Label("주의: 방 이름 변경/방 제거는 되돌릴 수 없습니다.");
            irreversibleWarningLabel.style.marginTop = 4;
            _roomSettingsContent.Add(irreversibleWarningLabel);

            _roomNameField = new TextField("방 이름")
            {
                isDelayed = true
            };
            _roomNameField.style.marginTop = 4;
            _roomNameField.tooltip = "방 이름 변경은 되돌릴 수 없습니다.";
            _roomNameField.RegisterValueChangedCallback(evt =>
            {
                if (_roomNameField == null || !_roomNameField.enabledSelf)
                    return;

                WorldMapData data = WorldMapToolContext.CurrentData;
                if (data == null)
                {
                    DebugUtill.Assert(false, "월드맵 데이터가 없는 상태에서 방 이름을 변경할 수 없습니다.");
                    return;
                }

                if (!WorldMapToolContext.TryGetSelectedRoom(out RoomData room))
                    return;

                string newName = (evt.newValue ?? string.Empty).Trim();
                if (room._roomName == newName)
                    return;

                if (string.IsNullOrWhiteSpace(newName))
                {
                    EditorUtility.DisplayDialog("방 이름 변경 실패", "방 이름은 비어있을 수 없습니다.", "확인");
                    RefreshRoomNameField();
                    return;
                }

                if (!WorldMapRoomPrefabUtility.IsRoomNameUnique(data, newName, room))
                {
                    EditorUtility.DisplayDialog("방 이름 변경 실패", "방 이름은 중복될 수 없습니다.", "확인");
                    RefreshRoomNameField();
                    return;
                }

                if (room._roomPrefab != null)
                {
                    if (!WorldMapRoomPrefabUtility.TryRenameRoomPrefab(room._roomPrefab, newName, out string prefabErr))
                    {
                        EditorUtility.DisplayDialog("프리팹 이름 변경 실패", prefabErr, "확인");
                        RefreshRoomNameField();
                        return;
                    }
                }

                Undo.RecordObject(data, "Rename Room");
                room._roomName = newName;

                if (room._roomPrefab != null)
                {
                    string newPrefabPath = $"{WorldMapRoomPrefabUtility.RoomPrefabFolder}/{newName}.prefab";
                    GameObject reloadedPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(newPrefabPath);
                    if (reloadedPrefab != null)
                        room._roomPrefab = reloadedPrefab;
                }

                EditorUtility.SetDirty(data);
                WorldMapToolContext.NotifyChanged();
            });
            _roomSettingsContent.Add(_roomNameField);

            VisualElement roomSequenceHeaderRow = new VisualElement();
            roomSequenceHeaderRow.style.flexDirection = FlexDirection.Row;
            roomSequenceHeaderRow.style.justifyContent = Justify.SpaceBetween;
            roomSequenceHeaderRow.style.alignItems = Align.Center;
            roomSequenceHeaderRow.style.marginTop = 10;

            Label roomSequenceLabel = new Label("방 시퀀스");
            roomSequenceLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            roomSequenceHeaderRow.Add(roomSequenceLabel);

            _addRoomSequenceButton = new Button(AddRoomSequence)
            {
                text = "추가",
                tooltip = "현재 방에 Room Sequence를 추가합니다."
            };
            roomSequenceHeaderRow.Add(_addRoomSequenceButton);

            _roomSettingsContent.Add(roomSequenceHeaderRow);

            _roomSequencesContent = new VisualElement();
            _roomSequencesContent.style.marginTop = 4;
            _roomSettingsContent.Add(_roomSequencesContent);

            _dataRequiredContent.Add(_roomSettingsContent);
        }

        private void SubscribeEvents()
        {
            if (_isSubscribed)
                return;

            _isSubscribed = true;
            WorldMapToolContext.Changed += OnContextChanged;
            WorldMapStageContext.Changed += OnStageContextChanged;
        }

        private void UnsubscribeEvents()
        {
            if (!_isSubscribed)
                return;

            _isSubscribed = false;
            WorldMapToolContext.Changed -= OnContextChanged;
            WorldMapStageContext.Changed -= OnStageContextChanged;
        }

        private void OnStageContextChanged()
        {
            RefreshAll();
            SceneView.RepaintAll();
        }

        private void OnContextChanged()
        {
            RefreshAll();
            SceneView.RepaintAll();
        }

        private void RefreshAll()
        {
            RefreshWorldMapDataField();
            RefreshWorldMapName();
            RefreshDataRequiredState();
            RefreshNavBakeToggles();
            RefreshShowAllDecoToggle();
            RefreshCameraBoundsToggle();
            RefreshTileSizeField();
            RefreshNavTestCharacterPopup();
            RefreshNavTestControls();
            RefreshRoomNameField();
            RefreshRoomSettingsVisibility();
            RefreshRoomSequenceList();
        }

        private void RefreshRoomSettingsVisibility()
        {
            if (_roomSettingsContent == null)
                return;

            bool visible = WorldMapToolContext.CurrentData != null;
            visible &= WorldMapToolContext.TryGetSelectedRoom(out RoomData _);
            visible &= WorldMapStageContext.IsActive;
            _roomSettingsContent.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;

            if (_removeRoomButton != null)
                _removeRoomButton.SetEnabled(visible);
        }

        private void RefreshDataRequiredState()
        {
            if (_dataRequiredContent == null)
                return;

            _dataRequiredContent.SetEnabled(WorldMapToolContext.CurrentData != null);
        }

        private void RefreshNavBakeToggles()
        {
            _showGroundNavBakeToggle?.SetValueWithoutNotify(WorldMapToolContext.ShowGroundNavBake);
            _showAirNavBakeToggle?.SetValueWithoutNotify(WorldMapToolContext.ShowAirNavBake);
            _validateTileBoundsToggle?.SetValueWithoutNotify(WorldMapToolContext.ValidateTileBounds);
            _showBoundsAssertToggle?.SetValueWithoutNotify(WorldMapToolContext.ShowBoundsAssert);
            _cancelTileOutOfBoundsToggle?.SetValueWithoutNotify(WorldMapToolContext.CancelTileOutOfBounds);
        }

        private void RefreshShowAllDecoToggle()
        {
            _showAllDecoToggle?.SetValueWithoutNotify(WorldMapToolContext.ShowAllDeco);
        }

        private void RefreshCameraBoundsToggle()
        {
            _showCameraBoundsToggle?.SetValueWithoutNotify(WorldMapToolContext.ShowCameraBounds);
        }

        private void RefreshTileSizeField()
        {
            if (_tileSizeField == null)
                return;

            WorldMapData data = WorldMapToolContext.CurrentData;
            _tileSizeField.SetValueWithoutNotify(data != null ? data._tileSize : 1f);
        }

        private void RefreshNavTestCharacterPopup()
        {
            if (_navTestCharacterPopup == null)
                return;

            List<string> choices = GetNavTestCharacterChoices();
            _navTestCharacterPopup.choices = choices;

            int index = GetNavTestCharacterIndex(choices);
            if (choices.Count > 0)
                _navTestCharacterPopup.SetValueWithoutNotify(choices[Mathf.Clamp(index, 0, choices.Count - 1)]);
        }

        private void RefreshNavTestControls()
        {
            if (_navTestModePopup != null)
                _navTestModePopup.SetValueWithoutNotify(kNavTestModeChoices[Mathf.Clamp(GetNavTestModeIndex(), 0, kNavTestModeChoices.Count - 1)]);

            _navTestCharacterPopup?.SetEnabled(true);
        }

        private static int GetNavTestModeIndex()
        {
            return WorldMapNavTestContext.Mode == WorldMapNavTestMode.Air ? 1 : 0;
        }

        private static WorldMapNavTestMode GetNavTestModeFromLabel(string label)
        {
            return label == "공중" ? WorldMapNavTestMode.Air : WorldMapNavTestMode.Ground;
        }

        private static List<string> GetNavTestCharacterChoices()
        {
            List<string> names = new List<string> { kNavTestNoneOption };
            ActorNavigationType requiredNavigationType = WorldMapNavTestContext.RequiredNavigationType;

            string[] guids = AssetDatabase.FindAssets("t:CharacterInfoData");
            if (guids != null && guids.Length > 0)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[0]);
                CharacterInfoData data = AssetDatabase.LoadAssetAtPath<CharacterInfoData>(path);
                if (data != null && data._characterInfos != null)
                {
                    for (int i = 0; i < data._characterInfos.Length; i++)
                    {
                        CharacterInfo info = data._characterInfos[i];
                        if (info == null || string.IsNullOrWhiteSpace(info._name))
                            continue;
                        if (info._navigationType != requiredNavigationType)
                            continue;

                        names.Add(info._name);
                    }
                }
            }

            if (names.Count > 1)
                names = names.Distinct().OrderBy(name => name == kNavTestNoneOption ? 0 : 1).ThenBy(name => name).ToList();

            return names;
        }

        private static int GetNavTestCharacterIndex(IReadOnlyList<string> choices)
        {
            if (choices == null || choices.Count == 0)
                return 0;

            string stored = WorldMapNavTestContext.SelectedCharacterName;
            if (string.IsNullOrEmpty(stored))
                return 0;

            for (int i = 0; i < choices.Count; i++)
            {
                if (choices[i] == stored)
                    return i;
            }

            return 0;
        }

        private void RefreshWorldMapDataField()
        {
            if (_worldMapDataField == null)
                return;

            _worldMapDataField.SetValueWithoutNotify(WorldMapToolContext.CurrentData);
            bool isEditMode = WorldMapStageContext.IsActive;
            _worldMapDataField.SetEnabled(!isEditMode && !WorldMapToolContext.IsSelectionLocked);
        }

        private void RefreshWorldMapName()
        {
            if (_worldMapNameField == null)
                return;

            WorldMapData data = WorldMapToolContext.CurrentData;
            if (data != null)
            {
                _worldMapNameField.SetValueWithoutNotify(data._worldName ?? string.Empty);
                _worldMapNameField.SetEnabled(true);
            }
            else
            {
                _worldMapNameField.SetValueWithoutNotify(string.Empty);
                _worldMapNameField.SetEnabled(false);
            }
        }

        private void RefreshRoomNameField()
        {
            if (_roomNameField == null)
                return;

            _roomNameField.SetEnabled(false);
            _roomNameField.SetValueWithoutNotify(string.Empty);

            WorldMapData data = WorldMapToolContext.CurrentData;
            if (data == null)
                return;

            if (!WorldMapToolContext.TryGetSelectedRoom(out RoomData room))
                return;

            _roomNameField.SetEnabled(true);
            _roomNameField.SetValueWithoutNotify(room._roomName ?? string.Empty);
        }

        private void RefreshRoomSequenceList()
        {
            if (_roomSequencesContent == null)
                return;

            _roomSequencesContent.Clear();

            bool canEdit = TryGetSelectedRoomForEditing(out WorldMapData data, out RoomData room);
            if (_addRoomSequenceButton != null)
                _addRoomSequenceButton.SetEnabled(canEdit);

            if (!canEdit)
                return;

            RoomSequenceReference[] roomSequences = room._roomSequences ?? Array.Empty<RoomSequenceReference>();
            if (roomSequences.Length == 0)
            {
                Label emptyLabel = new Label("등록된 방 시퀀스가 없습니다.");
                emptyLabel.style.unityFontStyleAndWeight = FontStyle.Italic;
                _roomSequencesContent.Add(emptyLabel);
                return;
            }

            for (int i = 0; i < roomSequences.Length; i++)
            {
                int sequenceIndex = i;
                SequenceAsset sequenceAsset = roomSequences[i]._sequenceAsset;

                VisualElement itemRoot = new VisualElement();
                itemRoot.style.marginBottom = 6;
                itemRoot.style.paddingLeft = 6;
                itemRoot.style.paddingRight = 6;
                itemRoot.style.paddingTop = 6;
                itemRoot.style.paddingBottom = 6;
                itemRoot.style.backgroundColor = new Color(0f, 0f, 0f, 0.08f);
                itemRoot.style.borderTopWidth = 1;
                itemRoot.style.borderRightWidth = 1;
                itemRoot.style.borderBottomWidth = 1;
                itemRoot.style.borderLeftWidth = 1;
                itemRoot.style.borderTopColor = new Color(1f, 1f, 1f, 0.08f);
                itemRoot.style.borderRightColor = new Color(1f, 1f, 1f, 0.08f);
                itemRoot.style.borderBottomColor = new Color(1f, 1f, 1f, 0.08f);
                itemRoot.style.borderLeftColor = new Color(1f, 1f, 1f, 0.08f);

                VisualElement itemHeaderRow = new VisualElement();
                itemHeaderRow.style.flexDirection = FlexDirection.Row;
                itemHeaderRow.style.justifyContent = Justify.SpaceBetween;
                itemHeaderRow.style.alignItems = Align.Center;

                Label itemLabel = new Label($"시퀀스 {sequenceIndex + 1}");
                itemLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
                itemHeaderRow.Add(itemLabel);

                VisualElement orderButtonRow = new VisualElement();
                orderButtonRow.style.flexDirection = FlexDirection.Row;

                Button moveUpButton = new Button(() => MoveRoomSequence(sequenceIndex, sequenceIndex - 1))
                {
                    text = "위",
                    tooltip = "시퀀스를 한 칸 위로 이동합니다."
                };
                moveUpButton.SetEnabled(sequenceIndex > 0);
                orderButtonRow.Add(moveUpButton);

                Button moveDownButton = new Button(() => MoveRoomSequence(sequenceIndex, sequenceIndex + 1))
                {
                    text = "아래",
                    tooltip = "시퀀스를 한 칸 아래로 이동합니다."
                };
                moveDownButton.style.marginLeft = 3;
                moveDownButton.SetEnabled(sequenceIndex < roomSequences.Length - 1);
                orderButtonRow.Add(moveDownButton);

                Button removeSequenceButton = new Button(() => RemoveRoomSequence(sequenceIndex))
                {
                    text = "제거",
                    tooltip = "현재 방에서 이 시퀀스 참조를 제거합니다."
                };
                removeSequenceButton.style.marginLeft = 3;
                orderButtonRow.Add(removeSequenceButton);

                itemHeaderRow.Add(orderButtonRow);
                itemRoot.Add(itemHeaderRow);

                ObjectField sequenceField = new ObjectField("Sequence")
                {
                    objectType = typeof(SequenceAsset),
                    allowSceneObjects = false,
                    value = sequenceAsset
                };
                sequenceField.style.marginTop = 4;
                sequenceField.RegisterValueChangedCallback(evt => SetRoomSequence(sequenceIndex, evt.newValue as SequenceAsset));
                itemRoot.Add(sequenceField);

                if (sequenceAsset != null)
                {
                    string metadataWarning = GetRoomSequenceMetadataWarning(sequenceAsset, data, room);

                    VisualElement actionRow = new VisualElement();
                    actionRow.style.flexDirection = FlexDirection.Row;
                    actionRow.style.marginTop = 4;

                    Button openButton = new Button(() => OpenSequenceEditor(sequenceAsset))
                    {
                        text = "열기",
                        tooltip = "Sequence Editor에서 이 시퀀스를 엽니다."
                    };
                    actionRow.Add(openButton);

                    if (string.IsNullOrEmpty(metadataWarning) == false)
                    {
                        Button syncButton = new Button(() => SyncRoomSequenceMetadata(sequenceIndex))
                        {
                            text = "동기화",
                            tooltip = "시퀀스 메타데이터를 현재 월드맵/방에 맞춥니다."
                        };
                        syncButton.style.marginLeft = 3;
                        actionRow.Add(syncButton);

                        HelpBox warningBox = new HelpBox(metadataWarning, HelpBoxMessageType.Warning);
                        warningBox.style.marginTop = 4;
                        itemRoot.Add(warningBox);
                    }

                    itemRoot.Add(actionRow);
                }

                _roomSequencesContent.Add(itemRoot);
            }
        }

        private bool TryGetSelectedRoomForEditing(out WorldMapData data, out RoomData room)
        {
            data = WorldMapToolContext.CurrentData;
            room = null;

            if (data == null)
                return false;
            if (!WorldMapStageContext.IsActive)
                return false;

            return WorldMapToolContext.TryGetSelectedRoom(out room);
        }

        private void AddRoomSequence()
        {
            if (!TryGetSelectedRoomForEditing(out WorldMapData data, out RoomData room))
                return;

            RoomSequenceReference[] roomSequences = room._roomSequences ?? Array.Empty<RoomSequenceReference>();
            RoomSequenceReference[] newRoomSequences = new RoomSequenceReference[roomSequences.Length + 1];
            if (roomSequences.Length > 0)
                Array.Copy(roomSequences, newRoomSequences, roomSequences.Length);

            Undo.RecordObject(data, "Add Room Sequence");
            room._roomSequences = newRoomSequences;
            EditorUtility.SetDirty(data);
            WorldMapToolContext.NotifyChanged();
        }

        private void SetRoomSequence(int index, SequenceAsset sequenceAsset)
        {
            if (!TryGetSelectedRoomForEditing(out WorldMapData data, out RoomData room))
                return;

            RoomSequenceReference[] roomSequences = room._roomSequences;
            if (roomSequences == null || index < 0 || index >= roomSequences.Length)
                return;

            if (roomSequences[index]._sequenceAsset == sequenceAsset)
                return;

            if (sequenceAsset != null)
            {
                if (!TryValidateRoomSequenceAsset(sequenceAsset, data, room, out string errorMessage))
                {
                    EditorUtility.DisplayDialog("방 시퀀스 추가 실패", errorMessage, "확인");
                    RefreshRoomSequenceList();
                    return;
                }
            }

            if (sequenceAsset != null)
                Undo.RecordObjects(new UnityEngine.Object[] { data, sequenceAsset }, "Change Room Sequence");
            else
                Undo.RecordObject(data, "Change Room Sequence");

            roomSequences[index]._sequenceAsset = sequenceAsset;
            EditorUtility.SetDirty(data);

            if (sequenceAsset != null)
                SyncRoomSequenceAssetMetadata(sequenceAsset, data, room);

            WorldMapToolContext.NotifyChanged();
        }

        private void MoveRoomSequence(int index, int nextIndex)
        {
            if (!TryGetSelectedRoomForEditing(out WorldMapData data, out RoomData room))
                return;

            RoomSequenceReference[] roomSequences = room._roomSequences;
            if (roomSequences == null || roomSequences.Length <= 1)
                return;
            if (index < 0 || index >= roomSequences.Length)
                return;
            if (nextIndex < 0 || nextIndex >= roomSequences.Length)
                return;
            if (index == nextIndex)
                return;

            Undo.RecordObject(data, "Reorder Room Sequence");

            RoomSequenceReference temp = roomSequences[index];
            roomSequences[index] = roomSequences[nextIndex];
            roomSequences[nextIndex] = temp;

            EditorUtility.SetDirty(data);
            WorldMapToolContext.NotifyChanged();
        }

        private void RemoveRoomSequence(int index)
        {
            if (!TryGetSelectedRoomForEditing(out WorldMapData data, out RoomData room))
                return;

            RoomSequenceReference[] roomSequences = room._roomSequences;
            if (roomSequences == null || index < 0 || index >= roomSequences.Length)
                return;

            int newLength = roomSequences.Length - 1;
            RoomSequenceReference[] newRoomSequences = newLength > 0 ? new RoomSequenceReference[newLength] : Array.Empty<RoomSequenceReference>();
            if (index > 0)
                Array.Copy(roomSequences, 0, newRoomSequences, 0, index);
            if (index < newLength)
                Array.Copy(roomSequences, index + 1, newRoomSequences, index, newLength - index);

            Undo.RecordObject(data, "Remove Room Sequence");
            room._roomSequences = newRoomSequences;
            EditorUtility.SetDirty(data);
            WorldMapToolContext.NotifyChanged();
        }

        private void SyncRoomSequenceMetadata(int index)
        {
            if (!TryGetSelectedRoomForEditing(out WorldMapData data, out RoomData room))
                return;

            RoomSequenceReference[] roomSequences = room._roomSequences;
            if (roomSequences == null || index < 0 || index >= roomSequences.Length)
                return;

            SequenceAsset sequenceAsset = roomSequences[index]._sequenceAsset;
            if (sequenceAsset == null)
                return;

            Undo.RecordObject(sequenceAsset, "Sync Room Sequence Metadata");
            SyncRoomSequenceAssetMetadata(sequenceAsset, data, room);
            WorldMapToolContext.NotifyChanged();
        }

        private static void OpenSequenceEditor(SequenceAsset sequenceAsset)
        {
            if (sequenceAsset == null)
                return;

            Selection.activeObject = sequenceAsset;
            EditorGUIUtility.PingObject(sequenceAsset);
            SequenceEditorWindow.OpenWindow();
        }

        private static string GetRoomSequenceMetadataWarning(SequenceAsset sequenceAsset, WorldMapData worldMapData, RoomData room)
        {
            if (sequenceAsset == null || worldMapData == null || room == null)
                return string.Empty;

            if (sequenceAsset._sequenceType != SequenceType.Room)
                return "이 시퀀스는 Room 타입이 아닙니다. 동기화하면 Room 타입과 현재 방 정보로 맞춰집니다.";

            if (sequenceAsset._worldMapData != worldMapData || sequenceAsset._roomId != room._roomId)
                return "이 시퀀스의 월드맵 또는 Room Id가 현재 방과 다릅니다. Sequence Editor 미리보기 컨텍스트가 어긋날 수 있습니다.";

            return string.Empty;
        }

        private static bool TryValidateRoomSequenceAsset(SequenceAsset sequenceAsset, WorldMapData worldMapData, RoomData room, out string errorMessage)
        {
            errorMessage = string.Empty;

            if (sequenceAsset == null)
                return true;
            if (worldMapData == null || room == null)
            {
                errorMessage = "현재 월드맵 또는 방 정보가 없어 시퀀스를 추가할 수 없습니다.";
                return false;
            }
            if (sequenceAsset._sequenceType != SequenceType.Room)
            {
                errorMessage = "선택한 시퀀스가 Room 타입이 아닙니다.";
                return false;
            }

            bool hasAssignedRoomInfo = sequenceAsset._worldMapData != null || sequenceAsset._roomId >= 0;
            if (!hasAssignedRoomInfo)
                return true;

            if (sequenceAsset._worldMapData != worldMapData || sequenceAsset._roomId != room._roomId)
            {
                errorMessage = $"선택한 시퀀스의 방 정보가 현재 방과 일치하지 않습니다.\n현재 방: {room._roomName} ({room._roomId})";
                return false;
            }

            return true;
        }

        private static void SyncRoomSequenceAssetMetadata(SequenceAsset sequenceAsset, WorldMapData worldMapData, RoomData room)
        {
            if (sequenceAsset == null || worldMapData == null || room == null)
                return;

            sequenceAsset._sequenceType = SequenceType.Room;
            sequenceAsset._worldMapData = worldMapData;
            sequenceAsset._roomId = room._roomId;
            EditorUtility.SetDirty(sequenceAsset);
        }

        private void RemoveSelectedRoom()
        {
            WorldMapData data = WorldMapToolContext.CurrentData;
            DebugUtill.Assert(data != null, "WorldMapEditorWindow.RemoveSelectedRoom - 월드맵 데이터가 없는 상태에서 방을 제거할 수 없습니다.");
            if (data == null)
                return;

            RoomData[] rooms = data._rooms;
            if (rooms == null || rooms.Length == 0)
                return;

            int idx = Mathf.Clamp(WorldMapToolContext.SelectedRoomIndex, 0, rooms.Length - 1);
            RoomData target = rooms[idx];
            if (target == null)
                return;

            bool confirm = EditorUtility.DisplayDialog(
                "방 제거",
                $"'{target._roomName}' 방을 제거합니다.\n\n주의: 이 작업은 되돌릴 수 없습니다.",
                "제거",
                "취소");

            if (!confirm)
                return;

            WorldMapSceneEditor editor = WorldMapStageContext.CurrentStage;
            if (editor != null)
                editor.RemoveLoadedRoomInstance(target._roomId);

            Undo.RecordObject(data, "Remove Room");

            int newLen = rooms.Length - 1;
            if (newLen <= 0)
            {
                data._rooms = Array.Empty<RoomData>();
                EditorUtility.SetDirty(data);
                WorldMapToolContext.SelectedRoomIndex = 0;
                WorldMapToolContext.NotifyChanged();
            }
            else
            {
                RoomData[] newArr = new RoomData[newLen];
                if (idx > 0)
                    Array.Copy(rooms, 0, newArr, 0, idx);
                if (idx < newLen)
                    Array.Copy(rooms, idx + 1, newArr, idx, newLen - idx);

                data._rooms = newArr;
                EditorUtility.SetDirty(data);

                int nextIdx = Mathf.Clamp(idx, 0, newArr.Length - 1);
                WorldMapToolContext.SelectedRoomIndex = nextIdx;
                WorldMapToolContext.NotifyChanged();
            }

            string prefabAssetPath = null;
            if (target._roomPrefab != null)
                prefabAssetPath = AssetDatabase.GetAssetPath(target._roomPrefab);

            if (string.IsNullOrEmpty(prefabAssetPath) == false && prefabAssetPath.StartsWith("Assets/", StringComparison.Ordinal))
            {
                bool deleted = AssetDatabase.DeleteAsset(prefabAssetPath);
                if (!deleted)
                {
                    EditorUtility.DisplayDialog(
                        "RoomPrefab 삭제 실패",
                        $"RoomPrefab 에셋을 삭제하지 못했습니다.\n경로: {prefabAssetPath}",
                        "확인");
                }

                AssetDatabase.Refresh();
            }
        }
    }
}