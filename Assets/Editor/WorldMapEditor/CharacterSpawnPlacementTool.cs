using UnityEditor;
using UnityEditor.EditorTools;
using UnityEngine;
using GameFramework.SequencerEditor;

namespace GameFramework.EditorTools
{
    [EditorTool("Character Spawn Placement Tool")]
    internal sealed class CharacterSpawnPlacementTool : EditorTool
    {
        public override GUIContent toolbarIcon => new GUIContent("CharSpawn", "Character Spawn Placement Tool");

        public override bool IsAvailable()
        {
            return CharacterSpawnPlacementContext.HasSelection && CharacterSpawnEditorUtility.IsPlacementStageActive();
        }

        public override void OnActivated()
        {
            Selection.activeGameObject = null;
        }

        public override void OnToolGUI(EditorWindow window)
        {
            if (window is not SceneView)
                return;

            if (IsAvailable() == false)
            {
                Tools.current = Tool.Move;
                return;
            }

            Event currentEvent = Event.current;
            if (currentEvent == null)
                return;

            if (currentEvent.type == EventType.Layout)
                HandleUtility.AddDefaultControl(GUIUtility.GetControlID(FocusType.Passive));

            if (HandleCancel(currentEvent))
                return;

            Vector3 worldPosition = GuiToWorldOnZPlane(currentEvent.mousePosition, 0f);
            worldPosition = CharacterSpawnEditorUtility.SnapWorldPosition(CharacterSpawnPlacementContext.SelectedCharacterKey, worldPosition);
            DrawPreview(worldPosition);

            if (currentEvent.alt)
                return;

            if (currentEvent.type == EventType.MouseDown && currentEvent.button == 0)
            {
                if (TryPlaceCharacter(worldPosition))
                {
                    currentEvent.Use();
                    SceneView.RepaintAll();
                }
            }
        }

        private static bool HandleCancel(Event currentEvent)
        {
            if (currentEvent.type != EventType.KeyDown || currentEvent.keyCode != KeyCode.Escape)
                return false;

            CharacterSpawnPlacementContext.ClearSelection();
            ToolManager.RestorePreviousTool();
            currentEvent.Use();
            SceneView.RepaintAll();
            return true;
        }

        private static bool TryPlaceCharacter(Vector3 worldPosition)
        {
            if (SequenceStageContext.IsActive && SequenceStageContext.CurrentStage != null)
                return SequenceStageContext.CurrentStage.TryAddCharacterSpawn(CharacterSpawnPlacementContext.SelectedCharacterKey, worldPosition);

            if (WorldMapStageContext.IsActive && WorldMapStageContext.CurrentStage != null)
                return WorldMapStageContext.CurrentStage.TryAddCharacterSpawnToSelectedRoom(CharacterSpawnPlacementContext.SelectedCharacterKey, worldPosition);

            return false;
        }

        private static void DrawPreview(Vector3 worldPosition)
        {
            float capsuleRadius = 0.35f;
            float capsuleHeight = 1.8f;
            string label = CharacterSpawnPlacementContext.SelectedCharacterKey;

            if (CharacterSpawnPlacementContext.TryFindCharacterInfo(CharacterSpawnPlacementContext.SelectedCharacterKey, out CharacterInfo characterInfo) && characterInfo != null)
            {
                capsuleRadius = Mathf.Max(0.05f, characterInfo._capsuleSize.x);
                capsuleHeight = Mathf.Max(characterInfo._capsuleSize.y, capsuleRadius * 2f);
                label = $"{label} [{characterInfo._navigationType}]";
            }

            Color outlineColor = new Color(0.2f, 0.85f, 1f, 1f);
            Color fillColor = new Color(0.2f, 0.85f, 1f, 0.12f);
            Vector3 topPosition = worldPosition + Vector3.up * capsuleHeight;
            Vector3 leftBottom = worldPosition + Vector3.left * capsuleRadius;
            Vector3 rightBottom = worldPosition + Vector3.right * capsuleRadius;
            Vector3 leftTop = topPosition + Vector3.left * capsuleRadius;
            Vector3 rightTop = topPosition + Vector3.right * capsuleRadius;

            Handles.color = fillColor;
            Handles.DrawSolidDisc(worldPosition, Vector3.forward, capsuleRadius);
            Handles.DrawSolidDisc(topPosition, Vector3.forward, capsuleRadius);
            Handles.DrawAAConvexPolygon(leftBottom, rightBottom, rightTop, leftTop);

            Handles.color = outlineColor;
            Handles.DrawWireDisc(worldPosition, Vector3.forward, capsuleRadius);
            Handles.DrawWireDisc(topPosition, Vector3.forward, capsuleRadius);
            Handles.DrawAAPolyLine(2f, leftBottom, leftTop);
            Handles.DrawAAPolyLine(2f, rightBottom, rightTop);
            Handles.Label(topPosition + Vector3.up * 0.25f, label, EditorStyles.boldLabel);
        }

        private static Vector3 GuiToWorldOnZPlane(Vector2 guiPosition, float z)
        {
            Ray ray = HandleUtility.GUIPointToWorldRay(guiPosition);
            float directionZ = ray.direction.z;
            if (Mathf.Abs(directionZ) < 0.000001f)
                return new Vector3(ray.origin.x, ray.origin.y, z);

            float distance = (z - ray.origin.z) / directionZ;
            return ray.origin + ray.direction * distance;
        }
    }
}