using System;
using System.Collections.Generic;
using UnityEngine;

namespace GameFramework
{
    public enum SequencePlaybackScope
    {
        Global,
        Room,
        Invocation,
    }

    public static class SequenceBindingKeys
    {
        public const string kInvoker = "Invoker";
        public const string kPlayer = "Player";
        public const string kGlobalRoot = "GlobalRoot";
        public const string kRoomRoot = "RoomRoot";
        public const string kRoomData = "RoomData";
        public const string kGameMaster = "GameMaster";
        public const string kMainCamera = "MainCamera";
    }

    public sealed class SequenceBindingSet
    {
        private readonly Dictionary<string, object> _bindings = new Dictionary<string, object>(StringComparer.Ordinal);

        public int Count => _bindings.Count;

        public void Clear()
        {
            _bindings.Clear();
        }

        public void SetBinding(string bindingKey, object bindingValue)
        {
            if (string.IsNullOrWhiteSpace(bindingKey))
                return;

            if (bindingValue == null)
            {
                _bindings.Remove(bindingKey);
                return;
            }

            _bindings[bindingKey] = bindingValue;
        }

        public bool RemoveBinding(string bindingKey)
        {
            if (string.IsNullOrWhiteSpace(bindingKey))
                return false;

            return _bindings.Remove(bindingKey);
        }

        public bool TryGetRawBinding(string bindingKey, out object bindingValue)
        {
            bindingValue = null;
            if (string.IsNullOrWhiteSpace(bindingKey))
                return false;

            return _bindings.TryGetValue(bindingKey, out bindingValue);
        }

        public void CopyTo(SequenceBindingSet targetBindingSet)
        {
            if (targetBindingSet == null)
                return;
            if (_bindings.Count == 0)
                return;

            foreach (KeyValuePair<string, object> bindingPair in _bindings)
            {
                targetBindingSet.SetBinding(bindingPair.Key, bindingPair.Value);
            }
        }
    }

    public sealed class SequencePlaybackRequest
    {
        public SequencePlaybackScope _playbackScope = SequencePlaybackScope.Global;
        public int _roomId = -1;
        public object _roomContext = null;
        public SequenceBindingSet _globalBindings = null;
        public SequenceBindingSet _roomBindings = null;
        public SequenceBindingSet _invocationBindings = null;
        public bool _loop = false;
        public bool _useUnscaledTime = false;
        public float _playSpeed = 1f;
        public bool _ignoreStateTrackHold = false;

        public static SequencePlaybackRequest CreateGlobal(
            SequenceBindingSet globalBindings = null,
            bool loop = false,
            bool useUnscaledTime = false,
            float playSpeed = 1f,
            bool ignoreStateTrackHold = false)
        {
            return new SequencePlaybackRequest
            {
                _playbackScope = SequencePlaybackScope.Global,
                _globalBindings = globalBindings,
                _loop = loop,
                _useUnscaledTime = useUnscaledTime,
                _playSpeed = playSpeed,
                _ignoreStateTrackHold = ignoreStateTrackHold,
            };
        }

        public static SequencePlaybackRequest CreateRoom(
            int roomId,
            object roomContext = null,
            SequenceBindingSet globalBindings = null,
            SequenceBindingSet roomBindings = null,
            bool loop = false,
            bool useUnscaledTime = false,
            float playSpeed = 1f,
            bool ignoreStateTrackHold = false)
        {
            return new SequencePlaybackRequest
            {
                _playbackScope = SequencePlaybackScope.Room,
                _roomId = roomId,
                _roomContext = roomContext,
                _globalBindings = globalBindings,
                _roomBindings = BuildRoomBindings(roomBindings, roomContext),
                _loop = loop,
                _useUnscaledTime = useUnscaledTime,
                _playSpeed = playSpeed,
                _ignoreStateTrackHold = ignoreStateTrackHold,
            };
        }

        public static SequencePlaybackRequest CreateInvocation(
            GameObject invokerObject = null,
            Transform invokerTransform = null,
            int roomId = -1,
            object roomContext = null,
            SequenceBindingSet globalBindings = null,
            SequenceBindingSet roomBindings = null,
            SequenceBindingSet invocationBindings = null,
            bool loop = false,
            bool useUnscaledTime = false,
            float playSpeed = 1f,
            bool ignoreStateTrackHold = false)
        {
            SequenceBindingSet bindings = invocationBindings ?? new SequenceBindingSet();
            GameObject resolvedInvokerObject = invokerObject != null
                ? invokerObject
                : invokerTransform != null ? invokerTransform.gameObject : null;
            Transform resolvedInvokerTransform = invokerTransform != null
                ? invokerTransform
                : invokerObject != null ? invokerObject.transform : null;

            if (resolvedInvokerObject != null)
                bindings.SetBinding(SequenceBindingKeys.kInvoker, resolvedInvokerObject);
            else if (resolvedInvokerTransform != null)
                bindings.SetBinding(SequenceBindingKeys.kInvoker, resolvedInvokerTransform);

            return new SequencePlaybackRequest
            {
                _playbackScope = SequencePlaybackScope.Invocation,
                _roomId = roomId,
                _roomContext = roomContext,
                _globalBindings = globalBindings,
                _roomBindings = BuildRoomBindings(roomBindings, roomContext),
                _invocationBindings = bindings,
                _loop = loop,
                _useUnscaledTime = useUnscaledTime,
                _playSpeed = playSpeed,
                _ignoreStateTrackHold = ignoreStateTrackHold,
            };
        }

        private static SequenceBindingSet BuildRoomBindings(SequenceBindingSet roomBindings, object roomContext)
        {
            if (roomContext == null)
                return roomBindings;

            SequenceBindingSet bindings = roomBindings ?? new SequenceBindingSet();
            bindings.SetBinding(SequenceBindingKeys.kRoomData, roomContext);
            if (roomContext is GameObject || roomContext is Transform || roomContext is Component)
                bindings.SetBinding(SequenceBindingKeys.kRoomRoot, roomContext);

            return bindings;
        }
    }

    public class SequenceContext
    {
        private readonly Dictionary<SequenceBindingTrackBase, SequenceBindingTrackContext> _bindingTrackContexts = new Dictionary<SequenceBindingTrackBase, SequenceBindingTrackContext>();
        private bool _excludeForwardClipStartsAtPreviousTimeInner = false;
        private bool _excludeForwardClipStartsAtCurrentTimeInner = false;

        public SequencerPlayer _player { get; protected set; }
        public SequenceAsset _sequenceAsset => _player != null ? _player.SequenceAsset : null;
        public GameObject _ownerObject => _player != null ? _player.OwnerObject : null;
        public Transform _ownerTransform => _player != null ? _player.OwnerTransform : null;
        public SequencePlaybackScope _playbackScope => _player != null ? _player.PlaybackScope : SequencePlaybackScope.Global;
        public int _roomId => _player != null ? _player.RoomId : -1;
        public object _roomContext => _player != null ? _player.RoomContext : null;
        public bool _excludeForwardClipStartsAtPreviousTime => _excludeForwardClipStartsAtPreviousTimeInner;
        public bool _excludeForwardClipStartsAtCurrentTime => _excludeForwardClipStartsAtCurrentTimeInner;

        public virtual void Initialize(SequencerPlayer player)
        {
            _player = player;
            _excludeForwardClipStartsAtPreviousTimeInner = false;
            _excludeForwardClipStartsAtCurrentTimeInner = false;
            if (_bindingTrackContexts.Count > 0)
                _bindingTrackContexts.Clear();
        }

        internal void SetClipBoundaryEvaluation(bool excludeForwardClipStartsAtPreviousTime, bool excludeForwardClipStartsAtCurrentTime)
        {
            _excludeForwardClipStartsAtPreviousTimeInner = excludeForwardClipStartsAtPreviousTime;
            _excludeForwardClipStartsAtCurrentTimeInner = excludeForwardClipStartsAtCurrentTime;
        }

        public virtual bool TryResolveRawBinding(string bindingKey, out object bindingValue)
        {
            bindingValue = null;
            if (_player == null)
                return false;

            return _player.TryResolveRawBinding(bindingKey, out bindingValue);
        }

        public virtual bool TryResolveBinding<T>(string bindingKey, out T bindingValue)
        {
            bindingValue = default;
            if (TryResolveRawBinding(bindingKey, out object rawBinding) == false)
                return false;

            return SequenceBindingUtility.TryConvertBinding(rawBinding, out bindingValue);
        }

        public GameObject ResolveGameObject(string bindingKey)
        {
            return TryResolveBinding(bindingKey, out GameObject gameObject) ? gameObject : null;
        }

        public ActorBase ResolveActor(string bindingKey)
        {
            return TryResolveBinding(bindingKey, out ActorBase actor) ? actor : null;
        }

        public T ResolveComponent<T>(string bindingKey) where T : Component
        {
            Debug.LogError($"SequenceContext.ResolveComponent<{typeof(T).Name}> is not supported. Sequence bindings only allow GameObject and ActorBase targets.");
            return TryResolveBinding(bindingKey, out T component) ? component : null;
        }

        public T ResolveActorComponent<T>(string bindingKey) where T : ActorComponentBase, new()
        {
            Debug.LogError($"SequenceContext.ResolveActorComponent<{typeof(T).Name}> is not supported. Sequence bindings only allow GameObject and ActorBase targets.");
            return TryResolveBinding(bindingKey, out T actorComponent) ? actorComponent : null;
        }

        public bool TryGetBindingTrackContext(SequenceBindingTrackBase bindingTrack, object targetObject, out SequenceBindingTrackContext bindingContext)
        {
            bindingContext = null;
            if (bindingTrack == null || targetObject == null)
                return false;

            if (_bindingTrackContexts.TryGetValue(bindingTrack, out bindingContext) == false)
            {
                bindingContext = new SequenceBindingTrackContext();
                _bindingTrackContexts.Add(bindingTrack, bindingContext);
            }

            bindingContext.Assign(this, bindingTrack, targetObject);
            return true;
        }
    }

    internal static class SequenceBindingUtility
    {
        public static bool TryConvertBinding<T>(object rawBinding, out T bindingValue)
        {
            if (IsMissingUnityObject(rawBinding))
            {
                bindingValue = default;
                return false;
            }

            if (rawBinding is T typedValue)
            {
                if (IsMissingUnityObject(typedValue))
                {
                    bindingValue = default;
                    return false;
                }

                bindingValue = typedValue;
                return true;
            }

            Type targetType = typeof(T);
            if (TryConvertToUnityObject(rawBinding, targetType, out object convertedBinding) == false)
            {
                bindingValue = default;
                return false;
            }

            bindingValue = (T)convertedBinding;
            return true;
        }

        private static bool TryConvertToUnityObject(object rawBinding, Type targetType, out object convertedBinding)
        {
            convertedBinding = null;
            if (rawBinding == null || targetType == null)
                return false;

            if (targetType == typeof(GameObject))
                return TryConvertToGameObject(rawBinding, out convertedBinding);

            if (targetType == typeof(ActorBase))
                return TryConvertToActor(rawBinding, out convertedBinding);

            Debug.LogError($"Sequence binding cast to '{targetType.Name}' is not supported. Only GameObject and ActorBase are allowed binding target types.");
            return false;
        }

        private static bool TryConvertToGameObject(object rawBinding, out object convertedBinding)
        {
            convertedBinding = null;
            if (rawBinding is GameObject gameObject)
            {
                if (gameObject == null)
                    return false;

                convertedBinding = gameObject;
                return true;
            }

            if (rawBinding is ActorBase actor)
            {
                if (actor == null)
                    return false;

                GameObject actorGameObject = actor.gameObject;
                if (actorGameObject == null)
                    return false;

                convertedBinding = actorGameObject;
                return true;
            }

            Debug.LogError($"Unsupported sequence binding value type '{rawBinding.GetType().Name}'. Only GameObject and ActorBase values are allowed.");
            return false;
        }

        private static bool TryConvertToActor(object rawBinding, out object convertedBinding)
        {
            convertedBinding = null;
            if (rawBinding is ActorBase actor)
            {
                if (actor == null)
                    return false;

                convertedBinding = actor;
                return true;
            }

            if (rawBinding is GameObject gameObject)
            {
                if (gameObject == null)
                    return false;

                convertedBinding = gameObject.GetComponent<ActorBase>();
                if (convertedBinding != null)
                    return true;

                Debug.LogError($"Sequence binding key resolved to GameObject '{gameObject.name}', but it does not have an ActorBase component.");
                return false;
            }

            Debug.LogError($"Unsupported sequence binding value type '{rawBinding.GetType().Name}'. Only GameObject and ActorBase values are allowed.");
            return false;
        }

        private static bool IsMissingUnityObject(object targetObject)
        {
            return targetObject is UnityEngine.Object unityObject && unityObject == null;
        }
    }
}