using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Experimental.GraphView;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace GameFramework
{
	public sealed class NarrativeEditorWindow : EditorWindow
	{
		private const float kInspectorWidth = 360f;
		private static readonly Vector2 kDefaultGraphOffset = new Vector2(80f, 80f);

		private NarrativeAsset _narrativeAsset = null;
		private NarrativeAsset _savedNarrativeSnapshot = null;
		private SerializedObject _serializedObject = null;
		private string _selectedNodeId = string.Empty;

		private ObjectField _assetField = null;
		private NarrativeGraphView _graphView = null;
		private IMGUIContainer _inspectorContainer = null;

		[MenuItem("Window/GameFramework/Narrative Editor")]
		public static void OpenWindow()
		{
			Open(null);
		}

		public static void Open(NarrativeAsset narrativeAsset)
		{
			NarrativeEditorWindow window = GetWindow<NarrativeEditorWindow>();
			window.titleContent = new GUIContent("Narrative Editor");
			window.minSize = new Vector2(1080f, 560f);
			window.Show();
			if (narrativeAsset != null)
				window.SetNarrativeAsset(narrativeAsset);
		}

		private void OnEnable()
		{
			saveChangesMessage = "NarrativeAsset has unsaved changes. Save before closing?";
			Undo.undoRedoPerformed += HandleUndoRedoPerformed;
		}

		private void OnDisable()
		{
			SaveGraphViewState();
			Undo.undoRedoPerformed -= HandleUndoRedoPerformed;
			ReleaseSavedSnapshot();
		}

		private void CreateGUI()
		{
			rootVisualElement.Clear();

			Toolbar toolbar = BuildToolbar();
			rootVisualElement.Add(toolbar);

			VisualElement contentRoot = new VisualElement();
			contentRoot.style.flexDirection = FlexDirection.Row;
			contentRoot.style.flexGrow = 1f;
			rootVisualElement.Add(contentRoot);

			_graphView = new NarrativeGraphView(this);
			_graphView.style.flexGrow = 1f;
			contentRoot.Add(_graphView);

			VisualElement inspectorRoot = new VisualElement();
			inspectorRoot.style.width = kInspectorWidth;
			inspectorRoot.style.minWidth = kInspectorWidth;
			inspectorRoot.style.borderLeftWidth = 1f;
			inspectorRoot.style.borderLeftColor = new Color(0f, 0f, 0f, 0.22f);
			inspectorRoot.style.backgroundColor = new Color(0.18f, 0.18f, 0.18f);
			contentRoot.Add(inspectorRoot);

			_inspectorContainer = new IMGUIContainer(DrawInspectorGUI);
			_inspectorContainer.style.flexGrow = 1f;
			inspectorRoot.Add(_inspectorContainer);

			if (Selection.activeObject is NarrativeAsset narrativeAsset)
				SetNarrativeAsset(narrativeAsset);
			else
				RefreshWindowState();
		}

		private void OnSelectionChange()
		{
			if (Selection.activeObject is NarrativeAsset narrativeAsset)
			{
				TrySwitchNarrativeAsset(narrativeAsset, revertFieldOnCancel: false);
				return;
			}

			Repaint();
		}

		private Toolbar BuildToolbar()
		{
			Toolbar toolbar = new Toolbar();

			_assetField = new ObjectField();
			_assetField.objectType = typeof(NarrativeAsset);
			_assetField.allowSceneObjects = false;
			_assetField.style.width = 260f;
			_assetField.RegisterValueChangedCallback(evt => TrySwitchNarrativeAsset(evt.newValue as NarrativeAsset, revertFieldOnCancel: true));
			toolbar.Add(_assetField);

			toolbar.Add(new ToolbarSpacer());

			toolbar.Add(CreateToolbarButton("Save", SaveNarrativeAssetIfNeeded));
			toolbar.Add(CreateToolbarButton("+ Line", () => AddNode(new NarrativeLineNode { _text = "New Line" })));
			toolbar.Add(CreateToolbarButton("+ Sequence", () => AddNode(new NarrativePlaySequenceNode())));
			toolbar.Add(CreateToolbarButton("+ Event", () => AddNode(new NarrativeExecuteGameEventNode())));
			toolbar.Add(CreateToolbarButton("+ End", () => AddNode(new NarrativeEndNode())));
			toolbar.Add(CreateToolbarButton("Reset View", ResetGraphView));
			toolbar.Add(CreateToolbarButton("Frame All", FrameAllNodes));
			toolbar.Add(CreateToolbarButton("Select Asset", () =>
			{
				if (_narrativeAsset != null)
					Selection.activeObject = _narrativeAsset;
			}));

			ToolbarSpacer flexibleSpacer = new ToolbarSpacer();
			flexibleSpacer.style.flexGrow = 1f;
			toolbar.Add(flexibleSpacer);

			Label titleLabel = new Label();
			titleLabel.name = "narrative-title";
			titleLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
			titleLabel.style.marginRight = 6f;
			toolbar.Add(titleLabel);

			return toolbar;
		}

		private static ToolbarButton CreateToolbarButton(string text, Action onClick)
		{
			ToolbarButton button = new ToolbarButton(onClick)
			{
				text = text,
			};
			return button;
		}

		private void SetNarrativeAsset(NarrativeAsset narrativeAsset)
		{
			if (_narrativeAsset == narrativeAsset && _serializedObject != null)
			{
				RefreshWindowState();
				return;
			}

			SaveGraphViewState();

			_narrativeAsset = narrativeAsset;
			_selectedNodeId = string.Empty;
			_serializedObject = _narrativeAsset != null ? new SerializedObject(_narrativeAsset) : null;

			if (_narrativeAsset != null)
			{
				_narrativeAsset.EnsureNodeData();
				_selectedNodeId = _narrativeAsset._entryNodeId;
				CaptureSavedSnapshot();
			}
			else
			{
				ReleaseSavedSnapshot();
				ClearUnsavedChanges();
			}

			RefreshWindowState();
		}

		private void TrySwitchNarrativeAsset(NarrativeAsset narrativeAsset, bool revertFieldOnCancel)
		{
			if (_narrativeAsset == narrativeAsset && _serializedObject != null)
			{
				RefreshWindowState();
				return;
			}

			if (PromptSaveBeforeAssetSwitch() == false)
			{
				if (revertFieldOnCancel && _assetField != null)
					_assetField.SetValueWithoutNotify(_narrativeAsset);
				return;
			}

			SetNarrativeAsset(narrativeAsset);
		}

		public override void SaveChanges()
		{
			SaveNarrativeAssetIfNeeded();
			base.SaveChanges();
		}

		public override void DiscardChanges()
		{
			DiscardNarrativeChanges();
			base.DiscardChanges();
		}

		private void RefreshWindowState()
		{
			if (_assetField != null && !Equals(_assetField.value, _narrativeAsset))
				_assetField.SetValueWithoutNotify(_narrativeAsset);

			if (rootVisualElement.Q<Label>("narrative-title") is Label titleLabel)
				titleLabel.text = _narrativeAsset != null ? _narrativeAsset._name : string.Empty;

			_graphView?.BindNarrative(_narrativeAsset);
			RefreshInspector();
			Repaint();
		}

		private void RefreshSerializedObject()
		{
			if (_narrativeAsset == null)
			{
				_serializedObject = null;
				return;
			}

			if (_serializedObject == null || _serializedObject.targetObject != _narrativeAsset)
				_serializedObject = new SerializedObject(_narrativeAsset);

			if (hasUnsavedChanges && EditorUtility.IsDirty(_narrativeAsset) == false)
				CaptureSavedSnapshot();

			_serializedObject.Update();
		}

		private void RefreshInspector()
		{
			_inspectorContainer?.MarkDirtyRepaint();
		}

		private void HandleEmbeddedSequenceChanged()
		{
			MarkUnsavedChanges();
			_graphView?.RefreshNodeTitles();
			RefreshInspector();
			Repaint();
		}

		private void MarkUnsavedChanges()
		{
			if (_narrativeAsset == null)
				return;

			hasUnsavedChanges = true;
		}

		private bool PromptSaveBeforeAssetSwitch()
		{
			if (hasUnsavedChanges == false || _narrativeAsset == null)
				return true;

			int choice = EditorUtility.DisplayDialogComplex(
				"Unsaved Narrative Changes",
				$"{_narrativeAsset.name} has unsaved changes. Save before switching?",
				"Save",
				"Cancel",
				"Discard");

			switch (choice)
			{
				case 0:
					SaveNarrativeAssetIfNeeded();
					return true;
				case 2:
					DiscardNarrativeChanges();
					return true;
				default:
					return false;
			}
		}

		private void ClearUnsavedChanges()
		{
			hasUnsavedChanges = false;
		}

		private void SaveNarrativeAssetIfNeeded()
		{
			if (_narrativeAsset == null)
				return;

			if (NarrativeGameEventNodeEditorUtility.TryParseAllNodes(_narrativeAsset, true) == false)
				return;

			SaveGraphViewState();
			AssetDatabase.SaveAssetIfDirty(_narrativeAsset);
			CaptureSavedSnapshot();
			ClearUnsavedChanges();
		}

		private void DiscardNarrativeChanges()
		{
			if (_narrativeAsset == null || _savedNarrativeSnapshot == null)
			{
				ClearUnsavedChanges();
				return;
			}

			EditorUtility.CopySerialized(_savedNarrativeSnapshot, _narrativeAsset);
			_serializedObject = new SerializedObject(_narrativeAsset);
			_selectedNodeId = _narrativeAsset._entryNodeId;
			AssetDatabase.SaveAssetIfDirty(_narrativeAsset);
			ClearUnsavedChanges();
			RefreshWindowState();
		}

		private void CaptureSavedSnapshot()
		{
			if (_narrativeAsset == null)
			{
				ReleaseSavedSnapshot();
				return;
			}

			if (_savedNarrativeSnapshot == null)
				_savedNarrativeSnapshot = CreateInstance<NarrativeAsset>();

			_savedNarrativeSnapshot.hideFlags = HideFlags.HideAndDontSave;
			EditorUtility.CopySerialized(_narrativeAsset, _savedNarrativeSnapshot);
			ClearUnsavedChanges();
		}

		private void TryUpdateSelectedGameEventNodeParsedData(bool showDialogs)
		{
			if (_narrativeAsset == null || string.IsNullOrWhiteSpace(_selectedNodeId))
				return;

			if (_narrativeAsset.FindNode(_selectedNodeId) is NarrativeExecuteGameEventNode gameEventNode == false)
				return;

			NarrativeGameEventNodeEditorUtility.TryParseNode(gameEventNode, _narrativeAsset, showDialogs);
		}

		private void ReleaseSavedSnapshot()
		{
			if (_savedNarrativeSnapshot == null)
				return;

			DestroyImmediate(_savedNarrativeSnapshot);
			_savedNarrativeSnapshot = null;
		}

		private void DrawInspectorGUI()
		{
			using (new GUILayout.VerticalScope())
			{
				GUILayout.Space(8f);
				if (_narrativeAsset == null)
				{
					EditorGUILayout.HelpBox("Select a NarrativeAsset to begin editing.", MessageType.Info);
					return;
				}

				RefreshSerializedObject();
				ValidateSelection();

				using (EditorGUI.ChangeCheckScope changeScope = new EditorGUI.ChangeCheckScope())
				{
					if (string.IsNullOrWhiteSpace(_selectedNodeId))
						DrawNarrativeInspector();
					else
						DrawSelectedNodeInspector();

					if (changeScope.changed)
					{
						_serializedObject.ApplyModifiedProperties();
						TryUpdateSelectedGameEventNodeParsedData(false);
						EditorUtility.SetDirty(_narrativeAsset);
						MarkUnsavedChanges();
						_graphView?.RefreshGraph();
					}
				}
			}
		}

		private void DrawNarrativeInspector()
		{
			GUILayout.Label("Narrative", EditorStyles.boldLabel);
			EditorGUILayout.PropertyField(_serializedObject.FindProperty("_name"));
			DrawOwnerInspector();
			DrawEntryNodePopup();
			EditorGUILayout.HelpBox("Use the graph to edit node flow, selection, and connections.", MessageType.Info);
		}

		private void DrawOwnerInspector()
		{
			SerializedProperty ownerTypeProperty = _serializedObject.FindProperty("_ownerType");
			if (ownerTypeProperty == null)
				return;

			EditorGUILayout.Space(6f);
			GUILayout.Label("Owner", EditorStyles.boldLabel);
			EditorGUILayout.PropertyField(ownerTypeProperty);

			NarrativeOwnerType ownerType = (NarrativeOwnerType)ownerTypeProperty.enumValueIndex;
			switch (ownerType)
			{
				case NarrativeOwnerType.Room:
					DrawOwnerRoomInspector();
					break;
				case NarrativeOwnerType.Sequence:
					DrawOwnerSequenceInspector();
					break;
				default:
					EditorGUILayout.HelpBox("Set an owner to expose character spawn entries for line speakers and embedded sequence bindings.", MessageType.Info);
					break;
			}
		}

		private void DrawOwnerRoomInspector()
		{
			SerializedProperty worldMapDataProperty = _serializedObject.FindProperty("_ownerWorldMapData");
			SerializedProperty roomIdProperty = _serializedObject.FindProperty("_ownerRoomId");

			EditorGUILayout.PropertyField(worldMapDataProperty, new GUIContent("World Map"));

			WorldMapData worldMapData = worldMapDataProperty.objectReferenceValue as WorldMapData;
			EnsureValidNarrativeRoomSelection(worldMapData, roomIdProperty);
			DrawNarrativeRoomPopup(worldMapData, roomIdProperty);

			RoomData roomData = FindNarrativeRoomData(worldMapData, roomIdProperty.intValue);
			int characterCount = roomData != null && roomData._characterSpawns != null ? roomData._characterSpawns.Length : 0;
			EditorGUILayout.HelpBox($"Owner room exposes {characterCount} character spawn entries.", MessageType.None);
		}

		private void DrawOwnerSequenceInspector()
		{
			SerializedProperty ownerSequenceAssetProperty = _serializedObject.FindProperty("_ownerSequenceAsset");
			if (ownerSequenceAssetProperty == null)
				return;

			EditorGUILayout.PropertyField(ownerSequenceAssetProperty, new GUIContent("Sequence"));
			SequenceAsset ownerSequenceAsset = ownerSequenceAssetProperty.objectReferenceValue as SequenceAsset;
			int characterCount = ownerSequenceAsset != null && ownerSequenceAsset._characterSpawns != null ? ownerSequenceAsset._characterSpawns.Length : 0;
			EditorGUILayout.HelpBox($"Owner sequence exposes {characterCount} character spawn entries.", MessageType.None);
		}

		private static void EnsureValidNarrativeRoomSelection(WorldMapData worldMapData, SerializedProperty roomIdProperty)
		{
			if (roomIdProperty == null)
				return;

			RoomData roomData = FindNarrativeRoomData(worldMapData, roomIdProperty.intValue);
			if (roomData != null)
				return;

			roomData = FindFirstNarrativeRoomData(worldMapData);
			roomIdProperty.intValue = roomData != null ? roomData._roomId : -1;
		}

		private static void DrawNarrativeRoomPopup(WorldMapData worldMapData, SerializedProperty roomIdProperty)
		{
			if (roomIdProperty == null)
				return;

			if (worldMapData == null || worldMapData._rooms == null || worldMapData._rooms.Length == 0)
			{
				using (new EditorGUI.DisabledScope(true))
					EditorGUILayout.IntField("Room Id", roomIdProperty.intValue);
				return;
			}

			List<string> roomLabels = new List<string>();
			List<int> roomIds = new List<int>();
			roomLabels.Add("None");
			roomIds.Add(-1);

			for (int i = 0; i < worldMapData._rooms.Length; i++)
			{
				RoomData roomData = worldMapData._rooms[i];
				if (roomData == null)
					continue;

				roomLabels.Add($"{roomData._roomName} ({roomData._roomId})");
				roomIds.Add(roomData._roomId);
			}

			int selectedIndex = 0;
			for (int i = 0; i < roomIds.Count; i++)
			{
				if (roomIds[i] != roomIdProperty.intValue)
					continue;

				selectedIndex = i;
				break;
			}

			int nextIndex = EditorGUILayout.Popup("Room", selectedIndex, roomLabels.ToArray());
			roomIdProperty.intValue = roomIds[Mathf.Clamp(nextIndex, 0, roomIds.Count - 1)];
		}

		private static RoomData FindNarrativeRoomData(WorldMapData worldMapData, int roomId)
		{
			if (worldMapData == null || worldMapData._rooms == null)
				return null;

			for (int i = 0; i < worldMapData._rooms.Length; i++)
			{
				RoomData roomData = worldMapData._rooms[i];
				if (roomData == null)
					continue;
				if (roomData._roomId != roomId)
					continue;

				return roomData;
			}

			return null;
		}

		private static RoomData FindFirstNarrativeRoomData(WorldMapData worldMapData)
		{
			if (worldMapData == null || worldMapData._rooms == null)
				return null;

			for (int i = 0; i < worldMapData._rooms.Length; i++)
			{
				RoomData roomData = worldMapData._rooms[i];
				if (roomData == null)
					continue;

				return roomData;
			}

			return null;
		}

		private void DrawSelectedNodeInspector()
		{
			SerializedProperty nodeProperty = GetNodeProperty(_selectedNodeId, out NarrativeNodeBase node);
			if (nodeProperty == null || node == null)
			{
				_selectedNodeId = string.Empty;
				DrawNarrativeInspector();
				return;
			}

			GUILayout.Label(node.GetNodeType().ToString(), EditorStyles.boldLabel);
			EditorGUILayout.Space(4f);

			using (new GUILayout.HorizontalScope())
			{
				if (GUILayout.Button("Set As Entry"))
					SetEntryNode(node._nodeId);

				if (GUILayout.Button("Delete Node"))
				{
					DeleteNode(node._nodeId);
					GUIUtility.ExitGUI();
				}
			}

			EditorGUILayout.Space(6f);

			switch (node)
			{
				case NarrativeLineNode:
					DrawLineNodeInspector(nodeProperty);
					return;
				case NarrativePlaySequenceNode playSequenceNode:
					DrawPlaySequenceNodeInspector(nodeProperty, playSequenceNode);
					return;
				case NarrativeExecuteGameEventNode gameEventNode:
					DrawExecuteGameEventNodeInspector(nodeProperty, gameEventNode);
					return;
				case NarrativeEndNode:
					EditorGUILayout.HelpBox("This node ends the narrative.", MessageType.None);
					return;
			}
		}

		private void DrawLineNodeInspector(SerializedProperty nodeProperty)
		{
			EditorGUILayout.PropertyField(nodeProperty.FindPropertyRelative("_speakerSpawnId"), new GUIContent("Speaker"));
			EditorGUILayout.PropertyField(nodeProperty.FindPropertyRelative("_speakerName"));
			EditorGUILayout.PropertyField(nodeProperty.FindPropertyRelative("_text"));
			EditorGUILayout.PropertyField(nodeProperty.FindPropertyRelative("_channel"));
			EditorGUILayout.PropertyField(nodeProperty.FindPropertyRelative("_useTypewriter"));
			EditorGUILayout.PropertyField(nodeProperty.FindPropertyRelative("_typewriterCharactersPerSecond"));
			EditorGUILayout.PropertyField(nodeProperty.FindPropertyRelative("_autoAdvance"));
			EditorGUILayout.PropertyField(nodeProperty.FindPropertyRelative("_autoAdvanceDelay"));
		}

		private void DrawPlaySequenceNodeInspector(SerializedProperty nodeProperty, NarrativePlaySequenceNode node)
		{
			SerializedProperty sequenceDataProperty = nodeProperty.FindPropertyRelative("_sequenceData");
			if (node._sequenceData != null)
				node._sequenceData.EnsureNarrativeSequenceType();

			if (GUILayout.Button("Edit In Sequence Editor"))
				NarrativeSequenceEditorBridge.Open(_narrativeAsset, node, HandleEmbeddedSequenceChanged);

			EditorGUILayout.Space(4f);
			DrawPlaySequenceSummary(sequenceDataProperty);
			DrawNarrativeSequenceBindingInspector(node._sequenceData, nodeProperty.FindPropertyRelative("_bindingDefinitions"));
			EditorGUILayout.PropertyField(nodeProperty.FindPropertyRelative("_waitForCompletion"));
			EditorGUILayout.PropertyField(nodeProperty.FindPropertyRelative("_useUnscaledTime"));
			EditorGUILayout.PropertyField(nodeProperty.FindPropertyRelative("_playSpeed"));
		}

		private void DrawExecuteGameEventNodeInspector(SerializedProperty nodeProperty, NarrativeExecuteGameEventNode node)
		{
			EditorGUILayout.PropertyField(nodeProperty.FindPropertyRelative("_executorSpawnId"), new GUIContent("Executor"));
			EditorGUILayout.PropertyField(nodeProperty.FindPropertyRelative("_targetSpawnId"), new GUIContent("Target"));
			EditorGUILayout.Space(6f);
			EditorGUILayout.PropertyField(nodeProperty.FindPropertyRelative("_gameEventXml"), new GUIContent("Event Xml"));

			SerializedProperty parseErrorProperty = nodeProperty.FindPropertyRelative("_gameEventParseError");
			if (parseErrorProperty != null && string.IsNullOrWhiteSpace(parseErrorProperty.stringValue) == false)
				EditorGUILayout.HelpBox(parseErrorProperty.stringValue, MessageType.Error);
			else if (node.GameEventData != null)
				EditorGUILayout.HelpBox($"Parsed Event: {node.GameEventData.GetEventType()}", MessageType.None);
			else
				EditorGUILayout.HelpBox("Enter a single game event XML node and it will be parsed on save.", MessageType.Info);
		}

		private static void DrawPlaySequenceSummary(SerializedProperty sequenceDataProperty)
		{
			if (sequenceDataProperty == null)
				return;

			SerializedProperty nameProperty = sequenceDataProperty.FindPropertyRelative("_name");
			string sequenceName = nameProperty != null && string.IsNullOrWhiteSpace(nameProperty.stringValue) == false
				? nameProperty.stringValue
				: "Unnamed Sequence";

			using (new EditorGUI.DisabledScope(true))
				EditorGUILayout.TextField("Sequence", sequenceName);

			EditorGUILayout.HelpBox("Sequence data can only be edited in the Sequence Editor.", MessageType.None);
		}

		private void DrawNarrativeSequenceBindingInspector(NarrativeSequenceData sequenceData, SerializedProperty bindingDefinitionsProperty)
		{
			if (bindingDefinitionsProperty == null)
				return;

			EditorGUILayout.Space(6f);
			GUILayout.Label("Sequence Bindings", EditorStyles.boldLabel);

			SequenceAsset runtimeSequenceAsset = sequenceData != null ? sequenceData.GetRuntimeSequenceAsset() : null;
			for (int i = 0; i < bindingDefinitionsProperty.arraySize; i++)
			{
				SerializedProperty bindingDefinitionProperty = bindingDefinitionsProperty.GetArrayElementAtIndex(i);
				if (bindingDefinitionProperty == null)
					continue;

				using (new GUILayout.VerticalScope(EditorStyles.helpBox))
				{
					using (new GUILayout.HorizontalScope())
					{
						GUILayout.Label($"Binding {i + 1}", EditorStyles.boldLabel);
						GUILayout.FlexibleSpace();
						if (GUILayout.Button("Remove", GUILayout.Width(70f)))
						{
							bindingDefinitionsProperty.DeleteArrayElementAtIndex(i);
							return;
						}
					}

					EditorGUILayout.PropertyField(bindingDefinitionProperty.FindPropertyRelative("_ownerSpawnId"), new GUIContent("Source"));
					DrawNarrativeSequenceTargetBindingPopup(
						runtimeSequenceAsset,
						bindingDefinitionProperty.FindPropertyRelative("_targetBindingId"),
						bindingDefinitionProperty.FindPropertyRelative("_targetBindingKey"));
				}
			}

			if (GUILayout.Button("Add Sequence Binding"))
			{
				int nextIndex = bindingDefinitionsProperty.arraySize;
				bindingDefinitionsProperty.InsertArrayElementAtIndex(nextIndex);
				SerializedProperty newBindingProperty = bindingDefinitionsProperty.GetArrayElementAtIndex(nextIndex);
				newBindingProperty.FindPropertyRelative("_ownerSpawnId").stringValue = string.Empty;
				newBindingProperty.FindPropertyRelative("_targetBindingId").stringValue = string.Empty;
				newBindingProperty.FindPropertyRelative("_targetBindingKey").stringValue = string.Empty;
			}
		}

		private static void DrawNarrativeSequenceTargetBindingPopup(SequenceAsset sequenceAsset, SerializedProperty targetBindingIdProperty, SerializedProperty targetBindingKeyProperty)
		{
			if (targetBindingIdProperty == null || targetBindingKeyProperty == null)
				return;

			const int kPlayerOptionIndex = 0;
			List<CharacterSpawnBindingDescriptor> bindingOptions = new List<CharacterSpawnBindingDescriptor>();
			CharacterSpawnBindingUtility.CollectDescriptors(sequenceAsset, bindingOptions);
			if (bindingOptions.Count == 0 && string.Equals(targetBindingIdProperty.stringValue, SequenceBindingKeys.kPlayer, StringComparison.Ordinal) == false)
			{
				targetBindingIdProperty.stringValue = SequenceBindingKeys.kPlayer;
				targetBindingKeyProperty.stringValue = SequenceBindingKeys.kPlayer;
			}

			int selectedIndex = kPlayerOptionIndex;
			if (string.Equals(targetBindingIdProperty.stringValue, SequenceBindingKeys.kPlayer, StringComparison.Ordinal)
				|| string.Equals(targetBindingKeyProperty.stringValue, SequenceBindingKeys.kPlayer, StringComparison.Ordinal))
			{
				selectedIndex = kPlayerOptionIndex;
			}

			for (int i = 0; i < bindingOptions.Count; i++)
			{
				CharacterSpawnBindingDescriptor option = bindingOptions[i];
				if (string.Equals(targetBindingIdProperty.stringValue, option._bindingId, StringComparison.Ordinal) == false)
					continue;

				selectedIndex = i + 1;
				break;
			}

			string[] optionLabels = new string[bindingOptions.Count + 1];
			optionLabels[kPlayerOptionIndex] = "Built-in / Player";
			for (int i = 0; i < bindingOptions.Count; i++)
			{
				CharacterSpawnBindingDescriptor option = bindingOptions[i];
				string ownerLabel = option._isSequenceOwned ? "Sequence" : $"Room {option._roomId}";
				string bindingLabel = string.IsNullOrWhiteSpace(option._bindingKey) ? option._bindingId : option._bindingKey;
				optionLabels[i + 1] = $"{option._characterKey} [{bindingLabel}] ({ownerLabel})";
			}

			int nextIndex = EditorGUILayout.Popup("Target", selectedIndex, optionLabels);
			if (nextIndex == kPlayerOptionIndex)
			{
				targetBindingIdProperty.stringValue = SequenceBindingKeys.kPlayer;
				targetBindingKeyProperty.stringValue = SequenceBindingKeys.kPlayer;
				return;
			}

			CharacterSpawnBindingDescriptor selectedOption = bindingOptions[Mathf.Clamp(nextIndex - 1, 0, bindingOptions.Count - 1)];
			targetBindingIdProperty.stringValue = selectedOption._bindingId;
			targetBindingKeyProperty.stringValue = selectedOption._bindingKey;
		}

		private void DrawEntryNodePopup()
		{
			SerializedProperty entryNodeIdProperty = _serializedObject.FindProperty("_entryNodeId");
			string[] labels = BuildNodeSelectionLabels(includeNone: false, out string[] nodeIds);
			if (labels.Length == 0)
			{
				EditorGUILayout.LabelField("Entry Node", "None");
				return;
			}

			int currentIndex = FindNodeChoiceIndex(nodeIds, entryNodeIdProperty.stringValue, defaultIndex: 0);
			int nextIndex = EditorGUILayout.Popup("Entry Node", currentIndex, labels);
			entryNodeIdProperty.stringValue = nodeIds[Mathf.Clamp(nextIndex, 0, nodeIds.Length - 1)];
		}

		private void DrawNextNodePopup(SerializedProperty nodeProperty, NarrativeNodeBase node)
		{
			SerializedProperty nextNodeIdProperty = nodeProperty.FindPropertyRelative("_nextNodeId");
			string[] labels = BuildNodeSelectionLabels(includeNone: true, out string[] nodeIds, node != null ? node._nodeId : string.Empty);
			int currentIndex = FindNodeChoiceIndex(nodeIds, nextNodeIdProperty.stringValue, defaultIndex: 0);
			int nextIndex = EditorGUILayout.Popup("Next Node", currentIndex, labels);
			nextNodeIdProperty.stringValue = nodeIds[Mathf.Clamp(nextIndex, 0, nodeIds.Length - 1)];
		}

		private void HandleUndoRedoPerformed()
		{
			if (_narrativeAsset != null)
				_narrativeAsset.EnsureNodeData();

			_graphView?.RefreshGraph();
			RefreshInspector();
			Repaint();
		}

		private void ValidateSelection()
		{
			if (_narrativeAsset == null || string.IsNullOrWhiteSpace(_selectedNodeId))
				return;

			if (_narrativeAsset.FindNode(_selectedNodeId) == null)
				_selectedNodeId = string.Empty;
		}

		private void ResetGraphView()
		{
			if (_narrativeAsset == null)
				return;

			Undo.RecordObject(_narrativeAsset, "Reset Narrative View");
			_narrativeAsset._graphViewOffset = kDefaultGraphOffset;
			_narrativeAsset._graphZoomScale = 1f;
			EditorUtility.SetDirty(_narrativeAsset);
			MarkUnsavedChanges();
			_graphView?.RestoreViewState();
		}

		private void FrameAllNodes()
		{
			_graphView?.FrameAll();
		}

		private void SaveGraphViewState()
		{
			if (_narrativeAsset == null || _graphView == null)
				return;

			_graphView.SaveViewState();
		}

		private void AddNode(NarrativeNodeBase node)
		{
			if (_narrativeAsset == null || node == null)
				return;

			RefreshSerializedObject();
			SerializedProperty nodesProperty = _serializedObject.FindProperty("_nodes");
			if (nodesProperty == null)
				return;

			Undo.RecordObject(_narrativeAsset, "Add Narrative Node");
			int insertIndex = nodesProperty.arraySize;
			nodesProperty.InsertArrayElementAtIndex(insertIndex);
			SerializedProperty newNodeProperty = nodesProperty.GetArrayElementAtIndex(insertIndex);
			node._nodeId = $"{node.GetNodeType()}_{Guid.NewGuid():N}";
			node._graphPosition = GetNewNodePosition(insertIndex);
			newNodeProperty.managedReferenceValue = node;
			_serializedObject.ApplyModifiedProperties();
			_narrativeAsset.EnsureNodeData();
			EditorUtility.SetDirty(_narrativeAsset);
			MarkUnsavedChanges();
			SelectNode(node._nodeId);
			_graphView?.RefreshGraph();
		}

		private void DeleteNode(string nodeId)
		{
			if (_narrativeAsset == null || string.IsNullOrWhiteSpace(nodeId))
				return;

			RefreshSerializedObject();
			SerializedProperty nodesProperty = _serializedObject.FindProperty("_nodes");
			if (nodesProperty == null)
				return;

			int removeIndex = -1;
			for (int i = 0; i < nodesProperty.arraySize; i++)
			{
				SerializedProperty nodeProperty = nodesProperty.GetArrayElementAtIndex(i);
				SerializedProperty nodeIdProperty = nodeProperty.FindPropertyRelative("_nodeId");
				if (nodeIdProperty == null || string.Equals(nodeIdProperty.stringValue, nodeId, StringComparison.Ordinal) == false)
					continue;

				removeIndex = i;
				break;
			}

			if (removeIndex < 0)
				return;

			Undo.RecordObject(_narrativeAsset, "Delete Narrative Node");
			for (int i = 0; i < nodesProperty.arraySize; i++)
			{
				if (i == removeIndex)
					continue;

				SerializedProperty nodeProperty = nodesProperty.GetArrayElementAtIndex(i);
				SerializedProperty nextNodeIdProperty = nodeProperty.FindPropertyRelative("_nextNodeId");
				if (nextNodeIdProperty == null)
					continue;

				if (string.Equals(nextNodeIdProperty.stringValue, nodeId, StringComparison.Ordinal))
					nextNodeIdProperty.stringValue = string.Empty;
			}

			SerializedProperty entryNodeIdProperty = _serializedObject.FindProperty("_entryNodeId");
			if (entryNodeIdProperty != null && string.Equals(entryNodeIdProperty.stringValue, nodeId, StringComparison.Ordinal))
				entryNodeIdProperty.stringValue = string.Empty;

			nodesProperty.DeleteArrayElementAtIndex(removeIndex);
			_serializedObject.ApplyModifiedProperties();
			_narrativeAsset.EnsureNodeData();
			EditorUtility.SetDirty(_narrativeAsset);
			MarkUnsavedChanges();
			SelectRoot();
			_graphView?.RefreshGraph();
		}

		private void SetEntryNode(string nodeId)
		{
			if (_narrativeAsset == null || string.IsNullOrWhiteSpace(nodeId))
				return;

			RefreshSerializedObject();
			SerializedProperty entryNodeIdProperty = _serializedObject.FindProperty("_entryNodeId");
			SerializedProperty nodesProperty = _serializedObject.FindProperty("_nodes");
			if (entryNodeIdProperty == null)
				return;

			Undo.RecordObject(_narrativeAsset, "Set Narrative Entry Node");
			entryNodeIdProperty.stringValue = nodeId;

			if (nodesProperty != null)
			{
				for (int i = 0; i < nodesProperty.arraySize; i++)
				{
					SerializedProperty nodeProperty = nodesProperty.GetArrayElementAtIndex(i);
					if (nodeProperty == null)
						continue;

					SerializedProperty currentNodeIdProperty = nodeProperty.FindPropertyRelative("_nodeId");
					SerializedProperty nextNodeIdProperty = nodeProperty.FindPropertyRelative("_nextNodeId");
					if (currentNodeIdProperty == null || nextNodeIdProperty == null)
						continue;
					if (string.Equals(currentNodeIdProperty.stringValue, nodeId, StringComparison.Ordinal))
						continue;
					if (string.Equals(nextNodeIdProperty.stringValue, nodeId, StringComparison.Ordinal) == false)
						continue;

					nextNodeIdProperty.stringValue = string.Empty;
				}
			}

			_serializedObject.ApplyModifiedProperties();
			EditorUtility.SetDirty(_narrativeAsset);
			MarkUnsavedChanges();
			_graphView?.RefreshNodeTitles();
			RefreshInspector();
		}

		private void SetNodeNext(string sourceNodeId, string targetNodeId)
		{
			if (_narrativeAsset == null || string.IsNullOrWhiteSpace(sourceNodeId))
				return;

			RefreshSerializedObject();
			SerializedProperty nodeProperty = GetNodeProperty(sourceNodeId, out _);
			if (nodeProperty == null)
				return;

			SerializedProperty nextNodeIdProperty = nodeProperty.FindPropertyRelative("_nextNodeId");
			if (nextNodeIdProperty == null)
				return;

			Undo.RecordObject(_narrativeAsset, "Set Narrative Connection");
			nextNodeIdProperty.stringValue = targetNodeId ?? string.Empty;
			_serializedObject.ApplyModifiedProperties();
			EditorUtility.SetDirty(_narrativeAsset);
			MarkUnsavedChanges();
			RefreshInspector();
		}

		private void UpdateNodePosition(string nodeId, Vector2 position)
		{
			if (_narrativeAsset == null || string.IsNullOrWhiteSpace(nodeId))
				return;

			NarrativeNodeBase node = _narrativeAsset.FindNode(nodeId);
			if (node == null)
				return;

			node._graphPosition = position;
			EditorUtility.SetDirty(_narrativeAsset);
			MarkUnsavedChanges();
			RefreshInspector();
		}

		private SerializedProperty GetNodeProperty(string nodeId, out NarrativeNodeBase node)
		{
			node = null;
			if (_serializedObject == null || string.IsNullOrWhiteSpace(nodeId))
				return null;

			SerializedProperty nodesProperty = _serializedObject.FindProperty("_nodes");
			if (nodesProperty == null)
				return null;

			for (int i = 0; i < nodesProperty.arraySize; i++)
			{
				SerializedProperty nodeProperty = nodesProperty.GetArrayElementAtIndex(i);
				SerializedProperty nodeIdProperty = nodeProperty.FindPropertyRelative("_nodeId");
				if (nodeIdProperty == null || string.Equals(nodeIdProperty.stringValue, nodeId, StringComparison.Ordinal) == false)
					continue;

				node = _narrativeAsset.FindNode(nodeId);
				return nodeProperty;
			}

			return null;
		}

		private string[] BuildNodeSelectionLabels(bool includeNone, out string[] nodeIds, string excludedNodeId = "")
		{
			List<string> labels = new List<string>();
			List<string> ids = new List<string>();

			if (includeNone)
			{
				labels.Add("None");
				ids.Add(string.Empty);
			}

			NarrativeNodeBase[] nodes = _narrativeAsset != null ? _narrativeAsset.Nodes : null;
			if (nodes != null)
			{
				for (int i = 0; i < nodes.Length; i++)
				{
					NarrativeNodeBase node = nodes[i];
					if (node == null)
						continue;
					if (string.Equals(node._nodeId, excludedNodeId, StringComparison.Ordinal))
						continue;

					labels.Add(BuildNodeLabel(node));
					ids.Add(node._nodeId);
				}
			}

			nodeIds = ids.ToArray();
			return labels.ToArray();
		}

		private static int FindNodeChoiceIndex(string[] nodeIds, string nodeId, int defaultIndex)
		{
			if (nodeIds == null || nodeIds.Length == 0)
				return -1;

			for (int i = 0; i < nodeIds.Length; i++)
			{
				if (string.Equals(nodeIds[i], nodeId, StringComparison.Ordinal))
					return i;
			}

			return Mathf.Clamp(defaultIndex, 0, nodeIds.Length - 1);
		}

		private string BuildNodeLabel(NarrativeNodeBase node)
		{
			if (node == null)
				return "Missing Node";

			string entryPrefix = string.Equals(_narrativeAsset._entryNodeId, node._nodeId, StringComparison.Ordinal) ? "[Entry] " : string.Empty;
			return entryPrefix + node.GetDisplayName();
		}

		private Vector2 GetNewNodePosition(int nodeIndex)
		{
			return new Vector2((nodeIndex % 3) * 280f, (nodeIndex / 3) * 140f);
		}

		internal void SelectNode(string nodeId)
		{
			_selectedNodeId = nodeId ?? string.Empty;
			RefreshInspector();
		}

		internal void SelectRoot()
		{
			_selectedNodeId = string.Empty;
			RefreshInspector();
		}

		private sealed class NarrativeGraphView : GraphView
		{
			private readonly NarrativeEditorWindow _window;
			private readonly Dictionary<string, NarrativeNodeView> _nodeViewsById = new Dictionary<string, NarrativeNodeView>(StringComparer.Ordinal);
			private bool _isRefreshingGraph = false;

			public NarrativeGraphView(NarrativeEditorWindow window)
			{
				_window = window;
				style.flexGrow = 1f;
				Insert(0, new GridBackground());
				SetupZoom(ContentZoomer.DefaultMinScale, ContentZoomer.DefaultMaxScale);
				this.AddManipulator(new ContentDragger());
				this.AddManipulator(new SelectionDragger());
				this.AddManipulator(new RectangleSelector());
				this.AddManipulator(new ClickSelector());
				graphViewChanged = HandleGraphViewChanged;
				viewTransformChanged = HandleViewTransformChanged;
				RegisterCallback<MouseDownEvent>(HandleBackgroundMouseDown);
				RegisterCallback<MouseUpEvent>(_ => SyncInspectorSelection());
				RegisterCallback<KeyUpEvent>(_ => SyncInspectorSelection());
			}

			public void BindNarrative(NarrativeAsset narrativeAsset)
			{
				RefreshGraph();
				RestoreViewState();
			}

			public void RefreshGraph()
			{
				_isRefreshingGraph = true;
				DeleteElements(graphElements.ToList());
				_nodeViewsById.Clear();

				NarrativeAsset narrativeAsset = _window._narrativeAsset;
				if (narrativeAsset == null || narrativeAsset.Nodes == null)
				{
					_isRefreshingGraph = false;
					return;
				}

				for (int i = 0; i < narrativeAsset.Nodes.Length; i++)
				{
					NarrativeNodeBase node = narrativeAsset.Nodes[i];
					if (node == null)
						continue;

					NarrativeNodeView nodeView = new NarrativeNodeView(_window, node);
					_nodeViewsById[node._nodeId] = nodeView;
					AddElement(nodeView);
				}

				for (int i = 0; i < narrativeAsset.Nodes.Length; i++)
				{
					NarrativeNodeBase sourceNode = narrativeAsset.Nodes[i];
					if (sourceNode == null || string.IsNullOrWhiteSpace(sourceNode._nextNodeId))
						continue;

					if (!_nodeViewsById.TryGetValue(sourceNode._nodeId, out NarrativeNodeView sourceView))
						continue;
					if (sourceView.OutputPort == null)
						continue;
					if (!_nodeViewsById.TryGetValue(sourceNode._nextNodeId, out NarrativeNodeView targetView))
						continue;

					Edge edge = sourceView.OutputPort.ConnectTo(targetView.InputPort);
					AddElement(edge);
				}

				RefreshNodeTitles();
				SelectNodeView(_window._selectedNodeId);
				_isRefreshingGraph = false;
			}

			public void RefreshNodeTitles()
			{
				foreach (KeyValuePair<string, NarrativeNodeView> nodePair in _nodeViewsById)
					nodePair.Value.RefreshTitle();
			}

			public override List<Port> GetCompatiblePorts(Port startPort, NodeAdapter nodeAdapter)
			{
				List<Port> compatiblePorts = new List<Port>();
				foreach (Port port in ports.ToList())
				{
					if (port == startPort)
						continue;
					if (port.node == startPort.node)
						continue;
					if (port.direction == startPort.direction)
						continue;
					if (port.portType != startPort.portType)
						continue;

					compatiblePorts.Add(port);
				}

				return compatiblePorts;
			}

			public void RestoreViewState()
			{
				NarrativeAsset narrativeAsset = _window._narrativeAsset;
				if (narrativeAsset == null)
					return;

				UpdateViewTransform(
					new Vector3(narrativeAsset._graphViewOffset.x, narrativeAsset._graphViewOffset.y, 0f),
					new Vector3(narrativeAsset._graphZoomScale, narrativeAsset._graphZoomScale, 1f));
			}

			public void SaveViewState()
			{
				NarrativeAsset narrativeAsset = _window._narrativeAsset;
				if (narrativeAsset == null)
					return;

#pragma warning disable CS0618
				Vector3 position = viewTransform.position;
				Vector3 scaleValue = viewTransform.scale;
#pragma warning restore CS0618

				narrativeAsset._graphViewOffset = new Vector2(position.x, position.y);
				narrativeAsset._graphZoomScale = Mathf.Clamp(scaleValue.x, 0.25f, 2f);
				EditorUtility.SetDirty(narrativeAsset);
				_window.MarkUnsavedChanges();
			}

			private void HandleViewTransformChanged(GraphView graphView)
			{
				if (graphView != this)
					return;

				SaveViewState();
			}

			private GraphViewChange HandleGraphViewChanged(GraphViewChange graphViewChange)
			{
				if (_isRefreshingGraph || _window._narrativeAsset == null)
					return graphViewChange;

				if (graphViewChange.movedElements != null)
				{
					for (int i = 0; i < graphViewChange.movedElements.Count; i++)
					{
						if (graphViewChange.movedElements[i] is NarrativeNodeView nodeView)
							_window.UpdateNodePosition(nodeView.NodeId, nodeView.GetPosition().position);
					}
				}

				if (graphViewChange.edgesToCreate != null)
				{
					for (int i = 0; i < graphViewChange.edgesToCreate.Count; i++)
					{
						Edge edge = graphViewChange.edgesToCreate[i];
						if (edge.output?.node is NarrativeNodeView sourceView && edge.input?.node is NarrativeNodeView targetView)
							_window.SetNodeNext(sourceView.NodeId, targetView.NodeId);
					}
				}

				if (graphViewChange.elementsToRemove != null)
				{
					for (int i = 0; i < graphViewChange.elementsToRemove.Count; i++)
					{
						switch (graphViewChange.elementsToRemove[i])
						{
							case Edge edge when edge.output?.node is NarrativeNodeView sourceView:
								_window.SetNodeNext(sourceView.NodeId, string.Empty);
								break;
							case NarrativeNodeView nodeView:
								EditorApplication.delayCall += () => _window.DeleteNode(nodeView.NodeId);
								break;
						}
					}
				}

				SaveViewState();
				return graphViewChange;
			}

			private void SelectNodeView(string nodeId)
			{
				ClearSelection();
				if (string.IsNullOrWhiteSpace(nodeId))
				{
					_window.SelectRoot();
					return;
				}

				if (_nodeViewsById.TryGetValue(nodeId, out NarrativeNodeView nodeView))
					AddToSelection(nodeView);

				SyncInspectorSelection();
			}

			private void SyncInspectorSelection()
			{
				for (int i = 0; i < selection.Count; i++)
				{
					if (selection[i] is NarrativeNodeView nodeView)
					{
						_window.SelectNode(nodeView.NodeId);
						return;
					}
				}

				_window.SelectRoot();
			}

			private void HandleBackgroundMouseDown(MouseDownEvent evt)
			{
				if (evt.target == this || evt.target == contentViewContainer)
					EditorApplication.delayCall += SyncInspectorSelection;
			}
		}

		private sealed class NarrativeNodeView : Node
		{
			private readonly NarrativeEditorWindow _window;
			private readonly NarrativeNodeBase _node;
			private readonly Label _summaryLabel;
			private readonly Port _inputPort;

			public string NodeId => _node._nodeId;
			public Port InputPort => HasInputPort ? _inputPort : null;
			public Port OutputPort { get; }
			private bool HasInputPort => string.Equals(_window._narrativeAsset?._entryNodeId, _node._nodeId, StringComparison.Ordinal) == false;

			public NarrativeNodeView(NarrativeEditorWindow window, NarrativeNodeBase node)
			{
				_window = window;
				_node = node;
				viewDataKey = node._nodeId;
				title = node.GetNodeType().ToString();
				SetPosition(new Rect(node._graphPosition, new Vector2(240f, 140f)));

				_inputPort = InstantiatePort(Orientation.Horizontal, Direction.Input, Port.Capacity.Multi, typeof(bool));
				_inputPort.portName = string.Empty;
				RefreshInputPort();

				if (node is NarrativeEndNode == false)
				{
					OutputPort = InstantiatePort(Orientation.Horizontal, Direction.Output, Port.Capacity.Single, typeof(bool));
					OutputPort.portName = "Next";
					outputContainer.Add(OutputPort);
				}

				_summaryLabel = new Label();
				_summaryLabel.style.whiteSpace = WhiteSpace.Normal;
				_summaryLabel.style.marginTop = 4f;
				_summaryLabel.style.marginBottom = 4f;
				extensionContainer.Add(_summaryLabel);

				RefreshTitle();
				RefreshExpandedState();
				RefreshPorts();

				RegisterCallback<MouseDownEvent>(_ => _window.SelectNode(_node._nodeId));
			}

			public void RefreshTitle()
			{
				RefreshInputPort();
				title = string.Equals(_window._narrativeAsset?._entryNodeId, _node._nodeId, StringComparison.Ordinal)
					? $"[Entry] {_node.GetNodeType()}"
					: _node.GetNodeType().ToString();
				_summaryLabel.text = _node.GetDisplayName();
			}

			private void RefreshInputPort()
			{
				if (HasInputPort)
				{
					if (_inputPort.parent != inputContainer)
						inputContainer.Add(_inputPort);
				}
				else if (_inputPort.parent == inputContainer)
				{
					_inputPort.DisconnectAll();
					inputContainer.Remove(_inputPort);
				}

				RefreshPorts();
				RefreshExpandedState();
			}
		}
	}
}