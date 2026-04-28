using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;

[ExecuteAlways]
public class MeshLight2D : MonoBehaviour
{
    [Tooltip("Sorting Layer IDs this mesh light applies to. Empty = all layers.")]
    public int[] _targetSortingLayers;

    [Tooltip("Determines when this mesh light is rendered, matching Light2D.lightOrder semantics.")]
    public int _lightOrder = 0;

    public Mesh _mesh = null;
    public Material _material = null;

    void OnEnable()
    {
        MeshLight2DRegistry.Register(this);
    }

    void OnDisable()
    {
        MeshLight2DRegistry.Unregister(this);
    }

    internal bool AffectsSortingLayer(int sortingLayerId)
    {
        if (_targetSortingLayers == null || _targetSortingLayers.Length == 0)
            return true;

        for (int i = 0; i < _targetSortingLayers.Length; i++)
        {
            if (_targetSortingLayers[i] == sortingLayerId)
                return true;
        }

        return false;
    }

    internal Bounds GetWorldBounds()
    {
        if (_mesh == null)
            return new Bounds(transform.position, Vector3.zero);

        var localBounds = _mesh.bounds;
        var center = transform.TransformPoint(localBounds.center);
        var extents = localBounds.extents;
        var axisX = transform.TransformVector(extents.x, 0, 0);
        var axisY = transform.TransformVector(0, extents.y, 0);
        var axisZ = transform.TransformVector(0, 0, extents.z);

        extents.x = Mathf.Abs(axisX.x) + Mathf.Abs(axisY.x) + Mathf.Abs(axisZ.x);
        extents.y = Mathf.Abs(axisX.y) + Mathf.Abs(axisY.y) + Mathf.Abs(axisZ.y);
        extents.z = Mathf.Abs(axisX.z) + Mathf.Abs(axisY.z) + Mathf.Abs(axisZ.z);

        return new Bounds(center, extents * 2);
    }
}

/// <summary>
/// Global registry for MeshLight2D. This is intentionally in global namespace so URP package code
/// can invoke it via reflection without a compile-time dependency.
/// </summary>
public static class MeshLight2DRegistry
{
    private static readonly List<MeshLight2D> s_Lights = new List<MeshLight2D>();

    private static readonly Plane[] s_FrustumPlanes = new Plane[6];

    // private static readonly MaterialPropertyBlock s_MaterialPropertyBlock = new MaterialPropertyBlock();

    public static void Register(MeshLight2D light)
    {
        if (light == null)
            return;

        if (!s_Lights.Contains(light))
            s_Lights.Add(light);
    }

    public static void Unregister(MeshLight2D light)
    {
        if (light == null)
            return;

        s_Lights.Remove(light);
    }

    private static bool IsRenderableForLayer(MeshLight2D light, int sortingLayerId)
    {
        if (light == null)
            return false;
        if (!light.isActiveAndEnabled)
            return false;
        if (!light.AffectsSortingLayer(sortingLayerId))
            return false;
        if (light._mesh == null || light._material == null)
            return false;

        return true;
    }

    public static bool AreLayersCompatible(int layerId1, int layerId2)
    {
        for (int i = s_Lights.Count - 1; i >= 0; i--)
        {
            var light = s_Lights[i];
            if (light == null)
            {
                s_Lights.RemoveAt(i);
                continue;
            }

            if (!light.isActiveAndEnabled)
                continue;

            if (light.AffectsSortingLayer(layerId1) != light.AffectsSortingLayer(layerId2))
                return false;
        }
        return true;
    }

    public static bool HasAny(int sortingLayerId)
    {
        for (int i = s_Lights.Count - 1; i >= 0; i--)
        {
            var light = s_Lights[i];
            if (light == null)
            {
                s_Lights.RemoveAt(i);
                continue;
            }

            if (!IsRenderableForLayer(light, sortingLayerId))
                continue;

            return true;
        }

        return false;
    }

    public static bool HasAny()
    {
        for (int i = s_Lights.Count - 1; i >= 0; i--)
        {
            var light = s_Lights[i];
            if (light == null)
            {
                s_Lights.RemoveAt(i);
                continue;
            }

            if (!light.isActiveAndEnabled)
                continue;
            if (light._mesh == null || light._material == null)
                continue;

            return true;
        }

        return false;
    }

    public static void GetSortedVisibleLights(List<MeshLight2D> results, int sortingLayerId, Camera camera = null)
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

        for (int i = s_Lights.Count - 1; i >= 0; i--)
        {
            var light = s_Lights[i];
            if (light == null)
            {
                s_Lights.RemoveAt(i);
                continue;
            }

            if (!IsRenderableForLayer(light, sortingLayerId))
                continue;

            if (frustumPlanes != null)
            {
                if (!GeometryUtility.TestPlanesAABB(frustumPlanes, light.GetWorldBounds()))
                    continue;
            }

            results.Add(light);
        }

        results.Sort(static (a, b) => a._lightOrder.CompareTo(b._lightOrder));
    }

    /// <summary>
    /// Draw mesh lights for a specific lightOrder.
    /// Assumes caller already set the current render target to the desired Light RT.
    /// </summary>
    public static void Draw(CommandBuffer cmd, int sortingLayerId, int lightOrder, Camera camera = null)
    {
        if (cmd == null)
            return;

        Plane[] frustumPlanes = null;
        if (camera != null)
        {
            GeometryUtility.CalculateFrustumPlanes(camera, s_FrustumPlanes);
            frustumPlanes = s_FrustumPlanes;
        }

        for (int i = s_Lights.Count - 1; i >= 0; i--)
        {
            var light = s_Lights[i];
            if (light == null)
            {
                s_Lights.RemoveAt(i);
                continue;
            }

            if (!light.isActiveAndEnabled)
                continue;
            if (light._lightOrder != lightOrder)
                continue;
            if (!light.AffectsSortingLayer(sortingLayerId))
                continue;
            if (light._mesh == null || light._material == null)
                continue;

            if (frustumPlanes != null)
            {
                if (!GeometryUtility.TestPlanesAABB(frustumPlanes, light.GetWorldBounds()))
                    continue;
            }

            // s_MaterialPropertyBlock.Clear();
            cmd.DrawMesh(light._mesh, light.transform.localToWorldMatrix, light._material, 0, -1, null);
        }
    }

    public static void Draw(RasterCommandBuffer cmd, int sortingLayerId, int lightOrder, Camera camera = null)
    {
        Plane[] frustumPlanes = null;
        if (camera != null)
        {
            GeometryUtility.CalculateFrustumPlanes(camera, s_FrustumPlanes);
            frustumPlanes = s_FrustumPlanes;
        }

        for (int i = s_Lights.Count - 1; i >= 0; i--)
        {
            var light = s_Lights[i];
            if (light == null)
            {
                s_Lights.RemoveAt(i);
                continue;
            }

            if (!light.isActiveAndEnabled)
                continue;
            if (light._lightOrder != lightOrder)
                continue;
            if (!light.AffectsSortingLayer(sortingLayerId))
                continue;
            if (light._mesh == null || light._material == null)
                continue;

            if (frustumPlanes != null)
            {
                if (!GeometryUtility.TestPlanesAABB(frustumPlanes, light.GetWorldBounds()))
                    continue;
            }

            // s_MaterialPropertyBlock.Clear();
            cmd.DrawMesh(light._mesh, light.transform.localToWorldMatrix, light._material, 0, -1, null);
        }
    }
}
