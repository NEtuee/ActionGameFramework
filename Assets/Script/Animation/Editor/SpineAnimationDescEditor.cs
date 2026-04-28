using System.Collections.Generic;
using Spine;
using Spine.Unity;
using UnityEditor;
using UnityEngine;

namespace GameFramework
{
    internal static class SpineAnimationDescEditorSelection
    {
        private static readonly Dictionary<int, string> sSelectedBoneNames = new Dictionary<int, string>();
        private static readonly Dictionary<int, int> sSelectedSocketIndices = new Dictionary<int, int>();

        public static string GetSelectedBoneName(int targetInstanceId)
        {
            sSelectedBoneNames.TryGetValue(targetInstanceId, out string boneName);
            return boneName ?? string.Empty;
        }

        public static void SetSelectedBoneName(int targetInstanceId, string boneName)
        {
            if (targetInstanceId == 0)
                return;

            if (string.IsNullOrEmpty(boneName))
                sSelectedBoneNames.Remove(targetInstanceId);
            else
                sSelectedBoneNames[targetInstanceId] = boneName;
        }

        public static int GetSelectedSocketIndex(int targetInstanceId)
        {
            sSelectedSocketIndices.TryGetValue(targetInstanceId, out int socketIndex);
            return socketIndex;
        }

        public static void SetSelectedSocketIndex(int targetInstanceId, int socketIndex)
        {
            if (targetInstanceId == 0)
                return;

            if (socketIndex < 0)
                sSelectedSocketIndices.Remove(targetInstanceId);
            else
                sSelectedSocketIndices[targetInstanceId] = socketIndex;
        }

        public static void Clear(int targetInstanceId)
        {
            if (targetInstanceId == 0)
                return;

            sSelectedBoneNames.Remove(targetInstanceId);
            sSelectedSocketIndices.Remove(targetInstanceId);
        }
    }

    [CustomEditor(typeof(SpineAnimationDesc))]
    public class SpineAnimationDescEditor : Editor
    {
        private SerializedProperty _defaultFlipProperty;
        private SerializedProperty _socketsProperty;

        private GUIStyle _selectedBoneStyle;
        private GUIStyle _normalBoneStyle;

        private SpineAnimationDesc _animationDesc;

        private int TargetInstanceId => _animationDesc != null ? _animationDesc.GetInstanceID() : 0;

        private string SelectedBoneName
        {
            get => SpineAnimationDescEditorSelection.GetSelectedBoneName(TargetInstanceId);
            set => SpineAnimationDescEditorSelection.SetSelectedBoneName(TargetInstanceId, value);
        }

        private int SelectedSocketIndex
        {
            get => SpineAnimationDescEditorSelection.GetSelectedSocketIndex(TargetInstanceId);
            set => SpineAnimationDescEditorSelection.SetSelectedSocketIndex(TargetInstanceId, value);
        }

        private void OnEnable()
        {
            _animationDesc = target as SpineAnimationDesc;
            _defaultFlipProperty = serializedObject.FindProperty("_defaultFlip");
            _socketsProperty = serializedObject.FindProperty("_sockets");
            CreateStyles();
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            EditorGUILayout.PropertyField(_defaultFlipProperty);

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Open Bone Editor Window"))
                    SpineAnimationDescEditorWindow.Open(_animationDesc);

                if (GUILayout.Button("Clear Editor Selection"))
                {
                    SpineAnimationDescEditorSelection.Clear(TargetInstanceId);
                    SceneView.RepaintAll();
                }
            }

            // SkeletonData skeletonData = _animationDesc != null ? _animationDesc.GetSkeletonData() : null;
            // DrawSkeletonSummary(skeletonData);
            // DrawSocketToolbar(skeletonData);
            // DrawSocketsSection(skeletonData);
            // DrawBoneTreeSection(skeletonData);

            if (serializedObject.ApplyModifiedProperties())
            {
                EditorUtility.SetDirty(_animationDesc);
                SceneView.RepaintAll();
            }
        }

        private void OnSceneGUI()
        {
            if (_animationDesc == null)
                return;

            SkeletonAnimation skeletonAnimation = _animationDesc.FindSkeletonAnimation();
            if (skeletonAnimation == null)
                return;

            skeletonAnimation.Initialize(false);
            Skeleton skeleton = skeletonAnimation.Skeleton;
            if (skeleton == null)
                return;

            DrawSceneBoneSelection(skeletonAnimation, skeleton);
            DrawSceneSockets(skeletonAnimation, skeleton);
            EditSelectedSocketHandle(skeletonAnimation, skeleton);
        }

        private void DrawSkeletonSummary(SkeletonData skeletonData)
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Spine Socket Settings", EditorStyles.boldLabel);

            if (skeletonData == null)
            {
                EditorGUILayout.HelpBox("SkeletonAnimation 또는 SkeletonDataAsset을 찾지 못했습니다.", MessageType.Warning);
                return;
            }

            EditorGUILayout.LabelField("Skeleton", skeletonData.Name);
            EditorGUILayout.LabelField("Bone Count", skeletonData.Bones.Count.ToString());
        }

        private void DrawSocketToolbar(SkeletonData skeletonData)
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Socket Tools", EditorStyles.boldLabel);

            using (new EditorGUILayout.HorizontalScope())
            {
                GUI.enabled = skeletonData != null && string.IsNullOrEmpty(SelectedBoneName) == false;
                if (GUILayout.Button("Add Socket To Selected Bone"))
                    AddSocket(SelectedBoneName);

                GUI.enabled = _socketsProperty.arraySize > 0;
                if (GUILayout.Button("Clear Selection"))
                {
                    SelectedBoneName = string.Empty;
                    SelectedSocketIndex = -1;
                    SceneView.RepaintAll();
                }

                GUI.enabled = true;
            }

            if (string.IsNullOrEmpty(SelectedBoneName) == false)
                EditorGUILayout.HelpBox($"Selected Bone: {SelectedBoneName}", MessageType.Info);
        }

        private void DrawSocketsSection(SkeletonData skeletonData)
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Sockets", EditorStyles.boldLabel);

            if (_socketsProperty.arraySize == 0)
            {
                EditorGUILayout.HelpBox("등록된 skeleton socket이 없습니다.", MessageType.None);
                return;
            }

            string[] boneNames = BuildBoneNames(skeletonData);
            for (int i = 0; i < _socketsProperty.arraySize; i++)
            {
                SerializedProperty socketProperty = _socketsProperty.GetArrayElementAtIndex(i);
                SerializedProperty nameProperty = socketProperty.FindPropertyRelative("_name");
                SerializedProperty boneNameProperty = socketProperty.FindPropertyRelative("_boneName");
                SerializedProperty positionOffsetProperty = socketProperty.FindPropertyRelative("_positionOffset");
                SerializedProperty followBoneRotationProperty = socketProperty.FindPropertyRelative("_followBoneRotation");
                SerializedProperty rotationOffsetProperty = socketProperty.FindPropertyRelative("_rotationOffset");

                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        if (GUILayout.Toggle(SelectedSocketIndex == i, "", GUILayout.Width(18f)))
                            SelectedSocketIndex = i;

                        EditorGUILayout.PropertyField(nameProperty, GUIContent.none);

                        if (GUILayout.Button("X", GUILayout.Width(24f)))
                        {
                            RemoveSocketAt(i);
                            return;
                        }
                    }

                    int selectedBoneIndex = FindBoneNameIndex(boneNames, boneNameProperty.stringValue);
                    int nextBoneIndex = selectedBoneIndex;
                    if (boneNames.Length > 0)
                        nextBoneIndex = EditorGUILayout.Popup("Bone", Mathf.Max(0, selectedBoneIndex), boneNames);
                    else
                        EditorGUILayout.LabelField("Bone", "No bones available");

                    if (boneNames.Length > 0 && nextBoneIndex >= 0 && nextBoneIndex < boneNames.Length)
                    {
                        boneNameProperty.stringValue = boneNames[nextBoneIndex];
                        if (SelectedSocketIndex == i)
                            SelectedBoneName = boneNameProperty.stringValue;
                    }

                    EditorGUILayout.PropertyField(positionOffsetProperty, new GUIContent("Position Offset"));
                    EditorGUILayout.PropertyField(followBoneRotationProperty, new GUIContent("Follow Bone Rotation"));
                    EditorGUILayout.PropertyField(rotationOffsetProperty, new GUIContent("Rotation Offset"));

                    if (string.IsNullOrEmpty(boneNameProperty.stringValue) || BoneExists(skeletonData, boneNameProperty.stringValue) == false)
                        EditorGUILayout.HelpBox("현재 bone 이름이 skeleton에 존재하지 않습니다.", MessageType.Warning);
                }
            }
        }

        private void DrawBoneTreeSection(SkeletonData skeletonData)
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Bone Structure", EditorStyles.boldLabel);

            if (skeletonData == null)
                return;

            ExposedList<BoneData> bones = skeletonData.Bones;
            for (int i = 0; i < bones.Count; i++)
            {
                BoneData boneData = bones.Items[i];
                if (boneData == null || boneData.Parent != null)
                    continue;

                DrawBoneTreeNode(boneData, bones, 0);
            }
        }

        private void DrawBoneTreeNode(BoneData boneData, ExposedList<BoneData> bones, int depth)
        {
            Rect rowRect = EditorGUILayout.GetControlRect(false);
            float indent = depth * 16f;
            Rect boneButtonRect = new Rect(rowRect.x + indent, rowRect.y, rowRect.width - indent - 84f, rowRect.height);
            Rect addButtonRect = new Rect(rowRect.xMax - 80f, rowRect.y, 80f, rowRect.height);

            bool isSelected = SelectedBoneName == boneData.Name;
            if (GUI.Button(boneButtonRect, boneData.Name, isSelected ? _selectedBoneStyle : _normalBoneStyle))
            {
                SelectedBoneName = boneData.Name;
                SceneView.RepaintAll();
            }

            if (GUI.Button(addButtonRect, "Add Socket"))
                AddSocket(boneData.Name);

            for (int i = 0; i < bones.Count; i++)
            {
                BoneData childBone = bones.Items[i];
                if (childBone == null || childBone.Parent != boneData)
                    continue;

                DrawBoneTreeNode(childBone, bones, depth + 1);
            }
        }

        private void DrawSceneBoneSelection(SkeletonAnimation skeletonAnimation, Skeleton skeleton)
        {
            if (string.IsNullOrEmpty(SelectedBoneName))
                return;

            Bone selectedBone = skeleton.FindBone(SelectedBoneName);
            if (selectedBone == null)
                return;

            Vector3 worldPosition = GetBoneWorldPosition(skeletonAnimation, selectedBone);
            Handles.color = new Color(1f, 0.85f, 0.2f, 1f);
            float handleSize = HandleUtility.GetHandleSize(worldPosition) * 0.08f;
            Handles.DrawSolidDisc(worldPosition, Vector3.forward, handleSize);
            Handles.Label(worldPosition + Vector3.up * handleSize * 2f, $"Bone: {selectedBone.Data.Name}");
        }

        private void DrawSceneSockets(SkeletonAnimation skeletonAnimation, Skeleton skeleton)
        {
            IReadOnlyList<SpineSocketData> sockets = _animationDesc._Sockets;
            for (int i = 0; i < sockets.Count; i++)
            {
                SpineSocketData socketData = sockets[i];
                if (socketData == null || string.IsNullOrEmpty(socketData._boneName))
                    continue;

                Bone socketBone = skeleton.FindBone(socketData._boneName);
                if (socketBone == null)
                    continue;

                GetSocketWorldPose(skeletonAnimation, socketBone, socketData, out Vector3 worldPosition, out Quaternion worldRotation);
                float handleSize = HandleUtility.GetHandleSize(worldPosition) * 0.06f;
                bool isSelected = SelectedSocketIndex == i;

                Handles.color = isSelected ? new Color(0.2f, 1f, 0.85f, 1f) : new Color(0.35f, 0.75f, 1f, 0.95f);
                Handles.DrawSolidDisc(worldPosition, Vector3.forward, handleSize);
                Handles.ArrowHandleCap(0, worldPosition, worldRotation, handleSize * 3f, EventType.Repaint);
                Handles.Label(worldPosition + Vector3.up * handleSize * 2f, socketData._name);
            }
        }

        private void EditSelectedSocketHandle(SkeletonAnimation skeletonAnimation, Skeleton skeleton)
        {
            if (SelectedSocketIndex < 0 || SelectedSocketIndex >= _animationDesc._Sockets.Count)
                return;

            SpineSocketData socketData = _animationDesc._Sockets[SelectedSocketIndex];
            if (socketData == null || string.IsNullOrEmpty(socketData._boneName))
                return;

            Bone socketBone = skeleton.FindBone(socketData._boneName);
            if (socketBone == null)
                return;

            GetSocketWorldPose(skeletonAnimation, socketBone, socketData, out Vector3 worldPosition, out Quaternion worldRotation);

            EditorGUI.BeginChangeCheck();
            Vector3 nextWorldPosition = Handles.PositionHandle(worldPosition, worldRotation);
            Quaternion nextWorldRotation = Handles.RotationHandle(worldRotation, nextWorldPosition);
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(_animationDesc, "Edit Spine Socket");
                ApplySocketHandlePose(skeletonAnimation, socketBone, socketData, nextWorldPosition, nextWorldRotation);
                EditorUtility.SetDirty(_animationDesc);
                serializedObject.Update();
            }
        }

        private void AddSocket(string boneName)
        {
            if (string.IsNullOrEmpty(boneName))
                return;

            serializedObject.Update();

            int nextIndex = _socketsProperty.arraySize;
            _socketsProperty.InsertArrayElementAtIndex(nextIndex);

            SerializedProperty socketProperty = _socketsProperty.GetArrayElementAtIndex(nextIndex);
            socketProperty.FindPropertyRelative("_name").stringValue = BuildUniqueSocketName(boneName);
            socketProperty.FindPropertyRelative("_boneName").stringValue = boneName;
            socketProperty.FindPropertyRelative("_positionOffset").vector2Value = Vector2.zero;
            socketProperty.FindPropertyRelative("_followBoneRotation").boolValue = true;
            socketProperty.FindPropertyRelative("_rotationOffset").floatValue = 0f;

            SelectedBoneName = boneName;
            SelectedSocketIndex = nextIndex;

            serializedObject.ApplyModifiedProperties();
            EditorUtility.SetDirty(_animationDesc);
            SceneView.RepaintAll();
        }

        private void RemoveSocketAt(int socketIndex)
        {
            if (socketIndex < 0 || socketIndex >= _socketsProperty.arraySize)
                return;

            serializedObject.Update();
            _socketsProperty.DeleteArrayElementAtIndex(socketIndex);
            serializedObject.ApplyModifiedProperties();

            if (SelectedSocketIndex == socketIndex)
                SelectedSocketIndex = -1;
            else if (SelectedSocketIndex > socketIndex)
                SelectedSocketIndex--;

            EditorUtility.SetDirty(_animationDesc);
            SceneView.RepaintAll();
        }

        private string BuildUniqueSocketName(string boneName)
        {
            string baseName = string.IsNullOrEmpty(boneName) ? "Socket" : $"{boneName}_Socket";
            string candidate = baseName;
            int suffix = 1;

            while (HasSocketName(candidate))
            {
                candidate = $"{baseName}_{suffix}";
                suffix++;
            }

            return candidate;
        }

        private bool HasSocketName(string socketName)
        {
            for (int i = 0; i < _socketsProperty.arraySize; i++)
            {
                SerializedProperty socketProperty = _socketsProperty.GetArrayElementAtIndex(i);
                if (socketProperty.FindPropertyRelative("_name").stringValue == socketName)
                    return true;
            }

            return false;
        }

        private static string[] BuildBoneNames(SkeletonData skeletonData)
        {
            if (skeletonData == null)
                return System.Array.Empty<string>();

            ExposedList<BoneData> bones = skeletonData.Bones;
            string[] boneNames = new string[bones.Count];
            for (int i = 0; i < bones.Count; i++)
                boneNames[i] = bones.Items[i] != null ? bones.Items[i].Name : string.Empty;

            return boneNames;
        }

        private static int FindBoneNameIndex(string[] boneNames, string boneName)
        {
            if (boneNames == null || boneNames.Length == 0)
                return -1;

            for (int i = 0; i < boneNames.Length; i++)
            {
                if (boneNames[i] == boneName)
                    return i;
            }

            return -1;
        }

        private static bool BoneExists(SkeletonData skeletonData, string boneName)
        {
            return skeletonData != null && string.IsNullOrEmpty(boneName) == false && skeletonData.FindBone(boneName) != null;
        }

        private static Vector3 GetBoneWorldPosition(SkeletonAnimation skeletonAnimation, Bone bone)
        {
            Vector3 skeletonLocalPosition = new Vector3(bone.WorldX, bone.WorldY, 0f);
            return skeletonAnimation.transform.TransformPoint(skeletonLocalPosition);
        }

        private static void GetSocketWorldPose(SkeletonAnimation skeletonAnimation, Bone bone, SpineSocketData socketData,
            out Vector3 worldPosition, out Quaternion worldRotation)
        {
            Vector3 skeletonLocalPosition = socketData.GetSkeletonPosition(bone);

            Quaternion skeletonLocalRotation = Quaternion.Euler(0f, 0f, socketData.GetSkeletonRotationZ(bone));
            worldPosition = skeletonAnimation.transform.TransformPoint(skeletonLocalPosition);
            worldRotation = skeletonAnimation.transform.rotation * skeletonLocalRotation;
        }

        private static void ApplySocketHandlePose(SkeletonAnimation skeletonAnimation, Bone bone, SpineSocketData socketData,
            Vector3 worldPosition, Quaternion worldRotation)
        {
            Vector3 skeletonLocalPosition = skeletonAnimation.transform.InverseTransformPoint(worldPosition);
            Quaternion skeletonLocalRotation = Quaternion.Inverse(skeletonAnimation.transform.rotation) * worldRotation;
            float socketRotationZ = NormalizeDeltaAngle(skeletonLocalRotation.eulerAngles.z);

            socketData.SetPositionOffsetFromSkeletonPosition(bone, skeletonLocalPosition);
            socketData.SetRotationOffsetFromSkeletonRotation(bone, socketRotationZ);
        }

        private static float NormalizeDeltaAngle(float angle)
        {
            return Mathf.DeltaAngle(0f, angle);
        }

        private void CreateStyles()
        {
            if (_selectedBoneStyle != null)
                return;

            _normalBoneStyle = new GUIStyle(EditorStyles.miniButtonLeft)
            {
                alignment = TextAnchor.MiddleLeft
            };

            _selectedBoneStyle = new GUIStyle(_normalBoneStyle);
            _selectedBoneStyle.normal.textColor = new Color(0.2f, 0.85f, 1f);
            _selectedBoneStyle.fontStyle = FontStyle.Bold;
        }
    }
}