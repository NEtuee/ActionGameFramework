using System.Collections.Generic;
using UnityEngine;

namespace GameFramework
{
	public enum SpeechSessionState
	{
		Idle,
		Showing,
		Suppressed,
		Completed,
	}

	public sealed class SpeechController
	{
		private const TextPresentationChannel kSpeechChannel = TextPresentationChannel.Subtitle;

		private sealed class SpeechSession
		{
			public string _requestKey = string.Empty;
			public TextPresentationRequest _request = null;
			public float _remainingDuration = 0f;
			public float _typewriterElapsed = 0f;
			public int _order = 0;
			public SpeechSessionState _state = SpeechSessionState.Idle;

			public bool IsTimed => _request != null && _request._duration > 0f;
			public bool IsCompleted => _state == SpeechSessionState.Completed;
			public bool IsSuppressed => _state == SpeechSessionState.Suppressed;

			public void Reset(TextPresentationRequest request, string requestKey, int order)
			{
				_request = request != null ? request.Clone() : null;
				_requestKey = requestKey;
				_order = order;
				_remainingDuration = _request != null ? Mathf.Max(0f, _request._duration) : 0f;
				_typewriterElapsed = 0f;
				_state = _request != null ? SpeechSessionState.Showing : SpeechSessionState.Completed;
			}

			public void UpdateTime(float deltaTime)
			{
				if (_request == null || _state != SpeechSessionState.Showing)
					return;

				_typewriterElapsed += Mathf.Max(0f, deltaTime);
				if (!IsTimed)
					return;

				_remainingDuration -= Mathf.Max(0f, deltaTime);
				if (_remainingDuration > 0f)
					return;

				_state = SpeechSessionState.Completed;
			}

			public int GetVisibleCharacterCount()
			{
				if (_request == null || string.IsNullOrEmpty(_request._text))
					return 0;

				if (!_request._useTypewriter || _request._typewriterCharactersPerSecond <= 0f)
					return -1;

				int visibleCharacterCount = Mathf.FloorToInt(_typewriterElapsed * _request._typewriterCharactersPerSecond);
				return Mathf.Clamp(visibleCharacterCount, 0, _request._text.Length);
			}
		}

		private readonly List<SpeechSession> _sessions = new List<SpeechSession>();
		private readonly Dictionary<string, SpeechSession> _sessionsByKey = new Dictionary<string, SpeechSession>();
		private readonly TextArbitrationPolicy _arbitrationPolicy = new TextArbitrationPolicy();

		private TextPresentationManager _presentationManager = null;
		private int _requestOrderSequence = 0;

		public void Initialize(TextPresentationManager presentationManager)
		{
			_presentationManager = presentationManager;
			_requestOrderSequence = 0;
			Clear();
		}

		public void Clear()
		{
			_sessions.Clear();
			_sessionsByKey.Clear();
			_presentationManager?.Hide(kSpeechChannel);
		}

		public void PlaySpeech(TextPresentationRequest request, string requestKey = null)
		{
			if (_presentationManager == null || request == null)
				return;

			string resolvedRequestKey = string.IsNullOrWhiteSpace(requestKey) ? $"Speech_{++_requestOrderSequence}" : requestKey;
			if (!_sessionsByKey.TryGetValue(resolvedRequestKey, out SpeechSession session))
			{
				session = new SpeechSession();
				_sessionsByKey.Add(resolvedRequestKey, session);
				_sessions.Add(session);
			}

			request._sessionType = TextSessionType.Speech;
			request._channel = kSpeechChannel;
			session.Reset(request, resolvedRequestKey, ++_requestOrderSequence);
		}

		public void StopSpeech(string requestKey)
		{
			if (string.IsNullOrWhiteSpace(requestKey))
				return;

			if (!_sessionsByKey.TryGetValue(requestKey, out SpeechSession session))
				return;

			session._state = SpeechSessionState.Completed;
		}

		public void OnUpdateFrame(float deltaTime, bool isNarrativeRunning)
		{
			if (_presentationManager == null)
				return;

			for (int i = _sessions.Count - 1; i >= 0; i--)
			{
				SpeechSession session = _sessions[i];
				if (session == null || session._request == null)
				{
					_sessions.RemoveAt(i);
					continue;
				}

				bool shouldSuppress = _arbitrationPolicy.ShouldSuppressSpeech(isNarrativeRunning);
				if (shouldSuppress)
				{
					session._state = session.IsCompleted ? SpeechSessionState.Completed : SpeechSessionState.Suppressed;
					continue;
				}

				if (session.IsSuppressed)
					session._state = SpeechSessionState.Showing;

				session.UpdateTime(deltaTime);
				if (!session.IsCompleted)
					continue;

				_sessionsByKey.Remove(session._requestKey);
				_sessions.RemoveAt(i);
			}

			RefreshPresentation();
		}

		private void RefreshPresentation()
		{
			RefreshChannel(kSpeechChannel);
		}

		private void RefreshChannel(TextPresentationChannel channel)
		{
			SpeechSession bestSession = null;
			for (int i = 0; i < _sessions.Count; i++)
			{
				SpeechSession session = _sessions[i];
				if (session == null || session.IsCompleted || session.IsSuppressed)
					continue;
				if (session._request == null || session._request._channel != channel)
					continue;

				if (bestSession == null || session._request._priority > bestSession._request._priority || session._order > bestSession._order)
					bestSession = session;
			}

			if (bestSession == null)
			{
				_presentationManager.Hide(channel);
				return;
			}

			_presentationManager.Show(bestSession._request);
			_presentationManager.SetVisibleCharacterCount(channel, bestSession.GetVisibleCharacterCount());
			_presentationManager.SetAdvanceIndicatorVisible(channel, false);
		}
	}
}