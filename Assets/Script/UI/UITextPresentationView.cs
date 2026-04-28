using TMPro;
using UnityEngine;

namespace GameFramework
{
	public class UITextPresentationView : MonoBehaviour
	{
		[SerializeField] private GameObject _rootObject;
		[SerializeField] private CanvasGroup _canvasGroup;
		[SerializeField] private TMP_Text _speakerText;
		[SerializeField] private TMP_Text _messageText;
		[SerializeField] private GameObject _advanceIndicatorObject;

		private TextPresentationRequest _currentRequest = null;

		public bool IsShowing => ResolveRootObject() != null && ResolveRootObject().activeSelf;

		public void Initialize()
		{
			_currentRequest = null;
			SetAdvanceIndicatorVisible(false);
			SetVisibleCharacterCount(-1);
			SetAlpha(0f);
			GameObject rootObject = ResolveRootObject();
			if (rootObject != null)
				rootObject.SetActive(false);
		}

		public void Show(TextPresentationRequest request)
		{
			if (request == null)
				return;

			_currentRequest = request;
			if (_speakerText != null)
			{
				_speakerText.text = string.IsNullOrWhiteSpace(request._speakerName) ? string.Empty : request._speakerName;
				_speakerText.gameObject.SetActive(string.IsNullOrWhiteSpace(request._speakerName) == false);
			}

			if (_messageText != null)
			{
				_messageText.text = string.IsNullOrWhiteSpace(request._text) ? string.Empty : request._text;
				_messageText.maxVisibleCharacters = int.MaxValue;
			}

			GameObject rootObject = ResolveRootObject();
			if (rootObject != null && rootObject.activeSelf == false)
				rootObject.SetActive(true);

			SetAlpha(1f);
		}

		public void Hide()
		{
			_currentRequest = null;
			SetAdvanceIndicatorVisible(false);
			SetVisibleCharacterCount(-1);
			SetAlpha(0f);
			GameObject rootObject = ResolveRootObject();
			if (rootObject != null)
				rootObject.SetActive(false);
		}

		public void SetVisibleCharacterCount(int visibleCharacterCount)
		{
			if (_messageText == null)
				return;

			_messageText.maxVisibleCharacters = visibleCharacterCount < 0 ? int.MaxValue : visibleCharacterCount;
		}

		public void SetAdvanceIndicatorVisible(bool visible)
		{
			if (_advanceIndicatorObject == null)
				return;

			// Advance indicator is only meaningful while the Main channel is presenting.
			bool isMainRequest = _currentRequest != null && _currentRequest._channel == TextPresentationChannel.Main;
			_advanceIndicatorObject.SetActive(visible && isMainRequest);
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