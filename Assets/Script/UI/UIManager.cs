using System;
using UnityEngine;
using UnityEngine.UI;

namespace GameFramework
{
	public class UIManager
	{
		private const string kInventoryDebugTextKey = "UI_Inventory";
		private static readonly Vector3 kInventoryDebugTextOffset = new Vector3(1.25f, 0.75f, 0f);

		public bool IsFading => _isFading;
		public float CurrentFadeAlpha => _fadeImage != null ? _fadeImage.color.a : 0f;
		public bool IsInventoryOpen => _isInventoryOpen;
		public bool IsGameplayBlocked => _gameplayBlockCount > 0;

		private Image _fadeImage;
		private RectTransform _hpRoot;
		private Image _hpHeartPrefab;
		private Image _sanityBar;
		private InventoryPopupView _inventoryPopupView;
		private UIPopupMessageView _popupMessageView;
		private UITextPresentationView _textPresentationView;
		private UIHeartBar _hpHeartBar;
		private UISkillCooltimeBar _skillCooltimeBar;
		private TextPresentationManager _textPresentationManager;
		private SpeechController _speechController;
		private NarrativeController _narrativeController;
		private ActorBase _uiTargetActor;
		private ActorBase _gameplayBlockedActor;
		private int _gameplayBlockCount;
		private bool _isInventoryOpen;

		private bool _isFading;
		private float _fadeFrom;
		private float _fadeTo;
		private float _fadeDuration;
		private float _fadeElapsed;
		private EasingType _fadeEasing;

		private StatusActorComponent _targetStatusComponent = null;
		private Action<StatusInfo> _onTargetHpChanged = null;
		private Action<StatusInfo> _onTargetSanityChanged = null;

		public bool IsNarrativeRunning => _narrativeController != null && _narrativeController.IsRunning;

		public void Initialize(Image fadeImage, RectTransform hpRoot, Image hpHeartPrefab, Image sanityBar, InventoryPopupView inventoryPopupView, UIPopupMessageView popupMessageView, RectTransform skillCooltimeRoot, UITextPresentationView textPresentationView)
		{
			_fadeImage = fadeImage;
			_isFading = false;
			_fadeFrom = 0f;
			_fadeTo = 0f;
			_fadeDuration = 0f;
			_fadeElapsed = 0f;
			_fadeEasing = EasingType.Linear;

			_hpRoot = hpRoot;
			_hpHeartPrefab = hpHeartPrefab;
			_hpHeartBar = new UIHeartBar();
			_hpHeartBar.Initialize(_hpRoot, _hpHeartPrefab);
			_uiTargetActor = null;
			_gameplayBlockedActor = null;
			_gameplayBlockCount = 0;
			_isInventoryOpen = false;

			_targetStatusComponent = null;
			_onTargetHpChanged = OnTargetHpChanged;
			_onTargetSanityChanged = OnTargetSanityChanged;
			_sanityBar = sanityBar;
			_inventoryPopupView = inventoryPopupView;
			_popupMessageView = popupMessageView;
			_textPresentationView = textPresentationView;
			_skillCooltimeBar = new UISkillCooltimeBar();
			_skillCooltimeBar.Initialize(
				skillCooltimeRoot,
				skillCooltimeRoot != null
					? skillCooltimeRoot.parent as RectTransform
					: sanityBar != null
						? sanityBar.rectTransform.parent as RectTransform
						: hpRoot != null
							? hpRoot.parent as RectTransform
							: fadeImage != null ? fadeImage.rectTransform.parent as RectTransform : null);
			InitializeInventoryPopup();
			InitializePopupMessageView();
			InitializeTextPresentation();
		}

		public void PlaySpeech(TextPresentationRequest request)
		{
			_speechController?.PlaySpeech(request);
		}

		public void PlayManagedSpeech(TextPresentationRequest request, string requestKey)
		{
			_speechController?.PlaySpeech(request, requestKey);
		}

		public void StopManagedSpeech(string requestKey)
		{
			_speechController?.StopSpeech(requestKey);
		}

		public bool StartNarrative(NarrativeAsset narrativeAsset, ActorBase actor = null, SequenceBindingSet narrativeBindings = null)
		{
			if (_narrativeController == null || narrativeAsset == null)
				return false;

			ActorBase targetActor = actor != null ? actor : _uiTargetActor;
			if (targetActor != null && !EnterGameplayBlockedMode(_uiTargetActor))
				return false;

			if (_narrativeController.StartNarrative(narrativeAsset, narrativeBindings))
				return true;

			if (targetActor != null)
				ExitGameplayBlockedMode();

			return false;
		}

		public bool AdvanceNarrative()
		{
			return _narrativeController != null && _narrativeController.AdvanceNarrative();
		}

		public bool CancelNarrative()
		{
			return _narrativeController != null && _narrativeController.CancelNarrative();
		}

		public void ShowPopupMessage(string message, float duration = -1f)
		{
			_popupMessageView?.ShowMessage(message, duration);
		}

		public void ShowPopupMessage(MessageSymbol messageSymbol, float duration = -1f)
		{
			if (messageSymbol.IsFail == false)
				return;

			if (!MessageCatalog.TryResolve(messageSymbol, out string message))
				return;

			ShowPopupMessage(message, duration);
		}

		public void SetFadeImage(Image fadeImage)
		{
			_fadeImage = fadeImage;
			SyncFadeImageActiveState(CurrentFadeAlpha);
		}

		public void SetUITarget(ActorBase actor)
		{
			HideInventoryDebugText();
			_uiTargetActor = actor;
			_skillCooltimeBar?.Bind(actor);
			UnsubscribeStatusChangeEvent();

			if (actor == null)
			{
				_targetStatusComponent = null;
				_hpHeartBar?.UpdateHearts(0f, 0f);
				_sanityBar.fillAmount = 1f;
				return;
			}

			_targetStatusComponent = actor.GetActorComponent<StatusActorComponent>();
			SubscribeStatusChangeEvent();

			if (_isInventoryOpen)
				RefreshInventoryView();
		}

		public bool OpenInventory(ActorBase actor = null)
		{
			if (_isInventoryOpen)
				return false;

			ActorBase targetActor = actor != null ? actor : _uiTargetActor;
			if (targetActor == null)
				return false;

			if (!EnterGameplayBlockedMode(targetActor))
				return false;

			_isInventoryOpen = true;
			ShowInventoryPopup(targetActor);
			return true;
		}

		public bool CloseInventory()
		{
			if (!_isInventoryOpen)
				return false;

			_isInventoryOpen = false;
			HideInventoryDebugText();
			HideInventoryPopup();
			ExitGameplayBlockedMode();
			return true;
		}

		public bool ToggleInventory(ActorBase actor = null)
		{
			if (_isInventoryOpen)
				return CloseInventory();

			return OpenInventory(actor);
		}

		public void Clear()
		{
			CancelNarrative();
			_isInventoryOpen = false;
			HideInventoryDebugText();
			ForceExitGameplayBlockedMode();
			SetUITarget(null);
			HideInventoryPopup();

			_isFading = false;
			_fadeFrom = 0f;
			_fadeTo = 0f;
			_fadeDuration = 0f;
			_fadeElapsed = 0f;
			_fadeEasing = EasingType.Linear;
			SetFadeAlpha(0f);
			_popupMessageView?.HideImmediate();
			_speechController?.Clear();
			_narrativeController?.Clear();
			_textPresentationManager?.HideAll();
		}

		private bool EnterGameplayBlockedMode(ActorBase actor)
		{
			if (actor == null)
				return false;

			if (_gameplayBlockCount == 0)
			{
				_gameplayBlockedActor = actor;
				_gameplayBlockedActor.PushControlOverride(ActorControlType.None, ActorControlOverridePriority.UIMode);

				InputActorComponent inputComponent = _gameplayBlockedActor.GetActorComponent<InputActorComponent>();
				inputComponent?.SetGameplayInputEnabled(false);
			}

			_gameplayBlockCount++;
			return true;
		}

		private void ExitGameplayBlockedMode()
		{
			if (_gameplayBlockCount <= 0)
				return;

			_gameplayBlockCount--;
			if (_gameplayBlockCount > 0)
				return;

			if (_gameplayBlockedActor != null)
			{
				_gameplayBlockedActor.PopControlOverride(ActorControlOverridePriority.UIMode);

				InputActorComponent inputComponent = _gameplayBlockedActor.GetActorComponent<InputActorComponent>();
				inputComponent?.SetGameplayInputEnabled(true);
			}

			_gameplayBlockedActor = null;
		}

		private void ForceExitGameplayBlockedMode()
		{
			_gameplayBlockCount = 0;

			if (_gameplayBlockedActor != null)
			{
				_gameplayBlockedActor.PopControlOverride(ActorControlOverridePriority.UIMode);

				InputActorComponent inputComponent = _gameplayBlockedActor.GetActorComponent<InputActorComponent>();
				inputComponent?.SetGameplayInputEnabled(true);
			}

			_gameplayBlockedActor = null;
		}

		private void SubscribeStatusChangeEvent()
		{
			_targetStatusComponent?.SubscribeStatusChangeEvent(StatusType.HP, _onTargetHpChanged);
			_targetStatusComponent?.SubscribeStatusChangeEvent(StatusType.Sanity, _onTargetSanityChanged);
		}

		private void UnsubscribeStatusChangeEvent()
		{
			_targetStatusComponent?.UnsubscribeStatusChangeEvent(StatusType.HP, _onTargetHpChanged);
			_targetStatusComponent?.UnsubscribeStatusChangeEvent(StatusType.Sanity, _onTargetSanityChanged);
		}

		private void OnTargetHpChanged(StatusInfo statusInfo)
		{
			if (statusInfo == null)
				return;

			float currentHp = statusInfo.CurrentValue.ToFloat();
			float maxHp = statusInfo.MaxValue.ToFloat();
			_hpHeartBar?.UpdateHearts(currentHp, maxHp);
		}

		private void OnTargetSanityChanged(StatusInfo statusInfo)
		{
			if (statusInfo == null)
				return;

			float currentSanity = statusInfo.CurrentValue.ToFloat();
			float maxSanity = statusInfo.MaxValue.ToFloat();
			if (_sanityBar != null)
				_sanityBar.fillAmount = maxSanity > 0f ? currentSanity / maxSanity : 0f;
		}

		public void OnUpdateFrame(float deltaTime)
		{
			_hpHeartBar?.OnUpdateFrame(deltaTime);
			_skillCooltimeBar?.OnUpdateFrame(deltaTime);
			_popupMessageView?.OnUpdateFrame(deltaTime);
			_narrativeController?.OnUpdateFrame(deltaTime);
			_speechController?.OnUpdateFrame(deltaTime, IsNarrativeRunning);
			UpdateInventoryDebugText();

			if (_fadeImage == null)
				return;

			if (_isFading == false)
				return;

			_fadeElapsed += deltaTime;

			float t = (_fadeDuration <= 0f) ? 1f : Mathf.Clamp01(_fadeElapsed / _fadeDuration);
			float eased = MathEx.Ease(t, _fadeEasing);
			float alpha = Mathf.Lerp(_fadeFrom, _fadeTo, eased);
			SetFadeAlpha(alpha);

			if (t >= 1f)
				_isFading = false;
		}

		public void SetFadeAlpha(float alpha)
		{
			if (_fadeImage == null)
				return;

			alpha = Mathf.Clamp01(alpha);
			SyncFadeImageActiveState(alpha);
			Color c = _fadeImage.color;
			c.a = alpha;
			_fadeImage.color = c;
		}

		public void FadeTo(float targetAlpha, float duration, EasingType easingType)
		{
			if (_fadeImage == null)
				return;

			targetAlpha = Mathf.Clamp01(targetAlpha);
			duration = Mathf.Max(0f, duration);

			_fadeFrom = _fadeImage.color.a;
			_fadeTo = targetAlpha;
			_fadeDuration = duration;
			_fadeElapsed = 0f;
			_fadeEasing = easingType;
			_isFading = true;
			SyncFadeImageActiveState(Mathf.Max(_fadeFrom, _fadeTo));

			if (_fadeDuration <= 0f)
			{
				SetFadeAlpha(_fadeTo);
				_isFading = false;
			}
		}

		private void SyncFadeImageActiveState(float alpha)
		{
			if (_fadeImage == null)
				return;

			bool shouldBeActive = alpha > 0f;
			GameObject fadeObject = _fadeImage.gameObject;
			if (fadeObject.activeSelf == shouldBeActive)
				return;

			fadeObject.SetActive(shouldBeActive);
		}

		public void FadeIn(float duration, EasingType easingType)
		{
			FadeTo(0f, duration, easingType);
		}

		public void FadeOut(float duration, EasingType easingType)
		{
			FadeTo(1f, duration, easingType);
		}

		private void UpdateInventoryDebugText()
		{
			if (_inventoryPopupView != null)
			{
				HideInventoryDebugText();
				return;
			}

			if (!_isInventoryOpen)
			{
				HideInventoryDebugText();
				return;
			}

			ActorBase targetActor = _gameplayBlockedActor != null ? _gameplayBlockedActor : _uiTargetActor;
			if (targetActor == null)
			{
				HideInventoryDebugText();
				return;
			}

			InventoryActorComponent inventoryComponent = targetActor.GetActorComponent<InventoryActorComponent>();
			if (inventoryComponent == null)
			{
				HideInventoryDebugText();
				return;
			}

			DebugTextManager.Instance?.ShowObjectText(
				kInventoryDebugTextKey,
				targetActor.gameObject,
				BuildInventoryDebugText(inventoryComponent),
				0f,
				Color.black,
				20f,
				kInventoryDebugTextOffset);
		}

		private void HideInventoryDebugText()
		{
			ActorBase targetActor = _gameplayBlockedActor != null ? _gameplayBlockedActor : _uiTargetActor;
			if (targetActor == null)
				return;

			DebugTextManager.Instance?.HideObjectText(kInventoryDebugTextKey, targetActor.gameObject);
		}

		private static string BuildInventoryDebugText(InventoryActorComponent inventoryComponent)
		{
			if (inventoryComponent == null)
				return "Inventory\n(empty)";

			System.Text.StringBuilder builder = new System.Text.StringBuilder();
			builder.Append("Inventory");

			var items = inventoryComponent._items;
			if (items == null || items.Count == 0)
			{
				builder.Append("\n(empty)");
				return builder.ToString();
			}

			for (int i = 0; i < items.Count; i++)
			{
				InventoryItemStack stack = items[i];
				if (stack == null || stack.ItemKeyHash == 0u)
					continue;

				ItemInfo itemInfo = stack.ItemInfo;
				if (itemInfo == null)
					continue;

				builder.Append('\n');
				builder.Append("- ");
				builder.Append(itemInfo._key);
				builder.Append(" x");
				builder.Append(Mathf.Max(0, stack._count));
			}

			return builder.ToString();
		}

		public void RefreshInventoryView()
		{
			if (_inventoryPopupView == null)
				return;

			_inventoryPopupView.RefreshContents();
		}

		private void InitializeInventoryPopup()
		{
			if (_inventoryPopupView == null)
				return;

			_inventoryPopupView.Initialize();
			_inventoryPopupView.OnCloseClicked -= HandleInventoryCloseClicked;
			_inventoryPopupView.OnCloseClicked += HandleInventoryCloseClicked;
		}

		private void InitializePopupMessageView()
		{
			_popupMessageView?.Initialize();
		}

		private void InitializeTextPresentation()
		{
			_textPresentationManager = new TextPresentationManager();
			_textPresentationManager.Initialize(_textPresentationView);

			_speechController = new SpeechController();
			_speechController.Initialize(_textPresentationManager);

			_narrativeController = new NarrativeController();
			_narrativeController.Initialize(_textPresentationManager);
			_narrativeController.OnNarrativeCompleted -= HandleNarrativeCompleted;
			_narrativeController.OnNarrativeCompleted += HandleNarrativeCompleted;
		}

		private void ShowInventoryPopup(ActorBase targetActor)
		{
			if (_inventoryPopupView == null)
				return;

			_inventoryPopupView.Bind(targetActor);
			_inventoryPopupView.Show();
		}

		private void HideInventoryPopup()
		{
			if (_inventoryPopupView == null)
				return;

			_inventoryPopupView.Hide();
		}

		private void HandleInventoryCloseClicked()
		{
			CloseInventory();
		}

		private void HandleNarrativeCompleted()
		{
			ExitGameplayBlockedMode();
		}
	}
}
