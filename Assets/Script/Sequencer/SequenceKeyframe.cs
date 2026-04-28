using System;
using UnityEngine;

namespace GameFramework
{
    public enum SequenceFloatInterpolationMode
    {
        Constant,
        Linear,
    }

    [Serializable]
    public sealed class SequenceBoolKeyframe
    {
        [HideInInspector]
        public int _id = 0;
        [Min(0f)]
        public float _time = 0f;
        public bool _value = false;
    }

    [Serializable]
    public sealed class SequenceFloatKeyframe
    {
        [HideInInspector]
        public int _id = 0;
        [Min(0f)]
        public float _time = 0f;
        public float _value = 0f;
        public SequenceFloatInterpolationMode _interpolation = SequenceFloatInterpolationMode.Linear;
    }

    public static class SequenceKeyframeUtility
    {
        public static bool SampleBool(SequenceBoolKeyframe[] keyframes, double localTime, bool defaultValue)
        {
            if (keyframes == null || keyframes.Length == 0)
                return defaultValue;

            int keyIndex = FindLastBoolKeyIndexAtOrBefore(keyframes, localTime);
            if (keyIndex < 0)
                return defaultValue;

            SequenceBoolKeyframe keyframe = keyframes[keyIndex];
            return keyframe != null ? keyframe._value : defaultValue;
        }

        public static float SampleFloat(SequenceFloatKeyframe[] keyframes, double localTime, float defaultValue)
        {
            if (keyframes == null || keyframes.Length == 0)
                return defaultValue;

            int previousKeyIndex = FindLastFloatKeyIndexAtOrBefore(keyframes, localTime);
            int nextKeyIndex = FindFirstFloatKeyIndexAtOrAfter(keyframes, localTime);
            SequenceFloatKeyframe previousKeyframe = previousKeyIndex >= 0 ? keyframes[previousKeyIndex] : null;
            SequenceFloatKeyframe nextKeyframe = nextKeyIndex >= 0 ? keyframes[nextKeyIndex] : null;

            if (previousKeyframe == null && nextKeyframe == null)
                return defaultValue;
            if (previousKeyframe == null)
                return defaultValue;
            if (nextKeyframe == null)
                return previousKeyframe._value;
            if (ReferenceEquals(previousKeyframe, nextKeyframe))
                return previousKeyframe._value;
            if (previousKeyframe._interpolation == SequenceFloatInterpolationMode.Constant)
                return previousKeyframe._value;

            double timeSpan = nextKeyframe._time - previousKeyframe._time;
            if (timeSpan <= 0.000001d)
                return previousKeyframe._value;

            float t = Mathf.Clamp01((float)((localTime - previousKeyframe._time) / timeSpan));
            return Mathf.Lerp(previousKeyframe._value, nextKeyframe._value, t);
        }

        private static int FindLastBoolKeyIndexAtOrBefore(SequenceBoolKeyframe[] keyframes, double localTime)
        {
            int leftIndex = 0;
            int rightIndex = keyframes.Length - 1;
            int foundIndex = -1;
            while (leftIndex <= rightIndex)
            {
                int middleIndex = leftIndex + ((rightIndex - leftIndex) >> 1);
                SequenceBoolKeyframe keyframe = keyframes[middleIndex];
                if (keyframe == null)
                {
                    rightIndex = middleIndex - 1;
                    continue;
                }

                if (keyframe._time <= localTime)
                {
                    foundIndex = middleIndex;
                    leftIndex = middleIndex + 1;
                }
                else
                {
                    rightIndex = middleIndex - 1;
                }
            }

            return foundIndex;
        }

        private static int FindLastFloatKeyIndexAtOrBefore(SequenceFloatKeyframe[] keyframes, double localTime)
        {
            int leftIndex = 0;
            int rightIndex = keyframes.Length - 1;
            int foundIndex = -1;
            while (leftIndex <= rightIndex)
            {
                int middleIndex = leftIndex + ((rightIndex - leftIndex) >> 1);
                SequenceFloatKeyframe keyframe = keyframes[middleIndex];
                if (keyframe == null)
                {
                    rightIndex = middleIndex - 1;
                    continue;
                }

                if (keyframe._time <= localTime)
                {
                    foundIndex = middleIndex;
                    leftIndex = middleIndex + 1;
                }
                else
                {
                    rightIndex = middleIndex - 1;
                }
            }

            return foundIndex;
        }

        private static int FindFirstFloatKeyIndexAtOrAfter(SequenceFloatKeyframe[] keyframes, double localTime)
        {
            int leftIndex = 0;
            int rightIndex = keyframes.Length - 1;
            int foundIndex = -1;
            while (leftIndex <= rightIndex)
            {
                int middleIndex = leftIndex + ((rightIndex - leftIndex) >> 1);
                SequenceFloatKeyframe keyframe = keyframes[middleIndex];
                if (keyframe == null)
                {
                    leftIndex = middleIndex + 1;
                    continue;
                }

                if (keyframe._time >= localTime)
                {
                    foundIndex = middleIndex;
                    rightIndex = middleIndex - 1;
                }
                else
                {
                    leftIndex = middleIndex + 1;
                }
            }

            return foundIndex;
        }
    }
}