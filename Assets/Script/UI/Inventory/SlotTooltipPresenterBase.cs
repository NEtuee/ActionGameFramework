using TMPro;
using UnityEngine;

namespace GameFramework
{
	public abstract class SlotTooltipPresenterBase
	{
		private readonly TMP_Text _tooltipText;
		private readonly float _offsetY;

		protected SlotTooltipPresenterBase(TMP_Text tooltipText, float offsetY)
		{
			_tooltipText = tooltipText;
			_offsetY = offsetY;
		}

		public void Hide()
		{
			if (_tooltipText != null)
				_tooltipText.gameObject.SetActive(false);
		}

		protected void ShowContent(string content, RectTransform slotRectTransform)
		{
			if (_tooltipText == null || slotRectTransform == null || string.IsNullOrWhiteSpace(content))
			{
				Hide();
				return;
			}

			_tooltipText.text = content;
			_tooltipText.gameObject.SetActive(true);
			Position(slotRectTransform);
		}

		private void Position(RectTransform slotRectTransform)
		{
			RectTransform infoRectTransform = _tooltipText.rectTransform;
			RectTransform parentRectTransform = infoRectTransform.parent as RectTransform;
			if (parentRectTransform == null)
				return;

			Canvas canvas = _tooltipText.canvas;
			Camera eventCamera = canvas != null && canvas.renderMode == RenderMode.ScreenSpaceOverlay
				? null
				: canvas != null ? canvas.worldCamera : null;

			Vector3[] corners = new Vector3[4];
			slotRectTransform.GetWorldCorners(corners);
			Vector3 topCenterWorld = (corners[1] + corners[2]) * 0.5f;
			Vector2 screenPoint = RectTransformUtility.WorldToScreenPoint(eventCamera, topCenterWorld);

			if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(parentRectTransform, screenPoint, eventCamera, out Vector2 localPoint))
				return;

			infoRectTransform.anchoredPosition = localPoint + new Vector2(0f, _offsetY);
		}
	}
}