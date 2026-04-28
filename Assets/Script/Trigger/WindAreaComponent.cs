using System.Collections.Generic;
using UnityEngine;

namespace GameFramework
{
    public sealed class WindAreaComponent : TriggerComponent
    {

        [Header("Wind")]
        [SerializeField] private Vector2 _windDirection = Vector2.right;
        [Min(0f)]
        [SerializeField] private float _windSpeed = 5f;

        private readonly Dictionary<ActorID, Vector2> _windVelocities = new Dictionary<ActorID, Vector2>();

        private void OnEnable()
        {
            OnStay += HandleStay;
            OnExit += HandleExit;
        }

        private void OnDisable()
        {
            OnStay -= HandleStay;
            OnExit -= HandleExit;
            _windVelocities.Clear();
        }

        private void HandleStay(ActorBase actor, uint triggerKey, SweepContactResult2D contact)
        {
            if (!Application.isPlaying)
                return;

            if (actor == null || actor._actorType != ActorType.Character)
                return;

            CharacterActorComponent character = actor.GetActorComponent<CharacterActorComponent>();
            if (character == null)
                return;

            if (character._onGround)
            {
                _windVelocities.Remove(actor._actorId);
                return;
            }

            Vector2 worldDirection = GetWorldWindDirection();
            if (worldDirection.sqrMagnitude <= 0.000001f)
                return;

            Vector2 targetVelocity = worldDirection * _windSpeed;
            Vector2 appliedVelocity = targetVelocity;

            character._movementController?.AddVelocity(appliedVelocity * Time.deltaTime);
        }

        private void HandleExit(ActorBase actor, uint triggerKey, SweepContactResult2D contact)
        {
            if (actor == null)
                return;

            _windVelocities.Remove(actor._actorId);
        }

        private Vector2 GetWorldWindDirection()
        {
            Vector2 direction = _windDirection;
            if (direction.sqrMagnitude <= 0.000001f)
                return Vector2.zero;

            Vector3 worldDir3 = transform.TransformDirection(new Vector3(direction.x, direction.y, 0f));
            Vector2 worldDir = new Vector2(worldDir3.x, worldDir3.y);
            if (worldDir.sqrMagnitude > 0.000001f)
                worldDir.Normalize();

            return worldDir;
        }

#if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            Vector2 dir = _windDirection;
            if (dir.sqrMagnitude <= 0.000001f)
                return;

            Vector3 worldDir3 = transform.TransformDirection(new Vector3(dir.x, dir.y, 0f)).normalized;
            Vector3 origin = transform.TransformPoint(new Vector3(Offset.x, Offset.y, 0f));
            float length = Mathf.Max(0.5f, _windSpeed);
            Vector3 end = origin + worldDir3 * length;

            Gizmos.color = new Color(0.4f, 0.7f, 1f, 0.9f);
            Gizmos.DrawLine(origin, end);
        }
#endif
    }
}
