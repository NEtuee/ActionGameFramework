using System;
using UnityEditor;
using UnityEngine;
using Spine;
using Spine.Unity;

namespace GameFramework
{
    public sealed class CharacterPreviewWindow : EditorWindow
    {
        private const float kToolbarPadding = 8f;
        private const float kPanelSpacing = 8f;
        private const float kCapsulePadding = 0.75f;
        private const float kPreviewCameraDistance = 10f;
        private const float kPreviewPanelMinWidth = 240f;
        private const float kPreviewPanelMinHeight = 240f;
        private const float kMinCameraOrthographicSize = 0.1f;
        private const float kMouseWheelZoomRate = 0.075f;
        private const float kPreviewBoxSnap = 0.01f;
        private const float kPreviewBoxMinSize = 0.01f;

        private sealed class PreviewBox
        {
            public Vector2 _localOffset;
            public Vector2 _size;
        }

        private CharacterInfoData _characterInfoData;
        private int _characterIndex = -1;

        private PreviewRenderUtility _previewUtility;
        private GameObject _previewRoot;
        private GameObject _previewInstance;
        private SpriteRenderer _previewSpriteRenderer;
        private SkeletonAnimation _previewSkeletonAnimation;
        private SpineAnimationDesc _previewSpineAnimationDesc;

        private AnimationPlayer _spriteAnimationPlayer;
        private SpineAnimationPlayer _spineAnimationPlayer;

        private bool _isSpineMode;
        private bool _isPlaying = true;
        private bool _loopPlayback;
        private bool _previewFacingLeft;
        private int _selectedAnimationIndex = 0;
        private double _lastEditorTime;
        private float _previewTime;
        private float _cameraSizeMultiplier = 1.15f;
        private bool _pendingRebuild;
        private Vector2 _cameraCenter = Vector2.zero;
        private float _cameraOrthographicSize = 5f;
        private bool _isPanningPreview;
        private Vector2 _lastPanMousePosition;
        private readonly System.Collections.Generic.List<PreviewBox> _previewBoxes = new System.Collections.Generic.List<PreviewBox>();
        private bool _isDrawingPreviewBox;
        private Vector2 _previewBoxDragStartWorld;
        private Vector2 _previewBoxDragCurrentWorld;
        private bool _isMovingPreviewBox;
        private int _movingPreviewBoxIndex = -1;
        private Vector2 _movingPreviewBoxGrabOffset;

        [MenuItem("Window/GameFramework/Character Preview")]
        private static void OpenEmptyWindow()
        {
            CharacterPreviewWindow window = GetWindow<CharacterPreviewWindow>();
            window.titleContent = new GUIContent("Character Preview");
            window.minSize = new Vector2(980f, 620f);
            window.Show();
        }

        public static void Open(CharacterInfoData data, int characterIndex)
        {
            CharacterPreviewWindow window = GetWindow<CharacterPreviewWindow>();
            window.titleContent = new GUIContent("Character Preview");
            window.minSize = new Vector2(980f, 620f);
            window.SetTarget(data, characterIndex);
            window.Show();
            window.Focus();
        }

        private CharacterInfo TargetCharacterInfo
        {
            get
            {
                if (_characterInfoData == null || _characterInfoData._characterInfos == null)
                    return null;
                if (_characterIndex < 0 || _characterIndex >= _characterInfoData._characterInfos.Length)
                    return null;
                return _characterInfoData._characterInfos[_characterIndex];
            }
        }

        private void OnEnable()
        {
            EditorApplication.update += OnEditorUpdate;
            _lastEditorTime = EditorApplication.timeSinceStartup;
        }

        private void OnDisable()
        {
            EditorApplication.update -= OnEditorUpdate;
            CleanupPreview();
        }

        private void OnSelectionChange()
        {
            Repaint();
        }

        private void SetTarget(CharacterInfoData data, int characterIndex)
        {
            _characterInfoData = data;
            _characterIndex = characterIndex;
            ClearPreviewBoxes();
            _previewFacingLeft = false;
            _previewTime = 0f;
            _isPlaying = true;
            ResetSelectionFromTarget();
            _pendingRebuild = true;
            Repaint();
        }

        private void ResetSelectionFromTarget()
        {
            _selectedAnimationIndex = 0;
        }

        private void OnEditorUpdate()
        {
            if (_isPlaying == false)
                return;

            if (TargetCharacterInfo == null)
                return;

            if (_pendingRebuild)
            {
                RebuildPreview();
                _pendingRebuild = false;
            }

            double currentEditorTime = EditorApplication.timeSinceStartup;
            float deltaTime = (float)(currentEditorTime - _lastEditorTime);
            _lastEditorTime = currentEditorTime;
            if (deltaTime <= 0f)
                return;

            if (UpdatePlayback(deltaTime))
                Repaint();
        }

        private void OnGUI()
        {
            _lastEditorTime = EditorApplication.timeSinceStartup;

            DrawToolbar();

            if (TargetCharacterInfo == null)
                return;

            if (_pendingRebuild)
            {
                RebuildPreview();
                _pendingRebuild = false;
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                DrawLeftPanel();
                GUILayout.Space(kPanelSpacing);
                DrawPreviewPanel();
            }
        }

        private void DrawToolbar()
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                EditorGUI.BeginChangeCheck();
                CharacterInfoData nextData = (CharacterInfoData)EditorGUILayout.ObjectField(_characterInfoData, typeof(CharacterInfoData), false, GUILayout.Width(260f));
                if (EditorGUI.EndChangeCheck())
                {
                    _characterInfoData = nextData;
                    _characterIndex = 0;
                    ClearPreviewBoxes();
                    ResetSelectionFromTarget();
                    _pendingRebuild = true;
                }

                string[] names = BuildCharacterNames();
                if (names.Length > 0)
                {
                    int clampedIndex = Mathf.Clamp(_characterIndex, 0, names.Length - 1);
                    int nextIndex = EditorGUILayout.Popup(clampedIndex, names, EditorStyles.toolbarPopup, GUILayout.Width(240f));
                    if (nextIndex != _characterIndex)
                    {
                        _characterIndex = nextIndex;
                        ClearPreviewBoxes();
                        ResetSelectionFromTarget();
                        _previewTime = 0f;
                        _pendingRebuild = true;
                    }
                }

                GUILayout.FlexibleSpace();
            }

            GUILayout.Space(kToolbarPadding);
        }

        private void DrawLeftPanel()
        {
            using (new EditorGUILayout.VerticalScope(GUILayout.Width(320f)))
            {
                DrawPlaybackSection();
                GUILayout.Space(8f);
                DrawCapsuleSection();
                GUILayout.Space(8f);
                DrawInfoSection();
            }
        }

        private void DrawPlaybackSection()
        {
            using (new EditorGUILayout.VerticalScope("box"))
            {
                EditorGUILayout.LabelField("Playback", EditorStyles.boldLabel);

                string[] animationNames = GetAvailableAnimationNames();
                bool hasAnimations = animationNames.Length > 0;
                string[] displayedAnimationNames = hasAnimations ? animationNames : new[] { "<none>" };
                int selectedAnimationIndex = hasAnimations ? Mathf.Clamp(_selectedAnimationIndex, 0, animationNames.Length - 1) : 0;

                EditorGUI.BeginDisabledGroup(hasAnimations == false);
                int nextAnimationIndex = EditorGUILayout.Popup("Animation", selectedAnimationIndex, displayedAnimationNames);
                if (hasAnimations && nextAnimationIndex != _selectedAnimationIndex)
                {
                    _selectedAnimationIndex = nextAnimationIndex;
                    RestartPlayback(true);
                }
                EditorGUI.EndDisabledGroup();

                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUI.BeginDisabledGroup(hasAnimations == false);
                    if (GUILayout.Button(_isPlaying ? "Pause" : "Play"))
                    {
                        _isPlaying = !_isPlaying;
                        _lastEditorTime = EditorApplication.timeSinceStartup;
                    }

                    if (GUILayout.Button("Restart"))
                    {
                        RestartPlayback(true);
                    }

                    if (GUILayout.Button("Focus"))
                    {
                        FitPreviewCamera();
                        Repaint();
                    }
                    EditorGUI.EndDisabledGroup();
                }

                EditorGUI.BeginDisabledGroup(hasAnimations == false);
                bool nextLoopPlayback = EditorGUILayout.Toggle("Loop", _loopPlayback);
                if (nextLoopPlayback != _loopPlayback)
                {
                    _loopPlayback = nextLoopPlayback;
                    RestartPlayback(false);
                }

                bool nextFacingLeft = EditorGUILayout.Toggle("Facing Left", _previewFacingLeft);
                if (nextFacingLeft != _previewFacingLeft)
                {
                    _previewFacingLeft = nextFacingLeft;
                    ApplyFacingDirection();
                    Repaint();
                }

                float duration = hasAnimations ? GetCurrentDuration() : 0f;
                float displayedTime = GetDisplayedPreviewTime(duration);
                EditorGUI.BeginDisabledGroup(duration <= 0f);
                EditorGUI.BeginChangeCheck();
                float nextTime = EditorGUILayout.Slider("Time", displayedTime, 0f, Mathf.Max(duration, 0.001f));
                if (EditorGUI.EndChangeCheck())
                {
                    _previewTime = NormalizePreviewTimeForDisplay(nextTime, duration);
                    SampleCurrentSelectionAtTime(_previewTime);
                    Repaint();
                }
                EditorGUI.EndDisabledGroup();
                EditorGUI.EndDisabledGroup();

                EditorGUILayout.LabelField("Mode", _isSpineMode ? "Spine" : "Sprite");
                EditorGUILayout.LabelField("Current Time", displayedTime.ToString("0.###"));
                EditorGUILayout.LabelField("Duration", duration.ToString("0.###"));
            }
        }

        private void DrawCapsuleSection()
        {
            CharacterInfo characterInfo = TargetCharacterInfo;
            if (characterInfo == null)
                return;

            using (new EditorGUILayout.VerticalScope("box"))
            {
                EditorGUILayout.LabelField("Capsule", EditorStyles.boldLabel);

                EditorGUI.BeginChangeCheck();
                float nextRadius = EditorGUILayout.FloatField("Radius", characterInfo._capsuleSize.x);
                float nextHeight = EditorGUILayout.FloatField("Height", characterInfo._capsuleSize.y);
                if (EditorGUI.EndChangeCheck())
                {
                    Undo.RecordObject(_characterInfoData, "Edit Character Capsule Size");
                    characterInfo._capsuleSize = new Vector2(nextRadius, nextHeight);
                    characterInfo.NormalizeCapsuleSize();
                    EditorUtility.SetDirty(_characterInfoData);
                    FitPreviewCamera();
                    Repaint();
                }
            }
        }

        private void DrawInfoSection()
        {
            CharacterInfo characterInfo = TargetCharacterInfo;
            if (characterInfo == null)
                return;

            using (new EditorGUILayout.VerticalScope("box"))
            {
                EditorGUILayout.LabelField("Character", EditorStyles.boldLabel);
                EditorGUILayout.LabelField("Name", string.IsNullOrEmpty(characterInfo._name) ? "<unnamed>" : characterInfo._name);
                EditorGUILayout.LabelField("Navigation", characterInfo._navigationType.ToString());
                EditorGUILayout.ObjectField("Render Prefab", characterInfo._renderPrefab, typeof(GameObject), false);

                if (_isSpineMode == false)
                    EditorGUILayout.ObjectField("Sprite Sheet Pack", GetTargetSpriteSheetPack(), typeof(SpriteSheetPack), false);
            }
        }

        private void DrawPreviewPanel()
        {
            Rect previewRect = GUILayoutUtility.GetRect(
                kPreviewPanelMinWidth,
                kPreviewPanelMinHeight,
                GUILayout.ExpandWidth(true),
                GUILayout.ExpandHeight(true));
            GUI.Box(previewRect, GUIContent.none, EditorStyles.helpBox);

            Rect innerRect = new Rect(previewRect.x + 4f, previewRect.y + 4f, previewRect.width - 8f, previewRect.height - 8f);
            if (innerRect.width <= 0f || innerRect.height <= 0f)
                return;

            EnsurePreview();
            HandlePreviewInput(innerRect);
            DrawPreview(innerRect);
            DrawCapsuleOverlay(innerRect);
            DrawPreviewBoxesOverlay(innerRect);
        }

        private void EnsurePreview()
        {
            if (_previewUtility != null)
                return;

            _previewUtility = new PreviewRenderUtility();
            _previewUtility.camera.orthographic = true;
            _previewUtility.camera.nearClipPlane = 0.01f;
            _previewUtility.camera.farClipPlane = 100f;
            _previewUtility.camera.clearFlags = CameraClearFlags.Color;
            _previewUtility.camera.backgroundColor = new Color(0.16f, 0.17f, 0.18f, 1f);
            _previewUtility.lights[0].intensity = 1f;
            _previewUtility.lights[0].transform.rotation = Quaternion.Euler(50f, 50f, 0f);
            _previewUtility.lights[1].intensity = 1f;
            _previewUtility.lights[1].transform.rotation = Quaternion.Euler(340f, 218f, 177f);

            RebuildPreview();
        }

        private void RebuildPreview()
        {
            CleanupPreviewObjects();

            if (_previewUtility == null || TargetCharacterInfo == null)
                return;

            _previewRoot = new GameObject("CharacterPreviewRoot");
            _previewRoot.hideFlags = HideFlags.HideAndDontSave;

            BuildPreviewObject(TargetCharacterInfo);

            _previewUtility.AddSingleGO(_previewRoot);
            RestartPlayback(true);
            FitPreviewCamera();
        }

        private void BuildPreviewObject(CharacterInfo characterInfo)
        {
            _spriteAnimationPlayer = null;
            _spineAnimationPlayer = null;
            _previewSpriteRenderer = null;
            _previewSkeletonAnimation = null;
            _previewSpineAnimationDesc = null;
            _previewInstance = null;
            _isSpineMode = false;

            if (characterInfo._renderPrefab != null)
            {
                _previewInstance = Instantiate(characterInfo._renderPrefab);
                _previewInstance.name = characterInfo._renderPrefab.name;
                _previewInstance.hideFlags = HideFlags.HideAndDontSave;
                _previewInstance.transform.SetParent(_previewRoot.transform, false);

                DisableRuntimePreviewDrivers(_previewInstance);

                _previewSkeletonAnimation = _previewInstance.GetComponentInChildren<SkeletonAnimation>(true);
                if (_previewSkeletonAnimation != null)
                {
                    _isSpineMode = true;
                    _previewSpineAnimationDesc = _previewInstance.GetComponentInChildren<SpineAnimationDesc>(true);
                }
                else
                {
                    _previewSpriteRenderer = _previewInstance.GetComponentInChildren<SpriteRenderer>(true);
                }
            }

            if (_isSpineMode)
            {
                _spineAnimationPlayer = new SpineAnimationPlayer();
                bool defaultFlip = _previewSpineAnimationDesc != null && _previewSpineAnimationDesc._defaultFlip;
                _spineAnimationPlayer.Initialize(_previewSkeletonAnimation, defaultFlip);
                return;
            }

            if (_previewSpriteRenderer == null)
            {
                GameObject spriteObject = new GameObject("SpritePreview");
                spriteObject.hideFlags = HideFlags.HideAndDontSave;
                spriteObject.transform.SetParent(_previewRoot.transform, false);
                _previewSpriteRenderer = spriteObject.AddComponent<SpriteRenderer>();
                if (_previewInstance == null)
                    _previewInstance = spriteObject;
            }

            _spriteAnimationPlayer = new AnimationPlayer();
            _spriteAnimationPlayer.Initialize();
        }

        private static void DisableRuntimePreviewDrivers(GameObject root)
        {
            if (root == null)
                return;

            Animator[] animators = root.GetComponentsInChildren<Animator>(true);
            for (int i = 0; i < animators.Length; i++)
                animators[i].enabled = false;

            UnityEngine.Animation[] animations = root.GetComponentsInChildren<UnityEngine.Animation>(true);
            for (int i = 0; i < animations.Length; i++)
                animations[i].enabled = false;
        }

        private void DrawPreview(Rect rect)
        {
            if (_previewUtility == null)
                return;

            Rect renderRect = GetSafeRenderRect(rect);
            if (renderRect.width <= 0f || renderRect.height <= 0f)
                return;

            ApplyCameraState();
            _previewUtility.BeginPreview(renderRect, GUIStyle.none);
            _previewUtility.camera.aspect = renderRect.width / Mathf.Max(1f, renderRect.height);
            _previewUtility.Render(true);
            Texture result = _previewUtility.EndPreview();
            GUI.DrawTexture(rect, result, ScaleMode.StretchToFill, false);
        }

        private void HandlePreviewInput(Rect rect)
        {
            UnityEngine.Event currentEvent = UnityEngine.Event.current;
            if (currentEvent == null)
                return;

            ApplyCameraState();
            EditorGUIUtility.AddCursorRect(rect, MouseCursor.Pan);

            if (currentEvent.type == EventType.ScrollWheel && rect.Contains(currentEvent.mousePosition))
            {
                float zoomDelta = 1f + (currentEvent.delta.y * kMouseWheelZoomRate);
                if (zoomDelta <= 0f)
                    zoomDelta = 0.1f;

                _cameraOrthographicSize = Mathf.Max(kMinCameraOrthographicSize, _cameraOrthographicSize * zoomDelta);
                currentEvent.Use();
                Repaint();
                return;
            }

            if (currentEvent.button == 0)
            {
                HandlePreviewBoxInput(rect, currentEvent);
                return;
            }

            if (currentEvent.button == 1 && currentEvent.control)
            {
                HandlePreviewBoxRemoveInput(rect, currentEvent);
                return;
            }

            if (currentEvent.button != 1)
            {
                if (currentEvent.rawType == EventType.MouseUp)
                    _isPanningPreview = false;
                return;
            }

            switch (currentEvent.type)
            {
                case EventType.MouseDown:
                    if (rect.Contains(currentEvent.mousePosition) == false)
                        return;

                    _isPanningPreview = true;
                    _lastPanMousePosition = currentEvent.mousePosition;
                    GUIUtility.hotControl = GUIUtility.GetControlID(FocusType.Passive);
                    currentEvent.Use();
                    break;

                case EventType.MouseDrag:
                    if (_isPanningPreview == false)
                        return;

                    Vector2 mouseDelta = currentEvent.mousePosition - _lastPanMousePosition;
                    _lastPanMousePosition = currentEvent.mousePosition;

                    float pixelsPerUnit = rect.height / Mathf.Max(_cameraOrthographicSize * 2f, 0.0001f);
                    if (pixelsPerUnit > 0.0001f)
                    {
                        Vector2 worldDelta = new Vector2(-mouseDelta.x / pixelsPerUnit, mouseDelta.y / pixelsPerUnit);
                        _cameraCenter += worldDelta;
                    }

                    currentEvent.Use();
                    Repaint();
                    break;

                case EventType.MouseUp:
                    if (_isPanningPreview == false)
                        return;

                    _isPanningPreview = false;
                    if (GUIUtility.hotControl != 0)
                        GUIUtility.hotControl = 0;
                    currentEvent.Use();
                    break;
            }
        }

        private void HandlePreviewBoxInput(Rect rect, UnityEngine.Event currentEvent)
        {
            if (rect.Contains(currentEvent.mousePosition) == false)
            {
                if (currentEvent.rawType == EventType.MouseUp)
                    StopPreviewBoxInteraction();
                return;
            }

            Vector2 worldPosition = GuiToWorld(rect, currentEvent.mousePosition);
            switch (currentEvent.type)
            {
                case EventType.MouseDown:
                    if (currentEvent.control)
                    {
                        _isDrawingPreviewBox = true;
                        _previewBoxDragStartWorld = SnapVector2(worldPosition);
                        _previewBoxDragCurrentWorld = _previewBoxDragStartWorld;
                        GUIUtility.hotControl = GUIUtility.GetControlID(FocusType.Passive);
                        currentEvent.Use();
                        return;
                    }

                    int previewBoxIndex = FindPreviewBoxIndexAtWorld(worldPosition);
                    if (previewBoxIndex < 0)
                        return;

                    _isMovingPreviewBox = true;
                    _movingPreviewBoxIndex = previewBoxIndex;
                    _movingPreviewBoxGrabOffset = _previewBoxes[previewBoxIndex]._localOffset - SnapVector2(worldPosition);
                    GUIUtility.hotControl = GUIUtility.GetControlID(FocusType.Passive);
                    currentEvent.Use();
                    break;

                case EventType.MouseDrag:
                    if (_isDrawingPreviewBox)
                    {
                        _previewBoxDragCurrentWorld = SnapVector2(worldPosition);
                        currentEvent.Use();
                        Repaint();
                        return;
                    }

                    if (_isMovingPreviewBox == false)
                        return;

                    MovePreviewBoxToWorld(worldPosition);
                    currentEvent.Use();
                    Repaint();
                    break;

                case EventType.MouseUp:
                    if (_isDrawingPreviewBox)
                    {
                        _previewBoxDragCurrentWorld = SnapVector2(worldPosition);
                        CommitPreviewBoxDrag();
                        StopPreviewBoxInteraction();
                        currentEvent.Use();
                        Repaint();
                        return;
                    }

                    if (_isMovingPreviewBox == false)
                        return;

                    MovePreviewBoxToWorld(worldPosition);
                    StopPreviewBoxInteraction();
                    currentEvent.Use();
                    Repaint();
                    break;
            }
        }

        private void HandlePreviewBoxRemoveInput(Rect rect, UnityEngine.Event currentEvent)
        {
            if (currentEvent.type != EventType.MouseDown)
                return;

            if (rect.Contains(currentEvent.mousePosition) == false)
                return;

            Vector2 worldPosition = GuiToWorld(rect, currentEvent.mousePosition);
            if (TryRemovePreviewBoxAtWorld(worldPosition) == false)
                return;

            StopPreviewBoxInteraction();
            currentEvent.Use();
            Repaint();
        }

        private void CommitPreviewBoxDrag()
        {
            PreviewBox previewBox = BuildPreviewBoxFromWorldBounds(_previewBoxDragStartWorld, _previewBoxDragCurrentWorld);
            if (previewBox == null)
                return;

            _previewBoxes.Add(previewBox);
        }

        private PreviewBox BuildPreviewBoxFromWorldBounds(Vector2 startWorld, Vector2 endWorld)
        {
            Vector2 min = Vector2.Min(startWorld, endWorld);
            Vector2 max = Vector2.Max(startWorld, endWorld);
            Vector2 size = SnapVector2(max - min);
            if (size.x < kPreviewBoxMinSize || size.y < kPreviewBoxMinSize)
                return null;

            Vector2 center = SnapVector2((min + max) * 0.5f);
            return new PreviewBox
            {
                _localOffset = center,
                _size = size,
            };
        }

        private bool TryRemovePreviewBoxAtWorld(Vector2 worldPosition)
        {
            int previewBoxIndex = FindPreviewBoxIndexAtWorld(worldPosition);
            if (previewBoxIndex < 0)
                return false;

            _previewBoxes.RemoveAt(previewBoxIndex);
            if (_movingPreviewBoxIndex == previewBoxIndex)
                StopPreviewBoxInteraction();
            else if (_movingPreviewBoxIndex > previewBoxIndex)
                _movingPreviewBoxIndex--;

            return true;
        }

        private int FindPreviewBoxIndexAtWorld(Vector2 worldPosition)
        {
            for (int i = _previewBoxes.Count - 1; i >= 0; i--)
            {
                PreviewBox previewBox = _previewBoxes[i];
                if (previewBox == null)
                    continue;

                Vector2 halfSize = previewBox._size * 0.5f;
                Vector2 min = previewBox._localOffset - halfSize;
                Vector2 max = previewBox._localOffset + halfSize;
                if (worldPosition.x < min.x || worldPosition.x > max.x || worldPosition.y < min.y || worldPosition.y > max.y)
                    continue;

                return i;
            }

            return -1;
        }

        private void MovePreviewBoxToWorld(Vector2 worldPosition)
        {
            if (_movingPreviewBoxIndex < 0 || _movingPreviewBoxIndex >= _previewBoxes.Count)
                return;

            PreviewBox previewBox = _previewBoxes[_movingPreviewBoxIndex];
            if (previewBox == null)
                return;

            previewBox._localOffset = SnapVector2(SnapVector2(worldPosition) + _movingPreviewBoxGrabOffset);
        }

        private void StopPreviewBoxInteraction()
        {
            _isDrawingPreviewBox = false;
            _isMovingPreviewBox = false;
            _movingPreviewBoxIndex = -1;
            _movingPreviewBoxGrabOffset = Vector2.zero;
            _previewBoxDragStartWorld = Vector2.zero;
            _previewBoxDragCurrentWorld = Vector2.zero;
            if (GUIUtility.hotControl != 0)
                GUIUtility.hotControl = 0;
        }

        private static Rect GetSafeRenderRect(Rect rect)
        {
            int maxTextureSize = Mathf.Max(1, SystemInfo.maxTextureSize);
            float safeWidth = Mathf.Clamp(rect.width, 1f, maxTextureSize);
            float safeHeight = Mathf.Clamp(rect.height, 1f, maxTextureSize);
            return new Rect(rect.x, rect.y, safeWidth, safeHeight);
        }

        private bool UpdatePlayback(float deltaTime)
        {
            if (HasSelectedAnimation() == false)
                return false;

            if (_isSpineMode)
            {
                if (_spineAnimationPlayer == null)
                    return false;

                _spineAnimationPlayer.OnUpdateAnimation(deltaTime);
                _spineAnimationPlayer.ApplyAnimationPose();
                _previewTime = _spineAnimationPlayer._CurrentActionTime;

                if (_spineAnimationPlayer._IsActionEnd)
                {
                    if (_loopPlayback)
                        SampleCurrentSelectionAtTime(0f);
                    else
                        _isPlaying = false;
                }

                return true;
            }

            if (_spriteAnimationPlayer == null)
                return false;

            _spriteAnimationPlayer.OnUpdateAnimation(deltaTime);
            ApplySpriteFrame();
            _previewTime = _spriteAnimationPlayer._currentActionTime;

            if (_spriteAnimationPlayer._isActionEnd)
            {
                if (_loopPlayback)
                    SampleCurrentSelectionAtTime(0f);
                else
                    _isPlaying = false;
            }

            return true;
        }

        private void RestartPlayback(bool resetTime)
        {
            if (resetTime)
                _previewTime = 0f;

            if (_isPlaying == false)
                _isPlaying = true;

            SampleCurrentSelectionAtTime(_previewTime);
            _lastEditorTime = EditorApplication.timeSinceStartup;
            Repaint();
        }

        private void SampleCurrentSelectionAtTime(float time)
        {
            string animationName = GetSelectedAnimationName();
            if (string.IsNullOrWhiteSpace(animationName))
                return;

            float sampledTime = NormalizePreviewTimeForDisplay(time, GetCurrentDuration());

            if (_isSpineMode)
            {
                if (_spineAnimationPlayer == null)
                    return;

                _spineAnimationPlayer.ChangeAnimation(animationName, _loopPlayback, 0f, 0f);
                ApplyFacingDirection();
                if (sampledTime > 0f)
                    _spineAnimationPlayer.OnUpdateAnimation(sampledTime);
                _spineAnimationPlayer.ApplyAnimationPose();
                _previewTime = NormalizePreviewTimeForDisplay(_spineAnimationPlayer._CurrentActionTime, GetCurrentDuration());
                return;
            }

            if (_spriteAnimationPlayer == null)
                return;

            SpriteSheetAnimationData animationData = FindSpriteAnimationData(animationName);
            _spriteAnimationPlayer.ChangeAnimation(animationData, 0f);
            if (sampledTime > 0f)
                _spriteAnimationPlayer.OnUpdateAnimation(sampledTime);
            ApplyFacingDirection();
            ApplySpriteFrame();
            _previewTime = NormalizePreviewTimeForDisplay(_spriteAnimationPlayer._currentActionTime, GetCurrentDuration());
        }

        private void ApplyFacingDirection()
        {
            if (_isSpineMode)
            {
                _spineAnimationPlayer?.SetFlip(_previewFacingLeft);
                _spineAnimationPlayer?.ApplyAnimationPose();
                return;
            }

            ApplySpriteFrame();
        }

        private void ApplySpriteFrame()
        {
            if (_previewSpriteRenderer == null || _spriteAnimationPlayer == null)
                return;

            _previewSpriteRenderer.sprite = _spriteAnimationPlayer.GetCurrentSprite();
            bool animationFlip = _spriteAnimationPlayer.GetCurrentFlip();
            _previewSpriteRenderer.flipX = _previewFacingLeft ? !animationFlip : animationFlip;
        }

        private void FitPreviewCamera()
        {
            if (_previewUtility == null)
                return;

            Bounds bounds = GetPreviewBounds();
            float aspect = Mathf.Max(0.1f, _previewUtility.camera.aspect);
            float verticalSize = bounds.extents.y;
            float horizontalSize = bounds.extents.x / aspect;
            float size = Mathf.Max(0.5f, Mathf.Max(verticalSize, horizontalSize) * _cameraSizeMultiplier);

            _cameraCenter = bounds.center;
            _cameraOrthographicSize = size;
            ApplyCameraState();
        }

        private void ApplyCameraState()
        {
            if (_previewUtility == null)
                return;

            _previewUtility.camera.transform.position = new Vector3(_cameraCenter.x, _cameraCenter.y, -kPreviewCameraDistance);
            _previewUtility.camera.transform.rotation = Quaternion.identity;
            _previewUtility.camera.orthographicSize = Mathf.Max(kMinCameraOrthographicSize, _cameraOrthographicSize);
        }

        private Bounds GetPreviewBounds()
        {
            Bounds bounds = BuildCapsuleBounds();
            bool hasRendererBounds = false;

            if (_previewRoot != null)
            {
                Renderer[] renderers = _previewRoot.GetComponentsInChildren<Renderer>(true);
                for (int i = 0; i < renderers.Length; i++)
                {
                    Renderer renderer = renderers[i];
                    if (renderer == null || renderer.enabled == false)
                        continue;

                    if (hasRendererBounds == false)
                    {
                        bounds = renderer.bounds;
                        hasRendererBounds = true;
                    }
                    else
                    {
                        bounds.Encapsulate(renderer.bounds);
                    }
                }
            }

            bounds.Encapsulate(BuildCapsuleBounds());
            for (int i = 0; i < _previewBoxes.Count; i++)
            {
                PreviewBox previewBox = _previewBoxes[i];
                if (previewBox == null)
                    continue;

                Bounds boxBounds = new Bounds(previewBox._localOffset, new Vector3(previewBox._size.x, previewBox._size.y, 0.1f));
                bounds.Encapsulate(boxBounds);
            }

            if (_isDrawingPreviewBox)
            {
                PreviewBox dragBox = BuildPreviewBoxFromWorldBounds(_previewBoxDragStartWorld, _previewBoxDragCurrentWorld);
                if (dragBox != null)
                    bounds.Encapsulate(new Bounds(dragBox._localOffset, new Vector3(dragBox._size.x, dragBox._size.y, 0.1f)));
            }

            return bounds;
        }

        private Bounds BuildCapsuleBounds()
        {
            CharacterInfo characterInfo = TargetCharacterInfo;
            if (characterInfo == null)
                return new Bounds(Vector3.zero, Vector3.one);

            float radius = Mathf.Max(0.01f, characterInfo._capsuleSize.x);
            float height = Mathf.Max(radius * 2f, characterInfo._capsuleSize.y);
            Vector3 center = new Vector3(0f, height * 0.5f, 0f);
            Vector3 size = new Vector3(radius * 2f, height, 0.1f);
            Bounds bounds = new Bounds(center, size);
            bounds.Expand(new Vector3(kCapsulePadding, kCapsulePadding, 0f));
            return bounds;
        }

        private void DrawCapsuleOverlay(Rect rect)
        {
            if (_previewUtility == null || TargetCharacterInfo == null)
                return;

            CharacterInfo characterInfo = TargetCharacterInfo;
            float radius = Mathf.Max(0.01f, characterInfo._capsuleSize.x);
            float height = Mathf.Max(radius * 2f, characterInfo._capsuleSize.y);
            float bodyHalfHeight = Mathf.Max(0f, (height * 0.5f) - radius);
            Vector3 capsuleCenter = new Vector3(0f, height * 0.5f, 0f);
            Vector3 topCenter = capsuleCenter + (Vector3.up * bodyHalfHeight);
            Vector3 bottomCenter = capsuleCenter - (Vector3.up * bodyHalfHeight);

            Vector2 topGui = WorldToGui(rect, topCenter);
            Vector2 bottomGui = WorldToGui(rect, bottomCenter);
            Vector2 leftTopGui = WorldToGui(rect, topCenter + (Vector3.left * radius));
            Vector2 rightTopGui = WorldToGui(rect, topCenter + (Vector3.right * radius));
            float radiusPixels = Mathf.Abs(rightTopGui.x - topGui.x);

            Handles.BeginGUI();
            Color prevColor = Handles.color;
            Handles.color = new Color(0.2f, 0.9f, 0.5f, 0.95f);

            Handles.DrawAAPolyLine(2f, leftTopGui, new Vector2(leftTopGui.x, bottomGui.y));
            Handles.DrawAAPolyLine(2f, rightTopGui, new Vector2(rightTopGui.x, bottomGui.y));
            Handles.DrawWireDisc(topGui, Vector3.forward, radiusPixels);
            Handles.DrawWireDisc(bottomGui, Vector3.forward, radiusPixels);

            Vector2 groundLeft = WorldToGui(rect, new Vector3(-radius * 1.5f, 0f, 0f));
            Vector2 groundRight = WorldToGui(rect, new Vector3(radius * 1.5f, 0f, 0f));
            Handles.color = new Color(0.95f, 0.7f, 0.2f, 0.9f);
            Handles.DrawAAPolyLine(2f, groundLeft, groundRight);

            Handles.color = prevColor;
            Handles.EndGUI();
        }

        private Vector2 WorldToGui(Rect rect, Vector3 worldPosition)
        {
            Camera camera = _previewUtility.camera;
            Vector3 viewport = camera.WorldToViewportPoint(worldPosition);
            return new Vector2(
                rect.x + (viewport.x * rect.width),
                rect.y + ((1f - viewport.y) * rect.height));
        }

        private Vector2 GuiToWorld(Rect rect, Vector2 guiPosition)
        {
            Camera camera = _previewUtility.camera;
            float viewportX = rect.width > 0f ? (guiPosition.x - rect.x) / rect.width : 0f;
            float viewportY = rect.height > 0f ? 1f - ((guiPosition.y - rect.y) / rect.height) : 0f;
            Vector3 world = camera.ViewportToWorldPoint(new Vector3(viewportX, viewportY, kPreviewCameraDistance));
            return new Vector2(world.x, world.y);
        }

        private void DrawPreviewBoxesOverlay(Rect rect)
        {
            if (_previewUtility == null)
                return;

            Handles.BeginGUI();
            Color previousColor = Handles.color;

            for (int i = 0; i < _previewBoxes.Count; i++)
            {
                DrawPreviewBox(rect, _previewBoxes[i], false);
            }

            if (_isDrawingPreviewBox)
            {
                PreviewBox dragBox = BuildPreviewBoxFromWorldBounds(_previewBoxDragStartWorld, _previewBoxDragCurrentWorld);
                if (dragBox != null)
                    DrawPreviewBox(rect, dragBox, true);
            }

            Handles.color = previousColor;
            Handles.EndGUI();
        }

        private void DrawPreviewBox(Rect rect, PreviewBox previewBox, bool isDraft)
        {
            if (previewBox == null)
                return;

            Vector2 halfSize = previewBox._size * 0.5f;
            Vector2 minWorld = previewBox._localOffset - halfSize;
            Vector2 maxWorld = previewBox._localOffset + halfSize;

            Vector2 topLeft = WorldToGui(rect, new Vector3(minWorld.x, maxWorld.y, 0f));
            Vector2 topRight = WorldToGui(rect, new Vector3(maxWorld.x, maxWorld.y, 0f));
            Vector2 bottomRight = WorldToGui(rect, new Vector3(maxWorld.x, minWorld.y, 0f));
            Vector2 bottomLeft = WorldToGui(rect, new Vector3(minWorld.x, minWorld.y, 0f));

            Handles.color = isDraft ? new Color(1f, 0.9f, 0.3f, 0.95f) : new Color(0.3f, 0.85f, 1f, 0.95f);
            Handles.DrawAAPolyLine(2f, topLeft, topRight, bottomRight, bottomLeft, topLeft);

            string label = $"Offset ({previewBox._localOffset.x:0.00}, {previewBox._localOffset.y:0.00})  Size ({previewBox._size.x:0.00}, {previewBox._size.y:0.00})";
            Vector2 labelPosition = topLeft + new Vector2(6f, -18f);
            GUI.Label(new Rect(labelPosition.x, labelPosition.y, 320f, 18f), label, EditorStyles.whiteMiniLabel);
        }

        private void ClearPreviewBoxes()
        {
            _previewBoxes.Clear();
            StopPreviewBoxInteraction();
        }

        private static Vector2 SnapVector2(Vector2 value)
        {
            return new Vector2(SnapFloat(value.x), SnapFloat(value.y));
        }

        private static float SnapFloat(float value)
        {
            return Mathf.Round(value / kPreviewBoxSnap) * kPreviewBoxSnap;
        }

        private string[] BuildCharacterNames()
        {
            if (_characterInfoData == null || _characterInfoData._characterInfos == null)
                return Array.Empty<string>();

            CharacterInfo[] infos = _characterInfoData._characterInfos;
            string[] result = new string[infos.Length];
            for (int i = 0; i < infos.Length; i++)
            {
                CharacterInfo info = infos[i];
                result[i] = info == null || string.IsNullOrWhiteSpace(info._name) ? $"Character {i}" : info._name;
            }

            return result;
        }

        private string[] GetAvailableAnimationNames()
        {
            if (_isSpineMode)
                return GetSpineAnimationNames();

            return GetSpriteAnimationNames();
        }

        private string GetSelectedAnimationName()
        {
            string[] animationNames = GetAvailableAnimationNames();
            if (animationNames.Length == 0)
                return string.Empty;

            _selectedAnimationIndex = Mathf.Clamp(_selectedAnimationIndex, 0, animationNames.Length - 1);
            return animationNames[_selectedAnimationIndex] ?? string.Empty;
        }

        private bool HasSelectedAnimation()
        {
            return string.IsNullOrWhiteSpace(GetSelectedAnimationName()) == false;
        }

        private string[] GetSpriteAnimationNames()
        {
            SpriteSheetPack spriteSheetPack = GetTargetSpriteSheetPack();
            if (spriteSheetPack == null || spriteSheetPack._spriteSheetAnimations == null)
                return Array.Empty<string>();

            SpriteSheetAnimationData[] animations = spriteSheetPack._spriteSheetAnimations;
            string[] result = new string[animations.Length];
            for (int i = 0; i < animations.Length; i++)
            {
                SpriteSheetAnimationData animationData = animations[i];
                result[i] = animationData != null && string.IsNullOrWhiteSpace(animationData._name) == false
                    ? animationData._name
                    : $"Animation {i}";
            }

            return result;
        }

        private string[] GetSpineAnimationNames()
        {
            if (_previewSkeletonAnimation == null || _previewSkeletonAnimation.Skeleton == null || _previewSkeletonAnimation.Skeleton.Data == null)
                return Array.Empty<string>();

            ExposedList<Spine.Animation> animations = _previewSkeletonAnimation.Skeleton.Data.Animations;
            if (animations == null || animations.Count == 0)
                return Array.Empty<string>();

            string[] result = new string[animations.Count];
            for (int i = 0; i < animations.Count; i++)
            {
                Spine.Animation animation = animations.Items[i];
                result[i] = animation != null ? animation.Name : $"Animation {i}";
            }

            return result;
        }

        private SpriteSheetPack GetTargetSpriteSheetPack()
        {
            CharacterInfo characterInfo = TargetCharacterInfo;
            return characterInfo != null && characterInfo._actionData != null ? characterInfo._actionData._spriteSheetPack : null;
        }

        private SpriteSheetAnimationData FindSpriteAnimationData(string animationName)
        {
            SpriteSheetPack spriteSheetPack = GetTargetSpriteSheetPack();
            if (spriteSheetPack == null || string.IsNullOrWhiteSpace(animationName))
                return null;

            return spriteSheetPack.FindAnimationData(animationName);
        }

        private float GetCurrentDuration()
        {
            string animationName = GetSelectedAnimationName();
            if (string.IsNullOrWhiteSpace(animationName))
                return 0f;

            if (_isSpineMode)
            {
                Spine.Animation animation = _spineAnimationPlayer != null ? _spineAnimationPlayer.FindAnimation(animationName) : null;
                float animationDuration = animation != null ? animation.Duration : 0f;
                return animationDuration;
            }

            SpriteSheetAnimationData animationData = FindSpriteAnimationData(animationName);
            float spriteDuration = animationData != null ? animationData.getTotalDuration() : 0f;
            return spriteDuration;
        }

        private float GetDisplayedPreviewTime(float duration)
        {
            return NormalizePreviewTimeForDisplay(_previewTime, duration);
        }

        private float NormalizePreviewTimeForDisplay(float time, float duration)
        {
            if (_loopPlayback == false)
                return time;

            if (duration <= 0f)
                return 0f;

            return Mathf.Repeat(time, duration);
        }

        private void CleanupPreview()
        {
            CleanupPreviewObjects();

            if (_previewUtility != null)
            {
                _previewUtility.Cleanup();
                _previewUtility = null;
            }
        }

        private void CleanupPreviewObjects()
        {
            if (_spineAnimationPlayer != null)
            {
                _spineAnimationPlayer.ClearRootMotionCompensation();
                _spineAnimationPlayer.Release();
                _spineAnimationPlayer = null;
            }

            _spriteAnimationPlayer = null;
            _previewSpriteRenderer = null;
            _previewSkeletonAnimation = null;
            _previewSpineAnimationDesc = null;

            if (_previewRoot != null)
            {
                DestroyImmediate(_previewRoot);
                _previewRoot = null;
            }

            _previewInstance = null;
        }
    }
}