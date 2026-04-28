using System;
using UnityEngine;

namespace GameFramework
{
    [Serializable]
    public sealed class GameObjectTranslationClip : SequenceClipBase
    {
        public float _defaultX = 0f;
        public float _defaultY = 0f;
        [SerializeField]
        private SequenceFloatKeyframe[] _xKeys = null;
        [SerializeField]
        private SequenceFloatKeyframe[] _yKeys = null;

        public SequenceFloatKeyframe[] XKeys => _xKeys;
        public SequenceFloatKeyframe[] YKeys => _yKeys;

        public override void OnEnter(SequenceContext context, SequenceClipEvaluation evaluation)
        {
            Apply(context, evaluation);
        }

        public override void OnUpdate(SequenceContext context, SequenceClipEvaluation evaluation)
        {
            Apply(context, evaluation);
        }

        public override void OnExit(SequenceContext context, SequenceClipEvaluation evaluation)
        {
            Apply(context, evaluation);
        }

        private void Apply(SequenceContext context, SequenceClipEvaluation evaluation)
        {
            SequenceBindingTrackContext bindingContext = context as SequenceBindingTrackContext;
            GameObject targetGameObject = bindingContext?._targetGameObject;
            if (targetGameObject == null)
                return;

            Transform targetTransform = targetGameObject.transform;
            Vector3 currentPosition = targetTransform.position;
            float positionX = SequenceKeyframeUtility.SampleFloat(_xKeys, evaluation._currentLocalTime, _defaultX);
            float positionY = SequenceKeyframeUtility.SampleFloat(_yKeys, evaluation._currentLocalTime, _defaultY);
            if (Mathf.Abs(currentPosition.x - positionX) <= 0.001f && Mathf.Abs(currentPosition.y - positionY) <= 0.001f)
                return;

            targetTransform.position = new Vector3(positionX, positionY, currentPosition.z);
        }
    }

    [Serializable]
    [SequenceBindingChildTrack(typeof(GameObjectBindingTrack))]
    public sealed class GameObjectTranslationTrack : SequenceClipTrackBase<GameObjectTranslationClip>
    {
        [SerializeField]
        private GameObjectTranslationClip[] _clips = null;

        public GameObjectTranslationClip[] Clips => _clips;
        protected override GameObjectTranslationClip[] ClipItems => _clips;

        public GameObjectTranslationTrack()
        {
            _name = "GameObject Translation";
        }
    }
}