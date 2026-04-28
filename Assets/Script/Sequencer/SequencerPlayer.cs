using System;
using UnityEngine;

namespace GameFramework
{
    public enum SequencerPlayerState
    {
        Stopped,
        Playing,
        Paused,
        Completed,
    }

    public sealed class SequencerPlayer
    {
        private const double kTimeEpsilon = 0.000001d;

        private SequenceAsset _sequenceAsset;
        private SequencePlaybackRequest _playbackRequest = null;
        private bool _loop = false;
        private bool _useUnscaledTime = false;
        private float _playSpeed = 1f;
        private bool _ignoreStateTrackHold = false;
        private GameObject _ownerObject = null;
        private Transform _ownerTransform = null;
        private ISequencePlaybackControlTrack _playbackControlTrack = null;

        private readonly SequenceContext _context = new SequenceContext();

        private double _currentTime = 0d;
        private SequencerPlayerState _state = SequencerPlayerState.Stopped;
        private bool _hasTrackRuntimeState = false;
        private bool _excludeClipStartsAtCurrentTimeForCurrentState = false;

        public SequenceAsset SequenceAsset => _sequenceAsset;
        public SequencePlaybackRequest PlaybackRequest => _playbackRequest;
        public GameObject OwnerObject => _ownerObject;
        public Transform OwnerTransform => _ownerTransform;
        public SequencePlaybackScope PlaybackScope => _playbackRequest != null ? _playbackRequest._playbackScope : SequencePlaybackScope.Global;
        public int RoomId => _playbackRequest != null ? _playbackRequest._roomId : -1;
        public object RoomContext => _playbackRequest != null ? _playbackRequest._roomContext : null;
        public double CurrentTime => _currentTime;
        public SequencerPlayerState State => _state;
        public bool IsPlaying => _state == SequencerPlayerState.Playing;
        public bool IsCompleted => _state == SequencerPlayerState.Completed;
        public bool IsStopped => _state == SequencerPlayerState.Stopped;
        public bool IsPaused => _state == SequencerPlayerState.Paused;
        public bool UseUnscaledTime => _useUnscaledTime;
        public float PlaySpeed => _playSpeed;
        public bool IsLooping => _loop;

        public SequencerPlayer(
            SequenceAsset sequenceAsset,
            SequencePlaybackRequest playbackRequest)
        {
            AssignSequence(sequenceAsset, playbackRequest);
        }

        public SequencerPlayer(
            SequenceAsset sequenceAsset,
            GameObject ownerObject = null,
            Transform ownerTransform = null,
            bool? loop = null,
            bool useUnscaledTime = false,
            float playSpeed = 1f)
        {
            AssignSequence(sequenceAsset, ownerObject, ownerTransform, loop, useUnscaledTime, playSpeed);
        }

        public void AssignSequence(
            SequenceAsset sequenceAsset,
            SequencePlaybackRequest playbackRequest)
        {
            ReleaseCurrentSequenceState();

            _sequenceAsset = sequenceAsset;
            _playbackRequest = playbackRequest ?? SequencePlaybackRequest.CreateGlobal(loop: ResolveDefaultLoop(sequenceAsset));
            _ownerObject = ResolveOwnerObject(_playbackRequest);
            _ownerTransform = ResolveOwnerTransform(_playbackRequest, _ownerObject);
            _loop = _playbackRequest._loop;
            _useUnscaledTime = _playbackRequest._useUnscaledTime;
            _playSpeed = _playbackRequest._playSpeed;
            _ignoreStateTrackHold = _playbackRequest._ignoreStateTrackHold;
            _playbackControlTrack = ResolvePlaybackControlTrack(sequenceAsset);
            _context.Initialize(this);

            _state = SequencerPlayerState.Stopped;
            _currentTime = 0d;
            ResetCurrentTimeRuntimeState();
        }

        public void AssignSequence(
            SequenceAsset sequenceAsset,
            GameObject ownerObject = null,
            Transform ownerTransform = null,
            bool? loop = null,
            bool useUnscaledTime = false,
            float playSpeed = 1f)
        {
            AssignSequence(sequenceAsset, CreateLegacyPlaybackRequest(sequenceAsset, ownerObject, ownerTransform, loop, useUnscaledTime, playSpeed));
        }

        public bool TryResolveRawBinding(string bindingKey, out object bindingValue)
        {
            bindingValue = null;
            if (TryResolveBindings(_playbackRequest != null ? _playbackRequest._invocationBindings : null, bindingKey, out bindingValue))
                return true;
            if (TryResolveBindings(_playbackRequest != null ? _playbackRequest._roomBindings : null, bindingKey, out bindingValue))
                return true;
            if (TryResolveBindings(_playbackRequest != null ? _playbackRequest._globalBindings : null, bindingKey, out bindingValue))
                return true;

            return TryResolveBuiltInBinding(bindingKey, out bindingValue);
        }

        public void OnUpdateFrame(double deltaTime)
        {
            if (_state != SequencerPlayerState.Playing)
                return;
            if (_sequenceAsset == null)
                return;
            if (Math.Abs(deltaTime) <= kTimeEpsilon)
                return;

            double targetTime = _currentTime + (deltaTime * _playSpeed);
            MoveToTime(targetTime);
        }

        public void Play()
        {
            if (_sequenceAsset == null)
            {
                Debug.LogWarning("SequencerPlayer.Play failed. SequenceAsset is null.", _ownerObject);
                return;
            }

            if (_state == SequencerPlayerState.Completed)
            {
                double restartTime = _playSpeed < 0f ? _sequenceAsset.GetDuration() : 0d;
                RebuildAtTime(restartTime);
            }

            _state = SequencerPlayerState.Playing;
        }

        public void Pause()
        {
            if (_state != SequencerPlayerState.Playing)
                return;

            _state = SequencerPlayerState.Paused;
        }

        public void Stop()
        {
            StopTracksAtCurrentTime();
            _currentTime = 0d;
            _state = SequencerPlayerState.Stopped;
            ResetCurrentTimeRuntimeState();
        }

        public void SetTime(float time)
        {
            SetTime((double)time);
        }

        public void SetTime(double time)
        {
            if (_sequenceAsset == null)
                return;

            RebuildAtTime(time);
        }

        public void SetTime(double time, bool allowLoopWrap)
        {
            if (_sequenceAsset == null)
                return;

            RebuildAtTime(time, allowLoopWrap);
        }

        public void RebuildAtTime(double time)
        {
            RebuildAtTime(time, true);
        }

        public void RebuildAtTime(double time, bool allowLoopWrap)
        {
            if (_sequenceAsset == null)
                return;

            double targetTime = ClampOrWrapTime(time, allowLoopWrap);
            StopTracksAtCurrentTime();
            _currentTime = 0d;
            ResetCurrentTimeRuntimeState();
            if (_state == SequencerPlayerState.Completed)
                _state = SequencerPlayerState.Stopped;

            if (Math.Abs(targetTime) > kTimeEpsilon)
            {
                EvaluateRange(0d, targetTime, true, false);
                RememberCurrentTimeRuntimeState(false);
            }

            _currentTime = targetTime;
        }

        private void EvaluateRange(double previousTime, double currentTime)
        {
            EvaluateRange(previousTime, currentTime, false, false);
        }

        private void EvaluateRange(
            double previousTime,
            double currentTime,
            bool excludeForwardClipStartsAtPreviousTime,
            bool excludeForwardClipStartsAtCurrentTime)
        {
            if (TryGetTracks(out SequenceTrackBase[] tracks) == false)
                return;

            _context.SetClipBoundaryEvaluation(excludeForwardClipStartsAtPreviousTime, excludeForwardClipStartsAtCurrentTime);

            for (int i = 0; i < tracks.Length; i++)
            {
                SequenceTrackBase track = tracks[i];
                if (CanProcessTrack(track) == false)
                    continue;

                track.Evaluate(_context, previousTime, currentTime);
            }

            _context.SetClipBoundaryEvaluation(false, false);
        }

        private void MoveToTime(double targetTime)
        {
            if (_sequenceAsset == null)
                return;

            double duration = _sequenceAsset.GetDuration();
            if (duration <= kTimeEpsilon)
            {
                _currentTime = 0d;
                return;
            }

            if (_playbackControlTrack != null && _loop == false && _playSpeed > 0f)
            {
                ProcessControlledForwardMove(targetTime, duration);
                return;
            }

            if (!_loop)
            {
                double clampedTime = ClampDouble(targetTime, 0d, duration);
                EvaluateRange(_currentTime, clampedTime, ShouldExcludeClipStartsAtPreviousTimeForForwardEvaluation(), false);
                _currentTime = clampedTime;
                RememberCurrentTimeRuntimeState(false);

                if ((_playSpeed > 0f && _currentTime >= duration) || (_playSpeed < 0f && _currentTime <= 0d))
                {
                    ForceCompleteActiveRuntimes(_currentTime);
                    _state = SequencerPlayerState.Completed;
                }

                return;
            }

            ProcessLoopingMove(targetTime, duration);
        }

        private void ProcessControlledForwardMove(double targetTime, double duration)
        {
            double clampedTime = ClampDouble(targetTime, 0d, duration);
            while (_currentTime < clampedTime - kTimeEpsilon)
            {
                if (TryResolvePlaybackBoundaryDirective(_currentTime, out SequencePlaybackControlDirective boundaryDirective))
                {
                    if (HandlePlaybackControlDirective(boundaryDirective))
                        return;
                }

                double nextTime = clampedTime;
                SequencePlaybackControlDirective nextBoundaryDirective = SequencePlaybackControlDirective.None;
                bool shouldExcludeClipStartsAtBoundary = false;
                if (_playbackControlTrack.TryGetForwardEvaluationBoundary(_context, _currentTime, clampedTime, out double boundaryTime))
                {
                    nextTime = ClampDouble(boundaryTime, _currentTime, clampedTime);
                    if (TryResolvePlaybackBoundaryDirective(nextTime, out nextBoundaryDirective))
                        shouldExcludeClipStartsAtBoundary = nextBoundaryDirective._action != SequencePlaybackControlAction.None;
                }
                if (nextTime <= _currentTime + kTimeEpsilon)
                    break;

                EvaluateRange(
                    _currentTime,
                    nextTime,
                    ShouldExcludeClipStartsAtPreviousTimeForForwardEvaluation(),
                    shouldExcludeClipStartsAtBoundary);
                _currentTime = nextTime;
                RememberCurrentTimeRuntimeState(shouldExcludeClipStartsAtBoundary);

                if (shouldExcludeClipStartsAtBoundary)
                {
                    if (HandlePlaybackControlDirective(nextBoundaryDirective))
                        return;

                    continue;
                }

                if (TryResolvePlaybackBoundaryDirective(_currentTime, out SequencePlaybackControlDirective postDirective))
                {
                    if (HandlePlaybackControlDirective(postDirective))
                        return;
                }
            }

            if ((_playSpeed > 0f && _currentTime >= duration) || (_playSpeed < 0f && _currentTime <= 0d))
            {
                ForceCompleteActiveRuntimes(_currentTime);
                _state = SequencerPlayerState.Completed;
            }
        }

        private void ProcessLoopingMove(double targetTime, double duration)
        {
            double time = _currentTime;
            double remaining = targetTime - time;

            if (Math.Abs(remaining) <= kTimeEpsilon)
                return;

            if (remaining > 0d)
            {
                while (remaining > 0d)
                {
                    double distanceToEnd = duration - time;
                    if (remaining <= distanceToEnd + kTimeEpsilon)
                    {
                        double nextTime = time + remaining;
                        EvaluateRange(time, nextTime, ShouldExcludeClipStartsAtPreviousTimeForForwardEvaluation(), false);
                        _currentTime = WrapTime(nextTime, duration);
                        if (Math.Abs(_currentTime) <= kTimeEpsilon)
                            ResetCurrentTimeRuntimeState();
                        else
                            RememberCurrentTimeRuntimeState(false);
                        return;
                    }

                    EvaluateRange(time, duration, ShouldExcludeClipStartsAtPreviousTimeForForwardEvaluation(), false);
                    StopTracksAtTime(duration);
                    time = 0d;
                    _currentTime = 0d;
                    ResetCurrentTimeRuntimeState();
                    remaining -= distanceToEnd;
                }

                return;
            }

            while (remaining < 0d)
            {
                double distanceToStart = time;
                if (-remaining <= distanceToStart + kTimeEpsilon)
                {
                    double nextTime = time + remaining;
                    EvaluateRange(time, nextTime);
                    _currentTime = WrapTime(nextTime, duration);
                    if (Math.Abs(_currentTime - duration) <= kTimeEpsilon || Math.Abs(_currentTime) <= kTimeEpsilon)
                        ResetCurrentTimeRuntimeState();
                    else
                        RememberCurrentTimeRuntimeState(false);
                    return;
                }

                EvaluateRange(time, 0d);
                StopTracksAtTime(0d);
                time = duration;
                _currentTime = duration;
                ResetCurrentTimeRuntimeState();
                remaining += distanceToStart;
            }
        }

        private double ClampOrWrapTime(double time)
        {
            return ClampOrWrapTime(time, true);
        }

        private double ClampOrWrapTime(double time, bool allowLoopWrap)
        {
            double duration = _sequenceAsset != null ? _sequenceAsset.GetDuration() : 0d;
            if (duration <= kTimeEpsilon)
                return 0d;

            if (_loop && allowLoopWrap)
                return WrapTime(time, duration);

            return ClampDouble(time, 0d, duration);
        }

        private static double WrapTime(double time, double duration)
        {
            if (duration <= kTimeEpsilon)
                return 0d;

            double wrapped = time % duration;
            if (wrapped < 0d)
                wrapped += duration;

            if (Math.Abs(wrapped - duration) <= kTimeEpsilon)
                return 0d;

            return wrapped;
        }

        private static double ClampDouble(double value, double min, double max)
        {
            if (value < min)
                return min;
            if (value > max)
                return max;

            return value;
        }

        private bool TryResolvePlaybackBoundaryDirective(double boundaryTime, out SequencePlaybackControlDirective directive)
        {
            directive = SequencePlaybackControlDirective.None;
            return _playbackControlTrack != null && _playbackControlTrack.TryResolveBoundaryDirective(_context, boundaryTime, out directive);
        }

        private bool HandlePlaybackControlDirective(SequencePlaybackControlDirective directive)
        {
            switch (directive._action)
            {
                case SequencePlaybackControlAction.None:
                    return false;

                case SequencePlaybackControlAction.Hold:
                    if (_ignoreStateTrackHold)
                        return false;

                    return true;

                case SequencePlaybackControlAction.Complete:
                    ForceCompleteActiveRuntimes(_currentTime);
                    _state = SequencerPlayerState.Completed;
                    return true;

                case SequencePlaybackControlAction.Jump:
                    JumpToTime(directive._jumpTime, directive._jumpMode);
                    return true;

                default:
                    return false;
            }
        }

        private void JumpToTime(double time, SequenceStateJumpMode jumpMode)
        {
            StateJumpToTime(time);
        }

        private void StateJumpToTime(double time)
        {
            DirectJumpToTime(time, true);
        }

        private void DirectJumpToTime(double time)
        {
            DirectJumpToTime(time, false);
        }

        private void DirectJumpToTime(double time, bool excludeClipStartsAtCurrentTime)
        {
            if (_sequenceAsset == null)
                return;

            double targetTime = ClampOrWrapTime(time, false);
            StopTracksAtCurrentTime();
            if (_state == SequencerPlayerState.Completed)
                _state = SequencerPlayerState.Stopped;

            _currentTime = targetTime;
            EvaluateRange(targetTime, targetTime, excludeClipStartsAtCurrentTime, excludeClipStartsAtCurrentTime);
            RememberCurrentTimeRuntimeState(excludeClipStartsAtCurrentTime);
        }

        private void ForceCompleteActiveRuntimes(double sequenceTime)
        {
            if (_hasTrackRuntimeState == false)
                return;

            SequencePlaybackDirection direction = _playSpeed < 0f
                ? SequencePlaybackDirection.Backward
                : SequencePlaybackDirection.Forward;

            if (TryGetTracks(out SequenceTrackBase[] tracks) == false)
                return;

            _context.SetClipBoundaryEvaluation(_excludeClipStartsAtCurrentTimeForCurrentState, _excludeClipStartsAtCurrentTimeForCurrentState);

            for (int i = 0; i < tracks.Length; i++)
            {
                SequenceTrackBase track = tracks[i];
                if (CanProcessTrack(track) == false)
                    continue;

                track.Complete(_context, sequenceTime, direction);
            }

            _context.SetClipBoundaryEvaluation(false, false);
            ResetCurrentTimeRuntimeState();
        }

        private void StopTracksAtCurrentTime()
        {
            if (_hasTrackRuntimeState == false)
                return;

            StopTracksAtTime(_currentTime, _excludeClipStartsAtCurrentTimeForCurrentState);
            ResetCurrentTimeRuntimeState();
        }

        private void StopTracksAtTime(double time)
        {
            StopTracksAtTime(time, false);
        }

        private void StopTracksAtTime(double time, bool excludeClipStartsAtCurrentTime)
        {
            if (TryGetTracks(out SequenceTrackBase[] tracks) == false)
                return;

            _context.SetClipBoundaryEvaluation(excludeClipStartsAtCurrentTime, excludeClipStartsAtCurrentTime);

            for (int i = 0; i < tracks.Length; i++)
            {
                SequenceTrackBase track = tracks[i];
                if (CanProcessTrack(track) == false)
                    continue;

                track.Stop(_context, time);
            }

            _context.SetClipBoundaryEvaluation(false, false);
        }

        private bool ShouldExcludeClipStartsAtPreviousTimeForForwardEvaluation()
        {
            return _hasTrackRuntimeState == false || _excludeClipStartsAtCurrentTimeForCurrentState;
        }

        private void RememberCurrentTimeRuntimeState(bool excludeClipStartsAtCurrentTime)
        {
            _hasTrackRuntimeState = true;
            _excludeClipStartsAtCurrentTimeForCurrentState = excludeClipStartsAtCurrentTime;
        }

        private void ResetCurrentTimeRuntimeState()
        {
            _hasTrackRuntimeState = false;
            _excludeClipStartsAtCurrentTimeForCurrentState = false;
        }

        private bool TryGetTracks(out SequenceTrackBase[] tracks)
        {
            tracks = _sequenceAsset != null ? _sequenceAsset.Tracks : null;
            return tracks != null;
        }

        private static bool CanProcessTrack(SequenceTrackBase track)
        {
            return track != null && track._mute == false;
        }

        private static ISequencePlaybackControlTrack ResolvePlaybackControlTrack(SequenceAsset sequenceAsset)
        {
            SequenceTrackBase[] tracks = sequenceAsset != null ? sequenceAsset.Tracks : null;
            if (tracks == null || tracks.Length == 0)
                return null;

            for (int i = 0; i < tracks.Length; i++)
            {
                if (tracks[i] is ISequencePlaybackControlTrack playbackControlTrack)
                    return playbackControlTrack;
            }

            return null;
        }

        private void ReleaseCurrentSequenceState()
        {
            if (_sequenceAsset == null)
                return;

            StopTracksAtCurrentTime();
        }

        private static bool ResolveDefaultLoop(SequenceAsset sequenceAsset)
        {
            return sequenceAsset != null && sequenceAsset._loop;
        }

        private static SequencePlaybackRequest CreateLegacyPlaybackRequest(SequenceAsset sequenceAsset, GameObject ownerObject, Transform ownerTransform, bool? loop, bool useUnscaledTime, float playSpeed)
        {
            bool resolvedLoop = loop ?? ResolveDefaultLoop(sequenceAsset);
            if (ownerObject != null || ownerTransform != null)
                return SequencePlaybackRequest.CreateInvocation(ownerObject, ownerTransform, loop: resolvedLoop, useUnscaledTime: useUnscaledTime, playSpeed: playSpeed);

            return SequencePlaybackRequest.CreateGlobal(loop: resolvedLoop, useUnscaledTime: useUnscaledTime, playSpeed: playSpeed);
        }

        private static GameObject ResolveOwnerObject(SequencePlaybackRequest playbackRequest)
        {
            if (playbackRequest == null)
                return null;

            if (TryResolveBindings(playbackRequest._invocationBindings, SequenceBindingKeys.kInvoker, out object bindingValue) == false)
                return null;

            return SequenceBindingUtility.TryConvertBinding(bindingValue, out GameObject ownerObject) ? ownerObject : null;
        }

        private static Transform ResolveOwnerTransform(SequencePlaybackRequest playbackRequest, GameObject ownerObject)
        {
            if (playbackRequest != null && TryResolveBindings(playbackRequest._invocationBindings, SequenceBindingKeys.kInvoker, out object bindingValue))
            {
                if (SequenceBindingUtility.TryConvertBinding(bindingValue, out Transform ownerTransform))
                    return ownerTransform;
            }

            return ownerObject != null ? ownerObject.transform : null;
        }

        private static bool TryResolveBindings(SequenceBindingSet bindingSet, string bindingKey, out object bindingValue)
        {
            bindingValue = null;
            return bindingSet != null && bindingSet.TryGetRawBinding(bindingKey, out bindingValue);
        }

        private bool TryResolveBuiltInBinding(string bindingKey, out object bindingValue)
        {
            bindingValue = null;
            if (string.IsNullOrWhiteSpace(bindingKey))
                return false;

            switch (bindingKey)
            {
                case SequenceBindingKeys.kInvoker:
                    bindingValue = (object)_ownerObject ?? _ownerTransform;
                    return bindingValue != null;
                    case SequenceBindingKeys.kPlayer:
                        bindingValue = GameMaster.Instance != null ? GameMaster.Instance._playerActor : null;
                        return bindingValue != null;
                case SequenceBindingKeys.kRoomData:
                    bindingValue = RoomContext;
                    return bindingValue != null;
                case SequenceBindingKeys.kRoomRoot:
                    if (RoomContext is GameObject || RoomContext is Transform || RoomContext is Component)
                    {
                        bindingValue = RoomContext;
                        return true;
                    }

                    return false;
                case SequenceBindingKeys.kGameMaster:
                    bindingValue = GameMaster.Instance;
                    return bindingValue != null;
                case SequenceBindingKeys.kGlobalRoot:
                    bindingValue = GameMaster.Instance != null ? GameMaster.Instance.gameObject : null;
                    return bindingValue != null;
                case SequenceBindingKeys.kMainCamera:
                    bindingValue = Camera.main;
                    return bindingValue != null;
                default:
                    return false;
            }
        }
    }
}