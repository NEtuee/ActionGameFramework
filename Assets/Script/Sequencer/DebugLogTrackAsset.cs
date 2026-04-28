using System;
using UnityEngine;

namespace GameFramework
{
    [Serializable]
    public sealed class DebugLogClip : SequenceClipBase
    {
        [TextArea]
        public string _message = "Sequence Debug";
        public bool _logOnEnter = true;
        public bool _logOnExit = true;
        public bool _logOnUpdate = false;

        public override void OnEnter(SequenceContext context, SequenceClipEvaluation evaluation)
        {
            if (_logOnEnter == false)
                return;

            Debug.Log($"[Sequence] Enter DebugClip: {_message} [dir: {evaluation._direction}] [time: {evaluation._currentSequenceTime:F3}]", context?._ownerObject);
        }

        public override void OnUpdate(SequenceContext context, SequenceClipEvaluation evaluation)
        {
            if (_logOnUpdate == false)
                return;

            Debug.Log($"[Sequence] Update DebugClip: {_message} [local: {evaluation._currentLocalTime:F3}] [sequence: {evaluation._currentSequenceTime:F3}] [dir: {evaluation._direction}]", context?._ownerObject);
        }

        public override void OnExit(SequenceContext context, SequenceClipEvaluation evaluation)
        {
            if (_logOnExit == false)
                return;

            Debug.Log($"[Sequence] Exit DebugClip: {_message} [dir: {evaluation._direction}] [time: {evaluation._currentSequenceTime:F3}]", context?._ownerObject);
        }
    }

    [Serializable]
    public sealed class DebugLogTrack : SequenceClipTrackBase<DebugLogClip>
    {
        [SerializeField]
        private DebugLogClip[] _clips = null;

        public DebugLogClip[] Clips => _clips;
        protected override DebugLogClip[] ClipItems => _clips;
    }
}