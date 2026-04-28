using System.Collections.Generic;
using UnityEngine;

namespace GameFramework
{
    public enum CooltimeSourceType
    {
        Action,
        Skill,
        AI,
        AILogic,
        GameEvent,
        Other,
    }

    public readonly struct CooltimeKey : System.IEquatable<CooltimeKey>
    {
        public readonly ulong _key;
        public readonly CooltimeSourceType _sourceType;

        public CooltimeKey(ulong key, CooltimeSourceType sourceType)
        {
            _key = key;
            _sourceType = sourceType;
        }

        public bool Equals(CooltimeKey other)
        {
            return _key == other._key && _sourceType == other._sourceType;
        }

        public override bool Equals(object obj)
        {
            return obj is CooltimeKey other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = _key.GetHashCode();
                hash = (hash * 397) ^ (int)_sourceType;
                return hash;
            }
        }
    }

    public class CooltimeActorComponent : ActorComponentBase
    {
        public override ActorComponentType GetActorComponentType() => ActorComponentType.Cooltime;

        private readonly Dictionary<CooltimeKey, float> _cooltimeEndTimes = new Dictionary<CooltimeKey, float>();

        public override void OnInitialize()
        {
            _cooltimeEndTimes.Clear();
        }

        public override void OnRelease()
        {
            _cooltimeEndTimes.Clear();
        }

        public void StartCooltime(ulong key, float duration, CooltimeSourceType sourceType)
        {
            if (duration <= 0f)
            {
                _cooltimeEndTimes.Remove(new CooltimeKey(key, sourceType));
                return;
            }

            _cooltimeEndTimes[new CooltimeKey(key, sourceType)] = GameMaster.Instance._globalTimer.CurrentGlobalTimeF + duration;
        }

        public bool IsCooltimeReady(ulong key, CooltimeSourceType sourceType)
        {
            CooltimeKey cooltimeKey = new CooltimeKey(key, sourceType);
            if (_cooltimeEndTimes.TryGetValue(cooltimeKey, out float endTime) == false)
                return true;

            float remaining = endTime - GameMaster.Instance._globalTimer.CurrentGlobalTimeF;
            if (remaining <= 0f)
            {
                _cooltimeEndTimes.Remove(cooltimeKey);
                return true;
            }

            return false;
        }

        public float GetCooltimeRemaining(ulong key, CooltimeSourceType sourceType)
        {
            if (_cooltimeEndTimes.TryGetValue(new CooltimeKey(key, sourceType), out float endTime) == false)
                return 0f;

            return Mathf.Max(0f, endTime - GameMaster.Instance._globalTimer.CurrentGlobalTimeF);
        }
    }
}
