using System;
using UnityEngine;

namespace GameFramework
{
    public enum SequencePlaybackDirection
    {
        None,
        Forward,
        Backward,
    }

    public readonly struct SequenceClipEvaluation
    {
        public readonly double _previousSequenceTime;
        public readonly double _currentSequenceTime;
        public readonly double _previousLocalTime;
        public readonly double _currentLocalTime;
        public readonly double _deltaTime;
        public readonly SequencePlaybackDirection _direction;

        public bool IsForward => _direction == SequencePlaybackDirection.Forward;
        public bool IsBackward => _direction == SequencePlaybackDirection.Backward;

        public SequenceClipEvaluation(
            double previousSequenceTime,
            double currentSequenceTime,
            double previousLocalTime,
            double currentLocalTime,
            double deltaTime,
            SequencePlaybackDirection direction)
        {
            _previousSequenceTime = previousSequenceTime;
            _currentSequenceTime = currentSequenceTime;
            _previousLocalTime = previousLocalTime;
            _currentLocalTime = currentLocalTime;
            _deltaTime = deltaTime;
            _direction = direction;
        }
    }

    [Serializable]
    public abstract class SequenceClipBase
    {
        protected const double kTimeEpsilon = 0.000001d;

        [Min(0f)]
        public float _startTime = 0f;
        [Min(0f)]
        public float _duration = 1f;

        public double StartTime => Math.Max(0d, _startTime);
        public double Duration => Math.Max(0d, _duration);
        public double EndTime => StartTime + Duration;

        public bool HasDuration => Duration > kTimeEpsilon;

        public bool IsTimeInRange(double sequenceTime)
        {
            return IsTimeInRange(sequenceTime, false);
        }

        public bool IsTimeInRange(double sequenceTime, bool excludeStartAtCurrentTime)
        {
            if (!HasDuration)
                return false;
            if (excludeStartAtCurrentTime && Math.Abs(sequenceTime - StartTime) <= kTimeEpsilon)
                return false;

            return sequenceTime >= StartTime && sequenceTime < EndTime;
        }

        public bool CrossesStart(double previousTime, double currentTime)
        {
            return CrossesStart(previousTime, currentTime, false, false);
        }

        public bool CrossesStart(double previousTime, double currentTime, bool excludeStartAtPreviousTime, bool excludeStartAtCurrentTime)
        {
            if (Math.Abs(currentTime - previousTime) <= kTimeEpsilon)
                return false;

            if (currentTime > previousTime)
            {
                bool passesPreviousBoundary = excludeStartAtPreviousTime
                    ? previousTime <= StartTime
                    : previousTime < StartTime;
                if (excludeStartAtCurrentTime)
                    return passesPreviousBoundary && currentTime > StartTime;

                return passesPreviousBoundary && currentTime >= StartTime;
            }

            bool passesPreviousBackwardBoundary = excludeStartAtPreviousTime
                ? previousTime >= StartTime
                : previousTime > StartTime;
            bool passesCurrentBackwardBoundary = excludeStartAtCurrentTime
                ? currentTime < StartTime
                : currentTime <= StartTime;
            return passesPreviousBackwardBoundary && passesCurrentBackwardBoundary;
        }

        public bool CrossesEnd(double previousTime, double currentTime)
        {
            if (!HasDuration)
                return false;

            if (Math.Abs(currentTime - previousTime) <= kTimeEpsilon)
                return false;

            if (currentTime > previousTime)
                return previousTime < EndTime && currentTime >= EndTime;

            return previousTime > EndTime && currentTime <= EndTime;
        }

        public SequencePlaybackDirection GetPlaybackDirection(double previousTime, double currentTime)
        {
            if (currentTime > previousTime)
                return SequencePlaybackDirection.Forward;
            if (currentTime < previousTime)
                return SequencePlaybackDirection.Backward;
            return SequencePlaybackDirection.None;
        }

        public virtual void OnEnter(SequenceContext context, SequenceClipEvaluation evaluation)
        {
        }

        public virtual void OnUpdate(SequenceContext context, SequenceClipEvaluation evaluation)
        {
        }

        public virtual void OnExit(SequenceContext context, SequenceClipEvaluation evaluation)
        {
        }
    }
}