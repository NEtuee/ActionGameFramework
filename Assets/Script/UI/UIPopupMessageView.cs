using TMPro;
using UnityEngine;

namespace GameFramework
{
	public class UIPopupMessageView : MonoBehaviour
	{
		[SerializeField] private GameObject _rootObject;
		[SerializeField] private CanvasGroup _canvasGroup;
		[SerializeField] private TMP_Text _messageText;
		[SerializeField] private float _defaultDuration = 1.75f;
		[SerializeField] private float _fadeDuration = 0.2f;

		private float _remainingTime;
		private bool _isShowing;

		public void Initialize()
		{
			_remainingTime = 0f;
			_isShowing = false;
			SetAlpha(0f);
			ResolveRootObject()?.SetActive(false);
		}

		public void ShowMessage(string message, float duration = -1f)
		{
			if (string.IsNullOrWhiteSpace(message))
				return;

			if (_messageText != null)
				_messageText.text = message;

			_remainingTime = duration > 0f ? duration : Mathf.Max(0.1f, _defaultDuration);
			_isShowing = true;
			SetAlpha(1f);
			ResolveRootObject()?.SetActive(true);
		}

		public void HideImmediate()
		{
			_remainingTime = 0f;
			_isShowing = false;
			SetAlpha(0f);
			ResolveRootObject()?.SetActive(false);
		}

		public void OnUpdateFrame(float deltaTime)
		{
			if (!_isShowing)
				return;

			_remainingTime -= Mathf.Max(0f, deltaTime);
			if (_remainingTime <= 0f)
			{
				HideImmediate();
				return;
			}

			if (_fadeDuration <= 0f)
			{
				SetAlpha(1f);
				return;
			}

			float alpha = _remainingTime < _fadeDuration ? Mathf.Clamp01(_remainingTime / _fadeDuration) : 1f;
			SetAlpha(alpha);
		}

		private GameObject ResolveRootObject()
		{
			return _rootObject != null ? _rootObject : gameObject;
		}

		private void SetAlpha(float alpha)
		{
			if (_canvasGroup != null)
				_canvasGroup.alpha = Mathf.Clamp01(alpha);
		}
	}
}