#if UNITY_EDITOR
using GameFramework;
using UnityEditor;
using UnityEditor.IMGUI.Controls;
using UnityEngine;

public abstract class TriggerComponentEditorBase : Editor
{
    private readonly BoxBoundsHandle _boundsHandle = new BoxBoundsHandle();

    protected SerializedProperty _triggerKeyHashProp;
    protected SerializedProperty _triggerKeyProp;
    protected SerializedProperty _useUpdateTypeFilterProp;
    protected SerializedProperty _targetUpdateTypeProp;
    protected SerializedProperty _usePhysicsCastProp;
    protected SerializedProperty _physicsCastLayerMaskProp;
    protected SerializedProperty _useSweepProp;
    protected SerializedProperty _offsetProp;
    protected SerializedProperty _sizeProp;

    protected virtual void OnEnable()
    {
        _triggerKeyHashProp = serializedObject.FindProperty("_triggerKeyHash");
        _triggerKeyProp = serializedObject.FindProperty("_triggerKeyString");
        _useUpdateTypeFilterProp = serializedObject.FindProperty("_useUpdateTypeFilter");
        _targetUpdateTypeProp = serializedObject.FindProperty("_targetUpdateType");
        _usePhysicsCastProp = serializedObject.FindProperty("_usePhysicsCast");
        _physicsCastLayerMaskProp = serializedObject.FindProperty("_physicsCastLayerMask");
        _useSweepProp = serializedObject.FindProperty("_useSweep");
        _offsetProp = serializedObject.FindProperty("_offset");
        _sizeProp = serializedObject.FindProperty("_size");

        _boundsHandle.axes = PrimitiveBoundsHandle.Axes.X | PrimitiveBoundsHandle.Axes.Y;
    }

    protected void DrawTriggerInspectorSection()
    {
        EditorGUILayout.LabelField("Trigger", EditorStyles.boldLabel);

        if (_triggerKeyProp != null)
        {
            EditorGUI.BeginChangeCheck();
            EditorGUILayout.PropertyField(_triggerKeyProp, new GUIContent("Trigger Key"));
            if (EditorGUI.EndChangeCheck())
            {
                string key = _triggerKeyProp.stringValue ?? string.Empty;
                _triggerKeyHashProp.uintValue = string.IsNullOrEmpty(key) ? 0u : MathEx.ComputeHash(key);
            }
        }

        using (new EditorGUI.DisabledScope(true))
        {
            EditorGUILayout.PropertyField(_triggerKeyHashProp, new GUIContent("Trigger Key Hash"));
        }

        EditorGUILayout.Space(8);
        EditorGUILayout.LabelField("Filter", EditorStyles.boldLabel);
        if (_useUpdateTypeFilterProp != null)
            EditorGUILayout.PropertyField(_useUpdateTypeFilterProp, new GUIContent("Use UpdateType Filter"));

        using (new EditorGUI.DisabledScope(_useUpdateTypeFilterProp != null && _useUpdateTypeFilterProp.boolValue == false))
        {
            if (_targetUpdateTypeProp != null)
                EditorGUILayout.PropertyField(_targetUpdateTypeProp, new GUIContent("Target UpdateType"));
        }

        EditorGUILayout.Space(8);
        EditorGUILayout.LabelField("Physics", EditorStyles.boldLabel);
        if (_usePhysicsCastProp != null)
            EditorGUILayout.PropertyField(_usePhysicsCastProp, new GUIContent("Use Physics Cast"));

        using (new EditorGUI.DisabledScope(_usePhysicsCastProp != null && _usePhysicsCastProp.boolValue == false))
        {
            if (_physicsCastLayerMaskProp != null)
                EditorGUILayout.PropertyField(_physicsCastLayerMaskProp, new GUIContent("Physics Cast Layer Mask"));
        }

        EditorGUILayout.Space(8);
        EditorGUILayout.LabelField("Optional", EditorStyles.boldLabel);
        if (_useSweepProp != null)
            EditorGUILayout.PropertyField(_useSweepProp, new GUIContent("Use Sweep"));

        EditorGUILayout.Space(8);
        EditorGUILayout.LabelField("Rect (Local Space)", EditorStyles.boldLabel);
        EditorGUILayout.PropertyField(_offsetProp);
        EditorGUILayout.PropertyField(_sizeProp);
    }

    protected void DrawTriggerBoundsHandle()
    {
        TriggerComponent c = target as TriggerComponent;
        if (c == null)
            return;

        Transform t = c.transform;

        // Edit in local space like BoxCollider2D.
        using (new Handles.DrawingScope(t.localToWorldMatrix))
        {
            _boundsHandle.center = new Vector3(_offsetProp.vector2Value.x, _offsetProp.vector2Value.y, 0f);
            _boundsHandle.size = new Vector3(_sizeProp.vector2Value.x, _sizeProp.vector2Value.y, 0f);

            EditorGUI.BeginChangeCheck();
            _boundsHandle.DrawHandle();
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(c, "Edit Trigger Rect");

                Vector3 newCenter = _boundsHandle.center;
                Vector3 newSize = _boundsHandle.size;

                serializedObject.Update();
                _offsetProp.vector2Value = new Vector2(newCenter.x, newCenter.y);
                _sizeProp.vector2Value = new Vector2(Mathf.Max(0f, newSize.x), Mathf.Max(0f, newSize.y));
                serializedObject.ApplyModifiedProperties();

                EditorUtility.SetDirty(c);
            }
        }
    }
}

[CustomEditor(typeof(TriggerComponent))]
public sealed class TriggerComponentEditor : TriggerComponentEditorBase
{
    public override void OnInspectorGUI()
    {
        serializedObject.Update();

        DrawTriggerInspectorSection();

        serializedObject.ApplyModifiedProperties();
    }

    private void OnSceneGUI()
    {
        DrawTriggerBoundsHandle();
    }
}

[CustomEditor(typeof(AuraComponent))]
public sealed class AuraComponentEditor : TriggerComponentEditorBase
{
    private SerializedProperty _skillKeyProp;

    protected override void OnEnable()
    {
        base.OnEnable();
        _skillKeyProp = serializedObject.FindProperty("_skillKey");
    }

    public override void OnInspectorGUI()
    {
        serializedObject.Update();

        EditorGUILayout.LabelField("Aura", EditorStyles.boldLabel);
        if (_skillKeyProp != null)
            EditorGUILayout.PropertyField(_skillKeyProp, new GUIContent("Skill Key"));

        EditorGUILayout.Space(8);
        DrawTriggerInspectorSection();

        serializedObject.ApplyModifiedProperties();
    }

    private void OnSceneGUI()
    {
        DrawTriggerBoundsHandle();
    }
}

[CustomEditor(typeof(WindAreaComponent))]
public sealed class WindAreaComponentEditor : TriggerComponentEditorBase
{
    private SerializedProperty _windDirectionProp;
    private SerializedProperty _windSpeedProp;
    private SerializedProperty _applyTypeProp;
    private SerializedProperty _accelerationProp;

    protected override void OnEnable()
    {
        base.OnEnable();
        _windDirectionProp = serializedObject.FindProperty("_windDirection");
        _windSpeedProp = serializedObject.FindProperty("_windSpeed");
        _applyTypeProp = serializedObject.FindProperty("_applyType");
        _accelerationProp = serializedObject.FindProperty("_acceleration");
    }

    public override void OnInspectorGUI()
    {
        serializedObject.Update();

        EditorGUILayout.LabelField("Wind", EditorStyles.boldLabel);
        if (_windDirectionProp != null)
            EditorGUILayout.PropertyField(_windDirectionProp, new GUIContent("Direction"));
        if (_windSpeedProp != null)
            EditorGUILayout.PropertyField(_windSpeedProp, new GUIContent("Speed"));
        if (_applyTypeProp != null)
            EditorGUILayout.PropertyField(_applyTypeProp, new GUIContent("Apply Type"));

        EditorGUILayout.Space(8);
        DrawTriggerInspectorSection();

        serializedObject.ApplyModifiedProperties();
    }

    private void OnSceneGUI()
    {
        DrawTriggerBoundsHandle();
        DrawWindDirectionHandle();
    }

    private void DrawWindDirectionHandle()
    {
        WindAreaComponent component = target as WindAreaComponent;
        if (component == null || _windDirectionProp == null)
            return;

        if (Selection.activeGameObject != component.gameObject)
            return;

        Transform t = component.transform;
        Vector3 localCenter = new Vector3(_offsetProp.vector2Value.x, _offsetProp.vector2Value.y, 0f);
        Vector3 worldCenter = t.TransformPoint(localCenter);

        Vector2 dir = _windDirectionProp.vector2Value;
        if (dir.sqrMagnitude <= 0.000001f)
            dir = Vector2.right;

        float length = _windSpeedProp != null ? Mathf.Max(0.5f, _windSpeedProp.floatValue) : 1f;
        Vector3 worldDir = t.TransformDirection(new Vector3(dir.x, dir.y, 0f)).normalized;
        Vector3 handlePos = worldCenter + worldDir * length;

        EditorGUI.BeginChangeCheck();
        Vector3 newHandlePos = Handles.PositionHandle(handlePos, Quaternion.identity);
        if (EditorGUI.EndChangeCheck())
        {
            Undo.RecordObject(component, "Edit Wind Direction");

            Vector3 worldDelta = newHandlePos - worldCenter;
            if (worldDelta.sqrMagnitude > 0.000001f)
            {
                Vector3 localDelta = t.InverseTransformDirection(worldDelta);
                Vector2 newDir = new Vector2(localDelta.x, localDelta.y).normalized;

                serializedObject.Update();
                _windDirectionProp.vector2Value = newDir;
                serializedObject.ApplyModifiedProperties();
            }
        }
    }
}
#endif
