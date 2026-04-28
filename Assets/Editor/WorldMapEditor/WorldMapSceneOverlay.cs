using UnityEditor;
using UnityEditor.EditorTools;
using UnityEditor.Overlays;
using UnityEngine;
using UnityEngine.UIElements;
using GameFramework;
using UnityEditor.UIElements;

namespace GameFramework.EditorTools
{
    [Overlay(typeof(SceneView), "World Map Tool")]
    public class WorldMapSceneOverlay : Overlay
    {
        private VisualElement _root;
        private ObjectField _worldMapDataField;
        private Label _statusLabel;
        private Label _selectionLabel;

        public override VisualElement CreatePanelContent()
        {
            _root = new VisualElement();
            _root.style.paddingLeft = 8;
            _root.style.paddingRight = 8;
            _root.style.paddingTop = 6;
            _root.style.paddingBottom = 8;

            Label headerLabel = new Label("Scene Tools");
            headerLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            _root.Add(headerLabel);

            _worldMapDataField = new ObjectField("월드맵 데이터")
            {
                objectType = typeof(WorldMapData),
                allowSceneObjects = false
            };
            _worldMapDataField.RegisterValueChangedCallback(evt =>
            {
                WorldMapToolContext.CurrentData = evt.newValue as WorldMapData;
            });
            _root.Add(_worldMapDataField);

            _statusLabel = new Label();
            _statusLabel.style.marginTop = 4;
            _root.Add(_statusLabel);

            _selectionLabel = new Label();
            _selectionLabel.style.marginBottom = 6;
            _root.Add(_selectionLabel);

            VisualElement rowTools = new VisualElement();
            rowTools.style.flexDirection = FlexDirection.Row;
            rowTools.style.flexWrap = Wrap.Wrap;
            rowTools.style.marginTop = 3;

            Button createRoomToolButton = new Button(() =>
            {
                if (WorldMapToolContext.CurrentData == null)
                {
                    DebugUtill.Assert(false, "월드맵 데이터가 없는 상태에서 방 생성 도구를 사용할 수 없습니다.");
                    return;
                }
                ToolManager.SetActiveTool<WorldMapCreateRoomTool>();
                SceneView.RepaintAll();
            })
            { text = "방 생성 도구" };
            rowTools.Add(createRoomToolButton);

            Button boundToolButton = new Button(() =>
            {
                if (WorldMapToolContext.CurrentData == null)
                {
                    DebugUtill.Assert(false, "월드맵 데이터가 없는 상태에서 방 경계 도구를 사용할 수 없습니다.");
                    return;
                }
                ToolManager.SetActiveTool<WorldMapBoundsTool>();
                SceneView.RepaintAll();
            })
            { text = "방 경계 도구" };
            boundToolButton.style.marginLeft = 3;
            rowTools.Add(boundToolButton);

            Button openEditorButton = new Button(() =>
            {
                WorldMapData data = WorldMapToolContext.CurrentData;
                if (data == null)
                {
                    DebugUtill.Assert(false, "월드맵 데이터가 없는 상태에서 편집을 시작할 수 없습니다.");
                    return;
                }
                WorldMapStageContext.Open(data);
            })
            { text = "편집" };
            rowTools.Add(openEditorButton);

            Button openControlWindowButton = new Button(WorldMapEditorWindow.OpenWindow)
            {
                text = "관리 창"
            };
            openControlWindowButton.style.marginLeft = 3;
            rowTools.Add(openControlWindowButton);

            Button characterPaletteButton = new Button(CharacterSpawnPaletteWindow.OpenWindow)
            {
                text = "캐릭터 팔레트"
            };
            characterPaletteButton.style.marginLeft = 3;
            rowTools.Add(characterPaletteButton);

            Button closeEditorButton = new Button(() =>
            {
                WorldMapStageContext.Close();
            })
            { text = "편집 종료" };
            closeEditorButton.style.marginLeft = 3;
            rowTools.Add(closeEditorButton);
            _root.Add(rowTools);

            _root.RegisterCallback<AttachToPanelEvent>(_ =>
            {
                WorldMapToolContext.IsOverlayVisible = true;
                WorldMapToolContext.Changed += OnContextChanged;
                WorldMapStageContext.Changed += OnStageContextChanged;

                WorldMapToolDrawer.OnAttach();
                RefreshContent();
            });

            _root.RegisterCallback<DetachFromPanelEvent>(_ =>
            {
                WorldMapToolContext.IsOverlayVisible = false;
                WorldMapToolContext.Changed -= OnContextChanged;
                WorldMapStageContext.Changed -= OnStageContextChanged;

                WorldMapToolDrawer.OnDetach();
            });

            RefreshContent();

            return _root;
        }

        private void OnStageContextChanged()
        {
            RefreshContent();
            SceneView.RepaintAll();
        }

        private void OnContextChanged()
        {
            RefreshContent();
            SceneView.RepaintAll();
        }

        private void RefreshContent()
        {
            if (_worldMapDataField == null)
                return;

            _worldMapDataField.SetValueWithoutNotify(WorldMapToolContext.CurrentData);
            bool isEditMode = WorldMapStageContext.IsActive;
            _worldMapDataField.SetEnabled(!isEditMode && !WorldMapToolContext.IsSelectionLocked);

            if (_statusLabel != null)
            {
                WorldMapData data = WorldMapToolContext.CurrentData;
                string worldName = data != null ? data._worldName : "None";
                string stageState = WorldMapStageContext.IsActive ? "Editing" : "Idle";
                _statusLabel.text = $"World: {worldName} / Stage: {stageState}";
            }

            if (_selectionLabel != null)
            {
                if (WorldMapToolContext.TryGetSelectedRoom(out RoomData room) && room != null)
                    _selectionLabel.text = $"Selected Room: {room._roomName} ({room._roomId})";
                else
                    _selectionLabel.text = "Selected Room: None";
            }
        }
    }
}
