using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace GameFramework.SequencerEditor
{
    internal sealed class SequenceStateTrackEditor : SequenceTrackEditorBase, ISequenceClipAlertProvider
    {
        private static readonly Color kTrackColor = new Color(0.58f, 0.78f, 0.30f, 1f);
        private static readonly Color kInvalidBorderColor = new Color(0.92f, 0.26f, 0.22f, 1f);
        private const string kClipsPropertyPathSegment = "._clips.Array.data[";

        private readonly struct StateOption
        {
            public readonly int _stateRuntimeKey;
            public readonly string _stateGuid;
            public readonly string _stateName;

            public StateOption(int stateRuntimeKey, string stateGuid, string stateName)
            {
                _stateRuntimeKey = stateRuntimeKey;
                _stateGuid = stateGuid;
                _stateName = stateName;
            }
        }

        public override Type TrackType => typeof(SequenceStateTrack);
        public override string MenuName => "Flow/State Track";
        public override string ClipMenuName => "State Clip";
        public override Color TrackColor => kTrackColor;

        protected override string DefaultTrackLabel => "State Track";
        protected override string DefaultClipLabel => "State";

        protected override string GetClipLabelText(SerializedProperty clipProperty, int clipIndex)
        {
            string stateId = GetStringPropertyValue(clipProperty, "_stateId");
            return string.IsNullOrWhiteSpace(stateId) ? $"State {clipIndex + 1}" : stateId;
        }

        public override void DrawTrackInspector(SerializedProperty trackProperty)
        {
            if (trackProperty == null)
                return;

            EnsureStableStateIds(trackProperty);
            EditorGUILayout.HelpBox("State clips hold at their end by default, or evaluate ordered conditional jumps to another state. Links are stored with stable ids, so renaming a state does not break existing transitions.", MessageType.Info);
        }

        public override void DrawClipInspector(SerializedProperty clipProperty)
        {
            if (clipProperty == null)
                return;

            SerializedProperty trackProperty = FindTrackProperty(clipProperty);
            EnsureStableStateIds(trackProperty);

            DrawDefaultClipTimingInspector(clipProperty);
            EditorGUILayout.PropertyField(FindRelativeProperty(clipProperty, "_stateId"), new GUIContent("State Name"));
            GUILayout.Space(4f);
            DrawTransitionsInspector(trackProperty, clipProperty);

            if (TryGetClipAlert(trackProperty, clipProperty, out SequenceClipAlert clipAlert) && clipAlert.HasTooltip)
            {
                GUILayout.Space(4f);
                EditorGUILayout.HelpBox(clipAlert._tooltip, MessageType.Warning);
            }
        }

        protected override void InitializeAdditionalClipProperties(SerializedProperty clipProperty, double time)
        {
            SetIntPropertyValue(clipProperty, "_stateRuntimeKey", 0);
            SetStringPropertyValue(clipProperty, "_stateGuid", Guid.NewGuid().ToString("N"));
            SetStringPropertyValue(clipProperty, "_stateId", "State");
        }

        public bool TryGetClipAlert(SerializedProperty trackProperty, SerializedProperty clipProperty, out SequenceClipAlert clipAlert)
        {
            clipAlert = default;
            if (trackProperty == null || clipProperty == null)
                return false;

            EnsureStableStateIds(trackProperty);
            if (TryBuildClipAlertMessage(trackProperty, clipProperty, out string alertMessage) == false)
                return false;

            clipAlert = new SequenceClipAlert(kInvalidBorderColor, alertMessage);
            return true;
        }

        private void DrawTransitionsInspector(SerializedProperty trackProperty, SerializedProperty clipProperty)
        {
            SerializedProperty transitionsProperty = FindRelativeProperty(clipProperty, "_transitions");
            if (transitionsProperty == null)
                return;

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField("Transitions", EditorStyles.boldLabel);
                    if (GUILayout.Button("Add", GUILayout.Width(72f)))
                        AddTransition(transitionsProperty);
                }

                if (transitionsProperty.arraySize == 0)
                {
                    EditorGUILayout.HelpBox("No transitions. Playback holds at this state end until a transition is added or conditions change.", MessageType.Info);
                    return;
                }

                int removeTransitionIndex = -1;
                for (int transitionIndex = 0; transitionIndex < transitionsProperty.arraySize; transitionIndex++)
                {
                    SerializedProperty transitionProperty = transitionsProperty.GetArrayElementAtIndex(transitionIndex);
                    using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                    {
                        using (new EditorGUILayout.HorizontalScope())
                        {
                            EditorGUILayout.LabelField($"Transition {transitionIndex + 1}", EditorStyles.miniBoldLabel);
                            if (GUILayout.Button("Remove", GUILayout.Width(72f)))
                                removeTransitionIndex = transitionIndex;
                        }

                        DrawTargetStatePopup(trackProperty, transitionProperty);
                        DrawTransitionConditionsInspector(transitionProperty);
                    }
                }

                if (removeTransitionIndex >= 0)
                    transitionsProperty.DeleteArrayElementAtIndex(removeTransitionIndex);
            }
        }

        private void DrawTransitionConditionsInspector(SerializedProperty transitionProperty)
        {
            SerializedProperty conditionsProperty = FindRelativeProperty(transitionProperty, "_conditions");
            SerializedProperty matchModeProperty = FindRelativeProperty(transitionProperty, "_conditionMatchMode");
            if (conditionsProperty == null)
                return;

            GUILayout.Space(2f);
            EditorGUILayout.LabelField("Conditions", EditorStyles.miniBoldLabel);
            if (conditionsProperty.arraySize > 1 && matchModeProperty != null)
                EditorGUILayout.PropertyField(matchModeProperty, new GUIContent("Match"));

            if (conditionsProperty.arraySize == 0)
                EditorGUILayout.HelpBox("No conditions means this transition executes immediately when the state end is reached.", MessageType.Info);

            int removeConditionIndex = -1;
            for (int conditionIndex = 0; conditionIndex < conditionsProperty.arraySize; conditionIndex++)
            {
                SerializedProperty conditionProperty = conditionsProperty.GetArrayElementAtIndex(conditionIndex);
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        EditorGUILayout.LabelField($"Condition {conditionIndex + 1}", EditorStyles.miniBoldLabel);
                        if (GUILayout.Button("Remove", GUILayout.Width(72f)))
                            removeConditionIndex = conditionIndex;
                    }

                    DrawConditionInspector(conditionProperty);
                }
            }

            if (removeConditionIndex >= 0)
                conditionsProperty.DeleteArrayElementAtIndex(removeConditionIndex);

            if (GUILayout.Button("Add Condition"))
                AddCondition(conditionsProperty);
        }

        private void DrawConditionInspector(SerializedProperty conditionProperty)
        {
            if (conditionProperty == null)
                return;

            SerializedProperty conditionTypeProperty = FindRelativeProperty(conditionProperty, "_conditionType");
            SerializedProperty bindingKeyProperty = FindRelativeProperty(conditionProperty, "_bindingKey");
            SerializedProperty expectedBoolValueProperty = FindRelativeProperty(conditionProperty, "_expectedBoolValue");
            SerializedProperty invertProperty = FindRelativeProperty(conditionProperty, "_invert");
            if (conditionTypeProperty == null)
                return;

            EditorGUILayout.PropertyField(conditionTypeProperty, new GUIContent("Type"));
            EditorGUILayout.PropertyField(bindingKeyProperty, new GUIContent("Binding Key"));
            if ((SequenceStateConditionType)conditionTypeProperty.enumValueIndex == SequenceStateConditionType.BoolBindingEquals)
                EditorGUILayout.PropertyField(expectedBoolValueProperty, new GUIContent("Expected Value"));
            EditorGUILayout.PropertyField(invertProperty, new GUIContent("Invert"));
        }

        private void DrawTargetStatePopup(SerializedProperty trackProperty, SerializedProperty transitionProperty)
        {
            if (trackProperty == null || transitionProperty == null)
                return;

            SerializedProperty targetStateGuidProperty = FindRelativeProperty(transitionProperty, "_targetStateGuid");
            SerializedProperty targetStateIdProperty = FindRelativeProperty(transitionProperty, "_targetStateId");
            SerializedProperty targetStateRuntimeKeyProperty = FindRelativeProperty(transitionProperty, "_targetStateRuntimeKey");
            SerializedProperty actionProperty = FindRelativeProperty(transitionProperty, "_action");
            SerializedProperty jumpModeProperty = FindRelativeProperty(transitionProperty, "_jumpMode");
            if (targetStateGuidProperty == null || targetStateIdProperty == null || targetStateRuntimeKeyProperty == null)
                return;

            List<StateOption> stateOptions = CollectStateOptions(trackProperty);
            List<GUIContent> popupOptions = new List<GUIContent>(stateOptions.Count + 2)
            {
                new GUIContent("<None>")
            };
            List<StateOption> popupStates = new List<StateOption>(stateOptions.Count + 2)
            {
                new StateOption(0, string.Empty, string.Empty)
            };

            int selectedIndex = 0;
            int currentTargetRuntimeKey = targetStateRuntimeKeyProperty.intValue;
            string currentTargetGuid = targetStateGuidProperty.stringValue;
            string currentTargetStateId = targetStateIdProperty.stringValue;
            bool hasResolvedSelection = false;

            for (int stateIndex = 0; stateIndex < stateOptions.Count; stateIndex++)
            {
                StateOption stateOption = stateOptions[stateIndex];
                popupOptions.Add(new GUIContent(stateOption._stateName));
                popupStates.Add(stateOption);
                if (currentTargetRuntimeKey > 0 && currentTargetRuntimeKey == stateOption._stateRuntimeKey)
                {
                    selectedIndex = popupOptions.Count - 1;
                    hasResolvedSelection = true;
                }
                else if (string.IsNullOrWhiteSpace(currentTargetGuid) == false && string.Equals(currentTargetGuid, stateOption._stateGuid, StringComparison.Ordinal))
                {
                    selectedIndex = popupOptions.Count - 1;
                    hasResolvedSelection = true;
                }
            }

            if (hasResolvedSelection == false && (currentTargetRuntimeKey > 0 || string.IsNullOrWhiteSpace(currentTargetGuid) == false))
            {
                string missingLabel = string.IsNullOrWhiteSpace(currentTargetStateId)
                    ? currentTargetRuntimeKey > 0 ? $"<Missing State: {currentTargetRuntimeKey}>" : $"<Missing State: {currentTargetGuid}>"
                    : $"<Missing State: {currentTargetStateId}>";
                popupOptions.Add(new GUIContent(missingLabel));
                popupStates.Add(new StateOption(currentTargetRuntimeKey, currentTargetGuid, currentTargetStateId));
                selectedIndex = popupOptions.Count - 1;
            }

            int nextSelectedIndex = EditorGUILayout.Popup(new GUIContent("Execute State"), selectedIndex, popupOptions.ToArray());
            if (nextSelectedIndex != selectedIndex)
            {
                StateOption selectedState = popupStates[nextSelectedIndex];
                targetStateRuntimeKeyProperty.intValue = selectedState._stateRuntimeKey;
                targetStateGuidProperty.stringValue = selectedState._stateGuid;
                targetStateIdProperty.stringValue = selectedState._stateName;
            }

            if (actionProperty != null)
                actionProperty.enumValueIndex = (int)SequenceStateTransitionAction.JumpToState;
            if (jumpModeProperty != null)
                jumpModeProperty.enumValueIndex = (int)SequenceStateJumpMode.Direct;
        }

        private static void AddTransition(SerializedProperty transitionsProperty)
        {
            int transitionIndex = transitionsProperty.arraySize;
            transitionsProperty.InsertArrayElementAtIndex(transitionIndex);
            SerializedProperty transitionProperty = transitionsProperty.GetArrayElementAtIndex(transitionIndex);
            if (transitionProperty == null)
                return;

            SerializedProperty labelProperty = FindRelativeProperty(transitionProperty, "_label");
            SerializedProperty actionProperty = FindRelativeProperty(transitionProperty, "_action");
            SerializedProperty targetStateRuntimeKeyProperty = FindRelativeProperty(transitionProperty, "_targetStateRuntimeKey");
            SerializedProperty targetStateGuidProperty = FindRelativeProperty(transitionProperty, "_targetStateGuid");
            SerializedProperty targetStateIdProperty = FindRelativeProperty(transitionProperty, "_targetStateId");
            SerializedProperty jumpModeProperty = FindRelativeProperty(transitionProperty, "_jumpMode");
            SerializedProperty conditionMatchModeProperty = FindRelativeProperty(transitionProperty, "_conditionMatchMode");
            SerializedProperty conditionsProperty = FindRelativeProperty(transitionProperty, "_conditions");

            if (labelProperty != null)
                labelProperty.stringValue = string.Empty;
            if (actionProperty != null)
                actionProperty.enumValueIndex = (int)SequenceStateTransitionAction.JumpToState;
            if (targetStateRuntimeKeyProperty != null)
                targetStateRuntimeKeyProperty.intValue = 0;
            if (targetStateGuidProperty != null)
                targetStateGuidProperty.stringValue = string.Empty;
            if (targetStateIdProperty != null)
                targetStateIdProperty.stringValue = string.Empty;
            if (jumpModeProperty != null)
                jumpModeProperty.enumValueIndex = (int)SequenceStateJumpMode.Direct;
            if (conditionMatchModeProperty != null)
                conditionMatchModeProperty.enumValueIndex = (int)SequenceStateConditionMatchMode.All;
            if (conditionsProperty != null)
                conditionsProperty.arraySize = 0;
        }

        private static void AddCondition(SerializedProperty conditionsProperty)
        {
            int conditionIndex = conditionsProperty.arraySize;
            conditionsProperty.InsertArrayElementAtIndex(conditionIndex);
            SerializedProperty conditionProperty = conditionsProperty.GetArrayElementAtIndex(conditionIndex);
            if (conditionProperty == null)
                return;

            SerializedProperty conditionTypeProperty = FindRelativeProperty(conditionProperty, "_conditionType");
            SerializedProperty bindingKeyProperty = FindRelativeProperty(conditionProperty, "_bindingKey");
            SerializedProperty expectedBoolValueProperty = FindRelativeProperty(conditionProperty, "_expectedBoolValue");
            SerializedProperty invertProperty = FindRelativeProperty(conditionProperty, "_invert");

            if (conditionTypeProperty != null)
                conditionTypeProperty.enumValueIndex = (int)SequenceStateConditionType.BindingExists;
            if (bindingKeyProperty != null)
                bindingKeyProperty.stringValue = string.Empty;
            if (expectedBoolValueProperty != null)
                expectedBoolValueProperty.boolValue = true;
            if (invertProperty != null)
                invertProperty.boolValue = false;
        }

        private static SerializedProperty FindTrackProperty(SerializedProperty clipProperty)
        {
            if (clipProperty == null)
                return null;

            string propertyPath = clipProperty.propertyPath;
            int clipsPathIndex = propertyPath.IndexOf(kClipsPropertyPathSegment, StringComparison.Ordinal);
            if (clipsPathIndex <= 0)
                return null;

            string trackPropertyPath = propertyPath.Substring(0, clipsPathIndex);
            return clipProperty.serializedObject.FindProperty(trackPropertyPath);
        }

        private static void EnsureStableStateIds(SerializedProperty trackProperty)
        {
            SerializedProperty clipsProperty = FindRelativeProperty(trackProperty, "_clips");
            if (clipsProperty == null)
                return;

            HashSet<string> usedStateGuids = new HashSet<string>(StringComparer.Ordinal);
            HashSet<int> usedStateRuntimeKeys = new HashSet<int>();
            Dictionary<string, StateOption> stateOptionsByGuid = new Dictionary<string, StateOption>(StringComparer.Ordinal);
            Dictionary<int, StateOption> stateOptionsByRuntimeKey = new Dictionary<int, StateOption>();
            Dictionary<string, StateOption> uniqueStateOptionsByName = new Dictionary<string, StateOption>(StringComparer.Ordinal);
            HashSet<string> duplicateStateNames = new HashSet<string>(StringComparer.Ordinal);
            int nextStateRuntimeKey = 1;

            for (int clipIndex = 0; clipIndex < clipsProperty.arraySize; clipIndex++)
            {
                SerializedProperty clipProperty = clipsProperty.GetArrayElementAtIndex(clipIndex);
                if (clipProperty == null)
                    continue;

                SerializedProperty stateRuntimeKeyProperty = FindRelativeProperty(clipProperty, "_stateRuntimeKey");
                SerializedProperty stateGuidProperty = FindRelativeProperty(clipProperty, "_stateGuid");
                if (stateRuntimeKeyProperty == null || stateGuidProperty == null)
                    continue;

                int stateRuntimeKey = stateRuntimeKeyProperty.intValue;
                if (stateRuntimeKey <= 0 || usedStateRuntimeKeys.Contains(stateRuntimeKey))
                {
                    while (usedStateRuntimeKeys.Contains(nextStateRuntimeKey))
                        nextStateRuntimeKey++;

                    stateRuntimeKey = nextStateRuntimeKey;
                    stateRuntimeKeyProperty.intValue = stateRuntimeKey;
                    nextStateRuntimeKey++;
                }

                usedStateRuntimeKeys.Add(stateRuntimeKey);

                string stateGuid = stateGuidProperty.stringValue;
                if (string.IsNullOrWhiteSpace(stateGuid) || usedStateGuids.Contains(stateGuid))
                {
                    stateGuid = Guid.NewGuid().ToString("N");
                    stateGuidProperty.stringValue = stateGuid;
                }

                usedStateGuids.Add(stateGuid);
                string stateName = GetStateDisplayName(clipProperty, clipIndex);
                StateOption stateOption = new StateOption(stateRuntimeKey, stateGuid, stateName);
                stateOptionsByGuid[stateGuid] = stateOption;
                stateOptionsByRuntimeKey[stateRuntimeKey] = stateOption;

                if (uniqueStateOptionsByName.ContainsKey(stateName))
                {
                    duplicateStateNames.Add(stateName);
                    uniqueStateOptionsByName.Remove(stateName);
                }
                else if (duplicateStateNames.Contains(stateName) == false)
                {
                    uniqueStateOptionsByName.Add(stateName, stateOption);
                }
            }

            for (int clipIndex = 0; clipIndex < clipsProperty.arraySize; clipIndex++)
            {
                SerializedProperty clipProperty = clipsProperty.GetArrayElementAtIndex(clipIndex);
                SerializedProperty transitionsProperty = FindRelativeProperty(clipProperty, "_transitions");
                if (transitionsProperty == null)
                    continue;

                for (int transitionIndex = 0; transitionIndex < transitionsProperty.arraySize; transitionIndex++)
                {
                    SerializedProperty transitionProperty = transitionsProperty.GetArrayElementAtIndex(transitionIndex);
                    SerializedProperty targetStateRuntimeKeyProperty = FindRelativeProperty(transitionProperty, "_targetStateRuntimeKey");
                    SerializedProperty targetStateGuidProperty = FindRelativeProperty(transitionProperty, "_targetStateGuid");
                    SerializedProperty targetStateIdProperty = FindRelativeProperty(transitionProperty, "_targetStateId");
                    if (targetStateRuntimeKeyProperty == null || targetStateGuidProperty == null || targetStateIdProperty == null)
                        continue;

                    int targetStateRuntimeKey = targetStateRuntimeKeyProperty.intValue;
                    string targetStateGuid = targetStateGuidProperty.stringValue;
                    string targetStateId = targetStateIdProperty.stringValue;
                    if (targetStateRuntimeKey > 0 && stateOptionsByRuntimeKey.TryGetValue(targetStateRuntimeKey, out StateOption runtimeResolvedStateOption))
                    {
                        targetStateGuidProperty.stringValue = runtimeResolvedStateOption._stateGuid;
                        targetStateIdProperty.stringValue = runtimeResolvedStateOption._stateName;
                        continue;
                    }

                    if (string.IsNullOrWhiteSpace(targetStateGuid) == false)
                    {
                        if (stateOptionsByGuid.TryGetValue(targetStateGuid, out StateOption resolvedStateOption))
                        {
                            targetStateRuntimeKeyProperty.intValue = resolvedStateOption._stateRuntimeKey;
                            targetStateIdProperty.stringValue = resolvedStateOption._stateName;
                        }

                        continue;
                    }

                    if (string.IsNullOrWhiteSpace(targetStateId))
                        continue;
                    if (uniqueStateOptionsByName.TryGetValue(targetStateId, out StateOption migratedStateOption) == false)
                        continue;

                    targetStateRuntimeKeyProperty.intValue = migratedStateOption._stateRuntimeKey;
                    targetStateGuidProperty.stringValue = migratedStateOption._stateGuid;
                    targetStateIdProperty.stringValue = migratedStateOption._stateName;
                }
            }
        }

        private static List<StateOption> CollectStateOptions(SerializedProperty trackProperty)
        {
            List<StateOption> stateOptions = new List<StateOption>();
            SerializedProperty clipsProperty = FindRelativeProperty(trackProperty, "_clips");
            if (clipsProperty == null)
                return stateOptions;

            for (int clipIndex = 0; clipIndex < clipsProperty.arraySize; clipIndex++)
            {
                SerializedProperty clipProperty = clipsProperty.GetArrayElementAtIndex(clipIndex);
                if (clipProperty == null)
                    continue;

                SerializedProperty stateRuntimeKeyProperty = FindRelativeProperty(clipProperty, "_stateRuntimeKey");
                SerializedProperty stateGuidProperty = FindRelativeProperty(clipProperty, "_stateGuid");
                if (stateRuntimeKeyProperty == null || stateGuidProperty == null)
                    continue;

                stateOptions.Add(new StateOption(stateRuntimeKeyProperty.intValue, stateGuidProperty.stringValue, GetStateDisplayName(clipProperty, clipIndex)));
            }

            return stateOptions;
        }

        private static bool TryBuildClipAlertMessage(SerializedProperty trackProperty, SerializedProperty clipProperty, out string alertMessage)
        {
            alertMessage = string.Empty;

            Dictionary<int, string> stateNamesByRuntimeKey = BuildStateNameMap(trackProperty);
            HashSet<string> stateGuids = BuildStateGuidSet(trackProperty);
            HashSet<string> duplicateStateNames = BuildDuplicateStateNameSet(trackProperty);
            SerializedProperty transitionsProperty = FindRelativeProperty(clipProperty, "_transitions");
            if (transitionsProperty == null)
                return false;

            List<string> messages = new List<string>();
            for (int transitionIndex = 0; transitionIndex < transitionsProperty.arraySize; transitionIndex++)
            {
                SerializedProperty transitionProperty = transitionsProperty.GetArrayElementAtIndex(transitionIndex);
                SerializedProperty targetStateRuntimeKeyProperty = FindRelativeProperty(transitionProperty, "_targetStateRuntimeKey");
                SerializedProperty targetStateGuidProperty = FindRelativeProperty(transitionProperty, "_targetStateGuid");
                SerializedProperty targetStateIdProperty = FindRelativeProperty(transitionProperty, "_targetStateId");
                if (targetStateRuntimeKeyProperty == null || targetStateGuidProperty == null || targetStateIdProperty == null)
                    continue;

                int targetStateRuntimeKey = targetStateRuntimeKeyProperty.intValue;
                string targetStateGuid = targetStateGuidProperty.stringValue;
                string targetStateId = targetStateIdProperty.stringValue;
                if (targetStateRuntimeKey > 0)
                {
                    if (stateNamesByRuntimeKey.ContainsKey(targetStateRuntimeKey) == false)
                    {
                        string targetLabel = string.IsNullOrWhiteSpace(targetStateId) ? targetStateRuntimeKey.ToString() : targetStateId;
                        messages.Add($"Transition {transitionIndex + 1} targets missing state '{targetLabel}'.");
                    }

                    continue;
                }

                if (string.IsNullOrWhiteSpace(targetStateGuid))
                {
                    if (string.IsNullOrWhiteSpace(targetStateId))
                    {
                        messages.Add($"Transition {transitionIndex + 1} does not have an execute state.");
                    }
                    else if (duplicateStateNames.Contains(targetStateId))
                    {
                        messages.Add($"Transition {transitionIndex + 1} still uses the legacy state name '{targetStateId}', but that name is duplicated. Re-select the execute state.");
                    }
                    else
                    {
                        messages.Add($"Transition {transitionIndex + 1} targets missing state '{targetStateId}'. Re-select the execute state.");
                    }

                    continue;
                }

                if (stateGuids.Contains(targetStateGuid) == false)
                {
                    string targetLabel = string.IsNullOrWhiteSpace(targetStateId) ? targetStateGuid : targetStateId;
                    messages.Add($"Transition {transitionIndex + 1} targets missing state '{targetLabel}'.");
                }
            }

            if (messages.Count == 0)
                return false;

            alertMessage = string.Join("\n", messages);
            return true;
        }

        private static Dictionary<int, string> BuildStateNameMap(SerializedProperty trackProperty)
        {
            Dictionary<int, string> stateNamesByRuntimeKey = new Dictionary<int, string>();
            SerializedProperty clipsProperty = FindRelativeProperty(trackProperty, "_clips");
            if (clipsProperty == null)
                return stateNamesByRuntimeKey;

            for (int clipIndex = 0; clipIndex < clipsProperty.arraySize; clipIndex++)
            {
                SerializedProperty clipProperty = clipsProperty.GetArrayElementAtIndex(clipIndex);
                SerializedProperty stateRuntimeKeyProperty = FindRelativeProperty(clipProperty, "_stateRuntimeKey");
                SerializedProperty stateGuidProperty = FindRelativeProperty(clipProperty, "_stateGuid");
                if (stateRuntimeKeyProperty == null || stateGuidProperty == null)
                    continue;

                int stateRuntimeKey = stateRuntimeKeyProperty.intValue;
                if (stateRuntimeKey <= 0)
                    continue;

                stateNamesByRuntimeKey[stateRuntimeKey] = GetStateDisplayName(clipProperty, clipIndex);
            }

            return stateNamesByRuntimeKey;
        }

        private static HashSet<string> BuildDuplicateStateNameSet(SerializedProperty trackProperty)
        {
            HashSet<string> duplicateStateNames = new HashSet<string>(StringComparer.Ordinal);
            HashSet<string> uniqueStateNames = new HashSet<string>(StringComparer.Ordinal);
            SerializedProperty clipsProperty = FindRelativeProperty(trackProperty, "_clips");
            if (clipsProperty == null)
                return duplicateStateNames;

            for (int clipIndex = 0; clipIndex < clipsProperty.arraySize; clipIndex++)
            {
                SerializedProperty clipProperty = clipsProperty.GetArrayElementAtIndex(clipIndex);
                string stateName = GetStateDisplayName(clipProperty, clipIndex);
                if (uniqueStateNames.Add(stateName) == false)
                    duplicateStateNames.Add(stateName);
            }

            return duplicateStateNames;
        }

        private static HashSet<string> BuildStateGuidSet(SerializedProperty trackProperty)
        {
            HashSet<string> stateGuids = new HashSet<string>(StringComparer.Ordinal);
            SerializedProperty clipsProperty = FindRelativeProperty(trackProperty, "_clips");
            if (clipsProperty == null)
                return stateGuids;

            for (int clipIndex = 0; clipIndex < clipsProperty.arraySize; clipIndex++)
            {
                SerializedProperty clipProperty = clipsProperty.GetArrayElementAtIndex(clipIndex);
                SerializedProperty stateGuidProperty = FindRelativeProperty(clipProperty, "_stateGuid");
                if (stateGuidProperty == null)
                    continue;

                string stateGuid = stateGuidProperty.stringValue;
                if (string.IsNullOrWhiteSpace(stateGuid))
                    continue;

                stateGuids.Add(stateGuid);
            }

            return stateGuids;
        }

        private static string GetStateDisplayName(SerializedProperty clipProperty, int clipIndex)
        {
            string stateName = GetStringPropertyValue(clipProperty, "_stateId");
            return string.IsNullOrWhiteSpace(stateName) ? $"State {clipIndex + 1}" : stateName;
        }
    }
}