using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace GameFramework
{
	public class UIHeartBar
	{
		private const float kHpPerHeart = 4f;
		private const int kMaxHeartCount = 20;
		private const float kMarginRatio = 0.15f;
		private const float kStepInterval = 0.04f;

		private RectTransform _root;
		private Image _heartPrefab;
		private readonly List<Image> _hearts = new List<Image>();

		private Vector2 _heartSize;
		private float _margin;
		private float _offsetX;

		private float _displayHp;
		private float _targetHp;
		private float _maxHp;
		private float _stepTimer;
		private bool _hasInitialized;

		public void Initialize(RectTransform root, Image heartPrefab)
		{
			_root = root;
			_heartPrefab = heartPrefab;

			if (_root == null || _heartPrefab == null)
				return;

			CacheSizing();
			EnsureHearts(0);

			_displayHp = 0f;
			_targetHp = 0f;
			_maxHp = 0f;
			_stepTimer = 0f;
			_hasInitialized = false;
		}

		public void Clear()
		{
			for (int i = 0; i < _hearts.Count; i++)
			{
				if (_hearts[i] != null)
					Object.Destroy(_hearts[i].gameObject);
			}

			_hearts.Clear();
		}

		public void UpdateHearts(float currentHp, float maxHp)
		{
			if (_root == null || _heartPrefab == null)
				return;

			_maxHp = Mathf.Max(0f, maxHp);
			_targetHp = Mathf.Clamp(currentHp, 0f, _maxHp);

			int heartCount = Mathf.CeilToInt(_maxHp / kHpPerHeart);
			heartCount = Mathf.Clamp(heartCount, 0, kMaxHeartCount);
			EnsureHearts(heartCount);

			if (_hasInitialized == false)
			{
				_displayHp = _targetHp;
				_stepTimer = 0f;
				_hasInitialized = true;
				ApplyHearts(_displayHp, _maxHp);
			}
		}

		public void OnUpdateFrame(float deltaTime)
		{
			if (_hasInitialized == false)
				return;

			if (Mathf.Approximately(_displayHp, _targetHp))
				return;

			_stepTimer += deltaTime;
			while (_stepTimer >= kStepInterval && !Mathf.Approximately(_displayHp, _targetHp))
			{
				_stepTimer -= kStepInterval;
				float direction = _displayHp < _targetHp ? 1f : -1f;
				_displayHp = Mathf.Clamp(_displayHp + direction, 0f, _maxHp);
			}

			ApplyHearts(_displayHp, _maxHp);
		}

		private void ApplyHearts(float currentHp, float maxHp)
		{
			if (_root == null || _heartPrefab == null)
				return;

			maxHp = Mathf.Max(0f, maxHp);
			currentHp = Mathf.Clamp(currentHp, 0f, maxHp);

			for (int i = 0; i < _hearts.Count; i++)
			{
				Image heart = _hearts[i];
				if (heart == null)
					continue;

				float heartValue = Mathf.Clamp(currentHp - (i * kHpPerHeart), 0f, kHpPerHeart);
				heart.fillAmount = heartValue / kHpPerHeart;
			}
		
			for (int i = 0; i < _hearts.Count; i++)
			{
				Image heart = _hearts[i];
				if (heart == null)
					continue;

				float heartValue = Mathf.Clamp(currentHp - (i * kHpPerHeart), 0f, kHpPerHeart);
				heart.fillAmount = heartValue / kHpPerHeart;
			}
		}

		private void EnsureHearts(int count)
		{
			if (_root == null || _heartPrefab == null)
				return;

			if (count < 0)
				count = 0;

			if (_hearts.Count > count)
			{
				for (int i = _hearts.Count - 1; i >= count; i--)
				{
					if (_hearts[i] != null)
						Object.Destroy(_hearts[i].gameObject);
					_hearts.RemoveAt(i);
				}
			}
			else if (_hearts.Count < count)
			{
				for (int i = _hearts.Count; i < count; i++)
				{
					Image heart = Object.Instantiate(_heartPrefab, _root);
					SetupHeartTransform(heart.rectTransform, i);
					SetupHeartImage(heart);
					_hearts.Add(heart);
				}
			}
			else
			{
				for (int i = 0; i < _hearts.Count; i++)
				{
					if (_hearts[i] != null)
						SetupHeartTransform(_hearts[i].rectTransform, i);
				}
			}
		}

		private void CacheSizing()
		{
			if (_heartPrefab == null)
				return;

			RectTransform rect = _heartPrefab.rectTransform;
			_heartSize = rect.rect.size;
			_margin = _heartSize.x * kMarginRatio;
			_offsetX = _heartSize.x + _margin;
		}

		private void SetupHeartTransform(RectTransform rectTransform, int index)
		{
			if (rectTransform == null)
				return;

			rectTransform.anchorMin = new Vector2(0f, 0.5f);
			rectTransform.anchorMax = new Vector2(0f, 0.5f);
			rectTransform.pivot = new Vector2(0f, 0.5f);
			rectTransform.anchoredPosition = new Vector2(index * _offsetX, 0f);
		}

		private static void SetupHeartImage(Image heart)
		{
			if (heart == null)
				return;

			if (heart.type != Image.Type.Filled)
				heart.type = Image.Type.Filled;

			heart.fillMethod = Image.FillMethod.Radial360;
			heart.fillOrigin = (int)Image.Origin360.Top;
			heart.fillClockwise = false;
		}
	}
}
