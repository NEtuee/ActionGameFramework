using System;
using UnityEngine;

namespace GameFramework
{
	public enum TextSessionType
	{
		Speech,
		Narrative,
	}

	public enum TextPresentationChannel
	{
		Main,
		Subtitle,
	}

	[Serializable]
	public sealed class TextPresentationRequest
	{
		public TextSessionType _sessionType = TextSessionType.Speech;
		public TextPresentationChannel _channel = TextPresentationChannel.Main;
		public int _priority = 0;

		public string _speakerName = string.Empty;
		[TextArea]
		public string _text = string.Empty;

		public bool _useTypewriter = false;
		public float _typewriterCharactersPerSecond = 0f;
		public float _duration = 0f;
		public bool _allowInputAdvance = false;
		public bool _blockGameplayInput = false;

		public string _styleKey = string.Empty;
		public Transform _followTarget = null;
		public Vector3 _worldOffset = Vector3.zero;

		public TextPresentationRequest Clone()
		{
			return new TextPresentationRequest
			{
				_sessionType = _sessionType,
				_channel = _channel,
				_priority = _priority,
				_speakerName = _speakerName,
				_text = _text,
				_useTypewriter = _useTypewriter,
				_typewriterCharactersPerSecond = _typewriterCharactersPerSecond,
				_duration = _duration,
				_allowInputAdvance = _allowInputAdvance,
				_blockGameplayInput = _blockGameplayInput,
				_styleKey = _styleKey,
				_followTarget = _followTarget,
				_worldOffset = _worldOffset,
			};
		}
	}
}