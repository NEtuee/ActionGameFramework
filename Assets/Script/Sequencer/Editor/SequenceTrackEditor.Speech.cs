using System;
using UnityEditor;
using UnityEngine;

namespace GameFramework.SequencerEditor
{
	internal sealed class SequenceSpeechTrackEditor : SequenceTrackEditorBase
	{
		private static readonly Color kTrackColor = new Color(0.94f, 0.58f, 0.22f, 1f);

		public override Type TrackType => typeof(SequenceSpeechTrack);
		public override string MenuName => "Binding/Character Speech Track";
		public override string ClipMenuName => "Speech Clip";
		public override Color TrackColor => kTrackColor;

		protected override string DefaultTrackLabel => "Character Speech Track";
		protected override string DefaultClipLabel => "Speech";

		protected override string GetClipLabelText(SerializedProperty clipProperty, int clipIndex)
		{
			string speakerName = ResolveSpeakerName(clipProperty);
			string text = GetStringPropertyValue(clipProperty, "_text");
			if (string.IsNullOrWhiteSpace(speakerName))
				return text;

			return string.IsNullOrWhiteSpace(text) ? speakerName : $"{speakerName}: {text}";
		}

		public override void DrawClipInspector(SerializedProperty clipProperty)
		{
			if (clipProperty == null)
				return;

			SyncSpeakerNameProperty(clipProperty);

			DrawDefaultClipTimingInspector(clipProperty);

			using (new EditorGUI.DisabledScope(true))
				EditorGUILayout.TextField("Speaker Name", ResolveSpeakerName(clipProperty));

			DrawPropertyFields(
				FindRelativeProperty(clipProperty, "_text"),
				FindRelativeProperty(clipProperty, "_useTypewriter"),
				FindRelativeProperty(clipProperty, "_typewriterCharactersPerSecond"));
		}

		protected override void InitializeAdditionalClipProperties(SerializedProperty clipProperty, double time)
		{
			SetStringPropertyValue(clipProperty, "_speakerName", ResolveSpeakerName(clipProperty));
			SetStringPropertyValue(clipProperty, "_text", "New Speech");
			SetBoolPropertyValue(clipProperty, "_useTypewriter", false);
			SetFloatPropertyValue(clipProperty, "_typewriterCharactersPerSecond", 30f);
		}

		private static void SyncSpeakerNameProperty(SerializedProperty clipProperty)
		{
			SerializedProperty speakerNameProperty = FindRelativeProperty(clipProperty, "_speakerName");
			if (speakerNameProperty == null)
				return;

			string resolvedSpeakerName = ResolveSpeakerName(clipProperty);
			if (string.Equals(speakerNameProperty.stringValue, resolvedSpeakerName, StringComparison.Ordinal))
				return;

			speakerNameProperty.stringValue = resolvedSpeakerName;
		}

		private static string ResolveSpeakerName(SerializedProperty clipProperty)
		{
			string fallbackName = GetStringPropertyValue(clipProperty, "_speakerName");
			SequenceBindingTrackBase bindingTrack = GetBindingTrack(clipProperty);
			SequenceAsset sequenceAsset = GetSequenceAsset(clipProperty);
			if (bindingTrack == null || sequenceAsset == null)
				return fallbackName;

			return CharacterSpawnBindingUtility.TryResolveCharacterName(sequenceAsset, bindingTrack._bindingId, bindingTrack._bindingKey, out string characterName)
				? characterName
				: fallbackName;
		}

		private static SequenceBindingTrackBase GetBindingTrack(SerializedProperty clipProperty)
		{
			SerializedProperty bindingTrackProperty = GetBindingTrackProperty(clipProperty);
			return bindingTrackProperty != null ? bindingTrackProperty.managedReferenceValue as SequenceBindingTrackBase : null;
		}

		private static SerializedProperty GetBindingTrackProperty(SerializedProperty clipProperty)
		{
			if (clipProperty == null || clipProperty.serializedObject == null)
				return null;

			const string kClipCollectionMarker = "._clips.Array.data[";
			const string kChildTrackCollectionMarker = "._childTracks.Array.data[";

			string clipPath = clipProperty.propertyPath;
			int clipMarkerIndex = clipPath.LastIndexOf(kClipCollectionMarker, StringComparison.Ordinal);
			if (clipMarkerIndex < 0)
				return null;

			string trackPath = clipPath.Substring(0, clipMarkerIndex);
			int childTrackMarkerIndex = trackPath.LastIndexOf(kChildTrackCollectionMarker, StringComparison.Ordinal);
			if (childTrackMarkerIndex < 0)
				return null;

			string bindingTrackPath = trackPath.Substring(0, childTrackMarkerIndex);
			return clipProperty.serializedObject.FindProperty(bindingTrackPath);
		}

		private static SequenceAsset GetSequenceAsset(SerializedProperty clipProperty)
		{
			return clipProperty != null ? clipProperty.serializedObject.targetObject as SequenceAsset : null;
		}
	}
}