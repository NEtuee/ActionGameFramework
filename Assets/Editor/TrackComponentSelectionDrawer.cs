#if UNITY_EDITOR
using GameFramework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// TrackComponent의 자식 오브젝트를 선택해도 씬 뷰에 트랙 경로가 보이도록 보조 드로어를 제공.
/// Track 오브젝트 자체를 선택했을 때는 TrackComponentEditor가 그리므로 중복 드로잉을 피한다.
/// </summary>
[InitializeOnLoad]
public static class TrackComponentSelectionDrawer
{
    private static readonly Color kTrackColor = new Color(0.2f, 1f, 0.6f, 0.9f);

    static TrackComponentSelectionDrawer()
    {
        SceneView.duringSceneGui += OnSceneGUI;
    }

    private static void OnSceneGUI(SceneView sceneView)
    {
        Transform active = Selection.activeTransform;
        if (active == null)
            return;

        TrackComponent track = active.GetComponentInParent<TrackComponent>();
        if (track == null)
            return;

        // Track 자체가 선택된 경우에는 기존 CustomEditor의 OnSceneGUI가 담당
        if (active == track.transform)
            return;

        DrawTrackPath(track);
    }

    private static void DrawTrackPath(TrackComponent track)
    {
        Handles.color = kTrackColor;

        if (track.Type == TrackType.Circular)
        {
            DrawCircle(track);
            DrawCircularDirectionArrows(track);
            return;
        }

        var points = track.Points;
        if (points == null || points.Count < 2)
            return;

        int count = points.Count;
        for (int i = 0; i < count - 1; i++)
        {
            Vector3 a = track.GetPointWorld(i);
            Vector3 b = track.GetPointWorld(i + 1);
            Handles.DrawLine(a, b);
            DrawArrowHeadOnSegment(a, b);
        }

        if (track.Loop && count > 2)
        {
            Vector3 a = track.GetPointWorld(count - 1);
            Vector3 b = track.GetPointWorld(0);
            Handles.DrawLine(a, b);
            DrawArrowHeadOnSegment(a, b);
        }
    }

    private static void DrawCircle(TrackComponent track)
    {
        float radius = track.Radius;
        if (radius <= 0.0001f)
            return;

        Vector3 center = track.transform.position;
        Handles.DrawWireDisc(center, Vector3.forward, radius);
    }

    private static void DrawCircularDirectionArrows(TrackComponent track)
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

            float size = HandleUtility.GetHandleSize(tip) * 0.16f;
            DrawArrowHeadWorld(tip, tangent, size);
        }
    }

    private static void DrawArrowHeadOnSegment(Vector3 worldA, Vector3 worldB)
    {
        Vector3 dir = worldB - worldA;
        float length = dir.magnitude;
        if (length < 0.0001f)
            return;

        Vector3 tip = Vector3.Lerp(worldA, worldB, 0.65f);
        float size = HandleUtility.GetHandleSize(tip) * 0.14f;
        DrawArrowHeadWorld(tip, dir.normalized, size);
    }

    private static void DrawArrowHeadWorld(Vector3 tip, Vector3 direction, float size)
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
}
#endif
