using UnityEngine;

namespace GameFramework
{
    public class AnimationTimeProcessor
    {

        private float[] _durations = null;

        private float _animationTime = 0f;
        private float _actionTime = 0f;

        private float _animationEndTime = 0f;

        public bool _isLoop { get; private set; } = false;
        public bool _isActionEnd { get; private set; } = false;
        public bool _isAnimationEnd { get; private set; } = false;

        public bool _isAnimationLoopedThisFrame { get; private set; } = false;
        public bool _isAnimationEndThisFrame { get; private set; } = false;

        private int _animationLoopCount = 0;
        public int _totalLoopCountPerFrame { get; private set; }

        public float _currentAnimationTime { get; private set; } = 0f;
        public float _prevActionTime { get; private set; } = 0f;
        public float _currentActionTime = 0f;
        public int _currentIndex { get; private set; } = 0;
        public float _currentAnimationRate { get { return _animationTime > 0f ? _currentAnimationTime / _animationTime : 0f; } }
        private int _endIndex = 0;

        public float _prevAnimationTime { get; private set; } = 0f;
        private int _prevIndex = 0;
        public float _prevAnimationRate { get { return _animationTime > 0f ? _prevAnimationTime / _animationTime : 0f; } }
        public int _prevAnimationIndex { get { return _prevIndex; } }
        public int _frameCount { get { return _durations != null ? _durations.Length : 0; } }

        public float _animationSpeed { get; set; } = 1f;


        private float _frameDurationStack = 0f;


        public void Initialize()
        {
            _durations = null;
            _frameDurationStack = 0f;

            _isActionEnd = false;
            _isLoop = false;
            _isAnimationLoopedThisFrame = false;
            _isAnimationEndThisFrame = false;
            _isAnimationEnd = false;

            _actionTime = 0f;
            _currentActionTime = 0f;

            _animationLoopCount = 0;

            _currentAnimationTime = 0f;
            _prevActionTime = 0f;
            _currentActionTime = 0f;
            _currentIndex = 0;
            _endIndex = 0;

            _prevAnimationTime = 0f;
            _prevIndex = 0;


            _animationTime = 0f;

            _animationEndTime = 0f;

            _totalLoopCountPerFrame = 0;
            _animationSpeed = 1f;
        }

        public void UpdateTime(float deltaTime)
        {
            _totalLoopCountPerFrame = 0;
            _isAnimationEndThisFrame = false;
            _isAnimationLoopedThisFrame = false;

            if (_isActionEnd == true)
                return;

            if (_durations == null)
                return;

            if (_animationSpeed == 0f)
            {
                DebugUtill.Assert(false, "애니메이션 속도는 0이 될 수 없습니다.");
                _animationSpeed = 1f;
            }

            if (_isAnimationEnd == false)
            {
                float scaledDeltaTime = deltaTime * _animationSpeed;
                _prevAnimationTime = _currentAnimationTime;
                _prevIndex = _currentIndex;

                _currentAnimationTime += scaledDeltaTime;

                UpdateTimeInner(scaledDeltaTime);
            }

            _prevActionTime = _currentActionTime;
            _currentActionTime += deltaTime;

            if(_actionTime > 0f)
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

        private bool UpdateTimeInner(float deltaTime)
        {
            bool forceEnd = false;

            for (int index = _currentIndex; index < _endIndex; ++index)
            {
                _currentIndex = index;
                if (_currentAnimationTime < _frameDurationStack + _durations[index])
                    break;

                _frameDurationStack += _durations[index];
            }

            _isAnimationEnd = CurrentAnimationIsEndInner();

            if ((_isLoop || _animationLoopCount > 0) && _isAnimationEnd)
            {
                _isAnimationEnd = false;
                while (_prevAnimationTime >= _animationEndTime)
                {
                    _prevAnimationTime -= _animationTime;
                }

                while (_currentAnimationTime >= _animationEndTime)
                {
                    _currentAnimationTime -= _animationTime;
                    ++_totalLoopCountPerFrame;
                    if (_animationLoopCount > 0 && --_animationLoopCount <= 0)
                    {
                        _isAnimationEnd = true;
                        _isLoop = false;

                        _currentAnimationTime = _animationTime;

                        break;
                    }
                }

                _isAnimationLoopedThisFrame = _isLoop || _animationLoopCount != 0;
                _frameDurationStack = 0f;

                float stack = 0f;
                for (int index = 0; index < _endIndex; ++index)
                {
                    stack += _durations[index];
                    _currentIndex = index;

                    if (_currentAnimationTime < stack)
                        break;

                    _frameDurationStack += _durations[index];
                }

                _animationSpeed = 1f;
            }
            else if (_isAnimationEnd)
            {
                _currentIndex = _endIndex - 1;
                _currentAnimationTime = _animationEndTime;
            }

            if (forceEnd)
            {
                _isAnimationEnd = true;
                return true;
            }

            _isAnimationEndThisFrame = _isAnimationEnd;
            return _isAnimationEnd;
        }

        public void ChangeAnimationKeepRate(SpriteSheetAnimationData animationData)
        {
            if (animationData == null)
                return;

            float currentRate = _currentAnimationRate;
            float prevRate = _prevAnimationRate;
            SetAnimationData(animationData);

            _currentAnimationTime = _animationTime * currentRate;
            _prevAnimationTime = _animationTime * prevRate;
            _prevActionTime = 0f;

            for (int index = 0; index < _endIndex; ++index)
            {
                float stack = _frameDurationStack + _durations[index];
                if (_prevAnimationTime >= stack)
                    _prevIndex = index;

                _currentIndex = index;

                if (_currentAnimationTime < stack)
                    break;

                _frameDurationStack = stack;
            }
        }

        public void SetAnimationData(SpriteSheetAnimationData animationData, float actionTime = 0f, bool forceLoopByActionTime = false)
        {
            if (animationData == null)
                return;

            Initialize();

            _durations = animationData._durations;
            _animationEndTime = animationData.getTotalDuration();
            _animationTime = _animationEndTime;

            _actionTime = actionTime;

            _endIndex = animationData._durations.Length;

            bool shouldForceLoop = forceLoopByActionTime && actionTime > _animationEndTime;
            _isLoop = animationData._playCount == 0 || shouldForceLoop;
            _animationLoopCount = shouldForceLoop ? 0 : animationData._playCount;
            _animationSpeed = 1f;
        }

        public float ConvertTimeFromFrameRate(float frameRate)
        {
            if (frameRate <= 0f)
                return 0f;

            if (_durations == null || _durations.Length == 0)
                return 0f;

            int frameIndex = (int)frameRate;

            if (frameIndex >= _durations.Length)
                return _animationTime;

            float accumulatedTime = 0f;
            for (int i = 0; i < frameIndex && i < _durations.Length; ++i)
            {
                accumulatedTime += _durations[i];
            }

            float frameFraction = frameRate - frameIndex;
            accumulatedTime += _durations[frameIndex] * frameFraction;

            return accumulatedTime;
        }

        public float ConvertFrameRateFromTime(float time)
        {
            if (time <= 0f)
                return 0f;

            if (_durations == null || _durations.Length == 0)
                return 0f;

            if (time >= _animationTime)
                return _durations.Length;

            float accumulatedTime = 0f;
            for (int i = 0; i < _durations.Length; ++i)
            {
                float frameDuration = _durations[i];
                if (time < accumulatedTime + frameDuration)
                {
                    if (frameDuration <= 0f)
                        return i;

                    return i + ((time - accumulatedTime) / frameDuration);
                }

                accumulatedTime += frameDuration;
            }

            return _durations.Length;
        }

        private bool CurrentAnimationIsEndInner()
        {
            return _animationTime <= _currentAnimationTime;
        }

    }

}