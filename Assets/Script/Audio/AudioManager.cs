using System.Collections.Generic;
using UnityEngine;

namespace GameFramework
{
    public class AudioManager
    {
        private sealed class AudioInstance
        {
            public GameObject _gameObject;
            public AudioSource _audioSource;
            public AudioPool _pool;
        }

        private sealed class AudioPool
        {
            private readonly Transform _rootTransform;
            private readonly Stack<AudioInstance> _poolStack = new Stack<AudioInstance>();

            public AudioPool(Transform rootTransform)
            {
                _rootTransform = rootTransform;
            }

            public AudioInstance Get()
            {
                if (_poolStack.Count > 0)
                {
                    AudioInstance instance = _poolStack.Pop();
                    instance._gameObject.SetActive(true);
                    return instance;
                }

                AudioInstance newInstance = CreateInstance();
                newInstance._gameObject.SetActive(true);
                return newInstance;
            }

            public void Return(AudioInstance instance)
            {
                if (instance == null || instance._gameObject == null || instance._audioSource == null)
                    return;

                instance._audioSource.Stop();
                instance._audioSource.clip = null;
                instance._gameObject.transform.SetParent(_rootTransform, false);
                instance._gameObject.transform.localPosition = Vector3.zero;
                instance._gameObject.SetActive(false);
                _poolStack.Push(instance);
            }

            private AudioInstance CreateInstance()
            {
                GameObject gameObject = new GameObject("AudioSourceInstance");
                gameObject.transform.SetParent(_rootTransform, false);

                AudioSource audioSource = gameObject.AddComponent<AudioSource>();
                audioSource.playOnAwake = false;
                audioSource.loop = false;
                audioSource.spatialBlend = 0f;

                gameObject.SetActive(false);

                return new AudioInstance
                {
                    _gameObject = gameObject,
                    _audioSource = audioSource,
                    _pool = this,
                };
            }
        }

        private readonly Dictionary<string, AudioClip> _audioClipCache = new Dictionary<string, AudioClip>();
        private readonly List<AudioInstance> _activeInstances = new List<AudioInstance>();

        private GameObject _rootObject = null;
        private AudioPool _audioPool = null;

        public void Initialize(Transform parentTransform = null)
        {
            if (_rootObject == null)
            {
                _rootObject = new GameObject("AudioManager");
                if (parentTransform != null)
                    _rootObject.transform.SetParent(parentTransform, false);
            }

            _audioPool = new AudioPool(_rootObject.transform);
        }

        public bool PlayAudio(string resourcePath)
        {
            if (string.IsNullOrWhiteSpace(resourcePath))
                return false;

            AudioClip audioClip = LoadAudioClip(resourcePath);
            if (audioClip == null)
                return false;

            if (_audioPool == null)
                Initialize();

            AudioInstance instance = _audioPool.Get();
            if (instance == null || instance._audioSource == null)
                return false;

            instance._audioSource.clip = audioClip;
            instance._audioSource.Play();
            _activeInstances.Add(instance);
            return true;
        }

        public void OnUpdateFrame(float deltaTime)
        {
            for (int i = _activeInstances.Count - 1; i >= 0; --i)
            {
                AudioInstance instance = _activeInstances[i];
                if (instance == null || instance._audioSource == null || instance._gameObject == null)
                {
                    _activeInstances.RemoveAt(i);
                    continue;
                }

                if (instance._audioSource.isPlaying)
                    continue;

                instance._pool.Return(instance);
                _activeInstances.RemoveAt(i);
            }
        }

        public void ReleaseAll()
        {
            for (int i = _activeInstances.Count - 1; i >= 0; --i)
            {
                AudioInstance instance = _activeInstances[i];
                instance?._pool?.Return(instance);
            }

            _activeInstances.Clear();
        }

        private AudioClip LoadAudioClip(string resourcePath)
        {
            if (_audioClipCache.TryGetValue(resourcePath, out AudioClip audioClip) && audioClip != null)
                return audioClip;

            audioClip = Resources.Load<AudioClip>(resourcePath);
            if (audioClip == null)
            {
                DebugUtill.Assert(false, $"AudioClip을 찾을 수 없습니다. [ResourcePath: {resourcePath}]");
                return null;
            }

            _audioClipCache[resourcePath] = audioClip;
            return audioClip;
        }
    }
}