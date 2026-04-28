using System;
#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;
using UnityEngine.Scripting.APIUpdating;

namespace GameFramework
{
	[MovedFrom(true, sourceNamespace: "GameFramework", sourceClassName: "DialogueSessionState")]
	public enum NarrativeSessionState
	{
		Idle,
		Opening,
		PresentingLine,
		WaitingForAdvance,
		WaitingForExternal,
		Closing,
	}

	[MovedFrom(true, sourceNamespace: "GameFramework", sourceClassName: "DialogueNodeType")]
	public enum NarrativeNodeType
	{
		Line,
		PlaySequence,
		ExecuteGameEvent,
		End,
	}

	[Serializable]
	public enum NarrativeOwnerType
	{
		None,
		Room,
		Sequence,
	}

	[Serializable]
	public sealed class NarrativeSequenceBindingDefinition
	{
		[KeySelector(KeySelectorIds.NarrativeBinding)]
		public string _ownerSpawnId = string.Empty;
		public string _targetBindingId = string.Empty;
		public string _targetBindingKey = string.Empty;
	}

	[Serializable]
	[MovedFrom(true, sourceNamespace: "GameFramework", sourceClassName: "DialogueSequenceData")]
	public sealed class NarrativeSequenceData
	{
		[NonSerialized]
		private SequenceAsset _runtimeSequenceAsset = null;

		public string _name = "New Sequence";
		public SequenceType _sequenceType = SequenceType.Narrative;
		public WorldMapData _worldMapData = null;
		public int _roomId = -1;
		[Min(0.1f)]
		public float _length = 5f;
		public bool _loop = false;
		public GameObject _ownedPrefab = null;
		public SequenceOwnedPrefabLoadMode _ownedPrefabLoadMode = SequenceOwnedPrefabLoadMode.OnDemand;
		public CharacterSpawnEntry[] _characterSpawns = Array.Empty<CharacterSpawnEntry>();
		[SerializeReference]
		private SequenceTrackBase[] _tracks = null;

		public SequenceTrackBase[] Tracks => _tracks;

		public void InvalidateRuntimeSequenceAsset()
		{
			_runtimeSequenceAsset = null;
		}

		public void EnsureNarrativeSequenceType()
		{
			if (_sequenceType == SequenceType.Narrative && _worldMapData == null && _roomId == -1)
				return;

			_sequenceType = SequenceType.Narrative;
			_worldMapData = null;
			_roomId = -1;
		}

		public SequenceAsset GetRuntimeSequenceAsset()
		{
			EnsureNarrativeSequenceType();

			if (_runtimeSequenceAsset != null)
				return _runtimeSequenceAsset;

			_runtimeSequenceAsset = ScriptableObject.CreateInstance<SequenceAsset>();
			_runtimeSequenceAsset.hideFlags = HideFlags.DontSave;
			_runtimeSequenceAsset.AssignRuntimeData(
				_name,
				_sequenceType,
				_worldMapData,
				_roomId,
				_length,
				_loop,
				_ownedPrefab,
				_ownedPrefabLoadMode,
				_characterSpawns ?? Array.Empty<CharacterSpawnEntry>(),
				_tracks ?? Array.Empty<SequenceTrackBase>());
			return _runtimeSequenceAsset;
		}

		#if UNITY_EDITOR
		public SequenceAsset CreateEditorSequenceAsset()
		{
			EnsureNarrativeSequenceType();

			SequenceAsset sequenceAsset = ScriptableObject.CreateInstance<SequenceAsset>();
			sequenceAsset.hideFlags = HideFlags.HideInHierarchy | HideFlags.DontSaveInEditor | HideFlags.DontUnloadUnusedAsset;
			EditorUtility.CopySerializedManagedFieldsOnly(this, sequenceAsset);
			sequenceAsset._sequenceType = SequenceType.Narrative;
			sequenceAsset._worldMapData = null;
			sequenceAsset._roomId = -1;
			EditorUtility.ClearDirty(sequenceAsset);
			return sequenceAsset;
		}

		public void ApplyFromSequenceAsset(SequenceAsset sequenceAsset)
		{
			if (sequenceAsset == null)
				return;

			EditorUtility.CopySerializedManagedFieldsOnly(sequenceAsset, this);
			EnsureNarrativeSequenceType();
			InvalidateRuntimeSequenceAsset();
		}
		#endif
	}

	[Serializable]
	[MovedFrom(true, sourceNamespace: "GameFramework", sourceClassName: "DialogueNodeBase")]
	public abstract class NarrativeNodeBase
	{
		public string _nodeId = string.Empty;
		public string _nextNodeId = string.Empty;

		#if UNITY_EDITOR
		public Vector2 _graphPosition = Vector2.zero;
		#endif

		public abstract NarrativeNodeType GetNodeType();

		#if UNITY_EDITOR
		public virtual string GetDisplayName()
		{
			return GetNodeType().ToString();
		}
		#endif
	}

	[Serializable]
	[MovedFrom(true, sourceNamespace: "GameFramework", sourceClassName: "DialogueLineNode")]
	public sealed class NarrativeLineNode : NarrativeNodeBase
	{
		[KeySelector(KeySelectorIds.NarrativeBinding)]
		public string _speakerSpawnId = string.Empty;
		public string _speakerName = string.Empty;
		[TextArea]
		public string _text = string.Empty;
		public TextPresentationChannel _channel = TextPresentationChannel.Main;
		public bool _useTypewriter = true;
		[Min(0f)]
		public float _typewriterCharactersPerSecond = 30f;
		public bool _autoAdvance = false;
		[Min(0f)]
		public float _autoAdvanceDelay = 0f;

		public override NarrativeNodeType GetNodeType() => NarrativeNodeType.Line;

		#if UNITY_EDITOR
		public override string GetDisplayName()
		{
			string summaryText = string.IsNullOrWhiteSpace(_text) ? "Empty Line" : _text.Trim();
			int lineBreakIndex = summaryText.IndexOfAny(new[] { '\r', '\n' });
			if (lineBreakIndex >= 0)
				summaryText = summaryText.Substring(0, lineBreakIndex).Trim();

			if (summaryText.Length > 24)
				summaryText = summaryText.Substring(0, 24).TrimEnd() + "...";

			if (string.IsNullOrWhiteSpace(_speakerName))
				return summaryText;

			return $"{_speakerName}: {summaryText}";
		}
		#endif
	}

	[Serializable]
	[MovedFrom(true, sourceNamespace: "GameFramework", sourceClassName: "DialoguePlaySequenceNode")]
	public sealed class NarrativePlaySequenceNode : NarrativeNodeBase
	{
		public NarrativeSequenceData _sequenceData = new NarrativeSequenceData();
		[SerializeField]
		private NarrativeSequenceBindingDefinition[] _bindingDefinitions = Array.Empty<NarrativeSequenceBindingDefinition>();
		public bool _waitForCompletion = true;
		public bool _useUnscaledTime = false;
		public float _playSpeed = 1f;

		public NarrativeSequenceBindingDefinition[] BindingDefinitions => _bindingDefinitions;

		public override NarrativeNodeType GetNodeType() => NarrativeNodeType.PlaySequence;

		#if UNITY_EDITOR
		public override string GetDisplayName()
		{
			return _sequenceData == null || string.IsNullOrWhiteSpace(_sequenceData._name)
				? "Play Sequence"
				: $"Play: {_sequenceData._name}";
		}
		#endif
	}

	[Serializable]
	public sealed class NarrativeExecuteGameEventNode : NarrativeNodeBase
	{
		[KeySelector(KeySelectorIds.NarrativeBinding)]
		public string _executorSpawnId = string.Empty;
		[KeySelector(KeySelectorIds.NarrativeBinding)]
		public string _targetSpawnId = string.Empty;
		[SerializeReference]
		private GameEventDataBase _gameEventData = null;

		#if UNITY_EDITOR
		[TextArea(4, 12)]
		public string _gameEventXml = "<Event Type=\"Log\" />";
		[TextArea(2, 6)]
		public string _gameEventParseError = string.Empty;
		#endif

		public GameEventDataBase GameEventData => _gameEventData;

		public void SetGameEventData(GameEventDataBase gameEventData)
		{
			_gameEventData = gameEventData;
		}

		public override NarrativeNodeType GetNodeType() => NarrativeNodeType.ExecuteGameEvent;

		#if UNITY_EDITOR
		public override string GetDisplayName()
		{
			if (_gameEventData != null)
				return $"Event: {_gameEventData.GetEventType()}";

			return "Game Event";
		}
		#endif
	}

	[Serializable]
	[MovedFrom(true, sourceNamespace: "GameFramework", sourceClassName: "DialogueEndNode")]
	public sealed class NarrativeEndNode : NarrativeNodeBase
	{
		public override NarrativeNodeType GetNodeType() => NarrativeNodeType.End;

		#if UNITY_EDITOR
		public override string GetDisplayName()
		{
			return "End";
		}
		#endif
	}

	[MovedFrom(true, sourceNamespace: "GameFramework", sourceClassName: "DialogueAsset")]
	[CreateAssetMenu(fileName = "NarrativeAsset", menuName = "Scriptable Objects/UI/Narrative Asset")]
	public sealed class NarrativeAsset : ScriptableObject
	{
		#if UNITY_EDITOR
		private static readonly Vector2 kLegacyLayoutSpacing = new Vector2(360f, 180f);
		#endif

		public string _name = "New Narrative";
		public string _entryNodeId = string.Empty;
		public NarrativeOwnerType _ownerType = NarrativeOwnerType.None;
		public WorldMapData _ownerWorldMapData = null;
		public int _ownerRoomId = -1;
		public SequenceAsset _ownerSequenceAsset = null;
		#if UNITY_EDITOR
		public Vector2 _graphViewOffset = new Vector2(80f, 80f);
		[Min(0.25f)]
		public float _graphZoomScale = 1f;
		#endif
		[SerializeReference]
		private NarrativeNodeBase[] _nodes = null;

		public NarrativeNodeBase[] Nodes => _nodes;

		#if UNITY_EDITOR
		public void EnsureNodeData()
		{
			EnsureNodeIds();
			EnsureEntryNodeId();
			EnsureLegacyNodeLayout();
			_graphZoomScale = Mathf.Clamp(_graphZoomScale, 0.25f, 2f);
		}
		#endif

		public bool TryGetOwnerCharacterSpawns(out CharacterSpawnEntry[] characterSpawns)
		{
			characterSpawns = null;

			switch (_ownerType)
			{
				case NarrativeOwnerType.Room:
					RoomData roomData = GetOwnerRoomData();
					if (roomData == null || roomData._characterSpawns == null || roomData._characterSpawns.Length == 0)
						return false;

					EnsureSpawnIds(roomData._characterSpawns);
					characterSpawns = roomData._characterSpawns;
					return true;
				case NarrativeOwnerType.Sequence:
					if (_ownerSequenceAsset == null || _ownerSequenceAsset._characterSpawns == null || _ownerSequenceAsset._characterSpawns.Length == 0)
						return false;

					EnsureSpawnIds(_ownerSequenceAsset._characterSpawns);
					characterSpawns = _ownerSequenceAsset._characterSpawns;
					return true;
				default:
					return false;
			}
		}

		public bool TryGetOwnerCharacterSpawn(string spawnId, out CharacterSpawnEntry spawnEntry)
		{
			spawnEntry = null;
			if (string.IsNullOrWhiteSpace(spawnId))
				return false;
			if (TryGetOwnerCharacterSpawns(out CharacterSpawnEntry[] characterSpawns) == false)
				return false;

			for (int i = 0; i < characterSpawns.Length; i++)
			{
				CharacterSpawnEntry currentSpawnEntry = characterSpawns[i];
				if (currentSpawnEntry == null)
					continue;

				currentSpawnEntry.EnsureSpawnId();
				if (string.Equals(currentSpawnEntry._spawnId, spawnId, StringComparison.Ordinal) == false)
					continue;

				spawnEntry = currentSpawnEntry;
				return true;
			}

			return false;
		}

		public RoomData GetOwnerRoomData()
		{
			if (_ownerType != NarrativeOwnerType.Room || _ownerWorldMapData == null || _ownerWorldMapData._rooms == null)
				return null;

			for (int i = 0; i < _ownerWorldMapData._rooms.Length; i++)
			{
				RoomData roomData = _ownerWorldMapData._rooms[i];
				if (roomData == null)
					continue;
				if (roomData._roomId != _ownerRoomId)
					continue;

				return roomData;
			}

			return null;
		}

		#if UNITY_EDITOR
		public bool TryGetNodeIndex(string nodeId, out int nodeIndex)
		{
			nodeIndex = -1;
			if (string.IsNullOrWhiteSpace(nodeId) || _nodes == null)
				return false;

			for (int i = 0; i < _nodes.Length; i++)
			{
				NarrativeNodeBase node = _nodes[i];
				if (node == null)
					continue;
				if (string.Equals(node._nodeId, nodeId, StringComparison.Ordinal) == false)
					continue;

				nodeIndex = i;
				return true;
			}

			return false;
		}
		#endif

		public NarrativeNodeBase FindNode(string nodeId)
		{
			if (string.IsNullOrWhiteSpace(nodeId) || _nodes == null)
				return null;

			for (int i = 0; i < _nodes.Length; i++)
			{
				NarrativeNodeBase node = _nodes[i];
				if (node == null)
					continue;
				if (string.Equals(node._nodeId, nodeId, StringComparison.Ordinal))
					return node;
			}

			return null;
		}

		public NarrativeNodeBase GetNextNode(NarrativeNodeBase node)
		{
			if (node == null)
				return null;

			return FindNode(node._nextNodeId);
		}

		public NarrativeNodeBase GetEntryNode()
		{
			NarrativeNodeBase entryNode = FindNode(_entryNodeId);
			if (entryNode != null)
				return entryNode;

			if (_nodes == null || _nodes.Length == 0)
				return null;

			for (int i = 0; i < _nodes.Length; i++)
			{
				if (_nodes[i] != null)
					return _nodes[i];
			}

			return null;
		}

		#if UNITY_EDITOR

		private void EnsureNodeIds()
		{
			if (_nodes == null)
				return;

			for (int i = 0; i < _nodes.Length; i++)
			{
				NarrativeNodeBase node = _nodes[i];
				if (node == null)
					continue;

				if (string.IsNullOrWhiteSpace(node._nodeId) == false && IsDuplicateNodeId(node._nodeId, i) == false)
					continue;

				node._nodeId = CreateNodeId(node.GetNodeType());
			}
		}

		private void EnsureEntryNodeId()
		{
			if (FindNode(_entryNodeId) != null)
				return;

			NarrativeNodeBase entryNode = GetFirstValidNode();
			_entryNodeId = entryNode != null ? entryNode._nodeId : string.Empty;
		}

		private void EnsureLegacyNodeLayout()
		{
			if (_nodes == null || _nodes.Length == 0)
				return;

			for (int i = 0; i < _nodes.Length; i++)
			{
				NarrativeNodeBase node = _nodes[i];
				if (node == null)
					continue;
				if (node._graphPosition != Vector2.zero)
					return;
			}

			int validNodeIndex = 0;
			for (int i = 0; i < _nodes.Length; i++)
			{
				NarrativeNodeBase node = _nodes[i];
				if (node == null)
					continue;

				node._graphPosition = new Vector2(
					(validNodeIndex % 3) * kLegacyLayoutSpacing.x,
					(validNodeIndex / 3) * kLegacyLayoutSpacing.y);
				validNodeIndex++;
			}
		}

		private NarrativeNodeBase GetFirstValidNode()
		{
			if (_nodes == null)
				return null;

			for (int i = 0; i < _nodes.Length; i++)
			{
				if (_nodes[i] != null)
					return _nodes[i];
			}

			return null;
		}

		private bool IsDuplicateNodeId(string nodeId, int nodeIndex)
		{
			if (string.IsNullOrWhiteSpace(nodeId) || _nodes == null)
				return false;

			for (int i = 0; i < _nodes.Length; i++)
			{
				if (i == nodeIndex)
					continue;

				NarrativeNodeBase otherNode = _nodes[i];
				if (otherNode == null)
					continue;
				if (string.Equals(otherNode._nodeId, nodeId, StringComparison.Ordinal))
					return true;
			}

			return false;
		}

		private static string CreateNodeId(NarrativeNodeType nodeType)
		{
			return $"{nodeType}_{Guid.NewGuid():N}";
		}

		private static void EnsureSpawnIds(CharacterSpawnEntry[] characterSpawns)
		{
			if (characterSpawns == null)
				return;

			for (int i = 0; i < characterSpawns.Length; i++)
				characterSpawns[i]?.EnsureSpawnId();
		}

		private void OnValidate()
		{
			EnsureNodeData();
		}
#endif
	}
}