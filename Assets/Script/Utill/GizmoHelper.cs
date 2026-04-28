using System.Collections.Generic;
using UnityEngine;

namespace GameFramework
{
	public enum GizmoShapeType
	{
		Circle,
		Rectangle,
		Capsule,
		Arrow
	}

	public struct GizmoRequest
	{
		public GizmoShapeType shapeType;
		public Vector2 position;
		public Vector2 size;
		public Color color;
		public float rotation;
		public float duration;
		public float startTime;
	}

	[DisallowMultipleComponent]
	public class GizmoHelper : SingletonMonoBehaviour<GizmoHelper>
	{
		private List<GizmoRequest> _gizmoRequests = new List<GizmoRequest>();
		private bool _gizmosEnabled = true;

		protected override void Awake()
		{
			base.Awake();
			_gizmoRequests.Clear();
		}

		protected void Update()
		{
			_gizmosEnabled = false;
		}

		public void DrawCircle(Vector2 position, float radius, Color color, float duration = 0f)
		{
			if (!_gizmosEnabled)
				return;

			_gizmoRequests.Add(new GizmoRequest
			{
				shapeType = GizmoShapeType.Circle,
				position = position,
				size = new Vector2(radius, radius),
				color = color,
				rotation = 0f,
				duration = duration,
				startTime = Time.time
			});
		}

		public void DrawRectangle(Vector2 position, Vector2 size, Color color, float rotation = 0f, float duration = 0f)
		{
			if (!_gizmosEnabled)
				return;

			_gizmoRequests.Add(new GizmoRequest
			{
				shapeType = GizmoShapeType.Rectangle,
				position = position,
				size = size,
				color = color,
				rotation = rotation,
				duration = duration,
				startTime = Time.time
			});
		}

		public void DrawCapsule(Vector2 position, Vector2 size, Color color, float rotation = 0f, float duration = 0f)
		{
			if (!_gizmosEnabled)
				return;

			_gizmoRequests.Add(new GizmoRequest
			{
				shapeType = GizmoShapeType.Capsule,
				position = position,
				size = size,
				color = color,
				rotation = rotation,
				duration = duration,
				startTime = Time.time
			});
		}

		public void DrawArrow(Vector2 from, Vector2 to, Color color, float duration = 0f)
		{
			if (!_gizmosEnabled)
				return;

			_gizmoRequests.Add(new GizmoRequest
			{
				shapeType = GizmoShapeType.Arrow,
				position = from,
				size = to,
				color = color,
				rotation = 0f,
				duration = duration,
				startTime = Time.time
			});
		}

        public void DrawCapsuleCast2D(Vector2 origin, Vector2 size, CapsuleDirection2D direction, float angle, Vector2 castDirection, float distance, Color color, RaycastHit2D[] hits = null, float duration = 0f)
        {
			DrawCapsuleCast2D(origin, size, direction, angle, castDirection, distance, color, hits != null ? hits.Length : 0, hits, duration);
        }

		public void DrawCircleCast2D(Vector2 origin, float radius, Vector2 castDirection, float distance, Color color, RaycastHit2D[] hits = null, float duration = 0f)
		{
			DrawCircleCast2D(origin, radius, castDirection, distance, color, hits != null ? hits.Length : 0, hits, duration);
		}

        public void DrawCapsuleCast2D(Vector2 origin, Vector2 size, CapsuleDirection2D direction, float angle, Vector2 castDirection, float distance, Color color, int hitCount = 0, RaycastHit2D[] hits = null, float duration = 0f)
		{
			if (!_gizmosEnabled)
				return;

			float rotation = angle;
			if (direction == CapsuleDirection2D.Horizontal)
			{
				rotation += 90f;
			}

			DrawCapsule(origin, size, color, rotation, duration);

			if (distance > 0f)
			{
				Vector2 endPosition = origin + castDirection.normalized * distance;
				DrawCapsule(endPosition, size, color, rotation, duration);
				DrawArrow(origin, endPosition, color, duration);
			}

			if (hits != null && hitCount > 0)
			{
				for(int i = 0; i < hitCount; ++i)
				{
					ref RaycastHit2D hit = ref hits[i];
                    if (hit.collider != null)
					{
						DrawCircle(hit.point, 0.1f, Color.red, duration);
						DrawArrow(hit.point, hit.point + hit.normal * 0.5f, Color.yellow, duration);
					}
				}
			}
		}

		private void DrawCircleCast2D(Vector2 origin, float radius, Vector2 castDirection, float distance, Color color, int hitCount = 0, RaycastHit2D[] hits = null, float duration = 0f)
		{
			if (!_gizmosEnabled)
				return;

			DrawCircle(origin, radius, color, duration);

			if (distance > 0f)
			{
				Vector2 endPosition = origin + castDirection.normalized * distance;
				DrawCircle(endPosition, radius, color, duration);
				DrawArrow(origin, endPosition, color, duration);
			}

			if (hits != null && hitCount > 0)
			{
				for (int i = 0; i < hitCount; ++i)
				{
					ref RaycastHit2D hit = ref hits[i];
					if (hit.collider != null)
					{
						DrawCircle(hit.point, 0.1f, Color.red, duration);
						DrawArrow(hit.point, hit.point + hit.normal * 0.5f, Color.yellow, duration);
					}
				}
			}
		}

		private void OnDrawGizmos()
		{
#if UNITY_EDITOR
			if (!UnityEditor.SceneView.lastActiveSceneView.drawGizmos)
			{
				_gizmosEnabled = false;
				_gizmoRequests.Clear();
				return;
			}

			_gizmosEnabled = true;
#endif

			float currentTime = Time.time;

			for (int i = _gizmoRequests.Count - 1; i >= 0; i--)
			{
				var request = _gizmoRequests[i];

				if (request.duration > 0f && currentTime - request.startTime >= request.duration)
				{
					_gizmoRequests.RemoveAt(i);
					continue;
				}

				Gizmos.color = request.color;

				switch (request.shapeType)
				{
					case GizmoShapeType.Circle:
						DrawCircleGizmo(request.position, request.size.x);
						break;

					case GizmoShapeType.Rectangle:
						DrawRectangleGizmo(request.position, request.size, request.rotation);
						break;

					case GizmoShapeType.Capsule:
						DrawCapsuleGizmo(request.position, request.size, request.rotation);
						break;

					case GizmoShapeType.Arrow:
						DrawArrowGizmo(request.position, request.size);
						break;
				}

				if (request.duration == 0f)
				{
					_gizmoRequests.RemoveAt(i);
				}
			}
		}

		private void DrawCircleGizmo(Vector2 position, float radius)
		{
			const int segments = 32;
			float angleStep = 360f / segments;
			Vector3 prevPoint = position + new Vector2(radius, 0f);

			for (int i = 1; i <= segments; i++)
			{
				float angle = angleStep * i * Mathf.Deg2Rad;
				Vector3 newPoint = position + new Vector2(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius);
				Gizmos.DrawLine(prevPoint, newPoint);
				prevPoint = newPoint;
			}
		}

		private void DrawRectangleGizmo(Vector2 position, Vector2 size, float rotation)
		{
			Vector2 halfSize = size * 0.5f;
			Vector3[] corners = new Vector3[4];

			corners[0] = new Vector2(-halfSize.x, -halfSize.y);
			corners[1] = new Vector2(halfSize.x, -halfSize.y);
			corners[2] = new Vector2(halfSize.x, halfSize.y);
			corners[3] = new Vector2(-halfSize.x, halfSize.y);

			if (rotation != 0f)
			{
				float rad = rotation * Mathf.Deg2Rad;
				float cos = Mathf.Cos(rad);
				float sin = Mathf.Sin(rad);

				for (int i = 0; i < 4; i++)
				{
					float x = corners[i].x;
					float y = corners[i].y;
					corners[i].x = x * cos - y * sin;
					corners[i].y = x * sin + y * cos;
				}
			}

			for (int i = 0; i < 4; i++)
			{
				corners[i] += (Vector3)position;
			}

			Gizmos.DrawLine(corners[0], corners[1]);
			Gizmos.DrawLine(corners[1], corners[2]);
			Gizmos.DrawLine(corners[2], corners[3]);
			Gizmos.DrawLine(corners[3], corners[0]);
		}

		private void DrawCapsuleGizmo(Vector2 position, Vector2 size, float rotation)
		{
			float width = size.x;
			float height = size.y;

			if (height < width)
			{
				float temp = width;
				width = height;
				height = temp;
			}

			float radius = width * 0.5f;
			float cylinderHeight = height - width;
			float halfCylinder = cylinderHeight * 0.5f;

			float rad = rotation * Mathf.Deg2Rad;
			float cos = Mathf.Cos(rad);
			float sin = Mathf.Sin(rad);

			Vector2 direction = new Vector2(sin, cos);
			Vector2 perpendicular = new Vector2(-direction.y, direction.x);

			Vector2 topCenter = position + direction * halfCylinder;
			Vector2 bottomCenter = position - direction * halfCylinder;

			Vector2 topLeft = topCenter + perpendicular * radius;
			Vector2 topRight = topCenter - perpendicular * radius;
			Vector2 bottomLeft = bottomCenter + perpendicular * radius;
			Vector2 bottomRight = bottomCenter - perpendicular * radius;

			Gizmos.DrawLine(topLeft, bottomLeft);
			Gizmos.DrawLine(topRight, bottomRight);

			DrawHalfCircle(topCenter, radius, rotation, true);
			DrawHalfCircle(bottomCenter, radius, rotation + 180f, true);
		}

		private void DrawHalfCircle(Vector2 center, float radius, float rotation, bool includeEnds)
		{
			const int segments = 16;
			float angleStep = 180f / segments;

			Vector3 prevPoint = center + GetRotatedVector(radius, rotation);

			for (int i = 1; i <= segments; i++)
			{
				float angle = rotation + angleStep * i;
				Vector3 newPoint = center + GetRotatedVector(radius, angle);
				Gizmos.DrawLine(prevPoint, newPoint);
				prevPoint = newPoint;
			}
		}

		private Vector2 GetRotatedVector(float radius, float angleDegrees)
		{
			float angleRad = angleDegrees * Mathf.Deg2Rad;
			return new Vector2(Mathf.Cos(angleRad) * radius, Mathf.Sin(angleRad) * radius);
		}

		private void DrawArrowGizmo(Vector2 from, Vector2 to)
		{
			Vector2 direction = (to - from).normalized;
			float distance = Vector2.Distance(from, to);

			Gizmos.DrawLine(from, to);

			if (distance > 0.01f)
			{
				float arrowHeadLength = Mathf.Min(0.3f, distance * 0.3f);
				float arrowHeadAngle = 25f;

				Vector2 right = new Vector2(direction.y, -direction.x);

				float angle1 = arrowHeadAngle * Mathf.Deg2Rad;
				float angle2 = -arrowHeadAngle * Mathf.Deg2Rad;

				Vector2 dir1 = -direction * Mathf.Cos(angle1) + right * Mathf.Sin(angle1);
				Vector2 dir2 = -direction * Mathf.Cos(angle2) + right * Mathf.Sin(angle2);

				Vector2 arrowPoint1 = to + dir1 * arrowHeadLength;
				Vector2 arrowPoint2 = to + dir2 * arrowHeadLength;

				Gizmos.DrawLine(to, arrowPoint1);
				Gizmos.DrawLine(to, arrowPoint2);
			}
		}
	}
}
