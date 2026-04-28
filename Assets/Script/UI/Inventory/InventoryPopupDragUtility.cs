using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GameFramework
{
	public static class InventoryPopupDragUtility
	{
		private static readonly Vector2 kFallbackDragIconSize = new Vector2(48f, 48f);

		public static bool TryBeginDrag(Component owner, PointerEventData eventData, CanvasGroup canvasGroup, Image iconImage, string dragObjectName, float sourceAlpha, float iconAlpha, out Canvas rootCanvas, out CanvasGroup resolvedCanvasGroup, out GameObject dragIconObject, out RectTransform dragIconRectTransform, out Image dragIconImage)
		{
			rootCanvas = FindRootCanvas(owner);
			resolvedCanvasGroup = canvasGroup != null ? canvasGroup : owner != null ? owner.GetComponent<CanvasGroup>() : null;
			if (resolvedCanvasGroup == null && owner != null)
				resolvedCanvasGroup = owner.gameObject.AddComponent<CanvasGroup>();

			dragIconObject = null;
			dragIconRectTransform = null;
			dragIconImage = null;

			if (rootCanvas == null || iconImage == null || iconImage.sprite == null)
				return false;

			dragIconObject = new GameObject(dragObjectName, typeof(RectTransform), typeof(CanvasGroup), typeof(Image));
			dragIconObject.transform.SetParent(rootCanvas.transform, false);

			dragIconRectTransform = dragIconObject.GetComponent<RectTransform>();
			dragIconRectTransform.anchorMin = new Vector2(0.5f, 0.5f);
			dragIconRectTransform.anchorMax = new Vector2(0.5f, 0.5f);
			dragIconRectTransform.pivot = new Vector2(0.5f, 0.5f);
			dragIconRectTransform.sizeDelta = iconImage.rectTransform.rect.size.sqrMagnitude > 0f ? iconImage.rectTransform.rect.size : kFallbackDragIconSize;

			CanvasGroup dragCanvasGroup = dragIconObject.GetComponent<CanvasGroup>();
			dragCanvasGroup.blocksRaycasts = false;
			dragCanvasGroup.interactable = false;

			dragIconImage = dragIconObject.GetComponent<Image>();
			dragIconImage.sprite = iconImage.sprite;
			dragIconImage.preserveAspect = true;
			dragIconImage.raycastTarget = false;
			Color color = iconImage.color;
			color.a = iconAlpha;
			dragIconImage.color = color;

			resolvedCanvasGroup.alpha = sourceAlpha;
			UpdateDragVisualPosition(rootCanvas, dragIconRectTransform, eventData);
			return true;
		}

		public static void UpdateDragVisualPosition(Canvas rootCanvas, RectTransform dragIconRectTransform, PointerEventData eventData)
		{
			if (dragIconRectTransform == null || rootCanvas == null || eventData == null)
				return;

			RectTransform canvasRect = rootCanvas.transform as RectTransform;
			if (canvasRect == null)
				return;

			Camera eventCamera = rootCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : eventData.pressEventCamera;
			if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, eventData.position, eventCamera, out Vector2 localPoint))
				return;

			dragIconRectTransform.anchoredPosition = localPoint;
		}

		public static void EndDrag(CanvasGroup canvasGroup, GameObject dragIconObject)
		{
			if (dragIconObject != null)
				Object.Destroy(dragIconObject);

			if (canvasGroup != null)
				canvasGroup.alpha = 1f;
		}

		public static ItemInfo ResolveSourceItemInfo(uint itemKeyHash)
		{
			if (itemKeyHash == 0u || GameMaster.InstanceOrNull == null || GameMaster.InstanceOrNull._itemInfoData == null)
				return null;

			return GameMaster.InstanceOrNull._itemInfoData.FindItemInfo(itemKeyHash);
		}

		public static Sprite ResolveSkillIcon(SkillInfo skillInfo, SkillApplySource source)
		{
			if (skillInfo != null && skillInfo._skillIcon != null)
				return skillInfo._skillIcon;

			ItemInfo sourceItemInfo = ResolveSourceItemInfo(source._itemKeyHash);
			return sourceItemInfo != null ? sourceItemInfo._sprite : null;
		}

		public static void ApplyOptionalSprite(Image image, Sprite sprite)
		{
			if (image == null)
				return;

			image.sprite = sprite;
			image.preserveAspect = true;
			image.enabled = sprite != null;
		}

		private static Canvas FindRootCanvas(Component owner)
		{
			if (owner == null)
				return null;

			Canvas[] canvases = owner.GetComponentsInParent<Canvas>(true);
			for (int i = 0; i < canvases.Length; i++)
			{
				if (canvases[i] != null && canvases[i].isRootCanvas)
					return canvases[i];
			}

			return owner.GetComponentInParent<Canvas>();
		}
	}
}