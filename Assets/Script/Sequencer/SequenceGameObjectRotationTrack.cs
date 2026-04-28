using System;
using UnityEngine;

namespace GameFramework
{
    [Serializable]
    public sealed class GameObjectRotationClip : SequenceClipBase
    {
        public float _defaultValue = 0f;
        [SerializeField]
        private SequenceFloatKeyframe[] _keys = null;

        public SequenceFloatKeyframe[] Keys => _keys;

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
            Vector3 currentEulerAngles = targetTransform.eulerAngles;
            float rotationZ = SequenceKeyframeUtility.SampleFloat(_keys, evaluation._currentLocalTime, _defaultValue);
            if (Mathf.Abs(Mathf.DeltaAngle(currentEulerAngles.z, rotationZ)) <= 0.001f)
                return;

            targetTransform.rotation = Quaternion.Euler(currentEulerAngles.x, currentEulerAngles.y, rotationZ);
        }
    }

    [Serializable]
    [SequenceBindingChildTrack(typeof(GameObjectBindingTrack))]
    public sealed class GameObjectRotationTrack : SequenceClipTrackBase<GameObjectRotationClip>
    {
        [SerializeField]
        private GameObjectRotationClip[] _clips = null;

        public GameObjectRotationClip[] Clips => _clips;
        protected override GameObjectRotationClip[] ClipItems => _clips;

        public GameObjectRotationTrack()
        {
            _name = "GameObject Rotation";
        }
    }
}