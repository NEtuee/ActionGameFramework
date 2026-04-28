using System;
using UnityEngine;

namespace GameFramework
{
    [Serializable]
    public sealed class BindingDebugLogClip : SequenceClipBase
    {
        [TextArea]
        public string _message = "Binding Debug";
        public bool _logOnEnter = true;
        public bool _logOnExit = true;
        public bool _logOnUpdate = false;

        public override void OnEnter(SequenceContext context, SequenceClipEvaluation evaluation)
        {
            if (_logOnEnter == false)
                return;

            SequenceBindingTrackContext bindingContext = context as SequenceBindingTrackContext;
            Debug.Log($"[Sequence] Enter BindingDebugClip: {_message} [target: {BuildTargetLabel(bindingContext)}] [dir: {evaluation._direction}] [time: {evaluation._currentSequenceTime:F3}]", bindingContext?._targetGameObject);
        }

        public override void OnUpdate(SequenceContext context, SequenceClipEvaluation evaluation)
        {
            if (_logOnUpdate == false)
                return;

            SequenceBindingTrackContext bindingContext = context as SequenceBindingTrackContext;
            Debug.Log($"[Sequence] Update BindingDebugClip: {_message} [target: {BuildTargetLabel(bindingContext)}] [local: {evaluation._currentLocalTime:F3}] [sequence: {evaluation._currentSequenceTime:F3}] [dir: {evaluation._direction}]", bindingContext?._targetGameObject);
        }

        public override void OnExit(SequenceContext context, SequenceClipEvaluation evaluation)
        {
            if (_logOnExit == false)
                return;

            SequenceBindingTrackContext bindingContext = context as SequenceBindingTrackContext;
            Debug.Log($"[Sequence] Exit BindingDebugClip: {_message} [target: {BuildTargetLabel(bindingContext)}] [dir: {evaluation._direction}] [time: {evaluation._currentSequenceTime:F3}]", bindingContext?._targetGameObject);
        }

        private static string BuildTargetLabel(SequenceBindingTrackContext context)
        {
            if (context == null)
                return "None";
            if (context._targetActor != null)
                return $"Actor:{context._targetActor.name}";
            if (context._targetGameObject != null)
                return $"GameObject:{context._targetGameObject.name}";
            if (context._targetObject is UnityEngine.Object unityObject)
                return $"Object:{unityObject.name}";

            return context._targetObject != null ? context._targetObject.GetType().Name : "None";
        }
    }

    [Serializable]
    [SequenceBindingChildTrack(typeof(GameObjectBindingTrack))]
    public sealed class BindingDebugLogTrack : SequenceClipTrackBase<BindingDebugLogClip>
    {
        [SerializeField]
        private BindingDebugLogClip[] _clips = null;

        public BindingDebugLogClip[] Clips => _clips;
        protected override BindingDebugLogClip[] ClipItems => _clips;

        public BindingDebugLogTrack()
        {
            _name = "Binding Debug Log";
        }
    }
}