using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace GameFramework
{
	public class UISkillCooltimeBar
	{
		private const float kSlotSize = 150f;
		private const float kSlotPadding = 6f;
		private const float kSlotGap = 10f;
		private static readonly Vector2 kFallbackAnchoredPosition = new Vector2(0f, 28f);
		private static readonly Color kSlotBackgroundColor = new Color(0.08f, 0.09f, 0.12f, 0.9f);
		private static readonly Color kSlotBorderColor = new Color(1f, 1f, 1f, 0.16f);
		private static readonly Color kCooldownOverlayColor = new Color(0f, 0f, 0f, 0.72f);

		private sealed class CooltimeSlotVisual
		{
			public RectTransform _root;
			public Image _iconImage;
			public Image _cooldownOverlayImage;
		}

		private readonly List<CooltimeSlotVisual> _slotVisuals = new List<CooltimeSlotVisual>();
		private readonly List<ShortcutSkillCooltimeView> _cooltimeViews = new List<ShortcutSkillCooltimeView>();

		private RectTransform _anchorRoot;
		private RectTransform _contentRoot;
		private bool _ownsAnchorRoot;
		private SkillActorComponent _boundSkillComponent;

		public void Initialize(RectTransform root, RectTransform fallbackParent)
		{
			ReleaseVisuals();

			_anchorRoot = root;
			_ownsAnchorRoot = false;
			if (_anchorRoot == null)
			{
				if (fallbackParent == null)
					return;

				_anchorRoot = CreateRectTransform("SkillCooltimeRoot", fallbackParent);
				_anchorRoot.anchorMin = new Vector2(0.5f, 0f);
				_anchorRoot.anchorMax = new Vector2(0.5f, 0f);
				_anchorRoot.pivot = new Vector2(0.5f, 0f);
				_anchorRoot.anchoredPosition = kFallbackAnchoredPosition;
				_ownsAnchorRoot = _anchorRoot != null;
			}

			if (_anchorRoot == null)
				return;

			_contentRoot = CreateRectTransform("SkillCooltimeContent", _anchorRoot);
			_contentRoot.anchorMin = new Vector2(0.5f, 0.5f);
			_contentRoot.anchorMax = new Vector2(0.5f, 0.5f);
			_contentRoot.pivot = new Vector2(0.5f, 0.5f);
			_contentRoot.anchoredPosition = Vector2.zero;
			_contentRoot.gameObject.SetActive(false);
		}

		public void Bind(ActorBase actor)
		{
			_boundSkillComponent = actor != null ? actor.GetActorComponent<SkillActorComponent>() : null;
			RefreshNow();
		}

		private void ReleaseVisuals()
		{
			_boundSkillComponent = null;

			for (int i = _slotVisuals.Count - 1; i >= 0; i--)
			{
				CooltimeSlotVisual slotVisual = _slotVisuals[i];
				if (slotVisual != null && slotVisual._root != null)
					Object.Destroy(slotVisual._root.gameObject);
			}

			_slotVisuals.Clear();
			_cooltimeViews.Clear();

			if (_contentRoot != null)
				Object.Destroy(_contentRoot.gameObject);

			if (_ownsAnchorRoot && _anchorRoot != null)
				Object.Destroy(_anchorRoot.gameObject);

			_contentRoot = null;
			_anchorRoot = null;
			_ownsAnchorRoot = false;
		}

		public void OnUpdateFrame(float deltaTime)
		{
			_ = deltaTime;
			RefreshNow();
		}

		private void RefreshNow()
		{
			if (_contentRoot == null)
				return;

			if (_boundSkillComponent == null)
			{
				EnsureSlotVisuals(0);
				if (_contentRoot.gameObject.activeSelf)
					_contentRoot.gameObject.SetActive(false);
				return;
			}

			_boundSkillComponent.CollectActiveShortcutCooltimeViews(_cooltimeViews);
			EnsureSlotVisuals(_cooltimeViews.Count);

			for (int i = 0; i < _cooltimeViews.Count; i++)
				ApplySlotVisual(_slotVisuals[i], _cooltimeViews[i]);

			LayoutSlotVisuals(_cooltimeViews.Count);
			bool shouldShow = _cooltimeViews.Count > 0;
			if (_contentRoot.gameObject.activeSelf != shouldShow)
				_contentRoot.gameObject.SetActive(shouldShow);
		}

		private void EnsureSlotVisuals(int count)
		{
			if (_contentRoot == null)
				return;

			if (_slotVisuals.Count > count)
			{
				for (int i = _slotVisuals.Count - 1; i >= count; i--)
				{
					CooltimeSlotVisual slotVisual = _slotVisuals[i];
					if (slotVisual != null && slotVisual._root != null)
						Object.Destroy(slotVisual._root.gameObject);

					_slotVisuals.RemoveAt(i);
				}
			}

			for (int i = _slotVisuals.Count; i < count; i++)
				_slotVisuals.Add(CreateSlotVisual(i));
		}

		private CooltimeSlotVisual CreateSlotVisual(int slotIndex)
		{
			RectTransform root = CreateRectTransform($"SkillCooltimeSlot_{slotIndex}", _contentRoot);
			root.sizeDelta = new Vector2(kSlotSize, kSlotSize);

			Image backgroundImage = root.gameObject.AddComponent<Image>();
			backgroundImage.color = kSlotBackgroundColor;
			backgroundImage.raycastTarget = false;

			Outline outline = root.gameObject.AddComponent<Outline>();
			outline.effectColor = kSlotBorderColor;
			outline.effectDistance = new Vector2(1f, -1f);

			RectTransform iconRoot = CreateRectTransform("Icon", root);
			iconRoot.anchorMin = Vector2.zero;
			iconRoot.anchorMax = Vector2.one;
			iconRoot.offsetMin = new Vector2(kSlotPadding, kSlotPadding);
			iconRoot.offsetMax = new Vector2(-kSlotPadding, -kSlotPadding);

			Image iconImage = iconRoot.gameObject.AddComponent<Image>();
			iconImage.raycastTarget = false;
			iconImage.preserveAspect = true;

			RectTransform overlayRoot = CreateRectTransform("CooltimeOverlay", iconRoot);
			overlayRoot.anchorMin = Vector2.zero;
			overlayRoot.anchorMax = Vector2.one;
			overlayRoot.offsetMin = Vector2.zero;
			overlayRoot.offsetMax = Vector2.zero;

			Image cooldownOverlayImage = overlayRoot.gameObject.AddComponent<Image>();
			cooldownOverlayImage.raycastTarget = false;
			cooldownOverlayImage.color = kCooldownOverlayColor;
			cooldownOverlayImage.preserveAspect = true;
			cooldownOverlayImage.type = Image.Type.Filled;
			cooldownOverlayImage.fillMethod = Image.FillMethod.Radial360;
			cooldownOverlayImage.fillOrigin = (int)Image.Origin360.Top;
			cooldownOverlayImage.fillClockwise = false;

			return new CooltimeSlotVisual
			{
				_root = root,
				_iconImage = iconImage,
				_cooldownOverlayImage = cooldownOverlayImage,
			};
		}

		private void ApplySlotVisual(CooltimeSlotVisual slotVisual, ShortcutSkillCooltimeView cooltimeView)
		{
			if (slotVisual == null)
				return;

			SkillInfo skillInfo = cooltimeView._skillInfo;
			ItemInfo sourceItemInfo = InventoryPopupDragUtility.ResolveSourceItemInfo(cooltimeView._source._itemKeyHash);
			Sprite iconSprite = skillInfo != null && skillInfo._skillIcon != null ? skillInfo._skillIcon : sourceItemInfo != null ? sourceItemInfo._sprite : null;

			if (slotVisual._iconImage != null)
			{
				slotVisual._iconImage.sprite = iconSprite;
				slotVisual._iconImage.enabled = iconSprite != null;
			}

			if (slotVisual._cooldownOverlayImage != null)
			{
				slotVisual._cooldownOverlayImage.sprite = iconSprite;
				slotVisual._cooldownOverlayImage.enabled = iconSprite != null;
				slotVisual._cooldownOverlayImage.fillAmount = cooltimeView._durationSeconds > 0f
					? Mathf.Clamp01(cooltimeView._remainingSeconds / cooltimeView._durationSeconds)
					: 0f;
			}

			if (slotVisual._root != null)
				slotVisual._root.gameObject.SetActive(true);
		}

		private void LayoutSlotVisuals(int count)
		{
			if (_contentRoot == null)
				return;

			float width = count > 0 ? (count * kSlotSize) + ((count - 1) * kSlotGap) : 0f;
			float startX = count > 0 ? (-width * 0.5f) + (kSlotSize * 0.5f) : 0f;

			for (int i = 0; i < _slotVisuals.Count; i++)
			{
				CooltimeSlotVisual slotVisual = _slotVisuals[i];
				if (slotVisual == null || slotVisual._root == null)
					continue;

				slotVisual._root.anchorMin = new Vector2(0.5f, 0.5f);
				slotVisual._root.anchorMax = new Vector2(0.5f, 0.5f);
				slotVisual._root.pivot = new Vector2(0.5f, 0.5f);
				slotVisual._root.anchoredPosition = new Vector2(startX + (i * (kSlotSize + kSlotGap)), 0f);
			}

			_contentRoot.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
			_contentRoot.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, kSlotSize);
		}

		private static RectTransform CreateRectTransform(string objectName, RectTransform parent)
		{
			GameObject gameObject = new GameObject(objectName, typeof(RectTransform));
			RectTransform rectTransform = gameObject.GetComponent<RectTransform>();
			rectTransform.SetParent(parent, false);
			return rectTransform;
		}
	}
}