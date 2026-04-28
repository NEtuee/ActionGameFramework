using System.Collections.Generic;
using UnityEngine;

namespace GameFramework
{
    public enum TrackType
    {
        Linear,
        Circular,
    }

    public class TrackComponent : MonoBehaviour
    {
        [SerializeField] private TrackType _trackType = TrackType.Linear;
        [Min(0.01f)]
        [SerializeField] private float _radius = 1f;
        [SerializeField] private bool _loop = false;
        [SerializeField] private List<Vector2> _points = new List<Vector2>();

        public TrackType Type => _trackType;
        public float Radius => _radius;
        public bool Loop => _loop;
        public IReadOnlyList<Vector2> Points => _points;

        public Vector3 GetPointWorld(int index)
        {
            if (_points == null || index < 0 || index >= _points.Count)
                return transform.position;

            Vector2 local = _points[index];
            return transform.TransformPoint(new Vector3(local.x, local.y, 0f));
        }

        public void EnsureDefaultPoints()
        {
            if (_points == null)
                _points = new List<Vector2>();

            if (_points.Count == 0)
            {
                _points.Add(Vector2.left);
                _points.Add(Vector2.right);
            }
        }

        private void Reset()
        {
            _trackType = TrackType.Linear;
            _radius = 1f;
            _loop = false;
            _points = new List<Vector2> { Vector2.left, Vector2.right };
        }

        private void OnValidate()
        {
            _radius = Mathf.Max(0.01f, _radius);
            if (_trackType == TrackType.Linear)
                EnsureDefaultPoints();
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.2f, 1f, 0.6f, 0.9f);

            if (_trackType == TrackType.Circular)
            {
                DrawCircleGizmo();
                return;
            }

            DrawLinearGizmo();
        }

        private void DrawCircleGizmo()
        {
            Vector3 center = transform.position;
            const int segments = 32;
            float step = Mathf.PI * 2f / segments;

            Vector3 prev = center + new Vector3(_radius, 0f, 0f);
            for (int i = 1; i <= segments; i++)
            {
                float angle = step * i;
                Vector3 next = center + new Vector3(Mathf.Cos(angle) * _radius, Mathf.Sin(angle) * _radius, 0f);
                Gizmos.DrawLine(prev, next);
                prev = next;
            }
        }

        private void DrawLinearGizmo()
        {
            if (_points == null || _points.Count == 0)
                return;

            Matrix4x4 prev = Gizmos.matrix;
            Gizmos.matrix = transform.localToWorldMatrix;

            for (int i = 0; i < _points.Count - 1; i++)
            {
                Vector3 a = new Vector3(_points[i].x, _points[i].y, 0f);
                Vector3 b = new Vector3(_points[i + 1].x, _points[i + 1].y, 0f);
                Gizmos.DrawLine(a, b);
            }

            if (_loop && _points.Count > 2)
            {
                Vector3 a = new Vector3(_points[_points.Count - 1].x, _points[_points.Count - 1].y, 0f);
                Vector3 b = new Vector3(_points[0].x, _points[0].y, 0f);
                Gizmos.DrawLine(a, b);
            }

            Gizmos.matrix = prev;
        }
    }
}
