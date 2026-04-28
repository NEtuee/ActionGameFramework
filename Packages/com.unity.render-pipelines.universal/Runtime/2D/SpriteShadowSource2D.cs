using System.Collections.Generic;
using UnityEngine;

// GameFramework: Shadow source component for sprite shadow mask generation.
// This is intentionally in the global namespace (like MeshLight2D) to keep usage simple.

[ExecuteAlways]
public class SpriteShadowSource2D : MonoBehaviour
{
    private void OnEnable()
    {
        SpriteShadowSource2DRegistry.Register(this);
    }

    private void OnDisable()
    {
        SpriteShadowSource2DRegistry.Unregister(this);
    }

    internal Bounds GetWorldBounds()
    {
        // A point-bounds is enough for frustum culling (we only care if the source is in view).
        return new Bounds(transform.position, Vector3.zero);
    }
}

public static class SpriteShadowSource2DRegistry
{
    private static readonly List<SpriteShadowSource2D> s_Sources = new List<SpriteShadowSource2D>();
    private static readonly Plane[] s_FrustumPlanes = new Plane[6];

    public static bool TryGetFirstActivePosition(out Vector3 position)
    {
        for (int i = s_Sources.Count - 1; i >= 0; i--)
        {
            var source = s_Sources[i];
            if (source == null)
            {
                s_Sources.RemoveAt(i);
                continue;
            }

            if (!source.isActiveAndEnabled)
                continue;

            position = source.transform.position;
            return true;
        }

        position = default;
        return false;
    }

    public static void Register(SpriteShadowSource2D source)
    {
        if (source == null)
            return;

        if (!s_Sources.Contains(source))
            s_Sources.Add(source);
    }

    public static void Unregister(SpriteShadowSource2D source)
    {
        if (source == null)
            return;

        s_Sources.Remove(source);
    }

    public static bool HasAny()
    {
        for (int i = s_Sources.Count - 1; i >= 0; i--)
        {
            var source = s_Sources[i];
            if (source == null)
            {
                s_Sources.RemoveAt(i);
                continue;
            }

            if (!source.isActiveAndEnabled)
                continue;

            return true;
        }

        return false;
    }

    public static void GetVisibleSources(List<SpriteShadowSource2D> results, Camera camera = null)
    {
        if (results == null)
            return;

        results.Clear();

        Plane[] frustumPlanes = null;
        if (camera != null)
        {
            GeometryUtility.CalculateFrustumPlanes(camera, s_FrustumPlanes);
            frustumPlanes = s_FrustumPlanes;
        }

        for (int i = s_Sources.Count - 1; i >= 0; i--)
        {
            var source = s_Sources[i];
            if (source == null)
            {
                s_Sources.RemoveAt(i);
                continue;
            }

            if (!source.isActiveAndEnabled)
                continue;

            if (frustumPlanes != null)
            {
                if (!GeometryUtility.TestPlanesAABB(frustumPlanes, source.GetWorldBounds()))
                    continue;
            }

            results.Add(source);
        }
    }
}
