using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections.Generic;

namespace GameFramework
{
    public class InputActorComponent : ActorComponentBase
    {
        private const float kButtonTriggerBufferDuration = 0.1f;

        public override ActorComponentType GetActorComponentType() => ActorComponentType.Input;

        private InputActionAsset _inputActionAsset;
        private InputActionMap _playerActionMap;
        private bool _gameplayInputEnabled = true;
        
        private Dictionary<string, InputAction> _cachedActions = new Dictionary<string, InputAction>();
        private readonly Dictionary<string, float> _pressStartTimes = new Dictionary<string, float>();
        private readonly Dictionary<string, float> _bufferedTriggerExpireTimes = new Dictionary<string, float>();
        private readonly List<string> _expiredBufferedActions = new List<string>();
        private float _moveInputStartTime = -1f;

        public bool _inversInput = false;
        public bool GameplayInputEnabled => _gameplayInputEnabled;

        public void SetInputActionAsset(InputActionAsset inputActionAsset)
        {
            if (_inputActionAsset != null)
            {
                DisableInput();
            }

            _inputActionAsset = inputActionAsset;
            _playerActionMap = null;
            _cachedActions.Clear();
            ClearBufferedButtonTriggers();
            
            if (_inputActionAsset != null)
            {
                _playerActionMap = _inputActionAsset.FindActionMap("Player");
                
                if (_playerActionMap == null)
                {
#if UNITY_EDITOR
                    DebugUtill.Assert(false, "Player ActionMap�� ã�� �� �����ϴ�!");
#endif
                    return;
                }

                EnableInput();
            }
        }

        public override void OnComponentAdded()
        {
            ResetRuntimeInputState();
        }

        public override void OnActorCreated()
        {
            ResetRuntimeInputState();
        }

        public override void OnInitialize()
        {
            _inputActionAsset = null;
            _playerActionMap = null;
            _gameplayInputEnabled = true;
            _inversInput = false;
            ResetRuntimeInputState();
        }

        public override void OnRelease()
        {
            DisableInput();
            ResetRuntimeInputState();
        }

        public override void OnPreUpdateFrame(float deltaTime)
        {
            UpdateBufferedTriggerInputs();
        }

        private void EnableInput()
        {
            if (_playerActionMap != null && !_playerActionMap.enabled)
            {
                _playerActionMap.Enable();
            }
        }

        private void DisableInput()
        {
            if (_playerActionMap != null && _playerActionMap.enabled)
            {
                _playerActionMap.Disable();
            }
        }

        private InputAction GetCachedAction(string actionName)
        {
            if (_playerActionMap == null)
                return null;

            if (_cachedActions.TryGetValue(actionName, out InputAction cachedAction))
            {
                return cachedAction;
            }

            InputAction action = _playerActionMap.FindAction(actionName);
            if (action != null)
            {
                _cachedActions[actionName] = action;
            }
            
            return action;
        }

        public void SetGameplayInputEnabled(bool enabled)
        {
            if (_gameplayInputEnabled == enabled)
                return;

            _gameplayInputEnabled = enabled;
            _pressStartTimes.Clear();
            ClearBufferedButtonTriggers();
            _moveInputStartTime = -1f;
        }

        public bool IsButtonTriggered(string actionName)
        {
            if (!_gameplayInputEnabled)
                return false;

            InputAction action = GetCachedAction(actionName);
            if (action == null)
                return false;

            return ConsumeBufferedTriggerInput(actionName);
        }

        public bool HasBufferedButtonTrigger(string actionName)
        {
            if (_gameplayInputEnabled == false)
                return false;

            InputAction action = GetCachedAction(actionName);
            if (action == null)
                return false;

            return HasValidBufferedTriggerInput(actionName);
        }

        public void ClearBufferedButtonTriggers()
        {
            _bufferedTriggerExpireTimes.Clear();
            _expiredBufferedActions.Clear();
        }

        public bool IsButtonReleased(string actionName)
        {
            if (!_gameplayInputEnabled)
                return false;

            InputAction action = GetCachedAction(actionName);
            if (action == null)
                return false;

            bool releasedThisFrame = action.WasReleasedThisFrame();
            if (releasedThisFrame)
                _pressStartTimes.Remove(actionName);

            return releasedThisFrame;
        }

        public bool IsButtonPressed(string actionName)
        {
            if (!_gameplayInputEnabled)
                return false;

            InputAction action = GetCachedAction(actionName);
            if (action == null)
                return false;

            bool pressed = action.IsPressed();
            if (pressed)
            {
                if (_pressStartTimes.ContainsKey(actionName) == false)
                    _pressStartTimes[actionName] = Time.time;
            }
            else
            {
                _pressStartTimes.Remove(actionName);
            }

            return pressed;
        }

        public float GetButtonPressDuration(string actionName)
        {
            if (!_gameplayInputEnabled)
                return 0f;

            InputAction action = GetCachedAction(actionName);
            if (action == null)
                return 0f;

            if (!action.IsPressed())
            {
                _pressStartTimes.Remove(actionName);
                return 0f;
            }

            if (_pressStartTimes.TryGetValue(actionName, out float startTime) == false)
            {
                startTime = Time.time;
                _pressStartTimes[actionName] = startTime;
            }

            return Mathf.Max(0f, Time.time - startTime);
        }

        public bool IsButtonPressedFor(string actionName, float seconds)
        {
            if (seconds <= 0f)
                return IsButtonPressed(actionName);

            return GetButtonPressDuration(actionName) >= seconds;
        }

        public float GetValueFloat(string actionName)
        {
            if (!_gameplayInputEnabled)
                return 0f;

            InputAction action = GetCachedAction(actionName);
            if (action == null)
                return 0f;

            return action.ReadValue<float>();
        }

        public Vector2 GetInputAxis()
        {
            if (!_gameplayInputEnabled)
                return Vector2.zero;

            Vector2 axis = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
            if(_inversInput)
                axis = -axis;

            return axis;
        }

        public float GetMoveInputDuration(float threshold = 0.1f)
        {
            float horizontal = GetInputAxis().x;
            if (Mathf.Abs(horizontal) > threshold)
            {
                if (_moveInputStartTime < 0f)
                    _moveInputStartTime = Time.time;
                return Mathf.Max(0f, Time.time - _moveInputStartTime);
            }

            _moveInputStartTime = -1f;
            return 0f;
        }

        public bool HasMoveInputFor(float seconds, float threshold = 0.1f)
        {
            if (seconds <= 0f)
                return Mathf.Abs(GetInputAxis().x) > threshold;

            return GetMoveInputDuration(threshold) >= seconds;
        }

        public Vector2 GetValueVector2(string actionName)
        {
            if (!_gameplayInputEnabled)
                return Vector2.zero;

            InputAction action = GetCachedAction(actionName);
            if (action == null)
                return Vector2.zero;

            return action.ReadValue<Vector2>();
        }

        public bool HasValueFloat(string actionName, float threshold = 0.1f)
        {
            float value = GetValueFloat(actionName);
            return Mathf.Abs(value) > threshold;
        }

        public bool HasValueVector2(string actionName, float threshold = 0.1f)
        {
            Vector2 value = GetValueVector2(actionName);
            return value.sqrMagnitude > threshold * threshold;
        }
        public bool IsActionEnabled(string actionName)
        {
            InputAction action = GetCachedAction(actionName);
            return action != null && action.enabled;
        }
        public InputActionPhase GetActionPhase(string actionName)
        {
            InputAction action = GetCachedAction(actionName);
            if (action == null)
                return InputActionPhase.Disabled;

            return action.phase;
        }

        private void UpdateBufferedTriggerInputs()
        {
            RemoveExpiredBufferedTriggerInputs();

            if (_gameplayInputEnabled == false || _playerActionMap == null || _playerActionMap.enabled == false)
                return;

            foreach (InputAction action in _playerActionMap.actions)
            {
                if (action == null)
                    continue;

                if (action.WasPressedThisFrame())
                    _bufferedTriggerExpireTimes[action.name] = Time.time + kButtonTriggerBufferDuration;
            }
        }

        private void ResetRuntimeInputState()
        {
            _cachedActions.Clear();
            _pressStartTimes.Clear();
            ClearBufferedButtonTriggers();
            _moveInputStartTime = -1f;
        }

        private void RemoveExpiredBufferedTriggerInputs()
        {
            if (_bufferedTriggerExpireTimes.Count == 0)
                return;

            _expiredBufferedActions.Clear();

            foreach (KeyValuePair<string, float> pair in _bufferedTriggerExpireTimes)
            {
                if (pair.Value > Time.time)
                    continue;

                _expiredBufferedActions.Add(pair.Key);
            }

            for (int i = 0; i < _expiredBufferedActions.Count; i++)
            {
                _bufferedTriggerExpireTimes.Remove(_expiredBufferedActions[i]);
            }

            _expiredBufferedActions.Clear();
        }

        private bool ConsumeBufferedTriggerInput(string actionName)
        {
            if (HasValidBufferedTriggerInput(actionName) == false)
                return false;

            _bufferedTriggerExpireTimes.Remove(actionName);
            _pressStartTimes[actionName] = Time.time;
            return true;
        }

        private bool HasValidBufferedTriggerInput(string actionName)
        {
            if (_bufferedTriggerExpireTimes.TryGetValue(actionName, out float expireTime) == false)
                return false;

            if (expireTime > Time.time)
                return true;

            _bufferedTriggerExpireTimes.Remove(actionName);
            return false;
        }
    }
}
