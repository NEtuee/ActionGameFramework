using System;
using UnityEditor;
using UnityEngine;

namespace GameFramework.SequencerEditor
{
    public sealed partial class SequenceEditorWindow
    {
        private void DrawToolbar()
        {
            Rect toolbarRect = new Rect(0f, 0f, position.width, kToolbarHeight);
            GUILayout.BeginArea(toolbarRect, EditorStyles.toolbar);
            GUILayout.BeginHorizontal();

            EditorGUI.BeginChangeCheck();
            SequenceAsset sequenceAsset = EditorGUILayout.ObjectField(_state._sequenceAsset, typeof(SequenceAsset), false, GUILayout.Width(260f)) as SequenceAsset;
            if (EditorGUI.EndChangeCheck())
                QueueSequenceChange(sequenceAsset);

            GUI.enabled = _state._sequenceAsset != null;

            if (GUILayout.Button("Add Track", EditorStyles.toolbarButton, GUILayout.Width(80f)))
                ShowAddTrackMenu();

            GUILayout.Space(8f);

            GUI.enabled = _state._sequenceAsset != null && _state.CanStartPreview;
            if (GUILayout.Button("Play", EditorStyles.toolbarButton, GUILayout.Width(44f)))
                _state.StartPreview();

            GUI.enabled = _state._sequenceAsset != null;
            if (GUILayout.Button("Pause", EditorStyles.toolbarButton, GUILayout.Width(48f)))
                _state.PausePreview();

            if (GUILayout.Button("Stop", EditorStyles.toolbarButton, GUILayout.Width(44f)))
                _state.StopPreview();

            GUILayout.Space(10f);
            GUILayout.Label($"Time: {_state._previewTime:F2}", EditorStyles.toolbarButton, GUILayout.Width(90f));

            double newPreviewTime = EditorGUILayout.DoubleField(_state._previewTime, GUILayout.Width(70f));
            if (Math.Abs(newPreviewTime - _state._previewTime) > 0.000001d)
                _state.SetPreviewTime(newPreviewTime);

            GUILayout.Space(10f);
            GUILayout.Label("Zoom", GUILayout.Width(36f));
            _state._pixelsPerSecond = GUILayout.HorizontalSlider(_state._pixelsPerSecond, kMinPixelsPerSecond, kMaxPixelsPerSecond, GUILayout.Width(120f));

            GUILayout.Space(10f);
            _enableSnap = GUILayout.Toggle(_enableSnap, "Snap", EditorStyles.toolbarButton, GUILayout.Width(52f));
            if (_enableSnap)
            {
                int snapModeIndex = EditorGUILayout.Popup((int)_snapMode, kSnapModeLabels, EditorStyles.toolbarPopup, GUILayout.Width(64f));
                _snapMode = (SnapMode)snapModeIndex;
            }

            GUILayout.FlexibleSpace();

            GUI.enabled = true;
            GUILayout.EndHorizontal();
            GUILayout.EndArea();

            TryReleaseFocusOnUnusedPanelClick(toolbarRect);
        }
    }
}
