using Spine;
using Spine.Unity;
using UnityEngine;

namespace GameFramework
{
    public sealed class SequenceCharacterAnimationPreviewDriver : MonoBehaviour
    {
        private const string kPreviewVisualRootName = "[CharacterSpawnPreviewVisual]";

        [SerializeField]
        private SpriteSheetPack _spriteSheetPack = null;

        private readonly AnimationPlayer _animationPlayer = new AnimationPlayer();
        private SpineAnimationPlayer _spineAnimationPlayer = null;
        private Transform _visualRoot = null;
        private SpriteRenderer _spriteRenderer = null;
        private SkeletonAnimation _skeletonAnimation = null;
        private bool _isAnimationPlayerInitialized = false;
        private bool _isSpineAnimationPlayerInitialized = false;
        private bool _hasCapturedDefaultState = false;
        private Vector3 _defaultVisualRootScale = Vector3.one;
        private Sprite _defaultSprite = null;
        private bool _defaultSpriteFlipX = false;
        private bool _defaultSpriteEnabled = false;
        private bool _currentFaceLeft = false;

        public void Configure(SpriteSheetPack spriteSheetPack)
        {
            _spriteSheetPack = spriteSheetPack;
            _hasCapturedDefaultState = false;
            RefreshTargets();
            CaptureDefaultState();
        }

        public void ApplyPreview(SequenceCharacterAnimationRuntimeSpec runtimeSpec, float localTime)
        {
            if (runtimeSpec == null || runtimeSpec.IsValid() == false)
            {
                RestoreDefaultState();
                return;
            }

            RefreshTargets();
            CaptureDefaultState();
            ApplyFacing(runtimeSpec);

            if (_skeletonAnimation != null)
            {
                ApplySpinePreview(runtimeSpec, localTime);
                return;
            }

            ApplySpritePreview(runtimeSpec, localTime);
        }

        public void ClearPreview()
        {
            RefreshTargets();
            RestoreDefaultState();
        }

        private void RefreshTargets()
        {
            _visualRoot = ResolveVisualRoot();
            _spriteRenderer = ResolveSpriteRenderer();
            _skeletonAnimation = ResolveSkeletonAnimation();

            if (_spineAnimationPlayer == null)
                _spineAnimationPlayer = new SpineAnimationPlayer();

            if (_skeletonAnimation != null)
            {
                if (_isSpineAnimationPlayerInitialized == false || _spineAnimationPlayer._SkeletonAnimation != _skeletonAnimation)
                {
                    _skeletonAnimation.Initialize(false);
                    _spineAnimationPlayer.Initialize(_skeletonAnimation, false);
                    _isSpineAnimationPlayerInitialized = true;
                }
            }
            else if (_isSpineAnimationPlayerInitialized)
            {
                _spineAnimationPlayer.Release();
                _isSpineAnimationPlayerInitialized = false;
            }

            if (_isAnimationPlayerInitialized == false)
            {
                _animationPlayer.Initialize();
                _isAnimationPlayerInitialized = true;
            }
        }

        private void CaptureDefaultState()
        {
            if (_hasCapturedDefaultState)
                return;

            _defaultVisualRootScale = _visualRoot != null ? _visualRoot.localScale : Vector3.one;
            _currentFaceLeft = _defaultVisualRootScale.x < 0f;

            if (_spriteRenderer != null)
            {
                _defaultSprite = _spriteRenderer.sprite;
                _defaultSpriteFlipX = _spriteRenderer.flipX;
                _defaultSpriteEnabled = _spriteRenderer.enabled;
            }

            _hasCapturedDefaultState = true;
        }

        private void RestoreDefaultState()
        {
            if (_hasCapturedDefaultState == false)
                return;

            if (_visualRoot != null)
                _visualRoot.localScale = _defaultVisualRootScale;

            _currentFaceLeft = _defaultVisualRootScale.x < 0f;

            if (_spriteRenderer != null)
            {
                _spriteRenderer.sprite = _defaultSprite;
                _spriteRenderer.flipX = _defaultSpriteFlipX;
                _spriteRenderer.enabled = _defaultSpriteEnabled;
            }

            if (_skeletonAnimation != null)
            {
                _skeletonAnimation.AnimationState?.ClearTracks();
                Skeleton skeleton = _skeletonAnimation.Skeleton;
                if (skeleton != null)
                {
                    skeleton.SetToSetupPose();
                    skeleton.UpdateWorldTransform(Skeleton.Physics.None);
                }

                _skeletonAnimation.ApplyAnimation();
            }
        }

        private void ApplySpritePreview(SequenceCharacterAnimationRuntimeSpec runtimeSpec, float localTime)
        {
            if (_spriteRenderer == null || _spriteSheetPack == null)
            {
                RestoreDefaultState();
                return;
            }

            SpriteSheetAnimationData animationData = _spriteSheetPack.FindAnimationData(runtimeSpec._animationName);
            if (animationData == null)
            {
                RestoreDefaultState();
                return;
            }

            _animationPlayer.ChangeAnimation(animationData, runtimeSpec._actionTime, true);
            _animationPlayer.SetAnimationSpeed(1f);
            _animationPlayer.OnUpdateAnimation(Mathf.Max(0f, localTime));

            _spriteRenderer.sprite = _animationPlayer.GetCurrentSprite();
            _spriteRenderer.flipX = _animationPlayer.GetCurrentFlip();
            _spriteRenderer.enabled = _spriteRenderer.sprite != null;
        }

        private void ApplySpinePreview(SequenceCharacterAnimationRuntimeSpec runtimeSpec, float localTime)
        {
            if (_skeletonAnimation == null || _spineAnimationPlayer == null)
            {
                RestoreDefaultState();
                return;
            }

            Spine.Animation animation = _spineAnimationPlayer.FindAnimation(runtimeSpec._animationName);
            if (animation == null)
            {
                RestoreDefaultState();
                return;
            }

            bool loop = ResolveSpineLoop(animation, runtimeSpec._actionTime);
            _spineAnimationPlayer.ChangeAnimation(runtimeSpec._animationName, loop, runtimeSpec._actionTime);
            _spineAnimationPlayer.SetAnimationSpeed(1f);
            _spineAnimationPlayer.OnUpdateAnimation(Mathf.Max(0f, localTime));
            _spineAnimationPlayer.ApplyAnimationPose();
        }

        private void ApplyFacing(SequenceCharacterAnimationRuntimeSpec runtimeSpec)
        {
            if (_visualRoot == null || runtimeSpec == null)
                return;

            bool baseFaceLeft = _defaultVisualRootScale.x < 0f;
            bool directionFaceLeft = ResolveDirectionFaceLeft(runtimeSpec._directionType, baseFaceLeft);
            bool targetFaceLeft = ResolveFlipFaceLeft(runtimeSpec._flipType, directionFaceLeft, _currentFaceLeft, baseFaceLeft);
            _currentFaceLeft = targetFaceLeft;

            float scaleX = Mathf.Abs(_defaultVisualRootScale.x);
            if (scaleX <= 0f)
                scaleX = 1f;

            Vector3 nextScale = _defaultVisualRootScale;
            nextScale.x = targetFaceLeft ? -scaleX : scaleX;
            _visualRoot.localScale = nextScale;
        }

        private bool ResolveDirectionFaceLeft(ActorDirectionType directionType, bool fallbackFaceLeft)
        {
            switch (directionType)
            {
                case ActorDirectionType.Left:
                    return true;
                case ActorDirectionType.Right:
                    return false;
                case ActorDirectionType.Keep:
                    return _currentFaceLeft;
                default:
                    return fallbackFaceLeft;
            }
        }

        private static bool ResolveFlipFaceLeft(ActorFlipType flipType, bool directionFaceLeft, bool currentFaceLeft, bool fallbackFaceLeft)
        {
            switch (flipType)
            {
                case ActorFlipType.True:
                    return true;
                case ActorFlipType.False:
                    return false;
                case ActorFlipType.Direction:
                    return directionFaceLeft;
                case ActorFlipType.CounterDirection:
                    return !directionFaceLeft;
                case ActorFlipType.Keep:
                    return currentFaceLeft;
                case ActorFlipType.Target:
                default:
                    return fallbackFaceLeft;
            }
        }

        private static bool ResolveSpineLoop(Spine.Animation animation, float actionTime)
        {
            if (actionTime <= 0f)
                return false;
            if (animation == null)
                return true;

            return actionTime > animation.Duration;
        }

        private Transform ResolveVisualRoot()
        {
            for (int i = 0; i < transform.childCount; i++)
            {
                Transform child = transform.GetChild(i);
                if (child != null && string.Equals(child.name, kPreviewVisualRootName, System.StringComparison.Ordinal))
                    return child;
            }

            return transform;
        }

        private SpriteRenderer ResolveSpriteRenderer()
        {
            if (_visualRoot != null)
            {
                SpriteRenderer visualRenderer = _visualRoot.GetComponentInChildren<SpriteRenderer>(true);
                if (visualRenderer != null)
                    return visualRenderer;
            }

            return GetComponent<SpriteRenderer>();
        }

        private SkeletonAnimation ResolveSkeletonAnimation()
        {
            return _visualRoot != null ? _visualRoot.GetComponentInChildren<SkeletonAnimation>(true) : null;
        }

        private void OnDestroy()
        {
            if (_spineAnimationPlayer != null)
                _spineAnimationPlayer.Release();
        }
    }
}