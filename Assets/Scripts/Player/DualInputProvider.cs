using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace HotelOblivion.Player
{
    /// <summary>
    /// Unified input provider for Windows PC (Unity Input System) and Android touch controls.
    /// Creates all PC <see cref="InputAction"/> bindings programmatically to avoid external asset breakage.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class DualInputProvider : MonoBehaviour
    {
        [Header("Platform Mode")]
        [Tooltip("When enabled in the Unity Editor, forces mobile touch input mode for testing.")]
        [SerializeField] private bool forceMobileControlsInEditor;

        [Header("PC Look Settings")]
        [Tooltip("Multiplier applied to raw mouse delta input on PC.")]
        [SerializeField, Min(0.01f)] private float mouseSensitivity = 0.15f;

        [Header("PC Crouch Behavior")]
        [Tooltip("If true, pressing Left Ctrl or C toggles crouch on PC. If false, crouch is held.")]
        [SerializeField] private bool crouchToggleOnPC;

        [Header("Lock State")]
        [Tooltip("When true, gameplay movement/look/action inputs are suppressed and cursor is unlocked on PC.")]
        [SerializeField] private bool inputLocked;

        /// <summary>
        /// Current normalized movement input vector (X = strafe, Y = forward).
        /// </summary>
        public Vector2 MoveInput { get; private set; }

        /// <summary>
        /// Current frame look delta input (already scaled by mouse or touch sensitivity).
        /// </summary>
        public Vector2 LookInput { get; private set; }

        /// <summary>
        /// True while the player is actively requesting sprint.
        /// </summary>
        public bool IsSprinting { get; private set; }

        /// <summary>
        /// True while the player is requesting crouch.
        /// </summary>
        public bool IsCrouching { get; private set; }

        /// <summary>
        /// True when running on a mobile platform, or when <see cref="forceMobileControlsInEditor"/> is enabled in the Editor.
        /// </summary>
        public bool IsMobileMode
        {
            get
            {
#if UNITY_EDITOR
                return Application.isMobilePlatform || forceMobileControlsInEditor;
#else
                return Application.isMobilePlatform;
#endif
            }
        }

        /// <summary>
        /// True when player gameplay input is currently locked (e.g., pause menu or cutscene).
        /// </summary>
        public bool InputLocked => inputLocked;

        /// <summary>
        /// Adjustable mouse sensitivity multiplier for PC look input.
        /// </summary>
        public float MouseSensitivity
        {
            get => mouseSensitivity;
            set => mouseSensitivity = Mathf.Max(0.01f, value);
        }

        /// <summary>
        /// Fired when the player presses Interact (E on PC or Interact button on mobile).
        /// </summary>
        public event Action OnInteractPressed;

        /// <summary>
        /// Fired when the player presses Flashlight toggle (F on PC or Flashlight button on mobile).
        /// </summary>
        public event Action OnFlashlightPressed;

        /// <summary>
        /// Fired when the player presses Watch/Notepad toggle (Tab on PC or Gear button on mobile).
        /// </summary>
        public event Action OnGearTogglePressed;

        /// <summary>
        /// Fired when the player presses Pause / Cursor Unlock (Escape on PC).
        /// </summary>
        public event Action OnPausePressed;

        private InputAction _moveAction;
        private InputAction _lookAction;
        private InputAction _sprintAction;
        private InputAction _crouchAction;
        private InputAction _interactAction;
        private InputAction _flashlightAction;
        private InputAction _gearToggleAction;
        private InputAction _pauseAction;

        private Vector2 _mobileMoveInput;
        private Vector2 _pendingMobileLookDelta;
        private bool _mobileSprinting;
        private bool _mobileCrouching;
        private bool _pcCrouching;
        private bool _wasMobileMode;

        private void Awake()
        {
            CreateInputActions();
            _wasMobileMode = IsMobileMode;
        }

        private void OnEnable()
        {
            SubscribeActions();
            EnableActions();
            ApplyCursorState();
        }

        private void Start()
        {
            ApplyCursorState();
        }

        private void OnDisable()
        {
            UnsubscribeActions();
            DisableActions();
        }

        private void OnDestroy()
        {
            DisposeActions();
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (hasFocus)
            {
                ApplyCursorState();
            }
        }

        private void Update()
        {
            bool isMobile = IsMobileMode;
            if (isMobile != _wasMobileMode)
            {
                _wasMobileMode = isMobile;
                _mobileMoveInput = Vector2.zero;
                _pendingMobileLookDelta = Vector2.zero;
                _mobileSprinting = false;
                ApplyCursorState();
            }

            if (inputLocked)
            {
                MoveInput = Vector2.zero;
                LookInput = Vector2.zero;
                IsSprinting = false;
                _pendingMobileLookDelta = Vector2.zero;
                return;
            }

            if (isMobile)
            {
                MoveInput = Vector2.ClampMagnitude(_mobileMoveInput, 1f);
                LookInput = _pendingMobileLookDelta;
                _pendingMobileLookDelta = Vector2.zero;
                IsSprinting = _mobileSprinting && MoveInput.y > 0.1f;
                IsCrouching = _mobileCrouching;
            }
            else
            {
                HandlePcCursorRelockClick();

                MoveInput = Vector2.ClampMagnitude(_moveAction.ReadValue<Vector2>(), 1f);
                Vector2 rawMouseDelta = _lookAction.ReadValue<Vector2>();
                LookInput = Cursor.lockState == CursorLockMode.Locked
                    ? rawMouseDelta * mouseSensitivity
                    : Vector2.zero;

                bool crouchHeld = _crouchAction.IsPressed();
                IsCrouching = crouchToggleOnPC ? _pcCrouching : crouchHeld;
                IsSprinting = _sprintAction.IsPressed() && !IsCrouching && MoveInput.y > 0.1f;
            }
        }

        /// <summary>
        /// Locks or unlocks player gameplay input and updates PC cursor lock state accordingly.
        /// </summary>
        public void SetInputLocked(bool locked)
        {
            inputLocked = locked;
            if (locked)
            {
                MoveInput = Vector2.zero;
                LookInput = Vector2.zero;
                IsSprinting = false;
                _pendingMobileLookDelta = Vector2.zero;
            }

            ApplyCursorState();
        }

        /// <summary>
        /// Updates PC mouse look sensitivity.
        /// </summary>
        public void SetMouseSensitivity(float sensitivity)
        {
            MouseSensitivity = sensitivity;
        }

        /// <summary>
        /// Sets movement input from the mobile virtual joystick.
        /// </summary>
        public void SetMobileMove(Vector2 move)
        {
            _mobileMoveInput = Vector2.ClampMagnitude(move, 1f);
        }

        /// <summary>
        /// Accumulates look delta from the mobile touch-look panel for consumption on the next update.
        /// </summary>
        public void AddMobileLookDelta(Vector2 delta)
        {
            if (inputLocked)
            {
                return;
            }

            _pendingMobileLookDelta += delta;
        }

        /// <summary>
        /// Sets sprint intent from the mobile virtual joystick auto-sprint threshold.
        /// </summary>
        public void SetMobileSprint(bool sprinting)
        {
            _mobileSprinting = sprinting;
        }

        /// <summary>
        /// Toggles crouched state from the mobile Crouch button.
        /// </summary>
        public void ToggleMobileCrouch()
        {
            if (inputLocked)
            {
                return;
            }

            _mobileCrouching = !_mobileCrouching;
            if (_mobileCrouching)
            {
                _mobileSprinting = false;
            }
        }

        /// <summary>
        /// Triggers an Interact action from the mobile Interact button.
        /// </summary>
        public void TriggerMobileInteract()
        {
            if (inputLocked)
            {
                return;
            }

            OnInteractPressed?.Invoke();
        }

        /// <summary>
        /// Triggers a Flashlight toggle action from the mobile Flashlight button.
        /// </summary>
        public void TriggerMobileFlashlight()
        {
            if (inputLocked)
            {
                return;
            }

            OnFlashlightPressed?.Invoke();
        }

        /// <summary>
        /// Triggers the Watch/Notepad toggle action from the mobile Gear button.
        /// </summary>
        public void TriggerMobileGear()
        {
            if (inputLocked)
            {
                return;
            }

            OnGearTogglePressed?.Invoke();
        }

        private void HandlePcCursorRelockClick()
        {
            if (Cursor.lockState != CursorLockMode.Locked &&
                Mouse.current != null &&
                Mouse.current.leftButton.wasPressedThisFrame)
            {
                ApplyCursorState();
            }
        }

        private void ApplyCursorState()
        {
            bool shouldUnlock = IsMobileMode || inputLocked;
            Cursor.lockState = shouldUnlock ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = shouldUnlock;
        }

        private void CreateInputActions()
        {
            _moveAction = new InputAction(name: "Move", type: InputActionType.Value, expectedControlType: "Vector2");
            _moveAction.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w")
                .With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a")
                .With("Right", "<Keyboard>/d");

            _lookAction = new InputAction(name: "Look", type: InputActionType.Value, binding: "<Mouse>/delta", expectedControlType: "Vector2");
            _sprintAction = new InputAction(name: "Sprint", type: InputActionType.Button, binding: "<Keyboard>/leftShift");

            _crouchAction = new InputAction(name: "Crouch", type: InputActionType.Button);
            _crouchAction.AddBinding("<Keyboard>/leftCtrl");
            _crouchAction.AddBinding("<Keyboard>/c");

            _interactAction = new InputAction(name: "Interact", type: InputActionType.Button, binding: "<Keyboard>/e");
            _flashlightAction = new InputAction(name: "Flashlight", type: InputActionType.Button, binding: "<Keyboard>/f");
            _gearToggleAction = new InputAction(name: "ToggleGear", type: InputActionType.Button, binding: "<Keyboard>/tab");
            _pauseAction = new InputAction(name: "Pause", type: InputActionType.Button, binding: "<Keyboard>/escape");
        }

        private void SubscribeActions()
        {
            _crouchAction.performed += HandleCrouchPerformed;
            _interactAction.performed += HandleInteractPerformed;
            _flashlightAction.performed += HandleFlashlightPerformed;
            _gearToggleAction.performed += HandleGearPerformed;
            _pauseAction.performed += HandlePausePerformed;
        }

        private void UnsubscribeActions()
        {
            if (_crouchAction != null) _crouchAction.performed -= HandleCrouchPerformed;
            if (_interactAction != null) _interactAction.performed -= HandleInteractPerformed;
            if (_flashlightAction != null) _flashlightAction.performed -= HandleFlashlightPerformed;
            if (_gearToggleAction != null) _gearToggleAction.performed -= HandleGearPerformed;
            if (_pauseAction != null) _pauseAction.performed -= HandlePausePerformed;
        }

        private void EnableActions()
        {
            _moveAction?.Enable();
            _lookAction?.Enable();
            _sprintAction?.Enable();
            _crouchAction?.Enable();
            _interactAction?.Enable();
            _flashlightAction?.Enable();
            _gearToggleAction?.Enable();
            _pauseAction?.Enable();
        }

        private void DisableActions()
        {
            _moveAction?.Disable();
            _lookAction?.Disable();
            _sprintAction?.Disable();
            _crouchAction?.Disable();
            _interactAction?.Disable();
            _flashlightAction?.Disable();
            _gearToggleAction?.Disable();
            _pauseAction?.Disable();
        }

        private void DisposeActions()
        {
            _moveAction?.Dispose();
            _lookAction?.Dispose();
            _sprintAction?.Dispose();
            _crouchAction?.Dispose();
            _interactAction?.Dispose();
            _flashlightAction?.Dispose();
            _gearToggleAction?.Dispose();
            _pauseAction?.Dispose();
        }

        private void HandleCrouchPerformed(InputAction.CallbackContext _)
        {
            if (inputLocked || IsMobileMode || !crouchToggleOnPC)
            {
                return;
            }

            _pcCrouching = !_pcCrouching;
        }

        private void HandleInteractPerformed(InputAction.CallbackContext _)
        {
            if (inputLocked || IsMobileMode)
            {
                return;
            }

            OnInteractPressed?.Invoke();
        }

        private void HandleFlashlightPerformed(InputAction.CallbackContext _)
        {
            if (inputLocked || IsMobileMode)
            {
                return;
            }

            OnFlashlightPressed?.Invoke();
        }

        private void HandleGearPerformed(InputAction.CallbackContext _)
        {
            if (inputLocked || IsMobileMode)
            {
                return;
            }

            OnGearTogglePressed?.Invoke();
        }

        private void HandlePausePerformed(InputAction.CallbackContext _)
        {
            if (!IsMobileMode)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }

            OnPausePressed?.Invoke();
        }
    }
}
