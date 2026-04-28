using System;
using UnityEngine;

namespace GameFramework
{
    [AttributeUsage(AttributeTargets.Class, AllowMultiple = true, Inherited = false)]
    public sealed class SequenceBindingChildTrackAttribute : Attribute
    {
        public readonly Type _parentTrackType;

        public SequenceBindingChildTrackAttribute(Type parentTrackType)
        {
            _parentTrackType = parentTrackType;
        }

        public bool SupportsParentTrack(Type parentTrackType)
        {
            if (_parentTrackType == null || parentTrackType == null)
                return false;

            return _parentTrackType.IsAssignableFrom(parentTrackType);
        }
    }

    public enum SequenceBindingTargetType
    {
        None,
        GameObject,
        Actor,
    }

    [Serializable]
    public struct SequenceGameObjectBindingDefaultState
    {
        public bool _isCaptured;
        public Vector3 _position;
        public Quaternion _rotation;
        public Vector3 _localScale;
        public bool _active;

        public bool Capture(GameObject targetObject)
        {
            if (targetObject == null)
                return false;

            Transform targetTransform = targetObject.transform;
            Vector3 nextPosition = targetTransform.position;
            Quaternion nextRotation = targetTransform.rotation;
            Vector3 nextLocalScale = targetTransform.localScale;
            bool nextActive = targetObject.activeSelf;

            bool isChanged = _isCaptured == false
                || Vector3.SqrMagnitude(_position - nextPosition) > 0.000001f
                || Quaternion.Angle(_rotation, nextRotation) > 0.001f
                || Vector3.SqrMagnitude(_localScale - nextLocalScale) > 0.000001f
                || _active != nextActive;

            _isCaptured = true;
            _position = nextPosition;
            _rotation = nextRotation;
            _localScale = nextLocalScale;
            _active = nextActive;
            return isChanged;
        }

        public void Restore(GameObject targetObject)
        {
            if (_isCaptured == false || targetObject == null)
                return;

            Transform targetTransform = targetObject.transform;
            targetTransform.position = _position;
            targetTransform.rotation = _rotation;
            targetTransform.localScale = _localScale;

            if (targetObject.activeSelf != _active)
                targetObject.SetActive(_active);
        }

        public float GetRotationZ()
        {
            return _rotation.eulerAngles.z;
        }
    }

    [Serializable]
    public abstract class SequenceBindingTrackBase : SequenceTrackBase
    {
        public string _bindingId = string.Empty;
        public string _bindingKey = string.Empty;
        public SequenceBindingTargetType _bindingTargetType = SequenceBindingTargetType.GameObject;
        public bool _optional = false;
        [SerializeReference]
        private SequenceTrackBase[] _childTracks = null;

        public SequenceTrackBase[] ChildTracks => _childTracks;

        public override float GetTrackEndTime()
        {
            SequenceTrackBase[] childTracks = _childTracks;
            if (childTracks == null || childTracks.Length == 0)
                return 0f;

            float endTime = 0f;
            for (int i = 0; i < childTracks.Length; i++)
            {
                SequenceTrackBase childTrack = childTracks[i];
                if (childTrack == null)
                    continue;

                endTime = Mathf.Max(endTime, childTrack.GetTrackEndTime());
            }

            return endTime;
        }

        public override void Evaluate(SequenceContext context, double previousTime, double currentTime)
        {
            if (TryCreateTrackContext(context, out SequenceBindingTrackContext bindingContext) == false)
                return;

            EvaluateChildTracks(bindingContext, previousTime, currentTime);
        }

        public override void Complete(SequenceContext context, double sequenceTime, SequencePlaybackDirection direction)
        {
            if (TryCreateTrackContext(context, out SequenceBindingTrackContext bindingContext) == false)
                return;

            CompleteChildTracks(bindingContext, sequenceTime, direction);
        }

        public override void Stop(SequenceContext context, double currentTime)
        {
            if (TryCreateTrackContext(context, out SequenceBindingTrackContext bindingContext) == false)
                return;

            StopChildTracks(bindingContext, currentTime);
        }

        public virtual bool TryResolveBinding(SequenceContext context, out object bindingValue)
        {
            bindingValue = null;
            if (context == null)
                return false;
            if (string.IsNullOrWhiteSpace(_bindingKey))
                return false;

            if (context.TryResolveRawBinding(_bindingKey, out object rawBindingValue) == false)
                return false;

            return TryResolveTargetObject(rawBindingValue, out bindingValue);
        }

        protected bool TryCreateTrackContext(SequenceContext context, out SequenceBindingTrackContext bindingContext)
        {
            bindingContext = null;
            if (TryResolveBinding(context, out object bindingValue) == false)
                return false;

            return context.TryGetBindingTrackContext(this, bindingValue, out bindingContext);
        }

        private bool TryResolveTargetObject(object rawBindingValue, out object bindingValue)
        {
            bindingValue = null;
            if (rawBindingValue == null)
                return false;

            switch (_bindingTargetType)
            {
                case SequenceBindingTargetType.None:
                    bindingValue = rawBindingValue;
                    return true;
                case SequenceBindingTargetType.GameObject:
                    return SequenceBindingUtility.TryConvertBinding(rawBindingValue, out GameObject gameObject)
                        ? AssignResolvedBinding(gameObject, out bindingValue)
                        : false;
                case SequenceBindingTargetType.Actor:
                    return SequenceBindingUtility.TryConvertBinding(rawBindingValue, out ActorBase actor)
                        ? AssignResolvedBinding(actor, out bindingValue)
                        : false;
                default:
                    return false;
            }
        }

        private static bool AssignResolvedBinding(object resolvedBindingValue, out object bindingValue)
        {
            bindingValue = resolvedBindingValue;
            return resolvedBindingValue != null;
        }

        private void EvaluateChildTracks(SequenceBindingTrackContext context, double previousTime, double currentTime)
        {
            SequenceTrackBase[] childTracks = _childTracks;
            if (childTracks == null || childTracks.Length == 0)
                return;

            for (int i = 0; i < childTracks.Length; i++)
            {
                SequenceTrackBase childTrack = childTracks[i];
                if (childTrack == null || childTrack._mute)
                    continue;

                childTrack.Evaluate(context, previousTime, currentTime);
            }
        }

        private void CompleteChildTracks(SequenceBindingTrackContext context, double sequenceTime, SequencePlaybackDirection direction)
        {
            SequenceTrackBase[] childTracks = _childTracks;
            if (childTracks == null || childTracks.Length == 0)
                return;

            for (int i = 0; i < childTracks.Length; i++)
            {
                SequenceTrackBase childTrack = childTracks[i];
                if (childTrack == null || childTrack._mute)
                    continue;

                childTrack.Complete(context, sequenceTime, direction);
            }
        }

        private void StopChildTracks(SequenceBindingTrackContext context, double currentTime)
        {
            SequenceTrackBase[] childTracks = _childTracks;
            if (childTracks == null || childTracks.Length == 0)
                return;

            for (int i = 0; i < childTracks.Length; i++)
            {
                SequenceTrackBase childTrack = childTracks[i];
                if (childTrack == null || childTrack._mute)
                    continue;

                childTrack.Stop(context, currentTime);
            }
        }
    }

    [Serializable]
    public class GameObjectBindingTrack : SequenceBindingTrackBase
    {
        public SequenceGameObjectBindingDefaultState _defaultState;

        public bool HasDefaultState => _defaultState._isCaptured;

        public GameObjectBindingTrack()
        {
            _name = "GameObject Binding";
            _bindingTargetType = SequenceBindingTargetType.GameObject;
        }

        public bool CaptureDefaultState(GameObject targetObject)
        {
            return _defaultState.Capture(targetObject);
        }

        public void RestoreDefaultState(GameObject targetObject)
        {
            _defaultState.Restore(targetObject);
        }
    }

    [Serializable]
    public sealed class CharacterActorBindingTrack : GameObjectBindingTrack
    {
        public CharacterActorBindingTrack()
        {
            _name = "Character Actor Binding";
            _bindingTargetType = SequenceBindingTargetType.Actor;
        }

        public override bool TryResolveBinding(SequenceContext context, out object bindingValue)
        {
            bindingValue = null;
            if (CharacterSpawnBindingUtility.TryResolveRuntimeActorBinding(context, _bindingId, _bindingKey, out ActorBase actor) == false)
            {
                if (TryResolvePreviewBinding(context, out GameObject previewObject) == false)
                    return false;

                bindingValue = previewObject;
                return true;
            }

            bindingValue = actor;
            return true;
        }

        private bool TryResolvePreviewBinding(SequenceContext context, out GameObject previewObject)
        {
            previewObject = null;
            if (context == null)
                return false;

            if (CharacterSpawnBindingUtility.TryResolveBindingKey(context._sequenceAsset, _bindingId, _bindingKey, out string resolvedBindingKey)
                && context.TryResolveBinding(resolvedBindingKey, out previewObject)
                && previewObject != null)
            {
                return true;
            }

            return context.TryResolveBinding(_bindingKey, out previewObject) && previewObject != null;
        }
    }
}
