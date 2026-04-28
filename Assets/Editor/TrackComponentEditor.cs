#if UNITY_EDITOR
using System.Collections.Generic;
using GameFramework;
using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(TrackComponent))]
public sealed class TrackComponentEditor : Editor
{
    private SerializedProperty _trackTypeProp;
    private SerializedProperty _radiusProp;
    private SerializedProperty _loopProp;
    private SerializedProperty _pointsProp;

    private void OnEnable()
    {
        _trackTypeProp = serializedObject.FindProperty("_trackType");
        _radiusProp = serializedObject.FindProperty("_radius");
        _loopProp = serializedObject.FindProperty("_loop");
        _pointsProp = serializedObject.FindProperty("_points");
    }

    public override void OnInspectorGUI()
    {
        serializedObject.Update();

        EditorGUILayout.PropertyField(_trackTypeProp, new GUIContent("Track Type"));

        TrackType type = (TrackType)_trackTypeProp.enumValueIndex;
        if (type == TrackType.Circular)
        {
            EditorGUILayout.PropertyField(_radiusProp, new GUIContent("Radius"));
        }
        else
        {
            EditorGUILayout.PropertyField(_loopProp, new GUIContent("Loop"));

            if (_pointsProp != null)
            {
                EditorGUILayout.Space(8);
                EditorGUILayout.LabelField("Points (Local)", EditorStyles.boldLabel);
                EditorGUILayout.PropertyField(_pointsProp, includeChildren: true);
            }

            EditorGUILayout.Space(8);
            if (GUILayout.Button("Add Point"))
            {
                AddPoint();
            }

            using (new EditorGUI.DisabledScope(_pointsProp == null || _pointsProp.arraySize <= 2))
            {
                if (GUILayout.Button("Remove Last"))
                {
                    RemoveLastPoint();
                }
            }
        }

        serializedObject.ApplyModifiedProperties();
    }

    private void OnSceneGUI()
    {
        TrackComponent track = target as TrackComponent;
        if (track == null)
            return;

        if (track.Type == TrackType.Circular)
        {
            DrawCircleHandle(track);
            return;
        }

        DrawLinearHandles(track);
        HandlePointInsertion(track);
    }

    private void DrawCircleHandle(TrackComponent track)
    {
        EditorGUI.BeginChangeCheck();
        float newRadius = Handles.RadiusHandle(Quaternion.identity, track.transform.position, track.Radius);
        if (EditorGUI.EndChangeCheck())
        {
            Undo.RecordObject(track, "Edit Track Radius");
            serializedObject.Update();
            _radiusProp.floatValue = Mathf.Max(0.01f, newRadius);
            serializedObject.ApplyModifiedProperties();
            EditorUtility.SetDirty(track);
        }

        DrawCircularDirectionArrows(track);
    }

    private void DrawLinearHandles(TrackComponent track)
    {
        if (_pointsProp == null || _pointsProp.arraySize == 0)
        {
            track.EnsureDefaultPoints();
            serializedObject.Update();
        }

        Transform t = track.transform;
        using (new Handles.DrawingScope(t.localToWorldMatrix))
        {
            Handles.color = new Color(0.2f, 1f, 0.6f, 0.9f);

            int count = _pointsProp.arraySize;
            for (int i = 0; i < count - 1; i++)
            {
                Vector3 a = GetPointLocal(i);
                Vector3 b = GetPointLocal(i + 1);
                Handles.DrawLine(a, b);
                DrawDirectionArrowOnSegment(a, b, track.transform);
            }

            if (_loopProp != null && _loopProp.boolValue && count > 2)
            {
                Vector3 a = GetPointLocal(count - 1);
                Vector3 b = GetPointLocal(0);
                Handles.DrawLine(a, b);
                DrawDirectionArrowOnSegment(a, b, track.transform);
            }

            for (int i = 0; i < count; i++)
            {
                Vector3 localPos = GetPointLocal(i);

                EditorGUI.BeginChangeCheck();
                float size = HandleUtility.GetHandleSize(localPos) * 0.08f;
                Vector3 newLocal = Handles.FreeMoveHandle(
                    localPos,
                    size,
                    Vector3.zero,
                    Handles.RectangleHandleCap
                );
                if (EditorGUI.EndChangeCheck())
                {
                    Undo.RecordObject(track, "Move Track Point");
                    if (Event.current != null && Event.current.shift)
                    {
                        Vector3 worldPos = t.TransformPoint(newLocal);
                        worldPos = SnapToGrid(worldPos, 0.5f);
                        newLocal = t.InverseTransformPoint(worldPos);
                    }
                    SetPointLocal(i, newLocal);
                    EditorUtility.SetDirty(track);
                }
            }
        }
    }

    private void DrawCircularDirectionArrows(TrackComponent track)
    {
        float radius = track.Radius;
        if (radius <= 0.0001f)
            return;

        Vector3 center = track.transform.position;
        const int arrowCount = 4;

        for (int i = 0; i < arrowCount; i++)
        {
            float t = (i + 0.5f) / arrowCount;
            float angle = t * Mathf.PI * 2f;

            Vector3 radial = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
            Vector3 tangent = new Vector3(-radial.y, radial.x, 0f); // CCW
            Vector3 tip = center + radial * radius;

            DrawArrowHead(tip, tangent, HandleUtility.GetHandleSize(tip) * 0.16f);
        }
    }

    private void DrawDirectionArrowOnSegment(Vector3 localA, Vector3 localB, Transform trackTransform)
    {
        Vector3 dir = localB - localA;
        float length = dir.magnitude;
        if (length < 0.0001f)
            return;

        Vector3 tip = Vector3.Lerp(localA, localB, 0.65f);
        Vector3 worldTip = trackTransform.TransformPoint(tip);
        DrawArrowHead(tip, dir.normalized, HandleUtility.GetHandleSize(worldTip) * 0.14f);
    }

    private static void DrawArrowHead(Vector3 tip, Vector3 direction, float size)
    {
        if (size <= 0.00001f)
            return;

        Vector3 dir = direction.normalized;
        Vector3 side = new Vector3(-dir.y, dir.x, 0f);

        Vector3 basePos = tip - dir * size;
        Vector3 left = basePos + side * (size * 0.45f);
        Vector3 right = basePos - side * (size * 0.45f);

        Handles.DrawLine(tip, left);
        Handles.DrawLine(tip, right);
    }

    private void HandlePointInsertion(TrackComponent track)
    {
        Event current = Event.current;
        if (current == null)
            return;

        if (GUIUtility.hotControl != 0)
            return;

        if (current.type != EventType.MouseDown || current.button != 0 || !current.shift)
            return;

        if (_pointsProp == null || _pointsProp.arraySize < 2)
            return;

        Vector3 worldPoint = GetMouseWorldPoint(track.transform.position.z);
        int insertIndex = FindClosestSegmentIndex(track, worldPoint, out Vector3 worldOnSegment);
        if (insertIndex < 0)
            return;

        Undo.RecordObject(track, "Insert Track Point");
        serializedObject.Update();

        Vector3 localPoint = track.transform.InverseTransformPoint(worldOnSegment);
        _pointsProp.InsertArrayElementAtIndex(insertIndex + 1);
        SerializedProperty element = _pointsProp.GetArrayElementAtIndex(insertIndex + 1);
        element.vector2Value = new Vector2(localPoint.x, localPoint.y);

        serializedObject.ApplyModifiedProperties();
        EditorUtility.SetDirty(track);
        current.Use();
    }

    private Vector3 GetPointLocal(int index)
    {
        SerializedProperty element = _pointsProp.GetArrayElementAtIndex(index);
        Vector2 v = element.vector2Value;
        return new Vector3(v.x, v.y, 0f);
    }

    private void SetPointLocal(int index, Vector3 local)
    {
        serializedObject.Update();
        SerializedProperty element = _pointsProp.GetArrayElementAtIndex(index);
        element.vector2Value = new Vector2(local.x, local.y);
        serializedObject.ApplyModifiedProperties();
    }

    private void AddPoint()
    {
        if (_pointsProp == null)
            return;

        serializedObject.Update();

        int count = _pointsProp.arraySize;
        Vector2 newPoint = Vector2.right;
        if (count > 0)
        {
            Vector2 last = _pointsProp.GetArrayElementAtIndex(count - 1).vector2Value;
            newPoint = last + Vector2.right;
        }

        _pointsProp.InsertArrayElementAtIndex(count);
        _pointsProp.GetArrayElementAtIndex(count).vector2Value = newPoint;

        serializedObject.ApplyModifiedProperties();
    }

    private void RemoveLastPoint()
    {
        if (_pointsProp == null || _pointsProp.arraySize <= 2)
            return;

        serializedObject.Update();
        _pointsProp.DeleteArrayElementAtIndex(_pointsProp.arraySize - 1);
        serializedObject.ApplyModifiedProperties();
    }

    private Vector3 GetMouseWorldPoint(float zPlane)
    {
        Ray ray = HandleUtility.GUIPointToWorldRay(Event.current.mousePosition);
        if (Mathf.Abs(ray.direction.z) < 0.0001f)
            return ray.origin;

        float t = (zPlane - ray.origin.z) / ray.direction.z;
        return ray.origin + ray.direction * t;
    }

    private int FindClosestSegmentIndex(TrackComponent track, Vector3 worldPoint, out Vector3 worldOnSegment)
    {
        worldOnSegment = Vector3.zero;

        int count = _pointsProp.arraySize;
        if (count < 2)
            return -1;

        List<Vector3> worldPoints = new List<Vector3>(count);
        for (int i = 0; i < count; i++)
        {
            Vector3 local = GetPointLocal(i);
            worldPoints.Add(track.transform.TransformPoint(local));
        }

        float minDist = float.MaxValue;
        int bestIndex = -1;
        Vector3 bestPoint = Vector3.zero;

        for (int i = 0; i < count - 1; i++)
        {
            Vector3 a = worldPoints[i];
            Vector3 b = worldPoints[i + 1];
            Vector3 proj = ProjectPointOnSegment(worldPoint, a, b);
            float dist = Vector3.Distance(worldPoint, proj);
            if (dist < minDist)
            {
                minDist = dist;
                bestIndex = i;
                bestPoint = proj;
            }
        }

        if (_loopProp != null && _loopProp.boolValue && count > 2)
        {
            Vector3 a = worldPoints[count - 1];
            Vector3 b = worldPoints[0];
            Vector3 proj = ProjectPointOnSegment(worldPoint, a, b);
            float dist = Vector3.Distance(worldPoint, proj);
            if (dist < minDist)
            {
                minDist = dist;
                bestIndex = count - 1;
                bestPoint = proj;
            }
        }

        const float kInsertMaxDistance = 0.25f;
        if (minDist > kInsertMaxDistance)
            return -1;

        worldOnSegment = bestPoint;
        return bestIndex;
    }

    private static Vector3 ProjectPointOnSegment(Vector3 point, Vector3 a, Vector3 b)
    {
        Vector3 ab = b - a;
        float abSqr = ab.sqrMagnitude;
        if (abSqr < 0.000001f)
            return a;

        float t = Vector3.Dot(point - a, ab) / abSqr;
        t = Mathf.Clamp01(t);
        return a + ab * t;
    }

    private static Vector3 SnapToGrid(Vector3 value, float grid)
    {
        if (grid <= 0f)
            return value;

        float x = Mathf.Round(value.x / grid) * grid;
        float y = Mathf.Round(value.y / grid) * grid;
        float z = Mathf.Round(value.z / grid) * grid;
        return new Vector3(x, y, z);
    }
}
#endif
