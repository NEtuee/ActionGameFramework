using System;
using UnityEngine;

namespace GameFramework
{
    public sealed class SequenceBindingTrackContext : SequenceContext
    {
        private SequenceBindingTrackBase _bindingTrackInner;
        private object _targetObjectInner;
        private GameObject _targetGameObjectInner;
        private ActorBase _targetActorInner;
        private bool _isTargetActorResolved = false;

        public SequenceBindingTrackBase _bindingTrack => _bindingTrackInner;
        public object _targetObject => _targetObjectInner;
        public GameObject _targetGameObject => _targetGameObjectInner;
        public ActorBase _targetActor => _targetActorInner;

        internal SequenceBindingTrackContext()
        {
        }

        internal void Assign(SequenceContext sequenceContext, SequenceBindingTrackBase bindingTrack, object targetObject)
        {
            SequencerPlayer nextPlayer = sequenceContext != null ? sequenceContext._player : null;
            if (_player != nextPlayer)
                Initialize(nextPlayer);
            else
                _player = nextPlayer;

            SetClipBoundaryEvaluation(
                sequenceContext != null && sequenceContext._excludeForwardClipStartsAtPreviousTime,
                sequenceContext != null && sequenceContext._excludeForwardClipStartsAtCurrentTime);

            _bindingTrackInner = bindingTrack;
            _targetObjectInner = targetObject;
            _targetGameObjectInner = null;
            _targetActorInner = null;
            _isTargetActorResolved = false;

            if (targetObject is GameObject gameObject)
            {
                _targetGameObjectInner = gameObject;
            }
            else if (targetObject is ActorBase actor)
            {
                _targetActorInner = actor;
                _targetGameObjectInner = actor.gameObject;
                _isTargetActorResolved = true;
            }
        }

        public bool TryGetTarget<T>(out T targetValue)
        {
            targetValue = default;
            if (_targetObjectInner == null)
                return false;

            if (_targetObjectInner is T typedTargetValue)
            {
                targetValue = typedTargetValue;
                return true;
            }

            if (typeof(T) == typeof(GameObject) && _targetGameObjectInner != null)
            {
                targetValue = (T)(object)_targetGameObjectInner;
                return true;
            }

            if (typeof(T) == typeof(ActorBase))
            {
                if (_targetActorInner != null)
                {
                    targetValue = (T)(object)_targetActorInner;
                    return true;
                }

                if (_isTargetActorResolved == false && _targetGameObjectInner != null)
                {
                    _targetActorInner = _targetGameObjectInner.GetComponent<ActorBase>();
                    _isTargetActorResolved = true;
                }

                if (_targetActorInner != null)
                {
                    targetValue = (T)(object)_targetActorInner;
                    return true;
                }
            }

            return false;
        }
    }
}