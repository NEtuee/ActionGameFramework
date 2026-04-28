namespace GameFramework
{
	public sealed class TextPresentationManager
	{
		private UITextPresentationView _view = null;
		private TextPresentationChannel _activeChannel = TextPresentationChannel.Subtitle;
		private bool _hasActiveRequest = false;

		public void Initialize(UITextPresentationView view)
		{
			_view = view;
			_activeChannel = TextPresentationChannel.Subtitle;
			_hasActiveRequest = false;
			_view?.Initialize();
		}

		public void Show(TextPresentationRequest request)
		{
			if (_view == null || request == null)
				return;

			// Channel arbitration: Main overrides Subtitle, Subtitle cannot overwrite Main.
			if (_hasActiveRequest && HasStrictlyHigherPriority(_activeChannel, request._channel))
				return;

			_activeChannel = request._channel;
			_hasActiveRequest = true;
			_view.Show(request);
		}

		public void Hide(TextPresentationChannel channel)
		{
			if (_view == null || _hasActiveRequest == false)
				return;

			if (_activeChannel != channel)
				return;

			_hasActiveRequest = false;
			_view.Hide();
		}

		public void HideAll()
		{
			if (_view == null)
				return;

			_hasActiveRequest = false;
			_view.Hide();
		}

		public void SetVisibleCharacterCount(TextPresentationChannel channel, int visibleCharacterCount)
		{
			if (_view == null || _hasActiveRequest == false || _activeChannel != channel)
				return;

			_view.SetVisibleCharacterCount(visibleCharacterCount);
		}

		public void SetAdvanceIndicatorVisible(TextPresentationChannel channel, bool visible)
		{
			if (_view == null || _hasActiveRequest == false || _activeChannel != channel)
				return;

			_view.SetAdvanceIndicatorVisible(visible);
		}

		private static bool HasStrictlyHigherPriority(TextPresentationChannel current, TextPresentationChannel incoming)
		{
			// Main has strictly higher priority than Subtitle.
			return current == TextPresentationChannel.Main && incoming != TextPresentationChannel.Main;
		}
	}
}