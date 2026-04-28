using System;
using UnityEngine;

namespace GameFramework
{
    public enum EffectType
    {
        Particle,
        Sprite,
    }

    [Serializable]
    public class EffectInfo
    {
        public string _key = "NewEffect";
        [HideInInspector] public uint _keyHash = 0;
        public EffectType _effectType = EffectType.Particle;
        public GameObject _prefab = null;
        public int _prewarmCount = 0;
        public SpriteSheetPack _spriteSheetPack = null;
        public string _animationName = string.Empty;
        public float _duration = 0f;
        public int _sortingOrder = 10;

        public bool IsValid()
        {
            if (_keyHash == 0)
                return false;

            switch (_effectType)
            {
                case EffectType.Particle:
                    return _prefab != null;

                case EffectType.Sprite:
                    return _spriteSheetPack != null && string.IsNullOrWhiteSpace(_animationName) == false;
            }

            DebugUtill.Assert(false, $"알 수 없는 이펙트 타입입니다. [EffectType: {_effectType}]");
            return false;
        }
    }

    [CreateAssetMenu(fileName = "EffectInfoData", menuName = "Scriptable Objects/EffectInfoData")]
    public class EffectInfoData : ScriptableObject
    {
        public EffectInfo[] _effectInfos = null;

        public EffectInfo FindEffectInfo(string key)
        {
            if (string.IsNullOrWhiteSpace(key) || _effectInfos == null)
                return null;

            uint hash = MathEx.ComputeHash(key);
            return FindEffectInfo(hash);
        }

        public EffectInfo FindEffectInfo(uint keyHash)
        {
            if (_effectInfos == null)
                return null;

            foreach (var info in _effectInfos)
            {
                if (info != null && info._keyHash == keyHash)
                    return info;
            }

            return null;
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (_effectInfos == null)
                return;

            foreach (var info in _effectInfos)
            {
                if (info == null)
                    continue;

                if (!string.IsNullOrEmpty(info._key))
                    info._keyHash = MathEx.ComputeHash(info._key);
                else
                    info._keyHash = 0;

                if (info._prewarmCount < 0)
                    info._prewarmCount = 0;

                if (info._duration < 0f)
                    info._duration = 0f;
            }
        }
#endif
    }
}
