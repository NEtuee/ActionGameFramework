using System.Collections.Generic;
using UnityEngine;

namespace GameFramework
{
    public enum EffectPositionType
    {
        Self,
        Target,
    }

    public class EffectManager
    {
        private class SpriteEffect
        {
            public SpriteRenderer _effectPrefab;
            public AnimationPlayer _animationPlayer;
            public float _duration;
            public Vector3 _baseScale;
        }

        private class EffectInstance
        {
            public GameObject _gameObject;
            public ParticleSystem[] _particleSystems;
            public EffectPool _pool;
            public Vector3 _baseScale;
        }

        private class EffectPool
        {
            private readonly GameObject _prefab;
            private readonly Stack<EffectInstance> _poolStack = new Stack<EffectInstance>();

            public EffectPool(GameObject prefab)
            {
                _prefab = prefab;
            }

            public void Prewarm(int count)
            {
                if (count <= 0 || _prefab == null)
                    return;

                for (int i = 0; i < count; i++)
                {
                    EffectInstance instance = CreateInstance();
                    if (instance == null)
                        break;
                    _poolStack.Push(instance);
                }
            }

            public EffectInstance Get()
            {
                if (_poolStack.Count > 0)
                {
                    EffectInstance instance = _poolStack.Pop();
                    instance._gameObject.SetActive(true);
                    return instance;
                }

                EffectInstance newInstance = CreateInstance();
                newInstance._gameObject.SetActive(true);
                return newInstance;
            }

            public void Return(EffectInstance instance)
            {
                if (instance == null || instance._gameObject == null)
                    return;

                if (instance._particleSystems != null)
                {
                    for (int i = 0; i < instance._particleSystems.Length; i++)
                    {
                        if (instance._particleSystems[i] != null)
                            instance._particleSystems[i].Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                    }
                }

                instance._gameObject.transform.SetParent(null);
                instance._gameObject.SetActive(false);
                _poolStack.Push(instance);
            }

            private EffectInstance CreateInstance()
            {
                if (_prefab == null)
                    return null;

                GameObject obj = GameObject.Instantiate(_prefab);
                ParticleSystem[] systems = obj.GetComponentsInChildren<ParticleSystem>(true);
                if (systems == null || systems.Length == 0)
                {
                    DebugUtill.Assert(false, $"VFX 프리팹에 ParticleSystem이 없습니다. [name: {_prefab.name}]");
                    GameObject.Destroy(obj);
                    return null;
                }

                obj.SetActive(false);
                return new EffectInstance
                {
                    _gameObject = obj,
                    _particleSystems = systems,
                    _pool = this,
                    _baseScale = obj.transform.localScale,
                };
            }
        }

        private readonly SimplePool<SpriteEffect> _spriteEffectPool;
        private readonly List<SpriteEffect> _activeSpriteEffects = new List<SpriteEffect>();

        private EffectInfoData _effectInfoData;
        private readonly Dictionary<uint, EffectInfo> _effectInfoMap = new Dictionary<uint, EffectInfo>();
        private readonly Dictionary<uint, EffectPool> _effectPools = new Dictionary<uint, EffectPool>();
        private readonly List<EffectInstance> _activeEffectInstances = new List<EffectInstance>();

        public EffectManager()
        {
            _spriteEffectPool = new SimplePool<SpriteEffect>(CreateEffectObjectInner, ReturnEffectObjectInner);
        }

        public void Initialize(EffectInfoData effectInfoData)
        {
            _effectInfoData = effectInfoData;
            BuildEffectPools();
        }

        public void CreateSpriteEffect(ActorBase actorBase, GameEventData_CreateSpriteEffect createEffectData)
        {
            Vector3 position = GetEffectPosition(actorBase, createEffectData);
            position += (Vector3)createEffectData._offset;

            TryCreateSpriteEffect(
                createEffectData._animationData,
                createEffectData._animationName,
                position,
                Quaternion.Euler(0f, 0f, createEffectData._rotation.Resolve(actorBase)),
                createEffectData._flip,
                createEffectData._duration.Resolve(actorBase),
                10,
                null);
        }

        public bool CreateEffect(string key, Vector3 position, Quaternion rotation, Transform parent = null)
        {
            if (string.IsNullOrWhiteSpace(key))
                return false;

            uint keyHash = MathEx.ComputeHash(key);
            return CreateEffect(keyHash, position, rotation, false, parent);
        }

        public bool CreateEffect(uint keyHash, Vector3 position, Quaternion rotation, Transform parent = null)
        {
            return CreateEffect(keyHash, position, rotation, false, parent);
        }

        public bool CreateEffect(uint keyHash, Vector3 position, Quaternion rotation, bool flipX, Transform parent = null)
        {
            if (_effectInfoMap.TryGetValue(keyHash, out EffectInfo effectInfo) == false)
            {
                DebugUtill.Assert(false, $"등록되지 않은 이펙트 키입니다. [keyHash: {keyHash}]");
                return false;
            }

            switch (effectInfo._effectType)
            {
                case EffectType.Particle:
                    return CreateParticleEffect(effectInfo, position, rotation, false, parent);

                case EffectType.Sprite:
                    return TryCreateSpriteEffect(effectInfo._spriteSheetPack, effectInfo._animationName, position, rotation, flipX, effectInfo._duration, effectInfo._sortingOrder, parent);
            }

            DebugUtill.Assert(false, $"알 수 없는 이펙트 타입입니다. [keyHash: {keyHash}] [EffectType: {effectInfo._effectType}]");
            return false;
        }

        private bool CreateParticleEffect(EffectInfo effectInfo, Vector3 position, Quaternion rotation, bool flipX, Transform parent)
        {
            if (effectInfo == null)
                return false;

            if (_effectPools.TryGetValue(effectInfo._keyHash, out EffectPool pool) == false)
            {
                DebugUtill.Assert(false, $"파티클 이펙트 풀이 없습니다. [keyHash: {effectInfo._keyHash}]");
                return false;
            }

            EffectInstance instance = pool.Get();
            if (instance == null || instance._gameObject == null || instance._particleSystems == null)
                return false;

            instance._gameObject.transform.SetParent(parent);
            instance._gameObject.transform.position = position;
            instance._gameObject.transform.rotation = rotation;
            instance._gameObject.transform.localScale = GetEffectScale(instance._baseScale, flipX);

            for (int i = 0; i < instance._particleSystems.Length; i++)
            {
                instance._particleSystems[i].Clear(true);
                instance._particleSystems[i].Play(true);
            }

            _activeEffectInstances.Add(instance);

            return true;
        }

        private bool TryCreateSpriteEffect(SpriteSheetPack spriteSheetPack, string animationName, Vector3 position, Quaternion rotation, bool flipX, float duration, int sortingOrder, Transform parent)
        {
            if (spriteSheetPack == null || string.IsNullOrWhiteSpace(animationName))
                return false;

            SpriteSheetAnimationData animationData = spriteSheetPack.FindAnimationData(animationName);
            if (animationData == null)
            {
                DebugUtill.Assert(false, $"스프라이트 이펙트 애니메이션을 찾을 수 없습니다. [AnimationName: {animationName}]");
                return false;
            }

            SpriteEffect effect = _spriteEffectPool.Get();
            if (effect == null || effect._effectPrefab == null || effect._animationPlayer == null)
                return false;

            effect._animationPlayer.ChangeAnimation(animationData);
            effect._effectPrefab.gameObject.SetActive(true);
            effect._effectPrefab.transform.SetParent(parent);
            effect._effectPrefab.transform.position = position;
            effect._effectPrefab.transform.rotation = rotation;
            effect._effectPrefab.sortingOrder = sortingOrder;
            effect._effectPrefab.flipX = animationData._flip ? !flipX : flipX;
            effect._effectPrefab.sprite = effect._animationPlayer.GetCurrentSprite();
            effect._effectPrefab.sortingLayerName = "Effect";
            effect._duration = duration;

            _activeSpriteEffects.Add(effect);
            return true;
        }

        private static Vector3 GetEffectScale(Vector3 baseScale, bool flipX)
        {
            float absX = Mathf.Abs(baseScale.x);
            baseScale.x = flipX ? -absX : absX;
            return baseScale;
        }

        public void ReleaseAllEffects()
        {
            for (int i = 0; i < _activeSpriteEffects.Count; i++)
            {
                _spriteEffectPool.Return(_activeSpriteEffects[i]);
            }
            _activeSpriteEffects.Clear();

            for (int i = 0; i < _activeEffectInstances.Count; i++)
            {
                ReturnEffectInstance(_activeEffectInstances[i]);
            }
            _activeEffectInstances.Clear();
        }

        public void OnUpdateFrame(float deltaTime)
        {
            for (int i = _activeSpriteEffects.Count - 1; i >= 0; --i)
            {
                var effect = _activeSpriteEffects[i];
                effect._animationPlayer.OnUpdateAnimation(deltaTime);
                effect._effectPrefab.sprite = effect._animationPlayer.GetCurrentSprite();

                bool isEffectEnd = effect._animationPlayer._isAnimationEnd;
                if (effect._duration > 0.0f)
                {
                    effect._duration -= deltaTime;
                    if (effect._duration <= 0.0f)
                        isEffectEnd = true;
                }

                if (isEffectEnd)
                {
                    _spriteEffectPool.Return(effect);
                    _activeSpriteEffects.RemoveAt(i);
                }
            }

            for (int i = _activeEffectInstances.Count - 1; i >= 0; --i)
            {
                var instance = _activeEffectInstances[i];
                if (IsEffectAlive(instance._particleSystems) == false)
                {
                    ReturnEffectInstance(instance);
                    _activeEffectInstances.RemoveAt(i);
                }
            }
        }

        private void BuildEffectPools()
        {
            _effectInfoMap.Clear();
            _effectPools.Clear();

            if (_effectInfoData == null || _effectInfoData._effectInfos == null)
                return;

            foreach (var info in _effectInfoData._effectInfos)
            {
                if (info == null || info.IsValid() == false)
                    continue;

                _effectInfoMap[info._keyHash] = info;

                if (info._effectType == EffectType.Particle)
                {
                    EffectPool pool = new EffectPool(info._prefab);
                    pool.Prewarm(info._prewarmCount);
                    _effectPools[info._keyHash] = pool;
                }
            }
        }

        private static SpriteEffect CreateEffectObjectInner()
        {
            SpriteEffect newEffect = new SpriteEffect();
            newEffect._animationPlayer = new AnimationPlayer();
            newEffect._animationPlayer.Initialize();

            GameObject effectObject = new GameObject("SpriteEffect");
            newEffect._effectPrefab = effectObject.AddComponent<SpriteRenderer>();
            newEffect._effectPrefab.sortingOrder = 10;
            newEffect._baseScale = effectObject.transform.localScale;

            return newEffect;
        }

        private static void ReturnEffectObjectInner(SpriteEffect effect)
        {
            effect._effectPrefab.transform.SetParent(null);
            effect._effectPrefab.transform.localScale = effect._baseScale;
            effect._effectPrefab.gameObject.SetActive(false);
            effect._effectPrefab.sprite = null;
            effect._effectPrefab.flipX = false;
            effect._effectPrefab.sortingOrder = 10;
            effect._animationPlayer.Initialize();
            effect._duration = 0f;
        }

        private static bool IsEffectAlive(ParticleSystem[] systems)
        {
            if (systems == null || systems.Length == 0)
                return false;

            for (int i = 0; i < systems.Length; i++)
            {
                if (systems[i] == null)
                    continue;

                if (systems[i].IsAlive(true))
                    return true;

                if (systems[i].particleCount > 0)
                    return true;
            }

            return false;
        }

        private static void ReturnEffectInstance(EffectInstance instance)
        {
            if (instance == null)
                return;

            instance._pool?.Return(instance);
        }

        private Vector3 GetEffectPosition(ActorBase actorBase, GameEventData_CreateSpriteEffect createEffectData)
        {
            switch (createEffectData._positionType)
            {
                case EffectPositionType.Self:
                    return actorBase._transform.position;
                case EffectPositionType.Target:
                    {
                        TargetActorComponent targetComponent = actorBase.GetActorComponent<TargetActorComponent>();
                        ActorBase targetActor = targetComponent != null ? targetComponent.GetEffectiveTargetActor() : null;
                        if (targetActor == null)
                            return actorBase._transform.position;

                        return targetActor._transform.position;
                    }
            }

            DebugUtill.Assert(false, "알 수 없는 이펙트 위치 타입");
            return actorBase._transform.position;
        }
    }
}
