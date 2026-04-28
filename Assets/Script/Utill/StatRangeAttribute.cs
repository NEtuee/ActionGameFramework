using UnityEngine;

namespace GameFramework
{
    public sealed class StatRangeAttribute : PropertyAttribute
    {
        public readonly float _min;
        public readonly float _max;

        public StatRangeAttribute(float min, float max)
        {
            _min = min;
            _max = max;
        }
    }
}