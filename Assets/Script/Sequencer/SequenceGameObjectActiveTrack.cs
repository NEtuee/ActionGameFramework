using System;
using UnityEngine;

namespace GameFramework
{
    [Serializable]
    public sealed class GameObjectActiveClip : SequenceClipBase
    {
        public bool _defaultValue = true;
        [SerializeField]
        private SequenceBoolKeyframe[] _keys = null;

        public SequenceBoolKeyframe[] Keys => _keys;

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

            bool isActive = SequenceKeyframeUtility.SampleBool(_keys, evaluation._currentLocalTime, _defaultValue);
            if (targetGameObject.activeSelf == isActive)
                return;

            targetGameObject.SetActive(isActive);
        }
    }

    [Serializable]
    [SequenceBindingChildTrack(typeof(GameObjectBindingTrack))]
    public sealed class GameObjectActiveTrack : SequenceClipTrackBase<GameObjectActiveClip>
    {
        [SerializeField]
        private GameObjectActiveClip[] _clips = null;

        public GameObjectActiveClip[] Clips => _clips;
        protected override GameObjectActiveClip[] ClipItems => _clips;

        public GameObjectActiveTrack()
        {
            _name = "GameObject Active";
        }
    }
}