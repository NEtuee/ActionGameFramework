using System.Collections.Generic;
using Spine;
using Spine.Unity;
using UnityEditor;
using UnityEngine;

namespace GameFramework
{
    public sealed class SpineAnimationDescEditorWindow : EditorWindow
    {
        private sealed class PoseCanvasContext
        {
            public Rect _canvasRect;
            public Rect _contentRect;
            public Vector2 _skeletonCenter;
            public float _scale;

            public Vector2 ToCanvas(Vector2 skeletonPosition)
            {
                return new Vector2(
                    _contentRect.center.x + ((skeletonPosition.x - _skeletonCenter.x) * _scale),
                    _contentRect.center.y - ((skeletonPosition.y - _skeletonCenter.y) * _scale));
            }
        }

        private sealed class PoseBoneDrawData
        {
            public Bone _bone;
            public Vector2 _startCanvas;
            public Vector2 _tipCanvas;
        }

        private sealed class PoseSocketDrawData
        {
            public int _socketIndex;
            public SpineSocketData _socketData;
            public Vector2 _canvasPosition;
        }

        private const float kLeftPanelWidth = 320f;
        private const float kCanvasPadding = 28f;
        private const float kPoseJointRadius = 5f;
        private const float kSocketRadius = 6f;
        private const float kBoneClickDistance = 10f;
        private const float kSocketClickDistance = 12f;
        private const float kWindowPadding = 8f;
        private const float kPanelSpacing = 8f;
        private const float kToolbarHeight = 22f;
        private const float kSummaryLineSpacing = 2f;

        private SpineAnimationDesc _animationDesc;
        private Vector2 _socketListScroll;

        private GUIStyle _selectedBoneButtonStyle;
        private GUIStyle _normalBoneButtonStyle;
        private GUIStyle _canvasBackgroundStyle;
        private GUIStyle _canvasOverlayLabelStyle;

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

        [MenuItem("Window/GameFramework/Spine Bone Editor")]
        private static void OpenFromMenu()
        {
            Open(ResolveSelectionTarget());
        }

        public static void Open(SpineAnimationDesc animationDesc)
        {
            SpineAnimationDescEditorWindow window = GetWindow<SpineAnimationDescEditorWindow>();
            window.titleContent = new GUIContent("Spine Bone Editor");
            window.minSize = new Vector2(900f, 520f);
            window.SetTarget(animationDesc);
            window.Show();
        }

        private void OnEnable()
        {
            CreateStyles();
            Selection.selectionChanged += HandleSelectionChanged;
        }

        private void OnDisable()
        {
            Selection.selectionChanged -= HandleSelectionChanged;
        }

        private void OnGUI()
        {
            CreateStyles();

            Rect toolbarRect = new Rect(
                kWindowPadding,
                kWindowPadding,
                Mathf.Max(1f, position.width - (kWindowPadding * 2f)),
                kToolbarHeight);
            DrawToolbar(toolbarRect);

            float contentTop = toolbarRect.yMax + 6f;

            if (_animationDesc == null)
            {
                Rect helpBoxRect = new Rect(
                    kWindowPadding,
                    contentTop,
                    Mathf.Max(1f, position.width - (kWindowPadding * 2f)),
                    40f);
                EditorGUI.HelpBox(helpBoxRect, "SpineAnimationDesc를 선택하거나 상단 Target 필드에 지정하세요.", MessageType.Info);
                return;
            }

            SkeletonData skeletonData = _animationDesc.GetSkeletonData();
            Rect summaryRect = new Rect(
                kWindowPadding,
                contentTop,
                Mathf.Max(1f, position.width - (kWindowPadding * 2f)),
                GetSummaryHeight(skeletonData));
            DrawSummary(summaryRect, skeletonData);
            contentTop = summaryRect.yMax + 6f;

            if (skeletonData == null)
            {
                Rect helpBoxRect = new Rect(
                    kWindowPadding,
                    contentTop,
                    Mathf.Max(1f, position.width - (kWindowPadding * 2f)),
                    40f);
                EditorGUI.HelpBox(helpBoxRect, "SkeletonData를 찾지 못했습니다.", MessageType.Warning);
                return;
            }

            Rect bodyRect = new Rect(
                kWindowPadding,
                contentTop,
                Mathf.Max(1f, position.width - (kWindowPadding * 2f)),
                Mathf.Max(1f, position.height - contentTop - kWindowPadding));

            float leftPanelWidth = Mathf.Min(kLeftPanelWidth, Mathf.Max(220f, bodyRect.width * 0.35f));
            if (bodyRect.width <= (leftPanelWidth + kPanelSpacing))
                leftPanelWidth = Mathf.Max(180f, bodyRect.width - kPanelSpacing - 1f);

            Rect leftRect = new Rect(bodyRect.x, bodyRect.y, leftPanelWidth, bodyRect.height);
            Rect rightRect = new Rect(
                leftRect.xMax + kPanelSpacing,
                bodyRect.y,
                Mathf.Max(1f, bodyRect.xMax - leftRect.xMax - kPanelSpacing),
                bodyRect.height);

            DrawSocketListPanel(leftRect, skeletonData);
            DrawPosePanel(rightRect);
        }

        private void DrawToolbar(Rect rect)
        {
            GUILayout.BeginArea(rect, EditorStyles.toolbar);
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUI.BeginChangeCheck();
                SpineAnimationDesc nextAnimationDesc = (SpineAnimationDesc)EditorGUILayout.ObjectField(
                    _animationDesc, typeof(SpineAnimationDesc), true, GUILayout.Width(320f));
                if (EditorGUI.EndChangeCheck())
                    SetTarget(nextAnimationDesc);

                if (GUILayout.Button("Use Selection", EditorStyles.toolbarButton, GUILayout.Width(100f)))
                    SetTarget(ResolveSelectionTarget());

                GUI.enabled = _animationDesc != null;
                if (GUILayout.Button("Ping", EditorStyles.toolbarButton, GUILayout.Width(60f)))
                    EditorGUIUtility.PingObject(_animationDesc);

                if (GUILayout.Button("Add Socket", EditorStyles.toolbarButton, GUILayout.Width(80f)))
                    AddSocketToSelectedBone();

                if (GUILayout.Button("Clear Bone", EditorStyles.toolbarButton, GUILayout.Width(80f)))
                {
                    SelectedBoneName = string.Empty;
                    SelectedSocketIndex = -1;
                    SceneView.RepaintAll();
                    Repaint();
                }

                GUI.enabled = true;
                GUILayout.FlexibleSpace();
            }
            GUILayout.EndArea();
        }

        private float GetSummaryHeight(SkeletonData skeletonData)
        {
            int lineCount = 2;
            if (skeletonData != null)
            {
                lineCount += 2;

                if (string.IsNullOrEmpty(SelectedBoneName) == false)
                {
                    BoneData selectedBone = skeletonData.FindBone(SelectedBoneName);
                    if (selectedBone != null)
                        lineCount += 2;
                }
            }

            return 16f + (lineCount * EditorGUIUtility.singleLineHeight) + ((lineCount - 1) * kSummaryLineSpacing);
        }

        private void DrawSummary(Rect rect, SkeletonData skeletonData)
        {
            GUI.BeginGroup(rect, EditorStyles.helpBox);

            Rect lineRect = new Rect(8f, 8f, Mathf.Max(1f, rect.width - 16f), EditorGUIUtility.singleLineHeight);
            EditorGUI.LabelField(lineRect, "Target", _animationDesc != null ? _animationDesc.name : "None");

            lineRect.y += EditorGUIUtility.singleLineHeight + kSummaryLineSpacing;
            EditorGUI.LabelField(lineRect, "Selected Bone", string.IsNullOrEmpty(SelectedBoneName) ? "None" : SelectedBoneName);

            if (skeletonData != null)
            {
                lineRect.y += EditorGUIUtility.singleLineHeight + kSummaryLineSpacing;
                EditorGUI.LabelField(lineRect, "Skeleton", skeletonData.Name);

                lineRect.y += EditorGUIUtility.singleLineHeight + kSummaryLineSpacing;
                EditorGUI.LabelField(lineRect, "Bone Count", skeletonData.Bones.Count.ToString());

                if (string.IsNullOrEmpty(SelectedBoneName) == false)
                {
                    BoneData selectedBone = skeletonData.FindBone(SelectedBoneName);
                    if (selectedBone != null)
                    {
                        lineRect.y += EditorGUIUtility.singleLineHeight + kSummaryLineSpacing;
                        EditorGUI.LabelField(lineRect, "Selected Parent", selectedBone.Parent != null ? selectedBone.Parent.Name : "Root");

                        lineRect.y += EditorGUIUtility.singleLineHeight + kSummaryLineSpacing;
                        EditorGUI.LabelField(lineRect, "Selected Length", selectedBone.Length.ToString("0.###"));
                    }
                }
            }

            GUI.EndGroup();
        }

        private void DrawSocketListPanel(Rect panelRect, SkeletonData skeletonData)
        {
            GUILayout.BeginArea(panelRect, EditorStyles.helpBox);
            EditorGUILayout.LabelField("Socket List", EditorStyles.boldLabel);
            EditorGUILayout.Space(4f);

            if (string.IsNullOrEmpty(SelectedBoneName))
            {
                EditorGUILayout.HelpBox("오른쪽 skeleton pose에서 bone을 선택하세요.", MessageType.Info);
                GUILayout.EndArea();
                return;
            }

            BoneData selectedBone = skeletonData != null ? skeletonData.FindBone(SelectedBoneName) : null;
            if (selectedBone == null)
            {
                EditorGUILayout.HelpBox("선택한 bone이 현재 skeleton에 없습니다.", MessageType.Warning);
                if (GUILayout.Button("Clear Bone Selection"))
                {
                    SelectedBoneName = string.Empty;
                    SelectedSocketIndex = -1;
                    SceneView.RepaintAll();
                    Repaint();
                }
                GUILayout.EndArea();
                return;
            }

            EditorGUILayout.LabelField("Selected Bone", SelectedBoneName);
            EditorGUILayout.LabelField("Parent", selectedBone.Parent != null ? selectedBone.Parent.Name : "Root");
            EditorGUILayout.LabelField("Length", selectedBone.Length.ToString("0.###"));
            EditorGUILayout.LabelField("Socket Count", CountSocketsForBone(SelectedBoneName).ToString());

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Add Socket"))
                    AddSocketToSelectedBone();

                GUI.enabled = IsSelectedSocketOnBone(SelectedBoneName);
                if (GUILayout.Button("Delete Selected"))
                {
                    SerializedObject deleteObject = new SerializedObject(_animationDesc);
                    RemoveSocketAt(deleteObject, SelectedSocketIndex);
                    GUI.enabled = true;
                    GUILayout.EndArea();
                    return;
                }

                GUI.enabled = true;
            }

            EditorGUILayout.Space(4f);

            SerializedObject serializedObject = new SerializedObject(_animationDesc);
            serializedObject.Update();
            SerializedProperty socketsProperty = serializedObject.FindProperty("_sockets");

            bool hasSocket = false;
            bool removedSocket = false;
            _socketListScroll = EditorGUILayout.BeginScrollView(_socketListScroll);
            for (int i = 0; i < socketsProperty.arraySize; i++)
            {
                SerializedProperty socketProperty = socketsProperty.GetArrayElementAtIndex(i);
                SerializedProperty boneNameProperty = socketProperty.FindPropertyRelative("_boneName");
                if (boneNameProperty.stringValue != SelectedBoneName)
                    continue;

                hasSocket = true;
                if (DrawSocketEntry(socketProperty, i))
                {
                    removedSocket = true;
                    break;
                }
            }

            if (hasSocket == false)
                EditorGUILayout.HelpBox("선택한 bone에 등록된 socket이 없습니다.", MessageType.None);

            EditorGUILayout.EndScrollView();

            if (removedSocket == false && serializedObject.ApplyModifiedProperties())
            {
                EditorUtility.SetDirty(_animationDesc);
                SceneView.RepaintAll();
                Repaint();
            }

            GUILayout.EndArea();
        }

        private bool DrawSocketEntry(SerializedProperty socketProperty, int socketIndex)
        {
            SerializedProperty nameProperty = socketProperty.FindPropertyRelative("_name");
            SerializedProperty positionOffsetProperty = socketProperty.FindPropertyRelative("_positionOffset");
            SerializedProperty followBoneRotationProperty = socketProperty.FindPropertyRelative("_followBoneRotation");
            SerializedProperty rotationOffsetProperty = socketProperty.FindPropertyRelative("_rotationOffset");

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    bool isSelected = SelectedSocketIndex == socketIndex;
                    if (GUILayout.Toggle(isSelected, GUIContent.none, GUILayout.Width(18f)) && isSelected == false)
                        SelectedSocketIndex = socketIndex;

                    string buttonLabel = string.IsNullOrEmpty(nameProperty.stringValue) ? "(Unnamed Socket)" : nameProperty.stringValue;
                    if (GUILayout.Button(buttonLabel, isSelected ? _selectedBoneButtonStyle : _normalBoneButtonStyle))
                        SelectedSocketIndex = socketIndex;

                    if (GUILayout.Button("X", GUILayout.Width(24f)))
                    {
                        RemoveSocketAt(socketProperty.serializedObject, socketIndex);
                        return true;
                    }
                }

                EditorGUILayout.PropertyField(nameProperty, new GUIContent("Socket Name"));
                EditorGUILayout.PropertyField(positionOffsetProperty, new GUIContent("Position Offset"));
                EditorGUILayout.PropertyField(followBoneRotationProperty, new GUIContent("Follow Bone Rotation"));
                EditorGUILayout.PropertyField(rotationOffsetProperty, new GUIContent("Rotation Offset"));
            }

            return false;
        }

        private void DrawPosePanel(Rect panelRect)
        {
            GUI.BeginGroup(panelRect, EditorStyles.helpBox);

            Rect innerRect = new Rect(8f, 8f, Mathf.Max(1f, panelRect.width - 16f), Mathf.Max(1f, panelRect.height - 16f));
            Rect titleRect = new Rect(innerRect.x, innerRect.y, innerRect.width, EditorGUIUtility.singleLineHeight);
            EditorGUI.LabelField(titleRect, "Skeleton Pose", EditorStyles.boldLabel);

            const string kPoseDescription = "실제 bone 배치를 그대로 표시합니다. 선분이나 관절을 클릭해서 bone을 선택할 수 있습니다.";
            float descriptionHeight = EditorStyles.wordWrappedMiniLabel.CalcHeight(new GUIContent(kPoseDescription), innerRect.width);
            Rect descriptionRect = new Rect(innerRect.x, titleRect.yMax + 4f, innerRect.width, descriptionHeight);
            EditorGUI.LabelField(descriptionRect, kPoseDescription, EditorStyles.wordWrappedMiniLabel);

            Rect canvasRect = new Rect(
                innerRect.x,
                descriptionRect.yMax + 8f,
                innerRect.width,
                Mathf.Max(1f, innerRect.yMax - descriptionRect.yMax - 8f));
            GUI.Box(canvasRect, GUIContent.none, _canvasBackgroundStyle);

            if (TryGetPreviewSkeleton(out SkeletonAnimation skeletonAnimation, out Skeleton skeleton) == false)
            {
                GUI.Label(canvasRect, "SkeletonAnimation preview를 찾지 못했습니다.", _canvasOverlayLabelStyle);
                GUI.EndGroup();
                return;
            }

            if (TryBuildPoseCanvasContext(canvasRect, skeleton, out PoseCanvasContext canvasContext) == false)
            {
                GUI.Label(canvasRect, "표시할 bone 데이터가 없습니다.", _canvasOverlayLabelStyle);
                GUI.EndGroup();
                return;
            }

            List<PoseBoneDrawData> poseBones = BuildPoseBoneDrawData(canvasContext, skeleton);
            List<PoseSocketDrawData> poseSockets = BuildPoseSocketDrawData(canvasContext, skeleton);

            HandlePoseCanvasInput(canvasRect, poseBones, poseSockets);
            DrawPoseGuides(canvasRect, canvasContext);
            DrawPoseBones(poseBones);
            DrawPoseSockets(poseSockets);
            DrawPoseSelectionLabel(canvasRect);

            GUI.EndGroup();
        }

        private bool TryGetPreviewSkeleton(out SkeletonAnimation skeletonAnimation, out Skeleton skeleton)
        {
            skeletonAnimation = null;
            skeleton = null;

            if (_animationDesc == null)
                return false;

            skeletonAnimation = _animationDesc.FindSkeletonAnimation();
            if (skeletonAnimation == null)
                return false;

            skeletonAnimation.Initialize(false);
            skeleton = skeletonAnimation.Skeleton;
            if (skeleton == null)
                return false;

            skeleton.UpdateWorldTransform(Skeleton.Physics.None);
            return true;
        }

        private bool TryBuildPoseCanvasContext(Rect canvasRect, Skeleton skeleton, out PoseCanvasContext context)
        {
            context = null;
            if (skeleton == null || skeleton.Bones == null || skeleton.Bones.Count == 0)
                return false;

            float minX = float.PositiveInfinity;
            float minY = float.PositiveInfinity;
            float maxX = float.NegativeInfinity;
            float maxY = float.NegativeInfinity;

            Bone[] bones = skeleton.Bones.Items;
            for (int i = 0; i < skeleton.Bones.Count; i++)
            {
                Bone bone = bones[i];
                if (bone == null)
                    continue;

                IncludePoint(ref minX, ref minY, ref maxX, ref maxY, new Vector2(bone.WorldX, bone.WorldY));
                IncludePoint(ref minX, ref minY, ref maxX, ref maxY, GetBoneTipPosition(bone));
            }

            IReadOnlyList<SpineSocketData> sockets = _animationDesc._Sockets;
            for (int i = 0; i < sockets.Count; i++)
            {
                SpineSocketData socketData = sockets[i];
                if (socketData == null || string.IsNullOrEmpty(socketData._boneName))
                    continue;

                Bone socketBone = skeleton.FindBone(socketData._boneName);
                if (socketBone == null)
                    continue;

                IncludePoint(ref minX, ref minY, ref maxX, ref maxY, GetSocketSkeletonPosition(socketBone, socketData));
            }

            if (float.IsInfinity(minX) || float.IsInfinity(minY) || float.IsInfinity(maxX) || float.IsInfinity(maxY))
                return false;

            float spanX = Mathf.Max(1f, maxX - minX);
            float spanY = Mathf.Max(1f, maxY - minY);
            Rect contentRect = new Rect(
                canvasRect.x + kCanvasPadding,
                canvasRect.y + kCanvasPadding,
                Mathf.Max(1f, canvasRect.width - (kCanvasPadding * 2f)),
                Mathf.Max(1f, canvasRect.height - (kCanvasPadding * 2f)));

            float scale = Mathf.Min(contentRect.width / spanX, contentRect.height / spanY);
            scale = Mathf.Max(0.001f, scale);

            context = new PoseCanvasContext
            {
                _canvasRect = canvasRect,
                _contentRect = contentRect,
                _skeletonCenter = new Vector2((minX + maxX) * 0.5f, (minY + maxY) * 0.5f),
                _scale = scale
            };

            return true;
        }

        private List<PoseBoneDrawData> BuildPoseBoneDrawData(PoseCanvasContext canvasContext, Skeleton skeleton)
        {
            List<PoseBoneDrawData> drawData = new List<PoseBoneDrawData>();
            Bone[] bones = skeleton.Bones.Items;
            for (int i = 0; i < skeleton.Bones.Count; i++)
            {
                Bone bone = bones[i];
                if (bone == null)
                    continue;

                Vector2 startSkeleton = new Vector2(bone.WorldX, bone.WorldY);
                Vector2 tipSkeleton = GetBoneTipPosition(bone);
                drawData.Add(new PoseBoneDrawData
                {
                    _bone = bone,
                    _startCanvas = canvasContext.ToCanvas(startSkeleton),
                    _tipCanvas = canvasContext.ToCanvas(tipSkeleton)
                });
            }

            return drawData;
        }

        private List<PoseSocketDrawData> BuildPoseSocketDrawData(PoseCanvasContext canvasContext, Skeleton skeleton)
        {
            List<PoseSocketDrawData> drawData = new List<PoseSocketDrawData>();
            IReadOnlyList<SpineSocketData> sockets = _animationDesc._Sockets;
            for (int i = 0; i < sockets.Count; i++)
            {
                SpineSocketData socketData = sockets[i];
                if (socketData == null || string.IsNullOrEmpty(socketData._boneName))
                    continue;

                Bone socketBone = skeleton.FindBone(socketData._boneName);
                if (socketBone == null)
                    continue;

                drawData.Add(new PoseSocketDrawData
                {
                    _socketIndex = i,
                    _socketData = socketData,
                    _canvasPosition = canvasContext.ToCanvas(GetSocketSkeletonPosition(socketBone, socketData))
                });
            }

            return drawData;
        }

        private void HandlePoseCanvasInput(Rect canvasRect, List<PoseBoneDrawData> poseBones, List<PoseSocketDrawData> poseSockets)
        {
            UnityEngine.Event currentEvent = UnityEngine.Event.current;
            if (currentEvent.type != EventType.MouseDown || currentEvent.button != 0)
                return;

            if (canvasRect.Contains(currentEvent.mousePosition) == false)
                return;

            Vector2 mousePosition = currentEvent.mousePosition;
            for (int i = 0; i < poseSockets.Count; i++)
            {
                PoseSocketDrawData socketData = poseSockets[i];
                if (Vector2.Distance(mousePosition, socketData._canvasPosition) > kSocketClickDistance)
                    continue;

                SelectedSocketIndex = socketData._socketIndex;
                if (socketData._socketData != null)
                    SelectBone(socketData._socketData._boneName);
                currentEvent.Use();
                return;
            }

            float bestDistance = float.MaxValue;
            Bone bestBone = null;
            for (int i = 0; i < poseBones.Count; i++)
            {
                PoseBoneDrawData poseBone = poseBones[i];
                if (poseBone._bone == null)
                    continue;

                float jointDistance = Vector2.Distance(mousePosition, poseBone._startCanvas);
                if (jointDistance < bestDistance && jointDistance <= kBoneClickDistance)
                {
                    bestDistance = jointDistance;
                    bestBone = poseBone._bone;
                }

                float segmentDistance = GetDistanceToSegment(mousePosition, poseBone._startCanvas, poseBone._tipCanvas);
                if (segmentDistance < bestDistance && segmentDistance <= kBoneClickDistance)
                {
                    bestDistance = segmentDistance;
                    bestBone = poseBone._bone;
                }
            }

            if (bestBone != null)
            {
                SelectedSocketIndex = -1;
                SelectBone(bestBone.Data.Name);
                currentEvent.Use();
            }
        }

        private void DrawPoseGuides(Rect canvasRect, PoseCanvasContext canvasContext)
        {
            Vector2 center = canvasContext.ToCanvas(canvasContext._skeletonCenter);
            Color axisColor = new Color(0.24f, 0.28f, 0.34f, 1f);

            Handles.color = axisColor;
            Handles.DrawAAPolyLine(1.5f,
                new Vector3(canvasRect.xMin, center.y, 0f),
                new Vector3(canvasRect.xMax, center.y, 0f));
            Handles.DrawAAPolyLine(1.5f,
                new Vector3(center.x, canvasRect.yMin, 0f),
                new Vector3(center.x, canvasRect.yMax, 0f));
        }

        private void DrawPoseBones(List<PoseBoneDrawData> poseBones)
        {
            for (int i = 0; i < poseBones.Count; i++)
            {
                PoseBoneDrawData poseBone = poseBones[i];
                if (poseBone._bone == null)
                    continue;

                bool isSelected = SelectedBoneName == poseBone._bone.Data.Name;
                Color boneColor = isSelected
                    ? new Color(0.2f, 0.95f, 1f, 1f)
                    : new Color(0.78f, 0.84f, 0.9f, 1f);

                float lineWidth = isSelected ? 4.5f : 2.5f;
                Handles.color = boneColor;

                if ((poseBone._tipCanvas - poseBone._startCanvas).sqrMagnitude > 0.01f)
                {
                    Handles.DrawAAPolyLine(lineWidth,
                        new Vector3(poseBone._startCanvas.x, poseBone._startCanvas.y, 0f),
                        new Vector3(poseBone._tipCanvas.x, poseBone._tipCanvas.y, 0f));
                }

                float jointRadius = isSelected ? kPoseJointRadius + 1.5f : kPoseJointRadius;
                Handles.DrawSolidDisc(new Vector3(poseBone._startCanvas.x, poseBone._startCanvas.y, 0f), Vector3.forward, jointRadius);

                if (isSelected)
                {
                    Handles.Label(
                        new Vector3(poseBone._tipCanvas.x + 8f, poseBone._tipCanvas.y - 4f, 0f),
                        poseBone._bone.Data.Name,
                        _canvasOverlayLabelStyle);
                }
            }
        }

        private void DrawPoseSockets(List<PoseSocketDrawData> poseSockets)
        {
            for (int i = 0; i < poseSockets.Count; i++)
            {
                PoseSocketDrawData poseSocket = poseSockets[i];
                if (poseSocket._socketData == null)
                    continue;

                bool isSelected = SelectedSocketIndex == poseSocket._socketIndex;
                Color socketColor = isSelected
                    ? new Color(1f, 0.55f, 0.2f, 1f)
                    : new Color(1f, 0.78f, 0.34f, 0.95f);

                Handles.color = socketColor;
                Handles.DrawSolidDisc(new Vector3(poseSocket._canvasPosition.x, poseSocket._canvasPosition.y, 0f), Vector3.forward,
                    isSelected ? kSocketRadius + 1.5f : kSocketRadius);

                Handles.Label(
                    new Vector3(poseSocket._canvasPosition.x + 8f, poseSocket._canvasPosition.y + 2f, 0f),
                    poseSocket._socketData._name,
                    _canvasOverlayLabelStyle);
            }
        }

        private void DrawPoseSelectionLabel(Rect canvasRect)
        {
            if (string.IsNullOrEmpty(SelectedBoneName))
                return;

            Rect labelRect = new Rect(canvasRect.x + 8f, canvasRect.y + 8f, canvasRect.width - 16f, 18f);
            GUI.Label(labelRect, $"Selected Bone: {SelectedBoneName}", _canvasOverlayLabelStyle);
        }

        private void AddSocketToSelectedBone()
        {
            if (_animationDesc == null || string.IsNullOrEmpty(SelectedBoneName))
                return;

            SerializedObject serializedObject = new SerializedObject(_animationDesc);
            SerializedProperty socketsProperty = serializedObject.FindProperty("_sockets");

            int nextIndex = socketsProperty.arraySize;
            socketsProperty.InsertArrayElementAtIndex(nextIndex);
            SerializedProperty socketProperty = socketsProperty.GetArrayElementAtIndex(nextIndex);
            socketProperty.FindPropertyRelative("_name").stringValue = BuildUniqueSocketName(socketsProperty, SelectedBoneName);
            socketProperty.FindPropertyRelative("_boneName").stringValue = SelectedBoneName;
            socketProperty.FindPropertyRelative("_positionOffset").vector2Value = Vector2.zero;
            socketProperty.FindPropertyRelative("_followBoneRotation").boolValue = true;
            socketProperty.FindPropertyRelative("_rotationOffset").floatValue = 0f;

            serializedObject.ApplyModifiedProperties();
            EditorUtility.SetDirty(_animationDesc);

            SelectedSocketIndex = nextIndex;
            SceneView.RepaintAll();
            Repaint();
        }

        private string BuildUniqueSocketName(SerializedProperty socketsProperty, string boneName)
        {
            string baseName = string.IsNullOrEmpty(boneName) ? "Socket" : $"{boneName}_Socket";
            string candidate = baseName;
            int suffix = 1;

            while (HasSocketName(socketsProperty, candidate))
            {
                candidate = $"{baseName}_{suffix}";
                suffix++;
            }

            return candidate;
        }

        private static bool HasSocketName(SerializedProperty socketsProperty, string socketName)
        {
            if (socketsProperty == null)
                return false;

            for (int i = 0; i < socketsProperty.arraySize; i++)
            {
                SerializedProperty socketProperty = socketsProperty.GetArrayElementAtIndex(i);
                if (socketProperty.FindPropertyRelative("_name").stringValue == socketName)
                    return true;
            }

            return false;
        }

        private void RemoveSocketAt(SerializedObject serializedObject, int socketIndex)
        {
            if (_animationDesc == null || serializedObject == null)
                return;

            serializedObject.Update();
            SerializedProperty socketsProperty = serializedObject.FindProperty("_sockets");
            if (socketsProperty == null || socketIndex < 0 || socketIndex >= socketsProperty.arraySize)
                return;

            socketsProperty.DeleteArrayElementAtIndex(socketIndex);
            serializedObject.ApplyModifiedProperties();

            if (SelectedSocketIndex == socketIndex)
                SelectedSocketIndex = -1;
            else if (SelectedSocketIndex > socketIndex)
                SelectedSocketIndex--;

            EditorUtility.SetDirty(_animationDesc);
            SceneView.RepaintAll();
            Repaint();
        }

        private int CountSocketsForBone(string boneName)
        {
            if (_animationDesc == null || string.IsNullOrEmpty(boneName))
                return 0;

            int socketCount = 0;
            IReadOnlyList<SpineSocketData> sockets = _animationDesc._Sockets;
            for (int i = 0; i < sockets.Count; i++)
            {
                SpineSocketData socketData = sockets[i];
                if (socketData != null && socketData._boneName == boneName)
                    socketCount++;
            }

            return socketCount;
        }

        private bool IsSelectedSocketOnBone(string boneName)
        {
            if (_animationDesc == null || SelectedSocketIndex < 0 || SelectedSocketIndex >= _animationDesc._Sockets.Count)
                return false;

            SpineSocketData socketData = _animationDesc._Sockets[SelectedSocketIndex];
            return socketData != null && socketData._boneName == boneName;
        }

        private void SelectBone(string boneName)
        {
            SelectedBoneName = boneName;
            SceneView.RepaintAll();
            Repaint();
        }

        private void HandleSelectionChanged()
        {
            Repaint();
        }

        private void SetTarget(SpineAnimationDesc animationDesc)
        {
            _animationDesc = animationDesc;
            _socketListScroll = Vector2.zero;
            Repaint();
        }

        private static SpineAnimationDesc ResolveSelectionTarget()
        {
            Object activeObject = Selection.activeObject;
            if (activeObject == null)
                return null;

            if (activeObject is SpineAnimationDesc animationDesc)
                return animationDesc;

            if (activeObject is GameObject gameObject)
                return gameObject.GetComponentInChildren<SpineAnimationDesc>(true);

            if (activeObject is Component component)
                return component.GetComponentInChildren<SpineAnimationDesc>(true);

            return null;
        }

        private static Vector2 GetBoneTipPosition(Bone bone)
        {
            if (bone == null)
                return Vector2.zero;

            Vector2 start = new Vector2(bone.WorldX, bone.WorldY);
            return start + new Vector2(bone.A, bone.C) * bone.Data.Length;
        }

        private static Vector2 GetSocketSkeletonPosition(Bone bone, SpineSocketData socketData)
        {
            return socketData != null ? socketData.GetSkeletonPosition(bone) : Vector2.zero;
        }

        private static void IncludePoint(ref float minX, ref float minY, ref float maxX, ref float maxY, Vector2 point)
        {
            minX = Mathf.Min(minX, point.x);
            minY = Mathf.Min(minY, point.y);
            maxX = Mathf.Max(maxX, point.x);
            maxY = Mathf.Max(maxY, point.y);
        }

        private static float GetDistanceToSegment(Vector2 point, Vector2 segmentStart, Vector2 segmentEnd)
        {
            Vector2 segment = segmentEnd - segmentStart;
            float segmentLengthSqr = segment.sqrMagnitude;
            if (segmentLengthSqr <= Mathf.Epsilon)
                return Vector2.Distance(point, segmentStart);

            float t = Vector2.Dot(point - segmentStart, segment) / segmentLengthSqr;
            t = Mathf.Clamp01(t);
            Vector2 projection = segmentStart + (segment * t);
            return Vector2.Distance(point, projection);
        }

        private void CreateStyles()
        {
            if (_normalBoneButtonStyle == null)
            {
                _normalBoneButtonStyle = new GUIStyle(EditorStyles.miniButtonLeft)
                {
                    alignment = TextAnchor.MiddleLeft
                };
            }

            if (_selectedBoneButtonStyle == null)
            {
                _selectedBoneButtonStyle = new GUIStyle(_normalBoneButtonStyle);
                _selectedBoneButtonStyle.normal.textColor = new Color(0.2f, 0.85f, 1f);
                _selectedBoneButtonStyle.fontStyle = FontStyle.Bold;
            }

            if (_canvasBackgroundStyle == null)
            {
                _canvasBackgroundStyle = new GUIStyle(EditorStyles.helpBox);
            }

            if (_canvasOverlayLabelStyle == null)
            {
                _canvasOverlayLabelStyle = new GUIStyle(EditorStyles.whiteMiniLabel)
                {
                    normal = { textColor = new Color(0.88f, 0.92f, 0.98f, 1f) },
                    fontStyle = FontStyle.Bold
                };
            }
        }
    }
}