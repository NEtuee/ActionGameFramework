using System.Collections.Generic;
using Spine;
using Spine.Unity;
using Spine.Unity.AnimationTools;
using UnityEngine;

namespace GameFramework
{
    public class SpineAnimationPlayer
    {
        private static readonly Dictionary<SkeletonData, Dictionary<uint, Spine.Animation>> _sharedAnimationCache
            = new Dictionary<SkeletonData, Dictionary<uint, Spine.Animation>>();

        private SkeletonAnimation _skeletonAnimation;
        private Spine.AnimationState _animationState;
        private Skeleton _skeleton;
        private Dictionary<uint, Spine.Animation> _animationCache;

        private float _prevAnimationTime = 0f;
        private float _currentAnimationTime = 0f;
        private float _animationTotalDuration = 0f;
        private float _animationSpeed = 1f;

        private float _actionTime = 0f;
        private float _prevActionTime = 0f;
        private float _currentActionTime = 0f;

        private bool _isLoop = false;
        private int _loopCount = 0;
        private int _totalLoopCountPerFrame = 0;
        private bool _isAnimationEnd = false;
        private bool _isAnimationEndThisFrame = false;
        private bool _isActionEnd = false;
        private bool _defaultFlip = false;
        private bool _rootMotionCompensationEnabled = false;
        private bool _pendingRootMotionCompensationClear = false;
        private bool _rootMotionCompensateX = false;
        private bool _rootMotionCompensateY = false;
        private string _rootMotionBoneName = string.Empty;
        private Bone _rootMotionBone = null;
        private Vector2 _rootMotionBoneInitialPosition = Vector2.zero;
        private string _currentAnimationName = string.Empty;
        private Vector2 _physicsPositionInheritanceFactor = Vector2.zero;
        private float _physicsRotationInheritanceFactor = 0f;
        private Vector3 _pendingPhysicsMotionWorldDelta = Vector3.zero;
        private float _pendingPhysicsRotationDelta = 0f;

        public const int TRACK_MAIN = 0;
        public const int TRACK_OVERLAY = 1;

        public bool _IsAnimationEnd => _isAnimationEnd;
        public bool _IsAnimationEndThisFrame => _isAnimationEndThisFrame;
        public bool _IsActionEnd => _isActionEnd;
        public float _PrevAnimationTime => _prevAnimationTime;
        public float _CurrentAnimationTime => _currentAnimationTime;
        public float _PrevActionTime => _prevActionTime;
        public float _CurrentActionTime => _currentActionTime;
        public int _TotalLoopCountPerFrame => _totalLoopCountPerFrame;
        public float _AnimationTotalDuration => _animationTotalDuration;
        public string _CurrentAnimationName => _currentAnimationName;
        public Skeleton _Skeleton => _skeleton;
        public SkeletonAnimation _SkeletonAnimation => _skeletonAnimation;
        public float _AnimationFrameCount => ConvertFrameRateFromTime(_animationTotalDuration);

        public void Initialize(SkeletonAnimation skeletonAnimation, bool defaultFlip = false)
        {
            Release();

            _skeletonAnimation = skeletonAnimation;
            _skeleton = skeletonAnimation.Skeleton;
            _animationState = skeletonAnimation.AnimationState;
            _animationCache = GetOrCreateAnimationCache(_skeleton.Data);
            _defaultFlip = defaultFlip;
            _physicsPositionInheritanceFactor = skeletonAnimation.PhysicsPositionInheritanceFactor;
            _physicsRotationInheritanceFactor = skeletonAnimation.PhysicsRotationInheritanceFactor;

            _skeletonAnimation.UpdateTiming = UpdateTiming.ManualUpdate;
            _skeletonAnimation.PhysicsPositionInheritanceFactor = Vector2.zero;
            _skeletonAnimation.PhysicsRotationInheritanceFactor = 0f;

            _animationState.Complete += OnAnimationComplete;
            ISkeletonAnimation animatedSkeleton = _skeletonAnimation as ISkeletonAnimation;
            if (animatedSkeleton != null)
            {
                animatedSkeleton.UpdateLocal -= HandleUpdateLocal;
                animatedSkeleton.UpdateLocal += HandleUpdateLocal;
                animatedSkeleton.OnAnimationRebuild -= HandleAnimationRebuild;
                animatedSkeleton.OnAnimationRebuild += HandleAnimationRebuild;
            }

            ResetState();
            SetFlip(false);
        }

        public void Release()
        {
            if (_skeletonAnimation != null)
            {
                _skeletonAnimation.PhysicsPositionInheritanceFactor = _physicsPositionInheritanceFactor;
                _skeletonAnimation.PhysicsRotationInheritanceFactor = _physicsRotationInheritanceFactor;
            }

            if (_animationState != null)
            {
                _animationState.Complete -= OnAnimationComplete;
            }

            ISkeletonAnimation animatedSkeleton = _skeletonAnimation as ISkeletonAnimation;
            if (animatedSkeleton != null)
            {
                animatedSkeleton.UpdateLocal -= HandleUpdateLocal;
                animatedSkeleton.OnAnimationRebuild -= HandleAnimationRebuild;
            }

            _skeletonAnimation = null;
            _animationState = null;
            _skeleton = null;
            _animationCache = null;
            _defaultFlip = false;
            _physicsPositionInheritanceFactor = Vector2.zero;
            _physicsRotationInheritanceFactor = 0f;
            _pendingPhysicsMotionWorldDelta = Vector3.zero;
            _pendingPhysicsRotationDelta = 0f;
            ClearRootMotionCompensation(true);

            ResetState();
        }

        private void ResetState()
        {
            _prevAnimationTime = 0f;
            _currentAnimationTime = 0f;
            _animationTotalDuration = 0f;
            _animationSpeed = 1f;

            _actionTime = 0f;
            _prevActionTime = 0f;
            _currentActionTime = 0f;

            _isLoop = false;
            _loopCount = 0;
            _totalLoopCountPerFrame = 0;
            _isAnimationEnd = false;
            _isAnimationEndThisFrame = false;
            _isActionEnd = false;
            _currentAnimationName = string.Empty;
        }

        public void OnUpdateAnimation(float deltaTime)
        {
            _totalLoopCountPerFrame = 0;
            _isAnimationEndThisFrame = false;

            AdvanceAnimationState(_isActionEnd ? 0f : deltaTime);

            if (_isActionEnd)
                return;

            TrackEntry current = _animationState.GetCurrent(TRACK_MAIN);
            if (current == null)
                return;

            _prevAnimationTime = _currentAnimationTime;
            _prevActionTime = _currentActionTime;

            float trackTime = current.TrackTime;
            float animDuration = GetEffectiveAnimationDuration(current.Animation);

            if (animDuration > 0f && _isLoop)
            {
                int prevLoops = (_prevAnimationTime > 0f) ? Mathf.FloorToInt(_prevAnimationTime / animDuration) : 0;
                int currentLoops = Mathf.FloorToInt(trackTime / animDuration);
                _totalLoopCountPerFrame = Mathf.Max(0, currentLoops - prevLoops);

                _currentAnimationTime = trackTime;
            }
            else
            {
                _currentAnimationTime = Mathf.Min(trackTime, animDuration);
            }

            if (!_isLoop && !_isAnimationEnd)
            {
                if (animDuration > 0f && _currentAnimationTime >= animDuration)
                {
                    _isAnimationEnd = true;
                    _isAnimationEndThisFrame = true;
                    _currentAnimationTime = animDuration;
                }
            }

            _currentActionTime += deltaTime;

            if (_actionTime > 0f)
            {
                if (_currentActionTime >= _actionTime)
                {
                    _currentActionTime = _actionTime;
                    _isActionEnd = true;
                }
            }
            else
            {
                _isActionEnd = _isAnimationEnd;
            }
        }

        public void ApplyAnimationPose()
        {
            if (_skeletonAnimation == null || _animationState == null || _skeleton == null)
                return;

            ApplyManualPhysicsMotion();
            _skeletonAnimation.ApplyAnimation();
        }

        public void SetPhysicsMotion(Vector3 worldDelta, float rotationDelta)
        {
            _pendingPhysicsMotionWorldDelta = worldDelta;
            _pendingPhysicsRotationDelta = rotationDelta;
        }

        private void AdvanceAnimationState(float deltaTime)
        {
            if (_animationState == null || _skeleton == null)
                return;

            float scaledDeltaTime = deltaTime * _animationSpeed;
            _animationState.Update(scaledDeltaTime);
            _skeleton.Update(scaledDeltaTime);
        }

        private void ApplyManualPhysicsMotion()
        {
            if (_skeleton == null || _skeletonAnimation == null)
                return;

            if (_physicsPositionInheritanceFactor != Vector2.zero)
            {
                Vector3 localDelta = _skeletonAnimation.transform.InverseTransformVector(_pendingPhysicsMotionWorldDelta);
                float translatedX = localDelta.x * _physicsPositionInheritanceFactor.x;
                float translatedY = localDelta.y * _physicsPositionInheritanceFactor.y;
                if (!Mathf.Approximately(translatedX, 0f) || !Mathf.Approximately(translatedY, 0f))
                    _skeleton.PhysicsTranslate(translatedX, translatedY);
            }

            if (!Mathf.Approximately(_physicsRotationInheritanceFactor, 0f) && !Mathf.Approximately(_pendingPhysicsRotationDelta, 0f))
                _skeleton.PhysicsRotate(0f, 0f, _pendingPhysicsRotationDelta * _physicsRotationInheritanceFactor);

            _pendingPhysicsMotionWorldDelta = Vector3.zero;
            _pendingPhysicsRotationDelta = 0f;
        }

        public void ChangeAnimation(string animationName, bool loop, float actionTime = 0f, float blendTime = 0f)
        {
            uint hash = animationName.ComputeHash();
            ChangeAnimation(hash, loop, actionTime, blendTime);
        }

        public void ChangeAnimation(uint animationNameHash, bool loop, float actionTime = 0f, float blendTime = 0f)
        {
            if (_animationState == null || _animationCache == null)
                return;

            if (!_animationCache.TryGetValue(animationNameHash, out Spine.Animation animation))
                return;

            _prevAnimationTime = 0f;
            _currentAnimationTime = 0f;
            _isAnimationEnd = false;
            _isAnimationEndThisFrame = false;
            _isActionEnd = false;
            _totalLoopCountPerFrame = 0;
            _prevActionTime = 0f;
            _currentActionTime = 0f;

            _currentAnimationName = animation.Name;
            _actionTime = actionTime;
            _isLoop = loop;

            TrackEntry entry = _animationState.SetAnimation(TRACK_MAIN, animation, loop);
            if (entry != null)
            {
                entry.SetMixDuration(Mathf.Max(0f, blendTime), 0f);
                _animationTotalDuration = GetEffectiveAnimationDuration(entry.Animation);

                if (!loop && actionTime <= 0f)
                {
                    entry.TrackEnd = float.PositiveInfinity;
                }
            }
        }
        public void ChangeAnimationKeepRate(string animationName, bool loop, float blendTime = 0f)
        {
            uint hash = animationName.ComputeHash();
            ChangeAnimationKeepRate(hash, loop, blendTime);
        }

        public void ChangeAnimationKeepRate(uint animationNameHash, bool loop, float blendTime = 0f)
        {
            if (_animationState == null || _animationCache == null)
                return;

            if (!_animationCache.TryGetValue(animationNameHash, out Spine.Animation animation))
                return;

            float currentRate = (_animationTotalDuration > 0f)
                ? _currentAnimationTime / _animationTotalDuration
                : 0f;

            _currentAnimationName = animation.Name;
            _isLoop = loop;
            _isAnimationEnd = false;
            _isAnimationEndThisFrame = false;
            _totalLoopCountPerFrame = 0;

            TrackEntry entry = _animationState.SetAnimation(TRACK_MAIN, animation, loop);
            if (entry != null)
            {
                entry.SetMixDuration(Mathf.Max(0f, blendTime), 0f);
                _animationTotalDuration = GetEffectiveAnimationDuration(entry.Animation);

                float restoredTime = _animationTotalDuration * currentRate;
                entry.TrackTime = restoredTime;
                _currentAnimationTime = restoredTime;
                _prevAnimationTime = restoredTime;

                if (!loop)
                    entry.TrackEnd = float.PositiveInfinity;
            }
        }

        public float ConvertTimeFromNormalizedRate(float normalizedRate)
        {
            return _animationTotalDuration * Mathf.Clamp01(normalizedRate);
        }

        private float GetEffectiveAnimationDuration(Spine.Animation animation)
        {
            if (animation == null)
                return 0f;

            if (animation.Duration > 0f)
                return animation.Duration;

            float fps = _skeleton != null ? _skeleton.Data.Fps : 0f;
            if (fps <= 0f)
                fps = 30f;

            return 1f / fps;
        }

        public float ConvertTimeFromFrameRate(float frameRate, float fps = 0f)
        {
            if (frameRate <= 0f)
                return 0f;

            float resolvedFps = fps;
            if (resolvedFps <= 0f)
                resolvedFps = _skeleton != null ? _skeleton.Data.Fps : 0f;

            if (resolvedFps <= 0f)
                resolvedFps = 30f;

            return frameRate / resolvedFps;
        }

        public float ConvertFrameRateFromTime(float time, float fps = 0f)
        {
            if (time <= 0f)
                return 0f;

            float resolvedFps = fps;
            if (resolvedFps <= 0f)
                resolvedFps = _skeleton != null ? _skeleton.Data.Fps : 0f;

            if (resolvedFps <= 0f)
                resolvedFps = 30f;

            return time * resolvedFps;
        }

        public bool TryGetSocketLocalPose(SpineAnimationDesc animationDesc, Transform rootTransform, string socketName,
            out Vector3 localPosition, out Quaternion localRotation)
        {
            localPosition = Vector3.zero;
            localRotation = Quaternion.identity;

            if (animationDesc == null || rootTransform == null || string.IsNullOrEmpty(socketName))
                return false;

            if (_skeletonAnimation == null || _skeleton == null)
                return false;

            SpineSocketData socketData = animationDesc.FindSocket(socketName);
            if (socketData == null || string.IsNullOrEmpty(socketData._boneName))
                return false;

            Bone socketBone = _skeleton.FindBone(socketData._boneName);
            if (socketBone == null)
                return false;

            Transform skeletonTransform = _skeletonAnimation.transform;
            Vector3 socketSkeletonLocalPosition = socketData.GetSkeletonPosition(socketBone);
            Quaternion socketSkeletonLocalRotation = Quaternion.Euler(0f, 0f, socketData.GetSkeletonRotationZ(socketBone));

            Vector3 socketWorldPosition = skeletonTransform.TransformPoint(socketSkeletonLocalPosition);
            Quaternion socketWorldRotation = skeletonTransform.rotation * socketSkeletonLocalRotation;

            localPosition = rootTransform.InverseTransformPoint(socketWorldPosition);
            localRotation = Quaternion.Inverse(rootTransform.rotation) * socketWorldRotation;
            return true;
        }

        public bool TryExtractRootMotionDelta(string rootBoneName, bool usePositionX, bool usePositionY,
            float scaleX, float scaleY, out Vector2 delta)
        {
            delta = Vector2.zero;

            if (_animationState == null || _skeleton == null || string.IsNullOrEmpty(rootBoneName))
                return false;

            Bone rootMotionBone = _skeleton.FindBone(rootBoneName);
            if (rootMotionBone == null)
                return false;

            TrackEntry currentTrack = _animationState.GetCurrent(TRACK_MAIN);
            if (currentTrack == null)
                return false;

            int rootBoneIndex = rootMotionBone.Data.Index;
            Vector2 accumulatedDelta = Vector2.zero;

            TrackEntry nextTrack = null;
            TrackEntry track = currentTrack;
            while (track != null)
            {
                Vector2 currentDelta = GetAnimationRootMotionDelta(track.Animation, track.AnimationLast, track.AnimationTime, rootBoneIndex);
                if (currentDelta.sqrMagnitude > 0f)
                {
                    float mixAlpha = 1f;
                    ApplyTrackMixAlpha(ref mixAlpha, nextTrack, track);
                    accumulatedDelta += currentDelta * mixAlpha;
                }

                nextTrack = track;
                track = track.MixingFrom;
            }

            accumulatedDelta.x *= _skeleton.ScaleX * scaleX;
            accumulatedDelta.y *= _skeleton.ScaleY * scaleY;

            if (usePositionX == false)
                accumulatedDelta.x = 0f;

            if (usePositionY == false)
                accumulatedDelta.y = 0f;

            delta = accumulatedDelta;
            return true;
        }

        public void SetRootMotionCompensation(string rootBoneName, bool compensateX, bool compensateY)
        {
            if (string.IsNullOrEmpty(rootBoneName) || (compensateX == false && compensateY == false))
            {
                ClearRootMotionCompensation();
                return;
            }

            bool boneChanged = _rootMotionBoneName != rootBoneName;

            _rootMotionCompensationEnabled = true;
            _pendingRootMotionCompensationClear = false;
            _rootMotionCompensateX = compensateX;
            _rootMotionCompensateY = compensateY;
            _rootMotionBoneName = rootBoneName;

            if (boneChanged || _rootMotionBone == null)
                RefreshRootMotionBone();
        }

        public void ClearRootMotionCompensation(bool immediate = false)
        {
            if (immediate == false && HasActiveRootMotionBlendOut())
            {
                _pendingRootMotionCompensationClear = true;
                return;
            }

            _rootMotionCompensationEnabled = false;
            _pendingRootMotionCompensationClear = false;
            _rootMotionCompensateX = false;
            _rootMotionCompensateY = false;
            _rootMotionBoneName = string.Empty;
            _rootMotionBone = null;
            _rootMotionBoneInitialPosition = Vector2.zero;
        }

        public void SetFlip(bool facingLeft)
        {
            if (_skeleton != null)
            {
                bool useFlippedScale = _defaultFlip ? !facingLeft : facingLeft;
                _skeleton.ScaleX = useFlippedScale ? -1f : 1f;
            }
        }

        public bool GetFlip()
        {
            if (_skeleton == null)
                return false;

            bool useFlippedScale = _skeleton.ScaleX < 0f;
            return _defaultFlip ? !useFlippedScale : useFlippedScale;
        }

        public TrackEntry PlayOverlay(string animationName, int trackIndex = TRACK_OVERLAY,
            bool loop = false, float mixDuration = 0f)
        {
            uint hash = animationName.ComputeHash();
            return PlayOverlay(hash, trackIndex, loop, mixDuration);
        }

        public TrackEntry PlayOverlay(uint animationNameHash, int trackIndex = TRACK_OVERLAY,
            bool loop = false, float mixDuration = 0f)
        {
            if (_animationState == null || _animationCache == null)
                return null;

            if (!_animationCache.TryGetValue(animationNameHash, out Spine.Animation animation))
                return null;

            TrackEntry entry = _animationState.SetAnimation(trackIndex, animation, loop);
            if (entry != null)
            {
                entry.SetMixDuration(mixDuration, 0f);
                if (!loop)
                    _animationState.AddEmptyAnimation(trackIndex, 0.2f, 0f);
            }
            return entry;
        }

        public void ClearOverlay(int trackIndex = TRACK_OVERLAY, float mixDuration = 0.2f)
        {
            _animationState?.AddEmptyAnimation(trackIndex, mixDuration, 0f);
        }

        public void SetAnimationSpeed(float speed)
        {
            _animationSpeed = speed;
            if (_skeletonAnimation != null)
                _skeletonAnimation.timeScale = speed;
        }

        public float GetAnimationSpeed()
        {
            return _animationSpeed;
        }

        private void HandleAnimationRebuild(ISkeletonAnimation animatedSkeleton)
        {
            _skeleton = _skeletonAnimation != null ? _skeletonAnimation.Skeleton : null;
            _animationState = _skeletonAnimation != null ? _skeletonAnimation.AnimationState : null;
            _animationCache = _skeleton != null ? GetOrCreateAnimationCache(_skeleton.Data) : null;

            if (_rootMotionCompensationEnabled)
                RefreshRootMotionBone();
        }

        private void HandleUpdateLocal(ISkeletonAnimation animatedSkeleton)
        {
            if (_pendingRootMotionCompensationClear && HasActiveRootMotionBlendOut() == false)
            {
                ClearRootMotionCompensation(true);
                return;
            }

            if (_rootMotionCompensationEnabled == false)
                return;

            if (_rootMotionBone == null)
            {
                RefreshRootMotionBone();
                if (_rootMotionBone == null)
                    return;
            }

            if (_rootMotionCompensateX)
                _rootMotionBone.X = _rootMotionBoneInitialPosition.x;

            if (_rootMotionCompensateY)
                _rootMotionBone.Y = _rootMotionBoneInitialPosition.y;
        }

        private void RefreshRootMotionBone()
        {
            _rootMotionBone = null;
            _rootMotionBoneInitialPosition = Vector2.zero;

            if (_skeleton == null || string.IsNullOrEmpty(_rootMotionBoneName))
                return;

            _rootMotionBone = _skeleton.FindBone(_rootMotionBoneName);
            if (_rootMotionBone == null)
                return;

            _rootMotionBoneInitialPosition = new Vector2(_rootMotionBone.Data.X, _rootMotionBone.Data.Y);
        }

        private bool HasActiveRootMotionBlendOut()
        {
            if (_animationState == null)
                return false;

            TrackEntry currentTrack = _animationState.GetCurrent(TRACK_MAIN);
            return currentTrack != null && currentTrack.MixingFrom != null;
        }

        private static Vector2 GetAnimationRootMotionDelta(Spine.Animation animation, float startTime, float endTime, int rootBoneIndex)
        {
            if (animation == null || Mathf.Approximately(startTime, endTime))
                return Vector2.zero;

            TranslateTimeline translateTimeline = animation.FindTranslateTimelineForBone(rootBoneIndex);
            TranslateXTimeline xTimeline = animation.FindTimelineForBone<TranslateXTimeline>(rootBoneIndex);
            TranslateYTimeline yTimeline = animation.FindTimelineForBone<TranslateYTimeline>(rootBoneIndex);

            Vector2 startPosition = EvaluateRootMotionPosition(translateTimeline, xTimeline, yTimeline, startTime);
            Vector2 endPosition = EvaluateRootMotionPosition(translateTimeline, xTimeline, yTimeline, endTime);
            Vector2 delta = endPosition - startPosition;

            if (startTime > endTime)
            {
                Vector2 loopEndPosition = EvaluateRootMotionPosition(translateTimeline, xTimeline, yTimeline, animation.Duration);
                Vector2 loopStartPosition = EvaluateRootMotionPosition(translateTimeline, xTimeline, yTimeline, 0f);
                delta += loopEndPosition - loopStartPosition;
            }

            return delta;
        }

        private static Vector2 EvaluateRootMotionPosition(TranslateTimeline translateTimeline,
            TranslateXTimeline xTimeline, TranslateYTimeline yTimeline, float time)
        {
            if (translateTimeline != null)
                return translateTimeline.Evaluate(time);

            if (xTimeline != null || yTimeline != null)
                return TimelineExtensions.Evaluate(xTimeline, yTimeline, time);

            return Vector2.zero;
        }

        private static void ApplyTrackMixAlpha(ref float accumulatedAlpha, TrackEntry nextTrack, TrackEntry track)
        {
            float mix;
            if (nextTrack != null)
            {
                if (Mathf.Approximately(nextTrack.MixDuration, 0f))
                {
                    mix = 1f;
                }
                else
                {
                    mix = Mathf.Clamp01(nextTrack.MixTime / nextTrack.MixDuration);
                }

                float mixAndAlpha = track.Alpha * nextTrack.InterruptAlpha * (1f - mix);
                accumulatedAlpha *= mixAndAlpha;
                return;
            }

            if (Mathf.Approximately(track.MixDuration, 0f))
            {
                mix = 1f;
            }
            else
            {
                mix = Mathf.Clamp01(track.Alpha * (track.MixTime / track.MixDuration));
            }

            accumulatedAlpha *= mix;
        }

        private static Dictionary<uint, Spine.Animation> GetOrCreateAnimationCache(SkeletonData data)
        {
            if (_sharedAnimationCache.TryGetValue(data, out var existing))
                return existing;

            var cache = new Dictionary<uint, Spine.Animation>();
            var animations = data.Animations;
            for (int i = 0, n = animations.Count; i < n; i++)
            {
                Spine.Animation anim = animations.Items[i];
                uint hash = anim.Name.ComputeHash();
                cache[hash] = anim;
            }

            _sharedAnimationCache[data] = cache;
            return cache;
        }

        public static void ClearSharedCache()
        {
            _sharedAnimationCache.Clear();
        }

        public static void ClearSharedCache(SkeletonData data)
        {
            _sharedAnimationCache.Remove(data);
        }

        public Spine.Animation FindAnimation(uint animationNameHash)
        {
            if (_animationCache != null && _animationCache.TryGetValue(animationNameHash, out Spine.Animation animation))
                return animation;
            return null;
        }

        public Spine.Animation FindAnimation(string animationName)
        {
            return FindAnimation(animationName.ComputeHash());
        }

        private void OnAnimationComplete(TrackEntry trackEntry)
        {
            if (trackEntry.TrackIndex != TRACK_MAIN)
                return;

            if (_isLoop)
            {
                if (_loopCount > 0)
                {
                    _loopCount--;
                    if (_loopCount <= 0)
                    {
                        _isAnimationEnd = true;
                        _isAnimationEndThisFrame = true;
                        _isLoop = false;
                    }
                }
            }
            else
            {
                _isAnimationEnd = true;
                _isAnimationEndThisFrame = true;
            }
        }
    }
}
