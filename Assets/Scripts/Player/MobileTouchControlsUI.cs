using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace HotelOblivion.Player
{
    /// <summary>
    /// Pure Unity UI multi-touch input handler for Android.
    /// Place on a full-screen transparent raycast Image behind action buttons inside the Mobile Canvas.
    /// Provides a left-side floating virtual joystick with auto-sprint and a right-side swipe-to-look surface.
    /// </summary>
    public class MobileTouchControlsUI : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        private const int InvalidPointerId = int.MinValue;

        [Header("References")]
        [Tooltip("Input provider receiving mobile movement, look, and action commands.")]
        [SerializeField] private DualInputProvider inputProvider;

        [Tooltip("Root GameObject of the mobile touch UI canvas. Hidden automatically on non-mobile platforms.")]
        [SerializeField] private GameObject mobileCanvasRoot;

        [Header("Floating Virtual Joystick (Left Half)")]
        [Tooltip("Outer ring RectTransform repositioned under the player's left thumb.")]
        [SerializeField] private RectTransform joystickBackground;

        [Tooltip("Inner thumb handle RectTransform moved within joystickRadius.")]
        [SerializeField] private RectTransform joystickHandle;

        [Tooltip("Maximum drag radius in UI local units for the joystick handle.")]
        [SerializeField, Min(20f)] private float joystickRadius = 90f;

        [Tooltip("Forward normalized threshold (0-1) above which auto-sprint engages.")]
        [SerializeField, Range(0.5f, 1f)] private float autoSprintThreshold = 0.85f;

        [Tooltip("If true, hides the joystick background while the left thumb is lifted.")]
        [SerializeField] private bool hideJoystickWhenReleased = true;

        [Header("Swipe-To-Look (Right Half)")]
        [Tooltip("Multiplier converting touch drag pixels to camera look delta.")]
        [SerializeField, Min(0.01f)] private float touchSensitivity = 0.15f;

        [Header("Action Buttons (Optional)")]
        [SerializeField] private Button interactButton;
        [SerializeField] private TMP_Text interactButtonLabel;
        [SerializeField] private CanvasGroup interactButtonCanvasGroup;
        [SerializeField] private bool hideInteractWhenUnavailable = true;
        [SerializeField] private Button flashlightButton;
        [SerializeField] private Button gearButton;
        [SerializeField] private Button crouchButton;

        private int _joystickPointerId = InvalidPointerId;
        private int _lookPointerId = InvalidPointerId;
        private Vector2 _lastLookPosition;
        private Vector3 _defaultJoystickLocalPos;
        private RectTransform _joystickParentRect;
        private bool _lastMobileMode;

        private void Awake()
        {
            if (inputProvider == null)
            {
                inputProvider = FindFirstObjectByType<DualInputProvider>();
            }

            if (joystickBackground != null)
            {
                _defaultJoystickLocalPos = joystickBackground.localPosition;
                _joystickParentRect = joystickBackground.parent as RectTransform;
                if (hideJoystickWhenReleased)
                {
                    joystickBackground.gameObject.SetActive(false);
                }
            }

            SetInteractButtonVisible(false, string.Empty);
        }

        private void OnEnable()
        {
            BindButtons();
            RefreshPlatformVisibility();
        }

        private void Start()
        {
            RefreshPlatformVisibility();
        }

        private void Update()
        {
#if UNITY_EDITOR
            if (inputProvider != null && inputProvider.IsMobileMode != _lastMobileMode)
            {
                RefreshPlatformVisibility();
            }
#endif
        }

        private void OnDisable()
        {
            UnbindButtons();
            ResetTouchState();
        }

        /// <summary>
        /// Updates touch look sensitivity at runtime.
        /// </summary>
        public void SetTouchSensitivity(float sensitivity)
        {
            touchSensitivity = Mathf.Max(0.01f, sensitivity);
        }

        /// <summary>
        /// Shows or hides (or dims) the mobile Interact button based on whether an interactable is targeted.
        /// </summary>
        public void SetInteractButtonVisible(bool visible, string promptText)
        {
            if (interactButtonLabel != null)
            {
                interactButtonLabel.text = visible && !string.IsNullOrEmpty(promptText)
                    ? promptText
                    : string.Empty;
            }

            if (interactButton == null)
            {
                return;
            }

            interactButton.interactable = visible;

            if (interactButtonCanvasGroup != null)
            {
                interactButtonCanvasGroup.alpha = visible ? 1f : (hideInteractWhenUnavailable ? 0f : 0.25f);
                interactButtonCanvasGroup.blocksRaycasts = visible;
                interactButtonCanvasGroup.interactable = visible;
            }
            else if (hideInteractWhenUnavailable)
            {
                interactButton.gameObject.SetActive(visible);
            }
        }

        /// <inheritdoc />
        public void OnPointerDown(PointerEventData eventData)
        {
            if (inputProvider == null || !inputProvider.IsMobileMode || inputProvider.InputLocked)
            {
                return;
            }

            bool isLeftHalf = eventData.position.x < Screen.width * 0.5f;

            if (isLeftHalf && _joystickPointerId == InvalidPointerId)
            {
                _joystickPointerId = eventData.pointerId;
                ActivateJoystickAt(eventData);
            }
            else if (!isLeftHalf && _lookPointerId == InvalidPointerId)
            {
                _lookPointerId = eventData.pointerId;
                _lastLookPosition = eventData.position;
            }
        }

        /// <inheritdoc />
        public void OnDrag(PointerEventData eventData)
        {
            if (inputProvider == null || !inputProvider.IsMobileMode || inputProvider.InputLocked)
            {
                ResetTouchState();
                return;
            }

            if (eventData.pointerId == _joystickPointerId)
            {
                UpdateJoystickDrag(eventData);
            }
            else if (eventData.pointerId == _lookPointerId)
            {
                Vector2 delta = (eventData.position - _lastLookPosition) * touchSensitivity;
                _lastLookPosition = eventData.position;
                inputProvider.AddMobileLookDelta(delta);
            }
        }

        /// <inheritdoc />
        public void OnPointerUp(PointerEventData eventData)
        {
            if (eventData.pointerId == _joystickPointerId)
            {
                ReleaseJoystick();
            }
            else if (eventData.pointerId == _lookPointerId)
            {
                _lookPointerId = InvalidPointerId;
            }
        }

        private void RefreshPlatformVisibility()
        {
            bool isMobile = inputProvider != null && inputProvider.IsMobileMode;
            _lastMobileMode = isMobile;

            if (mobileCanvasRoot != null)
            {
                mobileCanvasRoot.SetActive(isMobile);
            }
            else
            {
                gameObject.SetActive(isMobile);
            }

            if (!isMobile)
            {
                ResetTouchState();
            }
        }

        private void ActivateJoystickAt(PointerEventData eventData)
        {
            if (joystickBackground == null)
            {
                return;
            }

            if (_joystickParentRect != null &&
                RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    _joystickParentRect,
                    eventData.position,
                    eventData.pressEventCamera,
                    out Vector2 localPoint))
            {
                joystickBackground.localPosition = new Vector3(localPoint.x, localPoint.y, 0f);
            }

            joystickBackground.gameObject.SetActive(true);

            if (joystickHandle != null)
            {
                joystickHandle.localPosition = Vector3.zero;
            }

            inputProvider.SetMobileMove(Vector2.zero);
            inputProvider.SetMobileSprint(false);
        }

        private void UpdateJoystickDrag(PointerEventData eventData)
        {
            if (joystickBackground == null)
            {
                return;
            }

            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    joystickBackground,
                    eventData.position,
                    eventData.pressEventCamera,
                    out Vector2 localOffset))
            {
                return;
            }

            Vector2 clampedOffset = Vector2.ClampMagnitude(localOffset, joystickRadius);
            if (joystickHandle != null)
            {
                joystickHandle.localPosition = new Vector3(clampedOffset.x, clampedOffset.y, 0f);
            }

            Vector2 normalized = clampedOffset / joystickRadius;
            inputProvider.SetMobileMove(normalized);
            inputProvider.SetMobileSprint(normalized.y >= autoSprintThreshold);
        }

        private void ReleaseJoystick()
        {
            _joystickPointerId = InvalidPointerId;

            if (joystickHandle != null)
            {
                joystickHandle.localPosition = Vector3.zero;
            }

            if (joystickBackground != null)
            {
                joystickBackground.localPosition = _defaultJoystickLocalPos;
                if (hideJoystickWhenReleased)
                {
                    joystickBackground.gameObject.SetActive(false);
                }
            }

            if (inputProvider != null)
            {
                inputProvider.SetMobileMove(Vector2.zero);
                inputProvider.SetMobileSprint(false);
            }
        }

        private void ResetTouchState()
        {
            if (_joystickPointerId != InvalidPointerId)
            {
                ReleaseJoystick();
            }

            _lookPointerId = InvalidPointerId;
        }

        private void BindButtons()
        {
            if (interactButton != null) interactButton.onClick.AddListener(HandleInteractClicked);
            if (flashlightButton != null) flashlightButton.onClick.AddListener(HandleFlashlightClicked);
            if (gearButton != null) gearButton.onClick.AddListener(HandleGearClicked);
            if (crouchButton != null) crouchButton.onClick.AddListener(HandleCrouchClicked);
        }

        private void UnbindButtons()
        {
            if (interactButton != null) interactButton.onClick.RemoveListener(HandleInteractClicked);
            if (flashlightButton != null) flashlightButton.onClick.RemoveListener(HandleFlashlightClicked);
            if (gearButton != null) gearButton.onClick.RemoveListener(HandleGearClicked);
            if (crouchButton != null) crouchButton.onClick.RemoveListener(HandleCrouchClicked);
        }

        private void HandleInteractClicked()
        {
            inputProvider?.TriggerMobileInteract();
        }

        private void HandleFlashlightClicked()
        {
            inputProvider?.TriggerMobileFlashlight();
        }

        private void HandleGearClicked()
        {
            inputProvider?.TriggerMobileGear();
        }

        private void HandleCrouchClicked()
        {
            inputProvider?.ToggleMobileCrouch();
        }
    }
}
