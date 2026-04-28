using System;
using System.Collections.Generic;
using UnityEngine;

namespace GameFramework
{
	public sealed class NarrativeController
	{
		private TextPresentationManager _presentationManager = null;
		private NarrativeAsset _activeNarrativeAsset = null;
		private NarrativeNodeBase _currentNode = null;
		private NarrativeLineNode _currentLineNode = null;
		private TextPresentationRequest _currentLineRequest = null;
		private SequencerPlayer _waitingSequencePlayer = null;
		private SequenceBindingSet _ownerBindings = null;
		private readonly List<SequencerPlayer> _activeSequencePlaybacks = new List<SequencerPlayer>();

		private NarrativeSessionState _state = NarrativeSessionState.Idle;
		private float _typewriterElapsed = 0f;
		private float _autoAdvanceTimer = 0f;

		public bool IsRunning => _state != NarrativeSessionState.Idle;
		public NarrativeSessionState State => _state;
		public NarrativeAsset ActiveNarrativeAsset => _activeNarrativeAsset;

		public event Action OnNarrativeStarted;
		public event Action OnNarrativeCompleted;

		public void Initialize(TextPresentationManager presentationManager)
		{
			_presentationManager = presentationManager;
			Clear();
		}

		public void Clear()
		{
			ReleaseSequencePlaybacks(true);
			_presentationManager?.Hide(TextPresentationChannel.Main);
			_presentationManager?.Hide(TextPresentationChannel.Subtitle);
			_activeNarrativeAsset = null;
			_currentNode = null;
			_currentLineNode = null;
			_currentLineRequest = null;
			_waitingSequencePlayer = null;
			_ownerBindings = null;
			_typewriterElapsed = 0f;
			_autoAdvanceTimer = 0f;
			_state = NarrativeSessionState.Idle;
		}

		public bool StartNarrative(NarrativeAsset narrativeAsset, SequenceBindingSet ownerBindings = null)
		{
			if (_presentationManager == null || narrativeAsset == null)
				return false;

			CancelNarrative();
			_activeNarrativeAsset = narrativeAsset;
			_ownerBindings = ownerBindings;
			_state = NarrativeSessionState.Opening;
			OnNarrativeStarted?.Invoke();
			MoveToNode(narrativeAsset.GetEntryNode());
			return true;
		}

		public bool AdvanceNarrative()
		{
			if (!IsRunning)
				return false;

			if (_state == NarrativeSessionState.PresentingLine && !IsCurrentLineFullyVisible())
			{
				CompleteCurrentLineTyping();
				RefreshCurrentLinePresentation(false);
				return true;
			}

			if (_state != NarrativeSessionState.WaitingForAdvance)
				return false;

			MoveToNextNode();
			return true;
		}

		public bool CancelNarrative()
		{
			if (!IsRunning)
				return false;

			CompleteNarrative();
			return true;
		}

		public void OnUpdateFrame(float deltaTime)
		{
			RefreshSequencePlaybacks();
			if (!IsRunning)
				return;

			switch (_state)
			{
				case NarrativeSessionState.PresentingLine:
					UpdateCurrentLine(deltaTime);
					return;
				case NarrativeSessionState.WaitingForExternal:
					UpdateExternalWait();
					return;
			}
		}

		private void UpdateCurrentLine(float deltaTime)
		{
			if (_currentLineNode == null || _currentLineRequest == null)
			{
				MoveToNextNode();
				return;
			}

			_typewriterElapsed += Mathf.Max(0f, deltaTime);
			RefreshCurrentLinePresentation(false);

			if (!IsCurrentLineFullyVisible())
				return;

			if (_currentLineNode._autoAdvance)
			{
				_autoAdvanceTimer += Mathf.Max(0f, deltaTime);
				if (_autoAdvanceTimer < _currentLineNode._autoAdvanceDelay)
					return;

				MoveToNextNode();
				return;
			}

			_state = NarrativeSessionState.WaitingForAdvance;
			RefreshCurrentLinePresentation(true);
		}

		private void UpdateExternalWait()
		{
			if (_waitingSequencePlayer == null)
			{
				MoveToNextNode();
				return;
			}

			if (_waitingSequencePlayer.IsCompleted || _waitingSequencePlayer.IsStopped)
				MoveToNextNode();
		}

		private void MoveToNode(NarrativeNodeBase node)
		{
			_currentNode = node;
			_currentLineNode = null;
			_currentLineRequest = null;
			_waitingSequencePlayer = null;
			_typewriterElapsed = 0f;
			_autoAdvanceTimer = 0f;

			if (_currentNode == null)
			{
				CompleteNarrative();
				return;
			}

			switch (_currentNode)
			{
				case NarrativeLineNode lineNode:
					EnterLineNode(lineNode);
					return;
				case NarrativePlaySequenceNode sequenceNode:
					EnterPlaySequenceNode(sequenceNode);
					return;
				case NarrativeExecuteGameEventNode gameEventNode:
					EnterExecuteGameEventNode(gameEventNode);
					return;
				case NarrativeEndNode:
					CompleteNarrative();
					return;
				default:
					Debug.LogWarning($"NarrativeController encountered unsupported node type: {_currentNode.GetNodeType()}");
					CompleteNarrative();
					return;
			}
		}

		private void EnterLineNode(NarrativeLineNode lineNode)
		{
			if (lineNode == null)
			{
				MoveToNextNode();
				return;
			}

			_currentLineNode = lineNode;
			_currentLineRequest = new TextPresentationRequest
			{
				_sessionType = TextSessionType.Narrative,
				_channel = lineNode._channel,
				_priority = 100,
				_speakerName = NarrativeBindingUtility.ResolveSpeakerName(_activeNarrativeAsset, _ownerBindings, lineNode._speakerSpawnId, lineNode._speakerName),
				_text = lineNode._text,
				_useTypewriter = lineNode._useTypewriter,
				_typewriterCharactersPerSecond = lineNode._typewriterCharactersPerSecond,
				_allowInputAdvance = true,
				_blockGameplayInput = true,
			};

			if (NarrativeBindingUtility.TryResolveTransform(_activeNarrativeAsset, _ownerBindings, lineNode._speakerSpawnId, out Transform followTarget))
				_currentLineRequest._followTarget = followTarget;

			_state = NarrativeSessionState.PresentingLine;
			RefreshCurrentLinePresentation(false);
		}

		private void EnterPlaySequenceNode(NarrativePlaySequenceNode sequenceNode)
		{
			if (sequenceNode == null || sequenceNode._sequenceData == null)
			{
				MoveToNextNode();
				return;
			}

			SequenceAsset runtimeSequenceAsset = sequenceNode._sequenceData.GetRuntimeSequenceAsset();
			if (runtimeSequenceAsset == null)
			{
				MoveToNextNode();
				return;
			}

			SequenceBindingSet invocationBindings = NarrativeBindingUtility.BuildSequenceInvocationBindings(_activeNarrativeAsset, sequenceNode, _ownerBindings);
			SequencePlaybackRequest playbackRequest = SequencePlaybackRequest.CreateInvocation(
				GameMaster.Instance != null ? GameMaster.Instance.gameObject : null,
				null,
				invocationBindings: invocationBindings,
				loop: runtimeSequenceAsset._loop,
				useUnscaledTime: sequenceNode._useUnscaledTime,
				playSpeed: sequenceNode._playSpeed);
			SequencerManager sequencerManager = GameMaster.Instance?._sequencerManager;
			SequencerPlayer sequencePlayer = sequencerManager?.PlaySequence(runtimeSequenceAsset, playbackRequest);
			if (sequencePlayer == null)
			{
				MoveToNextNode();
				return;
			}

			RegisterSequencePlayback(sequencePlayer);
			_waitingSequencePlayer = sequencePlayer;

			if (sequenceNode._waitForCompletion)
			{
				_state = NarrativeSessionState.WaitingForExternal;
				return;
			}

			MoveToNextNode();
		}

		private void EnterExecuteGameEventNode(NarrativeExecuteGameEventNode gameEventNode)
		{
			if (gameEventNode == null || gameEventNode.GameEventData == null)
			{
				MoveToNextNode();
				return;
			}

			ActorBase executor = null;
			ActorBase target = null;
			NarrativeBindingUtility.TryResolveActor(_activeNarrativeAsset, _ownerBindings, gameEventNode._executorSpawnId, out executor);
			NarrativeBindingUtility.TryResolveActor(_activeNarrativeAsset, _ownerBindings, gameEventNode._targetSpawnId, out target);

			executor = executor != null ? executor : target;
			target = target != null ? target : executor;
			if (executor == null || target == null)
			{
				MoveToNextNode();
				return;
			}

			EventExecutionDesc executionDesc = new EventExecutionDesc(executor.PrimaryEventExecutionSource, false);
			gameEventNode.GameEventData.ExecuteEventToTarget(executor, target, in executionDesc);
			MoveToNextNode();
		}

		private void MoveToNextNode()
		{
			if (_activeNarrativeAsset == null || _currentNode == null)
			{
				CompleteNarrative();
				return;
			}

			MoveToNode(_activeNarrativeAsset.GetNextNode(_currentNode));
		}

		private void CompleteNarrative()
		{
			NarrativeSessionState previousState = _state;
			Clear();
			if (previousState != NarrativeSessionState.Idle)
				OnNarrativeCompleted?.Invoke();
		}

		private bool IsCurrentLineFullyVisible()
		{
			if (_currentLineNode == null || _currentLineRequest == null || string.IsNullOrEmpty(_currentLineRequest._text))
				return true;

			if (!_currentLineRequest._useTypewriter || _currentLineRequest._typewriterCharactersPerSecond <= 0f)
				return true;

			return GetCurrentLineVisibleCharacterCount() >= _currentLineRequest._text.Length;
		}

		private int GetCurrentLineVisibleCharacterCount()
		{
			if (_currentLineRequest == null)
				return -1;

			if (!_currentLineRequest._useTypewriter || _currentLineRequest._typewriterCharactersPerSecond <= 0f)
				return -1;

			return Mathf.Clamp(
				Mathf.FloorToInt(_typewriterElapsed * _currentLineRequest._typewriterCharactersPerSecond),
				0,
				string.IsNullOrEmpty(_currentLineRequest._text) ? 0 : _currentLineRequest._text.Length);
		}

		private void CompleteCurrentLineTyping()
		{
			if (_currentLineRequest == null || string.IsNullOrEmpty(_currentLineRequest._text))
				return;

			if (_currentLineRequest._typewriterCharactersPerSecond <= 0f)
				return;

			_typewriterElapsed = _currentLineRequest._text.Length / _currentLineRequest._typewriterCharactersPerSecond;
		}

		private void RefreshCurrentLinePresentation(bool showAdvanceIndicator)
		{
			if (_currentLineRequest == null)
				return;

			_presentationManager.Show(_currentLineRequest);
			_presentationManager.SetVisibleCharacterCount(_currentLineRequest._channel, GetCurrentLineVisibleCharacterCount());
			_presentationManager.SetAdvanceIndicatorVisible(_currentLineRequest._channel, showAdvanceIndicator);
		}

		private void RegisterSequencePlayback(SequencerPlayer sequencePlayer)
		{
			if (sequencePlayer == null)
				return;

			_activeSequencePlaybacks.Add(sequencePlayer);
		}

		private void RefreshSequencePlaybacks()
		{
			if (_activeSequencePlaybacks.Count == 0)
				return;

			SequencerManager sequencerManager = GameMaster.Instance?._sequencerManager;
			for (int i = _activeSequencePlaybacks.Count - 1; i >= 0; i--)
			{
				SequencerPlayer player = _activeSequencePlaybacks[i];
				if (player == null)
				{
					_activeSequencePlaybacks.RemoveAt(i);
					continue;
				}

				if (player != null && !player.IsCompleted && !player.IsStopped)
					continue;

				sequencerManager?.RemovePlayer(player, stop: false);
				if (_waitingSequencePlayer == player)
					_waitingSequencePlayer = null;

				_activeSequencePlaybacks.RemoveAt(i);
			}
		}

		private void ReleaseSequencePlaybacks(bool stopPlayers)
		{
			if (_activeSequencePlaybacks.Count == 0)
				return;

			SequencerManager sequencerManager = GameMaster.Instance?._sequencerManager;
			for (int i = _activeSequencePlaybacks.Count - 1; i >= 0; i--)
			{
				SequencerPlayer player = _activeSequencePlaybacks[i];
				if (player == null)
					continue;

				sequencerManager?.RemovePlayer(player, stopPlayers);
			}

			_activeSequencePlaybacks.Clear();
		}
	}
}