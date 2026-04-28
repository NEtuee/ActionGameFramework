using UnityEngine;

namespace GameFramework
{
	public class GimmickPlatformMoveModule
	{
		public Vector3 _deltaPosition { get; private set; } = Vector3.zero;

		private ActorBase _ownerActor = null;
		private Vector3 _lastPosition = Vector3.zero;
		private bool _hasLastPosition = false;

		public void Initialize(ActorBase ownerActor)
		{
			_ownerActor = ownerActor;
			_deltaPosition = Vector3.zero;

			if (_ownerActor != null)
			{
				_lastPosition = _ownerActor._transform.position;
				_hasLastPosition = true;
			}
			else
			{
				_lastPosition = Vector3.zero;
				_hasLastPosition = false;
			}
		}

		public void OnPreUpdateFrame(float deltaTime)
		{
			if (_ownerActor == null)
			{
				_deltaPosition = Vector3.zero;
				return;
			}

			if (!_hasLastPosition)
			{
				_lastPosition = _ownerActor._transform.position;
				_hasLastPosition = true;
				_deltaPosition = Vector3.zero;
				return;
			}

			Vector3 prevPosition = _lastPosition;

			UpdateMovement(deltaTime);

			Vector3 nextPosition = _ownerActor._transform.position;
			_deltaPosition = nextPosition - prevPosition;
			_lastPosition = nextPosition;
		}

		public void OnTeleport(Vector3 position)
		{
			_lastPosition = position;
			_deltaPosition = Vector3.zero;
			_hasLastPosition = true;
		}

		private void UpdateMovement(float deltaTime)
		{
		}
	}
}
