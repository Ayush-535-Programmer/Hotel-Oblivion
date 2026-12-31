using HotelOblivion.Core;
using HotelOblivion.Player;
using HotelOblivion.Story;
using UnityEngine;
using UnityEngine.Events;

namespace HotelOblivion.World
{
    /// <summary>
    /// Door and sliding iron gate interactable supporting standard, key-locked, permanent decoy,
    /// script-locked, and vertical sliding gate modes with checkpoint rewind restoration.
    /// </summary>
    [DefaultExecutionOrder(-20)]
    public class DoorInteractable : MonoBehaviour, IInteractable
    {
        /// <summary>
        /// Behavioral mode controlling how the door or gate responds to player interaction.
        /// </summary>
        public enum DoorMode
        {
            Standard,
            KeyLocked,
            PermanentDecoy,
            ScriptLocked,
            VerticalSlidingGate
        }

        [Header("Door Identity & Mode")]
        [SerializeField] private DoorMode mode = DoorMode.Standard;
        [SerializeField] private string doorId;
        [SerializeField] private string requiredKeyId;

        [Header("Prompts")]
        [SerializeField] private string lockedPromptText = "Locked";
        [SerializeField] private string openPromptText = "Open Door";
        [SerializeField] private string closePromptText = "Close Door";

        [Header("Motion Settings")]
        [Tooltip("Optional separate pivot to rotate/slide. Defaults to this transform if empty.")]
        [SerializeField] private Transform doorPivot;
        [SerializeField] private float closedYaw;
        [SerializeField] private float openYaw = 95f;
        [Tooltip("Initial angle offset when the scene starts (e.g., 15 for Room 102, 20 for Room 105).")]
        [SerializeField] private float initialOpenAngle;
        [SerializeField] private float rotateSpeed = 6f;
        [SerializeField] private float gateRaiseHeight = 2.6f;
        [SerializeField] private float gateSlideSpeed = 5f;

        [Header("Initial State")]
        [SerializeField] private bool isInitiallyLocked;

        [Header("Subtitle Feedback")]
        [SerializeField] private string rattledSpeaker = "Hotel";
        [SerializeField] private string rattledMessage = "The handle won't budge.";
        [SerializeField] private Color rattledSubtitleColor = new Color(0.85f, 0.85f, 0.9f);

        [Header("Events")]
        [SerializeField] private UnityEvent onUnlocked;
        [SerializeField] private UnityEvent onDecoyOrLockedRattled;
        [SerializeField] private UnityEvent onOpened;

        /// <summary>
        /// Unique identifier for this door or gate.
        /// </summary>
        public string DoorId => doorId;

        /// <summary>
        /// Current behavioral mode.
        /// </summary>
        public DoorMode Mode => mode;

        /// <summary>
        /// True when the door is currently open or the gate is raised.
        /// </summary>
        public bool IsOpen => _isOpen;

        /// <summary>
        /// True when the door is currently locked (key-locked, script-locked, or permanent decoy).
        /// </summary>
        public bool IsLocked => _isLocked || mode == DoorMode.PermanentDecoy;

        /// <inheritdoc />
        public string InteractionPrompt
        {
            get
            {
                if (mode == DoorMode.PermanentDecoy || _isLocked)
                {
                    return lockedPromptText;
                }

                return _isOpen ? closePromptText : openPromptText;
            }
        }

        private Transform Pivot => doorPivot != null ? doorPivot : transform;

        private bool _isLocked;
        private bool _isOpen;
        private float _currentYaw;
        private float _targetYaw;
        private Vector3 _closedLocalPos;
        private Vector3 _baseLocalEuler;
        private bool _isGateRaised;
        private bool _subscribedToRewind;

        private void Awake()
        {
            Transform p = Pivot;
            _closedLocalPos = p.localPosition;
            _baseLocalEuler = p.localEulerAngles;

            if (Mathf.Approximately(closedYaw, 0f) && Mathf.Approximately(openYaw, 95f))
            {
                closedYaw = _baseLocalEuler.y;
                openYaw = _baseLocalEuler.y + 95f;
            }

            ResetDoorToInitialState();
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
            float dt = Time.deltaTime;
            if (dt <= 0f)
            {
                return;
            }

            Transform p = Pivot;

            if (mode == DoorMode.VerticalSlidingGate)
            {
                Vector3 targetPos = _isGateRaised
                    ? _closedLocalPos + Vector3.up * gateRaiseHeight
                    : _closedLocalPos;
                float blend = 1f - Mathf.Exp(-gateSlideSpeed * dt);
                p.localPosition = Vector3.Lerp(p.localPosition, targetPos, blend);
            }
            else
            {
                float blend = 1f - Mathf.Exp(-rotateSpeed * dt);
                _currentYaw = Mathf.Lerp(_currentYaw, _targetYaw, blend);
                p.localEulerAngles = new Vector3(_baseLocalEuler.x, _currentYaw, _baseLocalEuler.z);
            }
        }

        /// <inheritdoc />
        public bool CanInteract(GameObject interactor)
        {
            return interactor != null && gameObject.activeInHierarchy;
        }

        /// <inheritdoc />
        public void Interact(GameObject interactor)
        {
            if (!CanInteract(interactor))
            {
                return;
            }

            if (mode == DoorMode.PermanentDecoy)
            {
                InvokeRattledFeedback();
                return;
            }

            if (mode == DoorMode.ScriptLocked && _isLocked)
            {
                InvokeRattledFeedback();
                return;
            }

            if (mode == DoorMode.VerticalSlidingGate)
            {
                if (_isLocked)
                {
                    InvokeRattledFeedback();
                    return;
                }

                SetGateRaised(!_isGateRaised);
                if (_isGateRaised)
                {
                    onOpened?.Invoke();
                }

                return;
            }

            if (mode == DoorMode.KeyLocked && _isLocked)
            {
                InventorySystem inventory = ResolveInventory(interactor);
                if (inventory != null && !string.IsNullOrEmpty(requiredKeyId) && inventory.TryConsumeItem(requiredKeyId))
                {
                    _isLocked = false;
                    onUnlocked?.Invoke();
                    _isOpen = true;
                    _targetYaw = openYaw;
                    onOpened?.Invoke();
                }
                else
                {
                    InvokeRattledFeedback();
                }

                return;
            }

            _isOpen = !_isOpen;
            _targetYaw = _isOpen ? openYaw : closedYaw;
            if (_isOpen)
            {
                onOpened?.Invoke();
            }
        }

        /// <summary>
        /// Forces the door open to a specific relative angle offset (or raises a sliding gate).
        /// </summary>
        public void ForceOpen(float targetAngle)
        {
            _isLocked = false;
            _isOpen = true;

            if (mode == DoorMode.VerticalSlidingGate)
            {
                _isGateRaised = true;
                return;
            }

            _targetYaw = closedYaw + targetAngle;
            onOpened?.Invoke();
        }

        /// <summary>
        /// Slams the door closed immediately and locks it.
        /// </summary>
        public void ForceSlamAndLock()
        {
            _isOpen = false;
            _isLocked = true;

            Transform p = Pivot;
            if (mode == DoorMode.VerticalSlidingGate)
            {
                _isGateRaised = false;
                p.localPosition = _closedLocalPos;
            }
            else
            {
                _targetYaw = closedYaw;
                _currentYaw = closedYaw;
                p.localEulerAngles = new Vector3(_baseLocalEuler.x, _currentYaw, _baseLocalEuler.z);
            }
        }

        /// <summary>
        /// Sets whether this door or gate is script-locked.
        /// </summary>
        public void SetScriptLocked(bool locked)
        {
            _isLocked = locked;
        }

        /// <summary>
        /// Switches this door to <see cref="DoorMode.Standard"/> and unlocks it regardless of initial Inspector mode.
        /// </summary>
        public void ForceUnlockAsStandard()
        {
            mode = DoorMode.Standard;
            _isLocked = false;
        }

        /// <summary>
        /// Smoothly raises or lowers a <see cref="DoorMode.VerticalSlidingGate"/>.
        /// </summary>
        public void SetGateRaised(bool raised)
        {
            _isGateRaised = raised;
            _isOpen = raised;
            if (raised)
            {
                _isLocked = false;
            }
        }

        /// <summary>
        /// Restores the door or gate back to its initial authored scene state.
        /// </summary>
        public void ResetDoorToInitialState()
        {
            _isLocked = isInitiallyLocked || mode == DoorMode.PermanentDecoy;
            Transform p = Pivot;

            if (mode == DoorMode.VerticalSlidingGate)
            {
                _isGateRaised = !isInitiallyLocked && Mathf.Abs(initialOpenAngle) > 0.01f;
                _isOpen = _isGateRaised;
                p.localPosition = _isGateRaised
                    ? _closedLocalPos + Vector3.up * gateRaiseHeight
                    : _closedLocalPos;
            }
            else
            {
                _currentYaw = closedYaw + initialOpenAngle;
                _targetYaw = _currentYaw;
                _isOpen = Mathf.Abs(initialOpenAngle) > 5f;
                p.localEulerAngles = new Vector3(_baseLocalEuler.x, _currentYaw, _baseLocalEuler.z);
            }
        }

        private void InvokeRattledFeedback()
        {
            onDecoyOrLockedRattled?.Invoke();
            if (!string.IsNullOrEmpty(rattledMessage))
            {
                GreyboxOutcomeUI.Instance?.ShowSubtitle(rattledSpeaker, rattledMessage, rattledSubtitleColor, 2.5f);
            }
        }

        private static InventorySystem ResolveInventory(GameObject interactor)
        {
            return interactor.GetComponent<InventorySystem>()
                ?? interactor.GetComponentInParent<InventorySystem>()
                ?? FindFirstObjectByType<InventorySystem>();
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
            ResetDoorToInitialState();
        }
    }
}
