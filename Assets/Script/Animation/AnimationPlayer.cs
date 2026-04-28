using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace GameFramework
{
    public class AnimationPlayer
    {
        private AnimationTimeProcessor _animationTimeProcessor = new AnimationTimeProcessor();
        private SpriteSheetAnimationData _currentAnimationData = null;

        public bool _isAnimationEnd { get { return _animationTimeProcessor._isAnimationEnd; } }
        public bool _isAnimationEndThisFrame { get { return _animationTimeProcessor._isAnimationEndThisFrame; } }
        public bool _isActionEnd { get { return _animationTimeProcessor._isActionEnd; } }
        public int _prevAnimationIndex { get { return _animationTimeProcessor._prevAnimationIndex; } }
        public int _currentAnimationIndex { get { return _animationTimeProcessor._currentIndex; } }
        public float _prevAnimationTime { get { return _animationTimeProcessor._prevAnimationTime; } }
        public float _currentAnimationTime { get { return _animationTimeProcessor._currentAnimationTime; } }
        public float _prevActionTime { get { return _animationTimeProcessor._prevActionTime; } }
        public float _currentActionTime { get { return _animationTimeProcessor._currentActionTime; } }
        public int _totalLoopCountPerFrame { get { return _animationTimeProcessor._totalLoopCountPerFrame; } }
        public int _animationFrameCount { get { return _animationTimeProcessor._frameCount; } }
        public float _animationTotalDuration { get { return _currentAnimationData?.getTotalDuration() ?? 0f; } }
        public string _currentAnimationName { get { return _currentAnimationData?._name ?? string.Empty; } }

        public void Initialize()
        {
            _animationTimeProcessor.Initialize();
            _currentAnimationData = null;
        }

        public void OnUpdateAnimation(float deltaTime)
        {
            _animationTimeProcessor.UpdateTime(deltaTime);
        }

        public void Release()
        {

        }

        public float ConvertTimeFromFrameRate(float frameRate)
        {
            return _animationTimeProcessor.ConvertTimeFromFrameRate(frameRate);
        }

        public float ConvertFrameRateFromTime(float time)
        {
            return _animationTimeProcessor.ConvertFrameRateFromTime(time);
        }

        public void SetAnimationSpeed(float speed)
        {
            _animationTimeProcessor._animationSpeed = Mathf.Max(0.01f, speed);
        }

        public float GetAnimationSpeed()
        {
            return _animationTimeProcessor._animationSpeed;
        }

        public void ChangeAnimation(SpriteSheetAnimationData playData, float actionTime = 0f, bool forceLoopByActionTime = false)
        {
            _currentAnimationData = playData;
            if (playData == null)
                return;

            _animationTimeProcessor.SetAnimationData(playData, actionTime, forceLoopByActionTime);
        }

        public void ChangeAnimationKeepRate(SpriteSheetAnimationData playData)
        {
            _currentAnimationData = playData;
            if (playData == null)
                return;

            _animationTimeProcessor.ChangeAnimationKeepRate(playData);
        }

        public Sprite GetCurrentSprite()
        {
            if (_currentAnimationData == null)
                return null;

            if (_currentAnimationData._sprites.Length <= _animationTimeProcessor._currentIndex)
            {
                DebugUtill.Assert(false, "스프라이트 Out Of Index 입니다. AnimationData가 잘못되어 있지는 않나요? End Frame을 확인해 주세요. [Length: {0}] [Index: {1}] [Loop: {2}]", _currentAnimationData._sprites.Length, _animationTimeProcessor._currentIndex, _animationTimeProcessor._isLoop);
                return null;
            }

            return _currentAnimationData._sprites[_animationTimeProcessor._currentIndex];
        }

        public bool GetCurrentFlip()
        {
            if (_currentAnimationData == null)
                return false;

            return _currentAnimationData._flip;
        }
    }
}