using System;
using UnityEditor;
using UnityEditor.EditorTools;
using UnityEngine;
using GameFramework.SequencerEditor;

namespace GameFramework.EditorTools
{
    internal sealed class CharacterSpawnPaletteWindow : EditorWindow
    {
        private Vector2 _scrollPosition;
        private string _searchText = string.Empty;

        [MenuItem("Tools/Character Spawn Palette")]
        internal static void OpenWindow()
        {
            CharacterSpawnPaletteWindow window = GetWindow<CharacterSpawnPaletteWindow>();
            window.titleContent = new GUIContent("Character Spawn Palette");
            window.minSize = new Vector2(280f, 320f);
            window.Show();
        }

        private void OnEnable()
        {
            CharacterSpawnPlacementContext.Changed += Repaint;
        }

        private void OnDisable()
        {
            CharacterSpawnPlacementContext.Changed -= Repaint;
        }

        private void OnGUI()
        {
            DrawTargetState();
            DrawSearchField();
            DrawCharacterList();
        }

        private void DrawTargetState()
        {
            string targetText = "편집 대상 없음";
            MessageType messageType = MessageType.Warning;

            if (SequenceStageContext.IsActive && SequenceStageContext.CurrentStage != null && SequenceStageContext.CurrentStage.SequenceAsset != null)
            {
                targetText = $"배치 대상: Sequence / {SequenceStageContext.CurrentStage.SequenceAsset.name}";
                messageType = MessageType.Info;
            }
            else if (WorldMapStageContext.IsActive && WorldMapToolContext.TryGetSelectedRoom(out RoomData room) && room != null)
            {
                targetText = $"배치 대상: Room / {room._roomName}";
                messageType = MessageType.Info;
            }

            EditorGUILayout.HelpBox(targetText, messageType);

            if (CharacterSpawnPlacementContext.HasSelection)
                EditorGUILayout.HelpBox($"선택된 캐릭터: {CharacterSpawnPlacementContext.SelectedCharacterKey}", MessageType.None);
        }

        private void DrawSearchField()
        {
            GUIStyle searchFieldStyle = GUI.skin.FindStyle("ToolbarSeachTextField") ?? EditorStyles.toolbarTextField;
            GUIStyle cancelButtonStyle = GUI.skin.FindStyle("ToolbarSeachCancelButton") ?? EditorStyles.toolbarButton;
            const float kCancelButtonWidth = 18f;

            EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
            Rect toolbarRect = EditorGUILayout.GetControlRect(false, EditorGUIUtility.singleLineHeight, GUILayout.ExpandWidth(true));
            Rect searchFieldRect = new Rect(toolbarRect.x, toolbarRect.y, Mathf.Max(0f, toolbarRect.width - kCancelButtonWidth), toolbarRect.height);
            Rect cancelButtonRect = new Rect(searchFieldRect.xMax, toolbarRect.y, kCancelButtonWidth, toolbarRect.height);

            string nextSearchText = EditorGUI.TextField(searchFieldRect, _searchText, searchFieldStyle);
            if (string.Equals(nextSearchText, _searchText, StringComparison.Ordinal) == false)
                _searchText = nextSearchText;

            if (GUI.Button(cancelButtonRect, string.Empty, cancelButtonStyle))
            {
                _searchText = string.Empty;
                GUI.FocusControl(string.Empty);
            }
            EditorGUILayout.EndHorizontal();
        }

        private void DrawCharacterList()
        {
            _scrollPosition = EditorGUILayout.BeginScrollView(_scrollPosition);

            bool hasAnyItem = false;
            var catalog = CharacterSpawnPlacementContext.Catalog;
            for (int i = 0; i < catalog.Count; i++)
            {
                CharacterSpawnCatalogItem item = catalog[i];
                if (MatchesSearch(item) == false)
                    continue;

                hasAnyItem = true;
                DrawCharacterItem(item);
            }

            if (hasAnyItem == false)
                EditorGUILayout.HelpBox("검색 결과가 없습니다.", MessageType.None);

            EditorGUILayout.EndScrollView();
        }

        private bool MatchesSearch(CharacterSpawnCatalogItem item)
        {
            if (string.IsNullOrWhiteSpace(_searchText))
                return true;

            string searchText = _searchText.Trim();
            if (item._characterKey.IndexOf(searchText, StringComparison.OrdinalIgnoreCase) >= 0)
                return true;

            string navigationName = item._characterInfo != null ? item._characterInfo._navigationType.ToString() : string.Empty;
            return navigationName.IndexOf(searchText, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private void DrawCharacterItem(CharacterSpawnCatalogItem item)
        {
            bool isSelected = string.Equals(CharacterSpawnPlacementContext.SelectedCharacterKey, item._characterKey, StringComparison.Ordinal);
            GUIStyle buttonStyle = new GUIStyle(EditorStyles.miniButton)
            {
                alignment = TextAnchor.MiddleLeft,
                fixedHeight = 0f,
                wordWrap = false,
                fontStyle = isSelected ? FontStyle.Bold : FontStyle.Normal,
            };

            Rect rowRect = EditorGUILayout.BeginHorizontal();
            string navigationText = item._characterInfo != null ? item._characterInfo._navigationType.ToString() : "Unknown";
            string label = $"{item._characterKey}    [{navigationText}]";
            if (GUILayout.Button(label, buttonStyle))
                ActivatePlacement(item._characterKey);

            EditorGUILayout.EndHorizontal();

            if (isSelected)
                EditorGUI.DrawRect(new Rect(rowRect.x, rowRect.yMax - 1f, rowRect.width, 1f), new Color(0.25f, 0.65f, 0.95f, 0.8f));
        }

        private static void ActivatePlacement(string characterKey)
        {
            CharacterSpawnPlacementContext.SelectCharacter(characterKey);
            ToolManager.SetActiveTool<CharacterSpawnPlacementTool>();
            SceneView.lastActiveSceneView?.Focus();
            SceneView.RepaintAll();
        }
    }
}