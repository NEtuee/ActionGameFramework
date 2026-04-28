using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace GameFramework
{
	public class UIHoverEventForwarder : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
	{
		private Action _onPointerEnter;
		private Action _onPointerExit;

		public void Bind(Action onPointerEnter, Action onPointerExit)
		{
			_onPointerEnter = onPointerEnter;
			_onPointerExit = onPointerExit;
		}

		public void OnPointerEnter(PointerEventData eventData)
		{
			_onPointerEnter?.Invoke();
		}

		public void OnPointerExit(PointerEventData eventData)
		{
			_onPointerExit?.Invoke();
		}
	}
}