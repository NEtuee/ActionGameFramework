using System;
using System.Collections.Generic;
using Spine;
using Spine.Unity;
using UnityEditor;
using UnityEngine;

namespace GameFramework.SequencerEditor
{
    internal sealed class SequenceCharacterAnimationTrackEditor : SequenceTrackEditorBase
    {
        private const float kOverlayVerticalPadding = 4f;

        private sealed class CharacterAnimationVisualCache
        {
            public readonly Dictionary<string, float> _durationByAnimationName = new Dictionary<string, float>(StringComparer.Ordinal);

            public CharacterAnimationVisualCache()
            {
            }
        }

        private readonly struct AnimationCandidate
        {
            public readonly SearchableKeySelectorItem _item;
            public readonly float _duration;

            public AnimationCandidate(SearchableKeySelectorItem item, float duration)
            {
                _item = item;
                _duration = Mathf.Max(0f, duration);
            }
        }

        private static readonly Color kTrackColor = new Color(0.24f, 0.66f, 0.87f, 1f);
        private static readonly Dictionary<string, CharacterInfo> s_characterInfoByName = new Dictionary<string, CharacterInfo>(StringComparer.Ordinal);
        private static readonly Dictionary<string, CharacterAnimationVisualCache> s_visualCacheByCharacterName = new Dictionary<string, CharacterAnimationVisualCache>(StringComparer.Ordinal);
        private static GUIStyle s_durationLabelStyle;

        static SequenceCharacterAnimationTrackEditor()
        {
            EditorApplication.projectChanged += ClearEditorCaches;
        }

        public override Type TrackType => typeof(SequenceCharacterAnimationTrack);
        public override string MenuName => "Binding/Character Animation Track";
        public override string ClipMenuName => "Character Animation Clip";
        public override Color TrackColor => kTrackColor;

        protected override string DefaultTrackLabel => "Character Animation Track";
        protected override string DefaultClipLabel => "Animation";

        protected override string GetClipLabelText(SerializedProperty clipProperty, int clipIndex)
        {
            string animationName = GetStringPropertyValue(clipProperty, "_animationName");
            return string.IsNullOrWhiteSpace(animationName) ? DefaultClipLabel : animationName;
        }

        public override void DrawClipContents(Rect rect, SerializedProperty clipProperty, bool isSelected)
        {
            DrawAnimationDurationOverlay(rect, clipProperty, isSelected);
            base.DrawClipContents(rect, clipProperty, isSelected);
            DrawDurationLabel(rect, clipProperty, isSelected);
        }

        public override void DrawClipInspector(SerializedProperty clipProperty)
        {
            if (clipProperty == null)
                return;

            DrawDefaultClipTimingInspector(clipProperty);
            DrawAnimationNameSelector(clipProperty);
            DrawPropertyFields(
                FindRelativeProperty(clipProperty, "_directionType"),
                FindRelativeProperty(clipProperty, "_flipType"),
                FindRelativeProperty(clipProperty, "_ignoreCollision"));

            EditorGUILayout.HelpBox("Sequence playback temporarily overrides actor control and injects a runtime action state for the selected animation.", MessageType.Info);
        }

        protected override void InitializeAdditionalClipProperties(SerializedProperty clipProperty, double time)
        {
            SetIntPropertyValue(clipProperty, "_directionType", (int)ActorDirectionType.Keep);
            SetIntPropertyValue(clipProperty, "_flipType", (int)ActorFlipType.False);
            SetBoolPropertyValue(clipProperty, "_ignoreCollision", false);
        }

        private static void DrawAnimationNameSelector(SerializedProperty clipProperty)
        {
            SerializedProperty animationNameProperty = FindRelativeProperty(clipProperty, "_animationName");
            if (animationNameProperty == null)
                return;

            Rect controlRect = EditorGUILayout.GetControlRect();
            const float buttonWidth = 48f;
            const float spacing = 4f;
            Rect fieldRect = new Rect(controlRect.x, controlRect.y, controlRect.width - buttonWidth - spacing, controlRect.height);
            Rect buttonRect = new Rect(fieldRect.xMax + spacing, controlRect.y, buttonWidth, controlRect.height);

            using (new EditorGUI.DisabledScope(true))
                EditorGUI.TextField(fieldRect, new GUIContent("Animation Name"), animationNameProperty.stringValue);

            if (GUI.Button(buttonRect, "Pick", EditorStyles.miniButton))
            {
                List<AnimationCandidate> candidates = BuildAnimationCandidates(clipProperty);
                if (candidates.Count == 0)
                {
                    EditorUtility.DisplayDialog(
                        "Animation Picker",
                        "Bound character animation candidates could not be resolved. Check the character binding, sprite sheet pack, or Spine render prefab.",
                        "OK");
                    return;
                }

                OpenAnimationSelector(buttonRect, clipProperty, animationNameProperty, candidates);
            }
        }

        private static void OpenAnimationSelector(Rect buttonRect, SerializedProperty clipProperty, SerializedProperty property, List<AnimationCandidate> candidates)
        {
            if (clipProperty == null || property == null)
                return;

            string propertyPath = property.propertyPath;
            string clipPropertyPath = clipProperty.propertyPath;
            UnityEngine.Object[] targets = property.serializedObject.targetObjects;
            string currentValue = property.stringValue;
            List<SearchableKeySelectorItem> items = new List<SearchableKeySelectorItem>(candidates.Count);
            Dictionary<string, float> durationByName = new Dictionary<string, float>(StringComparer.Ordinal);
            for (int i = 0; i < candidates.Count; i++)
            {
                AnimationCandidate candidate = candidates[i];
                items.Add(candidate._item);
                durationByName[candidate._item._key] = candidate._duration;
            }

            PopupWindow.Show(buttonRect, new SearchableKeySelectorPopup(items, currentValue, selectedKey =>
            {
                durationByName.TryGetValue(selectedKey ?? string.Empty, out float selectedDuration);

                for (int i = 0; i < targets.Length; i++)
                {
                    UnityEngine.Object target = targets[i];
                    if (target == null)
                        continue;

                    SerializedObject serializedObject = new SerializedObject(target);
                    SerializedProperty targetProperty = serializedObject.FindProperty(propertyPath);
                    if (targetProperty == null)
                        continue;

                    targetProperty.stringValue = selectedKey;

                    SerializedProperty durationProperty = serializedObject.FindProperty($"{clipPropertyPath}._duration");
                    if (durationProperty != null && selectedDuration > 0f)
                        durationProperty.floatValue = selectedDuration;

                    serializedObject.ApplyModifiedProperties();
                    EditorUtility.SetDirty(target);
                }
            }));
        }

        private static List<AnimationCandidate> BuildAnimationCandidates(SerializedProperty clipProperty)
        {
            List<AnimationCandidate> candidates = new List<AnimationCandidate>();
            SequenceAsset sequenceAsset = GetSequenceAsset(clipProperty);
            SequenceBindingTrackBase bindingTrack = GetBindingTrack(clipProperty);
            if (sequenceAsset == null || bindingTrack == null)
                return candidates;

            if (CharacterSpawnBindingUtility.TryResolveCharacterName(sequenceAsset, bindingTrack._bindingId, bindingTrack._bindingKey, out string characterName) == false)
                return candidates;

            CharacterInfo characterInfo = FindCharacterInfo(characterName);
            if (characterInfo == null)
                return candidates;

            HashSet<string> seenNames = new HashSet<string>(StringComparer.Ordinal);
            bool preferSpine = IsSpineCharacter(characterInfo);
            if (preferSpine)
            {
                CollectSpineAnimationItems(characterInfo, candidates, seenNames);
                CollectSpriteAnimationItems(characterInfo, candidates, seenNames);
            }
            else
            {
                CollectSpriteAnimationItems(characterInfo, candidates, seenNames);
                CollectSpineAnimationItems(characterInfo, candidates, seenNames);
            }

            candidates.Sort(CompareCandidates);
            return candidates;
        }

        private static void DrawAnimationDurationOverlay(Rect rect, SerializedProperty clipProperty, bool isSelected)
        {
            if (TryResolveClipAndAnimationDuration(clipProperty, out float clipDuration, out float animationDuration) == false)
                return;

            Rect overlayRect = BuildOverlayRect(rect);
            if (overlayRect.width <= 1f || overlayRect.height <= 1f)
                return;

            if (animationDuration <= 0.0001f)
                return;

            int segmentCount = Mathf.Max(1, Mathf.CeilToInt(clipDuration / animationDuration));
            Color guideColor = isSelected ? new Color(1f, 1f, 1f, 0.55f) : new Color(1f, 1f, 1f, 0.30f);
            Color boundaryColor = isSelected ? new Color(1f, 1f, 1f, 0.95f) : new Color(1f, 1f, 1f, 0.65f);
            float lineY = Mathf.Round(overlayRect.center.y) + 0.5f;
            float lineYMin = Mathf.Round(overlayRect.yMin) + 0.5f;
            float lineYMax = Mathf.Round(overlayRect.yMax) - 0.5f;

            Handles.color = guideColor;
            Handles.DrawAAPolyLine(
                1.5f,
                new Vector3(overlayRect.xMin, lineY, 0f),
                new Vector3(overlayRect.xMax, lineY, 0f));

            Handles.color = boundaryColor;
            Handles.DrawAAPolyLine(
                1.5f,
                new Vector3(overlayRect.xMin, lineYMin, 0f),
                new Vector3(overlayRect.xMin, lineYMax, 0f));

            for (int segmentIndex = 0; segmentIndex < segmentCount; segmentIndex++)
            {
                float segmentEndTime = Mathf.Min(clipDuration, (segmentIndex + 1) * animationDuration);
                float boundaryX = segmentIndex == segmentCount - 1
                    ? overlayRect.xMax
                    : overlayRect.xMin + (overlayRect.width * (segmentEndTime / clipDuration));
                boundaryX = Mathf.Round(boundaryX) + 0.5f;

                Handles.DrawAAPolyLine(
                    1.5f,
                    new Vector3(boundaryX, lineYMin, 0f),
                    new Vector3(boundaryX, lineYMax, 0f));
            }
        }

        private static void DrawDurationLabel(Rect rect, SerializedProperty clipProperty, bool isSelected)
        {
            if (TryResolveClipAndAnimationDuration(clipProperty, out float clipDuration, out float animationDuration) == false)
                return;

            Rect labelRect = new Rect(rect.x + 6f, rect.y + 2f, Mathf.Max(20f, rect.width - 12f), 12f);
            GUI.Label(labelRect, $"{clipDuration:0.##} / {animationDuration:0.##}", GetDurationLabelStyle(isSelected));
        }

        private static Rect BuildOverlayRect(Rect rect)
        {
            return new Rect(
                rect.x,
                rect.y + kOverlayVerticalPadding + 12f,
                Mathf.Max(8f, rect.width),
                Mathf.Max(8f, rect.height - (kOverlayVerticalPadding * 2f) - 14f));
        }

        private static bool TryResolveClipAndAnimationDuration(SerializedProperty clipProperty, out float clipDuration, out float animationDuration)
        {
            clipDuration = 0f;
            animationDuration = 0f;

            if (clipProperty == null)
                return false;

            SerializedProperty durationProperty = FindRelativeProperty(clipProperty, "_duration");
            clipDuration = durationProperty != null ? Mathf.Max(0f, durationProperty.floatValue) : 0f;
            if (clipDuration <= 0f)
                return false;

            string animationName = GetStringPropertyValue(clipProperty, "_animationName");
            if (string.IsNullOrWhiteSpace(animationName))
                return false;

            SequenceAsset sequenceAsset = GetSequenceAsset(clipProperty);
            SequenceBindingTrackBase bindingTrack = GetBindingTrack(clipProperty);
            if (sequenceAsset == null || bindingTrack == null)
                return false;

            if (CharacterSpawnBindingUtility.TryResolveCharacterName(sequenceAsset, bindingTrack._bindingId, bindingTrack._bindingKey, out string characterName) == false)
                return false;

            if (TryGetAnimationDuration(characterName, animationName, out animationDuration) == false)
                return false;

            return true;
        }

        private static bool TryGetAnimationDuration(string characterName, string animationName, out float animationDuration)
        {
            animationDuration = 0f;
            if (string.IsNullOrWhiteSpace(characterName) || string.IsNullOrWhiteSpace(animationName))
                return false;

            CharacterAnimationVisualCache visualCache = GetOrBuildVisualCache(characterName);
            if (visualCache == null)
                return false;

            return visualCache._durationByAnimationName.TryGetValue(animationName, out animationDuration) && animationDuration > 0f;
        }

        private static CharacterAnimationVisualCache GetOrBuildVisualCache(string characterName)
        {
            if (string.IsNullOrWhiteSpace(characterName))
                return null;

            if (s_visualCacheByCharacterName.TryGetValue(characterName, out CharacterAnimationVisualCache visualCache))
                return visualCache;

            CharacterInfo characterInfo = FindCharacterInfo(characterName);
            if (characterInfo == null)
                return null;

            bool preferSpine = IsSpineCharacter(characterInfo);
            visualCache = new CharacterAnimationVisualCache();
            HashSet<string> seenNames = new HashSet<string>(StringComparer.Ordinal);
            if (preferSpine)
            {
                CollectAnimationDurationsFromSpine(characterInfo, visualCache._durationByAnimationName, seenNames);
                CollectAnimationDurationsFromSprite(characterInfo, visualCache._durationByAnimationName, seenNames);
            }
            else
            {
                CollectAnimationDurationsFromSprite(characterInfo, visualCache._durationByAnimationName, seenNames);
                CollectAnimationDurationsFromSpine(characterInfo, visualCache._durationByAnimationName, seenNames);
            }

            s_visualCacheByCharacterName[characterName] = visualCache;
            return visualCache;
        }

        private static void CollectAnimationDurationsFromSprite(CharacterInfo characterInfo, Dictionary<string, float> durationsByName, HashSet<string> seenNames)
        {
            SpriteSheetAnimationData[] animations = characterInfo?._actionData?._spriteSheetPack?._spriteSheetAnimations;
            if (animations == null)
                return;

            for (int i = 0; i < animations.Length; i++)
            {
                SpriteSheetAnimationData animation = animations[i];
                string animationName = animation != null ? animation._name : string.Empty;
                if (string.IsNullOrWhiteSpace(animationName) || seenNames.Add(animationName) == false)
                    continue;

                durationsByName[animationName] = animation != null ? Mathf.Max(0f, animation.getTotalDuration()) : 0f;
            }
        }

        private static void CollectAnimationDurationsFromSpine(CharacterInfo characterInfo, Dictionary<string, float> durationsByName, HashSet<string> seenNames)
        {
            SkeletonData skeletonData = ResolveSkeletonData(characterInfo != null ? characterInfo._renderPrefab : null);
            ExposedList<Spine.Animation> animations = skeletonData != null ? skeletonData.Animations : default;
            if (animations == null || animations.Items == null)
                return;

            for (int i = 0; i < animations.Count; i++)
            {
                Spine.Animation animation = animations.Items[i];
                string animationName = animation != null ? animation.Name : string.Empty;
                if (string.IsNullOrWhiteSpace(animationName) || seenNames.Add(animationName) == false)
                    continue;

                durationsByName[animationName] = animation != null ? Mathf.Max(0f, animation.Duration) : 0f;
            }
        }

        private static void CollectSpriteAnimationItems(CharacterInfo characterInfo, List<AnimationCandidate> candidates, HashSet<string> seenNames)
        {
            SpriteSheetPack spriteSheetPack = characterInfo?._actionData?._spriteSheetPack;
            SpriteSheetAnimationData[] animations = spriteSheetPack != null ? spriteSheetPack._spriteSheetAnimations : null;
            if (animations == null || candidates == null || seenNames == null)
                return;

            string sourceName = spriteSheetPack != null ? spriteSheetPack.name : "SpriteSheetPack";
            for (int i = 0; i < animations.Length; i++)
            {
                SpriteSheetAnimationData animation = animations[i];
                string animationName = animation != null ? animation._name : string.Empty;
                if (string.IsNullOrWhiteSpace(animationName) || seenNames.Add(animationName) == false)
                    continue;

                float duration = animation != null ? animation.getTotalDuration() : 0f;
                candidates.Add(new AnimationCandidate(
                    new SearchableKeySelectorItem(animationName, animationName, $"Sprite | {sourceName}"),
                    duration));
            }
        }

        private static void CollectSpineAnimationItems(CharacterInfo characterInfo, List<AnimationCandidate> candidates, HashSet<string> seenNames)
        {
            GameObject renderPrefab = characterInfo != null ? characterInfo._renderPrefab : null;
            if (renderPrefab == null || candidates == null || seenNames == null)
                return;

            SkeletonData skeletonData = ResolveSkeletonData(renderPrefab);
            ExposedList<Spine.Animation> animations = skeletonData != null ? skeletonData.Animations : default;
            if (animations == null || animations.Items == null)
                return;

            string sourceName = renderPrefab.name;
            for (int i = 0; i < animations.Count; i++)
            {
                Spine.Animation animation = animations.Items[i];
                string animationName = animation != null ? animation.Name : string.Empty;
                if (string.IsNullOrWhiteSpace(animationName) || seenNames.Add(animationName) == false)
                    continue;

                float duration = animation != null ? animation.Duration : 0f;
                candidates.Add(new AnimationCandidate(
                    new SearchableKeySelectorItem(animationName, animationName, $"Spine | {sourceName}"),
                    duration));
            }
        }

        private static bool IsSpineCharacter(CharacterInfo characterInfo)
        {
            GameObject renderPrefab = characterInfo != null ? characterInfo._renderPrefab : null;
            if (renderPrefab == null)
                return false;

            return renderPrefab.GetComponentInChildren<SkeletonAnimation>(true) != null;
        }

        private static SkeletonData ResolveSkeletonData(GameObject renderPrefab)
        {
            if (renderPrefab == null)
                return null;

            SpineAnimationDesc animationDesc = renderPrefab.GetComponentInChildren<SpineAnimationDesc>(true);
            if (animationDesc != null)
            {
                SkeletonData skeletonData = animationDesc.GetSkeletonData();
                if (skeletonData != null)
                    return skeletonData;
            }

            SkeletonAnimation skeletonAnimation = renderPrefab.GetComponentInChildren<SkeletonAnimation>(true);
            if (skeletonAnimation == null)
                return null;

            SkeletonDataAsset skeletonDataAsset = skeletonAnimation.SkeletonDataAsset;
            if (skeletonDataAsset != null)
                return skeletonDataAsset.GetSkeletonData(true);

            Skeleton skeleton = skeletonAnimation.Skeleton;
            return skeleton != null ? skeleton.Data : null;
        }

        private static CharacterInfo FindCharacterInfo(string characterName)
        {
            if (string.IsNullOrWhiteSpace(characterName))
                return null;

            if (s_characterInfoByName.TryGetValue(characterName, out CharacterInfo cachedCharacterInfo))
                return cachedCharacterInfo;

            string[] assetGuids = AssetDatabase.FindAssets($"t:{nameof(CharacterInfoData)}");
            for (int i = 0; i < assetGuids.Length; i++)
            {
                string assetPath = AssetDatabase.GUIDToAssetPath(assetGuids[i]);
                CharacterInfoData asset = AssetDatabase.LoadAssetAtPath<CharacterInfoData>(assetPath);
                if (asset == null)
                    continue;

                CharacterInfo characterInfo = asset.FindCharacterInfo(characterName);
                if (characterInfo != null)
                {
                    s_characterInfoByName[characterName] = characterInfo;
                    return characterInfo;
                }
            }

            return null;
        }

        private static GUIStyle GetDurationLabelStyle(bool isSelected)
        {
            if (s_durationLabelStyle == null)
            {
                s_durationLabelStyle = new GUIStyle(EditorStyles.miniLabel)
                {
                    alignment = TextAnchor.UpperRight,
                    clipping = TextClipping.Clip,
                    wordWrap = false
                };
            }

            s_durationLabelStyle.normal.textColor = isSelected ? new Color(1f, 1f, 1f, 0.82f) : new Color(1f, 1f, 1f, 0.68f);
            return s_durationLabelStyle;
        }

        private static void ClearEditorCaches()
        {
            s_characterInfoByName.Clear();
            s_visualCacheByCharacterName.Clear();
        }

        private static int CompareCandidates(AnimationCandidate left, AnimationCandidate right)
        {
            return string.Compare(left._item._label, right._item._label, StringComparison.OrdinalIgnoreCase);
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

            string clipPath = clipProperty.propertyPath;
            int clipMarkerIndex = clipPath.LastIndexOf("._clips.Array.data[", StringComparison.Ordinal);
            if (clipMarkerIndex < 0)
                return null;

            string trackPath = clipPath.Substring(0, clipMarkerIndex);
            int childTrackMarkerIndex = trackPath.LastIndexOf("._childTracks.Array.data[", StringComparison.Ordinal);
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