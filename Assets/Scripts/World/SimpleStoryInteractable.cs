using System;
using HotelOblivion.Core;
using HotelOblivion.Player;
using HotelOblivion.Story;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

namespace HotelOblivion.World
{
    /// <summary>
    /// Reusable physical prop interactable supporting instant taps, hold-to-complete cranking,
    /// and two-step smash-and-grab interactions (e.g., Room 106 Glass Reliquary).
    /// </summary>
    [DefaultExecutionOrder(-20)]
    public class SimpleStoryInteractable : MonoBehaviour, IInteractable
    {
        /// <summary>
        /// Interaction gesture style for this story prop.
        /// </summary>
        public enum InteractionStyle
        {
            InstantTap,
            HoldToComplete,
            TwoStepBreakAndGrab
        }

        [Header("Core Settings")]
        [SerializeField] private InteractionStyle style = InteractionStyle.InstantTap;
        [SerializeField] private string promptText = "Interact";
        [SerializeField] private bool startsActive = true;
        [SerializeField] private bool singleUse = true;

        [Header("HoldToComplete Settings")]
        [SerializeField, Min(0.2f)] private float holdDuration = 2.0f;
        [SerializeField] private string holdProgressLabel = "Cranking Switch";

        [Header("TwoStepBreakAndGrab Settings")]
        [SerializeField] private string step1Prompt = "Smash Glass";
        [SerializeField] private string step1CooldownPrompt = "Glass Shattering...";
        [SerializeField] private string step2Prompt = "Grab Brass Ward";
        [SerializeField, Min(0.1f)] private float breakCooldown = 1.5f;
        [SerializeField] private GameObject glassMesh;

        [Header("Events")]
        [SerializeField] private UnityEvent onInteracted;

        /// <summary>
        /// Fired when the interaction fully completes (after hold finishes or step 2 grab).
        /// </summary>
        public event Action<SimpleStoryInteractable> OnCompleted;

        /// <summary>
        /// True after a two-step interactable's glass has been smashed and cooldown finished.
        /// </summary>
        public bool IsStepTwoReady => _stepIndex == 1 && _cooldownTimer <= 0f;

        /// <summary>
        /// True while the interactable can currently be used by the player.
        /// </summary>
        public bool IsActive => _isActive && !_isCompleted;

        /// <inheritdoc />
        public string InteractionPrompt
        {
            get
            {
                if (!string.IsNullOrEmpty(_promptOverride))
                {
                    return _promptOverride;
                }

                if (style == InteractionStyle.HoldToComplete && _isHolding && holdDuration > 0f)
                {
                    int percent = Mathf.Clamp(Mathf.RoundToInt((_holdElapsed / holdDuration) * 100f), 0, 100);
                    return $"{holdProgressLabel}... {percent}%";
                }

                if (style == InteractionStyle.TwoStepBreakAndGrab)
                {
                    if (_stepIndex == 0)
                    {
                        return step1Prompt;
                    }

                    return _cooldownTimer > 0f ? step1CooldownPrompt : step2Prompt;
                }

                return promptText;
            }
        }

        private bool _isActive;
        private bool _isCompleted;
        private string _promptOverride;

        private bool _isHolding;
        private float _holdElapsed;

        private int _stepIndex;
        private float _cooldownTimer;

        private DualInputProvider _inputProvider;
        private InteractionDetector _interactionDetector;
        private bool _subscribedToRewind;

        private void Awake()
        {
            _inputProvider = FindFirstObjectByType<DualInputProvider>();
            _interactionDetector = FindFirstObjectByType<InteractionDetector>();
            ResetInteractable();
        }

        private void OnEnable()
        {
            TrySubscribeRewind();
        }

        private void Start()
        {
            TrySubscribeRewind();
        }

        private void OnDisable()
        {
            UnsubscribeRewind();
        }

        private void Update()
        {
            if (_cooldownTimer > 0f)
            {
                _cooldownTimer = Mathf.Max(0f, _cooldownTimer - Time.deltaTime);
            }

            if (style == InteractionStyle.HoldToComplete && _isHolding && _isActive && !_isCompleted)
            {
                UpdateHoldProgress();
            }
        }

        /// <inheritdoc />
        public bool CanInteract(GameObject interactor)
        {
            if (!_isActive || _isCompleted || interactor == null || !gameObject.activeInHierarchy)
            {
                return false;
            }

            if (style == InteractionStyle.TwoStepBreakAndGrab && _stepIndex == 1 && _cooldownTimer > 0f)
            {
                return false;
            }

            return true;
        }

        /// <inheritdoc />
        public void Interact(GameObject interactor)
        {
            if (!CanInteract(interactor))
            {
                return;
            }

            if (style == InteractionStyle.InstantTap)
            {
                CompleteInteraction();
            }
            else if (style == InteractionStyle.HoldToComplete)
            {
                _isHolding = true;
            }
            else if (style == InteractionStyle.TwoStepBreakAndGrab)
            {
                if (_stepIndex == 0)
                {
                    _stepIndex = 1;
                    _cooldownTimer = breakCooldown;
                    if (glassMesh != null)
                    {
                        glassMesh.SetActive(false);
                    }
                }
                else if (_cooldownTimer <= 0f)
                {
                    CompleteInteraction();
                }
            }
        }

        /// <summary>
        /// Enables or disables interaction availability for this prop.
        /// </summary>
        public void SetInteractableActive(bool active)
        {
            _isActive = active;
            if (!active)
            {
                _isHolding = false;
                _holdElapsed = 0f;
            }
        }

        /// <summary>
        /// Temporarily overrides the displayed interaction prompt. Pass null or empty to restore default.
        /// </summary>
        public void SetPromptOverride(string text)
        {
            _promptOverride = text;
        }

        /// <summary>
        /// Resets hold progress, two-step glass state, completion flags, and active state to initial defaults.
        /// </summary>
        public void ResetInteractable()
        {
            _isActive = startsActive;
            _isCompleted = false;
            _isHolding = false;
            _holdElapsed = 0f;
            _stepIndex = 0;
            _cooldownTimer = 0f;
            _promptOverride = null;

            if (glassMesh != null)
            {
                glassMesh.SetActive(true);
            }
        }

        private void UpdateHoldProgress()
        {
            if (_interactionDetector == null)
            {
                _interactionDetector = FindFirstObjectByType<InteractionDetector>();
            }

            if (_inputProvider == null)
            {
                _inputProvider = FindFirstObjectByType<DualInputProvider>();
            }

            bool isTargeted = _interactionDetector != null && ReferenceEquals(_interactionDetector.CurrentTarget, this);
            if (!isTargeted)
            {
                _isHolding = false;
                _holdElapsed = 0f;
                return;
            }

            bool shouldAdvance;
            if (_inputProvider != null && _inputProvider.IsMobileMode)
            {
                // On mobile, allow cranking to continue cleanly once tapped while keeping aim on the switch.
                shouldAdvance = true;
            }
            else
            {
                shouldAdvance = Keyboard.current != null && Keyboard.current.eKey.isPressed;
            }

            if (!shouldAdvance)
            {
                _isHolding = false;
                _holdElapsed = 0f;
                return;
            }

            _holdElapsed += Time.deltaTime;
            if (_holdElapsed >= holdDuration)
            {
                _isHolding = false;
                _holdElapsed = holdDuration;
                CompleteInteraction();
            }
        }

        private void CompleteInteraction()
        {
            if (singleUse)
            {
                _isCompleted = true;
            }

            onInteracted?.Invoke();
            OnCompleted?.Invoke(this);
        }

        private void TrySubscribeRewind()
        {
            if (_subscribedToRewind || CheckpointRewindManager.Instance == null)
            {
                return;
            }

            CheckpointRewindManager.Instance.OnCheckpointRestored += HandleCheckpointRestored;
            _subscribedToRewind = true;
        }

        private void UnsubscribeRewind()
        {
            if (!_subscribedToRewind)
            {
                return;
            }

            if (CheckpointRewindManager.Instance != null)
            {
                CheckpointRewindManager.Instance.OnCheckpointRestored -= HandleCheckpointRestored;
            }

            _subscribedToRewind = false;
        }

        private void HandleCheckpointRestored(BeatCheckpointId _)
        {
            ResetInteractable();
        }
    }
}
