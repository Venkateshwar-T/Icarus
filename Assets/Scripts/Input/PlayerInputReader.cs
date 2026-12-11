using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.Utilities;
using InputTouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace Icarus.Input
{
    /// <summary>
    /// Reads horizontal steering intent from Gameplay actions (keyboard/gamepad) and split-screen touch halves.
    /// </summary>
    [DisallowMultipleComponent]
    public class PlayerInputReader : MonoBehaviour
    {
        private const int MaxTrackedIgnoredTouches = 10;

        [SerializeField] private InputActionAsset inputActions;
        [SerializeField] private string gameplayMapName = "Gameplay";
        [SerializeField] private string moveActionName = "Move";

        private readonly int[] _ignoredUiTouchIds = new int[MaxTrackedIgnoredTouches];
        private int _ignoredTouchCount;
        private InputActionMap _gameplayMap;
        private InputAction _moveAction;
        private bool _isInputEnabled = true;
        private bool _usingProjectWideActions;

        public float HorizontalInput { get; private set; }
        public bool InputEnabled => _isInputEnabled;

        private void Awake()
        {
            ResolveActions();
        }

        private void OnEnable()
        {
            if (_gameplayMap == null)
            {
                ResolveActions();
            }

            if (_gameplayMap != null)
            {
                _gameplayMap.Enable();
            }
        }

        private void OnDisable()
        {
            if (!_usingProjectWideActions && _gameplayMap != null)
            {
                _gameplayMap.Disable();
            }

            _ignoredTouchCount = 0;
            HorizontalInput = 0f;
        }

        private void Update()
        {
            if (!_isInputEnabled)
            {
                HorizontalInput = 0f;
                return;
            }

            float actionX = 0f;
            if (_moveAction != null)
            {
                Vector2 move = _moveAction.ReadValue<Vector2>();
                actionX = Mathf.Clamp(move.x, -1f, 1f);
            }

            if (Mathf.Abs(actionX) > 0.01f)
            {
                HorizontalInput = actionX;
                return;
            }

            HorizontalInput = EvaluateSplitScreenTouch();
        }

        /// <summary>
        /// Assigns an InputActionAsset at runtime (useful for tests) and re-resolves actions.
        /// </summary>
        public void SetInputActions(InputActionAsset asset)
        {
            if (!_usingProjectWideActions && _gameplayMap != null)
            {
                _gameplayMap.Disable();
            }

            inputActions = asset;
            _gameplayMap = null;
            _moveAction = null;

            ResolveActions();

            if (isActiveAndEnabled && _gameplayMap != null)
            {
                _gameplayMap.Enable();
            }
        }

        /// <summary>
        /// Enables or disables gameplay input delivery without disabling the component.
        /// </summary>
        public void SetInputEnabled(bool enabledState)
        {
            _isInputEnabled = enabledState;
            if (!enabledState)
            {
                _ignoredTouchCount = 0;
                HorizontalInput = 0f;
            }
        }

        public static float EvaluateHorizontalForScreenPosition(float screenX, float screenWidth)
        {
            float width = screenWidth > 1f ? screenWidth : 1080f;
            return screenX < width * 0.5f ? -1f : 1f;
        }

        private float EvaluateSplitScreenTouch()
        {
            Touchscreen touchscreen = Touchscreen.current;
            if (touchscreen == null)
            {
                _ignoredTouchCount = 0;
                return 0f;
            }

            ReadOnlyArray<TouchControl> touches = touchscreen.touches;
            bool anyPressed = false;
            double latestStartTime = double.MinValue;
            bool hasSteerTouch = false;
            float latestX = 0f;

            for (int i = 0; i < touches.Count; i++)
            {
                TouchControl touch = touches[i];
                bool pressed = touch.press.isPressed;
                int touchId = touch.touchId.ReadValue();
                InputTouchPhase phase = touch.phase.ReadValue();

                if (!pressed || phase == InputTouchPhase.Ended || phase == InputTouchPhase.Canceled || phase == InputTouchPhase.None)
                {
                    RemoveIgnoredTouch(touchId);
                    continue;
                }

                anyPressed = true;

                if (phase == InputTouchPhase.Began && EventSystem.current != null && EventSystem.current.IsPointerOverGameObject(touchId))
                {
                    AddIgnoredTouch(touchId);
                    continue;
                }

                if (IsTouchIgnored(touchId))
                {
                    continue;
                }

                double startTime = touch.startTime.ReadValue();
                if (!hasSteerTouch || startTime >= latestStartTime)
                {
                    latestStartTime = startTime;
                    latestX = touch.position.ReadValue().x;
                    hasSteerTouch = true;
                }
            }

            if (!anyPressed)
            {
                _ignoredTouchCount = 0;
            }

            return hasSteerTouch ? EvaluateHorizontalForScreenPosition(latestX, Screen.width) : 0f;
        }

        private void AddIgnoredTouch(int touchId)
        {
            if (IsTouchIgnored(touchId) || _ignoredTouchCount >= MaxTrackedIgnoredTouches)
            {
                return;
            }

            _ignoredUiTouchIds[_ignoredTouchCount++] = touchId;
        }

        private void RemoveIgnoredTouch(int touchId)
        {
            for (int i = _ignoredTouchCount - 1; i >= 0; i--)
            {
                if (_ignoredUiTouchIds[i] == touchId)
                {
                    _ignoredUiTouchIds[i] = _ignoredUiTouchIds[_ignoredTouchCount - 1];
                    _ignoredTouchCount--;
                }
            }
        }

        private bool IsTouchIgnored(int touchId)
        {
            for (int i = 0; i < _ignoredTouchCount; i++)
            {
                if (_ignoredUiTouchIds[i] == touchId)
                {
                    return true;
                }
            }

            return false;
        }

        private void ResolveActions()
        {
            InputActionAsset sourceAsset = inputActions != null ? inputActions : InputSystem.actions;
            _usingProjectWideActions = inputActions == null && InputSystem.actions != null;

            if (sourceAsset == null)
            {
                Debug.LogError($"{nameof(PlayerInputReader)} on '{name}' has no InputActionAsset assigned and no project-wide InputSystem.actions configured.", this);
                return;
            }

            _gameplayMap = sourceAsset.FindActionMap(gameplayMapName, throwIfNotFound: false);
            if (_gameplayMap == null)
            {
                Debug.LogError($"{nameof(PlayerInputReader)} could not find action map '{gameplayMapName}' in '{sourceAsset.name}'.", this);
                return;
            }

            _moveAction = _gameplayMap.FindAction(moveActionName, throwIfNotFound: false);
            if (_moveAction == null)
            {
                Debug.LogError($"{nameof(PlayerInputReader)} could not find '{moveActionName}' in map '{gameplayMapName}'.", this);
            }
        }
    }
}
