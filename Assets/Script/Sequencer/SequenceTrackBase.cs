using System;
using UnityEngine;

namespace GameFramework
{
    [Serializable]
    public abstract class SequenceTrackBase
    {
        public string _name = "New Track";
        public bool _mute = false;

        public abstract float GetTrackEndTime();
        public abstract void Evaluate(SequenceContext context, double previousTime, double currentTime);

        public virtual void Complete(SequenceContext context, double sequenceTime, SequencePlaybackDirection direction)
        {
            Stop(context, sequenceTime);
        }

        public abstract void Stop(SequenceContext context, double currentTime);
    }

    [Serializable]
    public abstract class SequenceClipTrackBase<TClip> : SequenceTrackBase
        where TClip : SequenceClipBase
    {
        protected abstract TClip[] ClipItems { get; }

        public override float GetTrackEndTime()
        {
            TClip[] clips = ClipItems;
            if (clips == null || clips.Length == 0)
                return 0f;

            double endTime = 0d;
            for (int i = 0; i < clips.Length; i++)
            {
                TClip clip = clips[i];
                if (clip == null)
                    continue;

                endTime = Math.Max(endTime, clip.EndTime);
            }

            return (float)endTime;
        }

        public override void Evaluate(SequenceContext context, double previousTime, double currentTime)
        {
            TClip[] clips = ClipItems;
            if (clips == null || clips.Length == 0)
                return;

            SequencePlaybackDirection direction = currentTime > previousTime
                ? SequencePlaybackDirection.Forward
                : currentTime < previousTime
                    ? SequencePlaybackDirection.Backward
                    : SequencePlaybackDirection.None;

            if (direction == SequencePlaybackDirection.None)
            {
                EvaluateStaticTime(clips, context, previousTime, currentTime, direction);
                return;
            }

            for (int i = 0; i < clips.Length; i++)
            {
                TClip clip = clips[i];
                if (clip == null)
                    continue;

                bool excludeForwardClipStartsAtPreviousTime = direction == SequencePlaybackDirection.Forward
                    && context != null
                    && context._excludeForwardClipStartsAtPreviousTime;
                bool excludeForwardClipStartsAtCurrentTime = direction == SequencePlaybackDirection.Forward
                    && context != null
                    && context._excludeForwardClipStartsAtCurrentTime;
                bool wasPlaying = clip.IsTimeInRange(previousTime, excludeForwardClipStartsAtPreviousTime);
                bool isPlaying = clip.IsTimeInRange(currentTime, excludeForwardClipStartsAtCurrentTime);
                bool crossedStart = clip.CrossesStart(previousTime, currentTime, excludeForwardClipStartsAtPreviousTime, excludeForwardClipStartsAtCurrentTime);
                bool crossedEnd = clip.CrossesEnd(previousTime, currentTime);
                bool hasEvaluation = false;
                SequenceClipEvaluation evaluation = default;

                if (direction == SequencePlaybackDirection.Forward)
                {
                    if (!wasPlaying && (isPlaying || crossedStart))
                        OnClipEnter(context, clip, GetOrBuildEvaluation(ref hasEvaluation, ref evaluation, clip, previousTime, currentTime, direction));

                    if (isPlaying)
                        OnClipUpdate(context, clip, GetOrBuildEvaluation(ref hasEvaluation, ref evaluation, clip, previousTime, currentTime, direction));

                    if ((wasPlaying || crossedStart) && crossedEnd)
                        OnClipExit(context, clip, GetOrBuildEvaluation(ref hasEvaluation, ref evaluation, clip, previousTime, currentTime, direction));
                }
                else
                {
                    if (!wasPlaying && crossedEnd)
                        OnClipEnter(context, clip, GetOrBuildEvaluation(ref hasEvaluation, ref evaluation, clip, previousTime, currentTime, direction));

                    if (isPlaying)
                        OnClipUpdate(context, clip, GetOrBuildEvaluation(ref hasEvaluation, ref evaluation, clip, previousTime, currentTime, direction));

                    if ((wasPlaying || crossedEnd) && crossedStart)
                        OnClipExit(context, clip, GetOrBuildEvaluation(ref hasEvaluation, ref evaluation, clip, previousTime, currentTime, direction));
                }
            }
        }

        public override void Complete(SequenceContext context, double sequenceTime, SequencePlaybackDirection direction)
        {
            TClip[] clips = ClipItems;
            if (clips == null || clips.Length == 0)
                return;

            bool excludeClipStartsAtCurrentTime = context != null && context._excludeForwardClipStartsAtCurrentTime;

            for (int i = 0; i < clips.Length; i++)
            {
                TClip clip = clips[i];
                if (clip == null || clip.IsTimeInRange(sequenceTime, excludeClipStartsAtCurrentTime) == false)
                    continue;

                OnClipExit(context, clip, BuildEvaluation(clip, sequenceTime, sequenceTime, direction));
            }
        }

        public override void Stop(SequenceContext context, double currentTime)
        {
            TClip[] clips = ClipItems;
            if (clips == null || clips.Length == 0)
                return;

            bool excludeClipStartsAtCurrentTime = context != null && context._excludeForwardClipStartsAtCurrentTime;

            for (int i = 0; i < clips.Length; i++)
            {
                TClip clip = clips[i];
                if (clip == null || clip.IsTimeInRange(currentTime, excludeClipStartsAtCurrentTime) == false)
                    continue;

                OnClipExit(context, clip, BuildEvaluation(clip, currentTime, currentTime, SequencePlaybackDirection.None));
            }
        }

        protected virtual void OnClipEnter(SequenceContext context, TClip clip, SequenceClipEvaluation evaluation)
        {
            clip.OnEnter(context, evaluation);
        }

        protected virtual void OnClipUpdate(SequenceContext context, TClip clip, SequenceClipEvaluation evaluation)
        {
            clip.OnUpdate(context, evaluation);
        }

        protected virtual void OnClipExit(SequenceContext context, TClip clip, SequenceClipEvaluation evaluation)
        {
            clip.OnExit(context, evaluation);
        }

        protected SequenceClipEvaluation BuildEvaluation(TClip clip, double previousTime, double currentTime, SequencePlaybackDirection direction)
        {
            double startTime = clip.StartTime;
            double duration = clip.Duration;
            double previousLocalTime = duration > 0d ? Mathf.Clamp((float)(previousTime - startTime), 0f, (float)duration) : 0d;
            double currentLocalTime = duration > 0d ? Mathf.Clamp((float)(currentTime - startTime), 0f, (float)duration) : 0d;
            double deltaTime = currentTime - previousTime;

            return new SequenceClipEvaluation(previousTime, currentTime, previousLocalTime, currentLocalTime, deltaTime, direction);
        }

        private void EvaluateStaticTime(TClip[] clips, SequenceContext context, double previousTime, double currentTime, SequencePlaybackDirection direction)
        {
            bool excludeClipStartsAtCurrentTime = context != null && context._excludeForwardClipStartsAtCurrentTime;

            for (int i = 0; i < clips.Length; i++)
            {
                TClip clip = clips[i];
                if (clip == null)
                    continue;

                bool wasActive = clip.IsTimeInRange(previousTime, excludeClipStartsAtCurrentTime);
                bool isActive = clip.IsTimeInRange(currentTime, excludeClipStartsAtCurrentTime);
                bool hasEvaluation = false;
                SequenceClipEvaluation evaluation = default;

                if (!wasActive && isActive)
                    OnClipEnter(context, clip, GetOrBuildEvaluation(ref hasEvaluation, ref evaluation, clip, previousTime, currentTime, direction));

                if (isActive)
                    OnClipUpdate(context, clip, GetOrBuildEvaluation(ref hasEvaluation, ref evaluation, clip, previousTime, currentTime, direction));

                if (wasActive && !isActive)
                    OnClipExit(context, clip, GetOrBuildEvaluation(ref hasEvaluation, ref evaluation, clip, previousTime, currentTime, direction));
            }
        }

        private SequenceClipEvaluation GetOrBuildEvaluation(ref bool hasEvaluation, ref SequenceClipEvaluation evaluation, TClip clip, double previousTime, double currentTime, SequencePlaybackDirection direction)
        {
            if (hasEvaluation)
                return evaluation;

            evaluation = BuildEvaluation(clip, previousTime, currentTime, direction);
            hasEvaluation = true;
            return evaluation;
        }
    }
}