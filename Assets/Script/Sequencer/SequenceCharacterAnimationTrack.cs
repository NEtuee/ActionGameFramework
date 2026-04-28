using System;
using UnityEngine;

namespace GameFramework
{
    [Serializable]
    public sealed class SequenceCharacterAnimationClip : SequenceClipBase
    {
        public string _animationName = string.Empty;
        public ActorDirectionType _directionType = ActorDirectionType.Keep;
        public ActorFlipType _flipType = ActorFlipType.False;
        public bool _ignoreCollision = false;

        public override void OnEnter(SequenceContext context, SequenceClipEvaluation evaluation)
        {
            Apply(context, evaluation);
        }

        public override void OnUpdate(SequenceContext context, SequenceClipEvaluation evaluation)
        {
            ApplyPreview(context, evaluation);
        }

        public override void OnExit(SequenceContext context, SequenceClipEvaluation evaluation)
        {
            CharacterActorComponent characterComponent = ResolveCharacterComponent(context);
            characterComponent?.StopSequenceAnimation(this);

            SequenceCharacterAnimationPreviewDriver previewDriver = ResolvePreviewDriver(context);
            previewDriver?.ClearPreview();
        }

        private void Apply(SequenceContext context, SequenceClipEvaluation evaluation)
        {
            SequenceCharacterAnimationRuntimeSpec runtimeSpec = new SequenceCharacterAnimationRuntimeSpec
            {
                _animationName = _animationName,
                _actionTime = Mathf.Max(0f, (float)_duration),
                _directionType = _directionType,
                _flipType = _flipType,
                _ignoreCollision = _ignoreCollision,
            };

            CharacterActorComponent characterComponent = ResolveCharacterComponent(context);
            if (characterComponent != null)
                characterComponent.PlaySequenceAnimation(this, runtimeSpec);

            SequenceCharacterAnimationPreviewDriver previewDriver = ResolvePreviewDriver(context);
            if (previewDriver != null)
                previewDriver.ApplyPreview(runtimeSpec, (float)evaluation._currentLocalTime);
        }

        private void ApplyPreview(SequenceContext context, SequenceClipEvaluation evaluation)
        {
            SequenceCharacterAnimationPreviewDriver previewDriver = ResolvePreviewDriver(context);
            if (previewDriver == null)
                return;

            SequenceCharacterAnimationRuntimeSpec runtimeSpec = new SequenceCharacterAnimationRuntimeSpec
            {
                _animationName = _animationName,
                _actionTime = Mathf.Max(0f, (float)_duration),
                _directionType = _directionType,
                _flipType = _flipType,
                _ignoreCollision = _ignoreCollision,
            };

            previewDriver.ApplyPreview(runtimeSpec, (float)evaluation._currentLocalTime);
        }

        private static CharacterActorComponent ResolveCharacterComponent(SequenceContext context)
        {
            SequenceBindingTrackContext bindingContext = context as SequenceBindingTrackContext;
            ActorBase targetActor = bindingContext?._targetActor;
            if (targetActor == null)
                return null;

            return targetActor.GetActorComponent<CharacterActorComponent>();
        }

        private static SequenceCharacterAnimationPreviewDriver ResolvePreviewDriver(SequenceContext context)
        {
            SequenceBindingTrackContext bindingContext = context as SequenceBindingTrackContext;
            GameObject targetGameObject = bindingContext?._targetGameObject;
            if (targetGameObject == null)
                return null;

            return targetGameObject.GetComponent<SequenceCharacterAnimationPreviewDriver>();
        }
    }

    [Serializable]
    [SequenceBindingChildTrack(typeof(CharacterActorBindingTrack))]
    public sealed class SequenceCharacterAnimationTrack : SequenceClipTrackBase<SequenceCharacterAnimationClip>
    {
        [SerializeField]
        private SequenceCharacterAnimationClip[] _clips = null;

        public SequenceCharacterAnimationClip[] Clips => _clips;
        protected override SequenceCharacterAnimationClip[] ClipItems => _clips;

        public SequenceCharacterAnimationTrack()
        {
            _name = "Character Animation";
        }
    }
}