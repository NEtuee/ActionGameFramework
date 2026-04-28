using System;
using UnityEngine;

namespace GameFramework
{
	[Serializable]
	public sealed class SequenceSpeechClip : SequenceClipBase
	{
		public string _speakerName = string.Empty;
		[TextArea]
		public string _text = "New Speech";
		public bool _useTypewriter = false;
		public float _typewriterCharactersPerSecond = 30f;

		public override void OnEnter(SequenceContext context, SequenceClipEvaluation evaluation)
		{
			if (Application.isPlaying == false)
				return;

			string speakerName = ResolveSpeakerName(context);

			TextPresentationRequest request = new TextPresentationRequest
			{
				_sessionType = TextSessionType.Speech,
				_priority = 0,
				_speakerName = speakerName,
				_text = _text,
				_useTypewriter = _useTypewriter,
				_typewriterCharactersPerSecond = _typewriterCharactersPerSecond,
				_duration = 0f,
			};

			GameMaster.Instance?._uiManager?.PlayManagedSpeech(request, BuildSpeechRequestKey(context));
		}

		public override void OnExit(SequenceContext context, SequenceClipEvaluation evaluation)
		{
			if (Application.isPlaying == false)
				return;

			GameMaster.Instance?._uiManager?.StopManagedSpeech(BuildSpeechRequestKey(context));
		}

		private string BuildSpeechRequestKey(SequenceContext context)
		{
			int playerHash = context?._player != null ? context._player.GetHashCode() : 0;
			return $"SequenceSpeech:{playerHash}:{GetHashCode()}";
		}

		private string ResolveSpeakerName(SequenceContext context)
		{
			if (TryResolveRuntimeBindingSpeakerName(context, out string runtimeDisplayName))
			{
				return runtimeDisplayName;
			}

			if (context is SequenceBindingTrackContext bindingContext
				&& bindingContext._bindingTrack != null
				&& CharacterSpawnBindingUtility.TryResolveCharacterName(context._sequenceAsset, bindingContext._bindingTrack._bindingId, bindingContext._bindingTrack._bindingKey, out string characterName))
			{
				return characterName;
			}

			return _speakerName;
		}

		private static bool TryResolveRuntimeBindingSpeakerName(SequenceContext context, out string speakerName)
		{
			speakerName = string.Empty;
			if (context is not SequenceBindingTrackContext bindingContext || bindingContext._bindingTrack == null)
				return false;

			if (context.TryResolveRawBinding(bindingContext._bindingTrack._bindingKey, out object bindingValue) == false)
				return false;

			return NarrativeBindingUtility.TryResolveDisplayName(bindingValue, out speakerName);
		}
	}

	[Serializable]
	[SequenceBindingChildTrack(typeof(CharacterActorBindingTrack))]
	public sealed class SequenceSpeechTrack : SequenceClipTrackBase<SequenceSpeechClip>
	{
		[SerializeField]
		private SequenceSpeechClip[] _clips = null;

		public SequenceSpeechClip[] Clips => _clips;
		protected override SequenceSpeechClip[] ClipItems => _clips;

		public SequenceSpeechTrack()
		{
			_name = "Character Speech";
		}
	}
}