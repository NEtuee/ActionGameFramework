using Spine.Unity;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace GameFramework
{
    public enum RenderType
    {
        SpriteRenderer,
        SpineAnimation,
    }

    public class RenderActorComponent : ActorComponentBase
    {
        public override ActorComponentType GetActorComponentType() { return ActorComponentType.Render; }

        public RenderType _renderType { get; private set; } = RenderType.SpriteRenderer;
        public SpriteRenderer _spriteRenderer { get; private set; } = null;
        public SkeletonAnimation _skeletonAnimation { get; private set; } = null;
        public SpineAnimationDesc _spineAnimationDesc { get; private set; } = null;
        public bool _isSpine => _renderType == RenderType.SpineAnimation;
        public bool _defaultSpineFlip => _spineAnimationDesc != null && _spineAnimationDesc._defaultFlip;

        private GameObject _renderInstance = null;

        private float _flashDuration = 0.0f;
        private float _flashTimer = 0.0f;
        private float _invincibleBlinkTimer = 0.0f;
        private int _invincibleBlinkStateCount = 0;

        private MaterialPropertyBlock _mpb;
        private Renderer _flashRenderer;
        private static readonly int s_flashRateId = Shader.PropertyToID("_FlashRate");
        private const float kInvincibleBlinkRate = 12.0f;

        public override void OnComponentAdded()
        {
            base.OnComponentAdded();
        }

        public void SetupRenderer(CharacterInfo characterInfo)
        {
            if (characterInfo._renderPrefab != null)
            {
                _renderInstance = Object.Instantiate(characterInfo._renderPrefab, _ownerActor._transform);
                _renderInstance.transform.localPosition = Vector3.zero;

                _skeletonAnimation = _renderInstance.GetComponentInChildren<SkeletonAnimation>();
                if (_skeletonAnimation != null)
                {
                    _renderType = RenderType.SpineAnimation;
                    _spineAnimationDesc = _renderInstance.GetComponentInChildren<SpineAnimationDesc>();
                    _flashRenderer = _skeletonAnimation.GetComponent<MeshRenderer>();
                }
                else
                {
                    _spriteRenderer = _renderInstance.GetComponentInChildren<SpriteRenderer>();
                    _renderType = RenderType.SpriteRenderer;
                    _spineAnimationDesc = null;
                    _flashRenderer = _spriteRenderer;

                    if (_spriteRenderer != null)
                        _spriteRenderer.sharedMaterial = GameMaster.Instance._characterMaterial;
                }
            }
            else
            {
                SetupFallbackSpriteRenderer();
            }

            _mpb = new MaterialPropertyBlock();
            SetRendererVisible(true);
            SetFlashRate(0.0f);
        }

        public void SetupForGimmick()
        {
            _spriteRenderer = _ownerActor.GetComponent<SpriteRenderer>();
            if (_spriteRenderer == null)
            {
                SetupFallbackSpriteRenderer();
            }
            else
            {
                _spriteRenderer.sharedMaterial = GameMaster.Instance._characterMaterial;
            }

            _renderType = RenderType.SpriteRenderer;
            _flashRenderer = _spriteRenderer;

            _mpb = new MaterialPropertyBlock();
            SetRendererVisible(true);
            SetFlashRate(0.0f);
        }

        private void SetupFallbackSpriteRenderer()
        {
            GameObject renderGameObject = new GameObject("Renderer");
            _spriteRenderer = renderGameObject.AddComponent<SpriteRenderer>();
            _spriteRenderer.sortingLayerName = "Object";
            _spriteRenderer.sortingOrder = 5;

            renderGameObject.transform.SetParent(_ownerActor._transform);
            renderGameObject.transform.localPosition = Vector3.zero;

            _spriteRenderer.sharedMaterial = GameMaster.Instance._characterMaterial;

            _flashRenderer = _spriteRenderer;
            _renderInstance = renderGameObject;
        }

        public override void OnInitialize()
        {
            base.OnInitialize();

            _flashDuration = 0.0f;
            _flashTimer = 0.0f;
            _invincibleBlinkTimer = 0.0f;
            SetRendererVisible(true);
            SetFlashRate(0.0f);

            ResetRenderFlipState();
        }

        public override void OnUpdateFrame(float deltaTime)
        {
            UpdateFlashEffect(deltaTime);
            UpdateInvincibleBlink(deltaTime);

            if (_isSpine)
                ApplySpineBlinkVisibility();
        }

        public override void OnRelease()
        {
            // if (_spriteRenderer != null)
            //     _spriteRenderer.sprite = null;

            _flashDuration = 0.0f;
            _flashTimer = 0.0f;
            _invincibleBlinkTimer = 0.0f;
            _invincibleBlinkStateCount = 0;
            SetRendererVisible(true);
            SetFlashRate(0.0f);
        }

        public void DestroyRenderInstance()
        {
            if (_renderInstance != null)
            {
                Object.Destroy(_renderInstance);
                _renderInstance = null;
            }

            _spriteRenderer = null;
            _skeletonAnimation = null;
            _spineAnimationDesc = null;
            _flashRenderer = null;
            _renderType = RenderType.SpriteRenderer;
        }

        public void FlashWhite(float duration)
        {
            _flashDuration = duration;
            _flashTimer = 0.0f;

            SetFlashRate(1.0f);
        }

        public void AddInvincibleBlinkState()
        {
            if (_isSpine == false)
                return;

            _invincibleBlinkStateCount++;
            if (_invincibleBlinkStateCount == 1)
                _invincibleBlinkTimer = 0.0f;

            ApplySpineBlinkVisibility();
        }

        public void RemoveInvincibleBlinkState()
        {
            if (_isSpine == false)
                return;

            if (_invincibleBlinkStateCount <= 0)
            {
                DebugUtill.Assert(false, "무적 렌더 상태가 이미 해제되어 있습니다.");
                _invincibleBlinkStateCount = 0;
                return;
            }

            _invincibleBlinkStateCount--;
            if (_invincibleBlinkStateCount == 0)
                _invincibleBlinkTimer = 0.0f;

            ApplySpineBlinkVisibility();
        }

        public void SetSprite(Sprite sprite)
        {
            if (_spriteRenderer == null)
                return;

            _spriteRenderer.sprite = sprite;
        }

        private void ResetRenderFlipState()
        {
            if (_isSpine)
            {
                if (_skeletonAnimation?.Skeleton != null)
                    _skeletonAnimation.Skeleton.ScaleX = _defaultSpineFlip ? -1f : 1f;

                return;
            }

            if (_spriteRenderer != null)
                _spriteRenderer.flipX = false;
        }

        private void UpdateFlashEffect(float deltaTime)
        {
            if (_flashDuration <= 0.0f)
                return;

            _flashTimer = Mathf.Clamp(_flashTimer + deltaTime, 0.0f, _flashDuration);
            float flashRate = _flashTimer <= 0.0f ? 1.0f : Mathf.Lerp(1.0f, 0.0f, _flashTimer / _flashDuration);

            SetFlashRate(flashRate);

            if (flashRate <= 0.0f)
            {
                _flashDuration = 0.0f;
                _flashTimer = 0.0f;
            }
        }

        private void UpdateInvincibleBlink(float deltaTime)
        {
            if (_isSpine == false || _invincibleBlinkStateCount <= 0)
                return;

            _invincibleBlinkTimer += deltaTime;
        }

        private float ResolveInvincibleBlinkRate()
        {
            if (_invincibleBlinkStateCount <= 0)
                return 0.0f;

            return Mathf.PingPong(_invincibleBlinkTimer * kInvincibleBlinkRate, 1.0f);
        }

        private void ApplySpineBlinkVisibility()
        {
            if (_isSpine == false)
                return;

            if (_invincibleBlinkStateCount <= 0)
            {
                SetRendererVisible(true);
                return;
            }

            bool isHidden = ResolveInvincibleBlinkRate() > 0.5f;
            SetRendererVisible(!isHidden);
        }

        private void SetFlashRate(float value)
        {
            if (_flashRenderer == null)
                return;

            _flashRenderer.GetPropertyBlock(_mpb);
            _mpb.SetFloat(s_flashRateId, value);
            _flashRenderer.SetPropertyBlock(_mpb);
        }

        private void SetRendererVisible(bool visible)
        {
            if (_flashRenderer == null)
                return;

            if (_flashRenderer.enabled == visible)
                return;

            _flashRenderer.enabled = visible;
        }
    }
}