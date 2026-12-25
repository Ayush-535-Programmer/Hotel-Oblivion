using System;
using UnityEngine;

namespace HotelOblivion.Player
{
    /// <summary>
    /// First-person character motor handling movement, stamina, crouching with ceiling check,
    /// camera look, procedural headbob, and surface-tagged footstep events.
    /// </summary>
    [RequireComponent(typeof(CharacterController), typeof(DualInputProvider))]
    public class PlayerMotor : MonoBehaviour
    {
        [Header("References")]
        [Tooltip("Child transform holding the main camera, flashlight, and diegetic gear pivots.")]
        [SerializeField] private Transform cameraHolder;

        [Header("Movement")]
        [SerializeField] private float walkSpeed = 2.8f;
        [SerializeField] private float sprintSpeed = 4.6f;
        [SerializeField] private float crouchSpeed = 1.6f;
        [SerializeField] private float acceleration = 12f;
        [SerializeField] private float gravity = -18f;
        [SerializeField] private float groundedStickForce = -2f;

        [Header("CharacterController Slope Settings")]
        [SerializeField] private float slopeLimit = 45f;
        [SerializeField] private float stepOffset = 0.35f;
        [SerializeField] private float skinWidth = 0.05f;

        [Header("Stamina")]
        [SerializeField] private float maxStamina = 100f;
        [SerializeField] private float sprintDrainPerSecond = 20f;
        [SerializeField] private float regenPerSecond = 16f;
        [SerializeField] private float regenDelay = 1.1f;
        [SerializeField] private float exhaustRecoveryThreshold = 25f;

        [Header("Crouch")]
        [SerializeField] private float standingHeight = 1.8f;
        [SerializeField] private float crouchingHeight = 1.05f;
        [SerializeField] private float standingCameraY = 1.62f;
        [SerializeField] private float crouchingCameraY = 0.88f;
        [SerializeField] private float crouchTransitionSpeed = 10f;
        [SerializeField] private LayerMask ceilingCheckMask = ~0;
        [SerializeField] private float ceilingCheckPadding = 0.05f;

        [Header("Look")]
        [SerializeField, Min(0.01f)] private float lookSensitivityMultiplier = 1f;
        [SerializeField] private bool invertY;
        [SerializeField] private float minPitch = -80f;
        [SerializeField] private float maxPitch = 80f;

        [Header("Headbob")]
        [SerializeField] private bool enableHeadbob = true;
        [SerializeField] private float walkBobFrequency = 1.8f;
        [SerializeField] private float sprintBobFrequency = 2.6f;
        [SerializeField] private float crouchBobFrequency = 1.3f;
        [SerializeField] private float walkBobAmplitudeY = 0.035f;
        [SerializeField] private float walkBobAmplitudeX = 0.02f;
        [SerializeField] private float sprintBobMultiplier = 1.4f;
        [SerializeField] private float crouchBobMultiplier = 0.6f;
        [SerializeField] private float bobSmoothing = 10f;

        [Header("Footsteps")]
        [SerializeField] private float walkStrideDistance = 1.85f;
        [SerializeField] private float sprintStrideDistance = 2.4f;
        [SerializeField] private float crouchStrideDistance = 1.4f;
        [SerializeField] private float surfaceRayDistance = 0.6f;
        [SerializeField] private LayerMask groundLayerMask = ~0;

        /// <summary>
        /// Fired when normalized stamina (0-1) changes.
        /// </summary>
        public event Action<float> OnStaminaNormalizedChanged;

        /// <summary>
        /// Fired on each stride step with detected surface tag ("Wood", "Carpet", "Stone", "Tile", or "Default")
        /// and whether the player was sprinting.
        /// </summary>
        public event Action<string, bool> OnFootstep;

        /// <summary>
        /// Current stamina value between 0 and <see cref="maxStamina"/>.
        /// </summary>
        public float CurrentStamina => _currentStamina;

        /// <summary>
        /// Normalized stamina value between 0 and 1.
        /// </summary>
        public float NormalizedStamina => maxStamina > 0f ? _currentStamina / maxStamina : 0f;

        /// <summary>
        /// True while stamina is depleted and has not yet recovered past the exhaust threshold.
        /// </summary>
        public bool IsExhausted => _isExhausted;

        /// <summary>
        /// True while the player capsule is currently crouched.
        /// </summary>
        public bool IsCrouching => _isCrouching;

        /// <summary>
        /// True while movement is frozen by <see cref="SetMovementFrozen"/>.
        /// </summary>
        public bool IsMovementFrozen => _isMovementFrozen;

        /// <summary>
        /// Multiplier applied on top of <see cref="DualInputProvider.LookInput"/>.
        /// </summary>
        public float SensitivityMultiplier
        {
            get => lookSensitivityMultiplier;
            set => lookSensitivityMultiplier = Mathf.Max(0.01f, value);
        }

        /// <summary>
        /// Inverts vertical camera look when true.
        /// </summary>
        public bool InvertY
        {
            get => invertY;
            set => invertY = value;
        }

        /// <summary>
        /// Enables or disables subtle procedural headbob.
        /// </summary>
        public bool HeadbobEnabled
        {
            get => enableHeadbob;
            set => enableHeadbob = value;
        }

        private CharacterController _controller;
        private DualInputProvider _input;

        private float _yaw;
        private float _pitch;
        private Vector3 _horizontalVelocity;
        private float _verticalVelocity;

        private float _currentStamina;
        private float _lastReportedNormalizedStamina = -1f;
        private float _regenDelayTimer;
        private bool _isExhausted;

        private bool _isCrouching;
        private float _currentHeight;
        private float _currentCameraY;

        private Vector3 _baseCameraLocalXZ;
        private Vector2 _currentBobOffset;
        private float _bobTimer;
        private float _strideAccumulator;

        private bool _isMovementFrozen;

        private readonly RaycastHit[] _ceilingHitBuffer = new RaycastHit[4];

        private void Awake()
        {
            _controller = GetComponent<CharacterController>();
            _input = GetComponent<DualInputProvider>();

            _controller.slopeLimit = slopeLimit;
            _controller.stepOffset = stepOffset;
            _controller.skinWidth = skinWidth;
            _controller.height = standingHeight;
            _controller.center = new Vector3(0f, standingHeight * 0.5f, 0f);

            _currentHeight = standingHeight;
            _currentCameraY = standingCameraY;
            _currentStamina = maxStamina;
            _yaw = transform.eulerAngles.y;

            if (cameraHolder != null)
            {
                Vector3 localPos = cameraHolder.localPosition;
                _baseCameraLocalXZ = new Vector3(localPos.x, 0f, localPos.z);
                cameraHolder.localPosition = new Vector3(_baseCameraLocalXZ.x, _currentCameraY, _baseCameraLocalXZ.z);
                cameraHolder.localRotation = Quaternion.identity;
            }
            else
            {
                Debug.LogWarning("[PlayerMotor] CameraHolder reference is not assigned.", this);
            }
        }

        private void Start()
        {
            NotifyStaminaChanged(force: true);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f)
            {
                return;
            }

            if (_isMovementFrozen)
            {
                _horizontalVelocity = Vector3.zero;
                _currentBobOffset = Vector2.Lerp(_currentBobOffset, Vector2.zero, 1f - Mathf.Exp(-bobSmoothing * dt));
                ApplyGravityOnly(dt);
                UpdateCameraTransform();
                return;
            }

            UpdateLook();
            UpdateCrouch(dt);

            bool canSprint = UpdateStamina(dt, out bool isSprinting);
            UpdateMovement(dt, canSprint && isSprinting, out float horizontalSpeed);
            UpdateHeadbob(dt, horizontalSpeed, isSprinting);
            UpdateFootsteps(dt, horizontalSpeed, isSprinting);
            UpdateCameraTransform();
        }

        /// <summary>
        /// Safely teleports the player by disabling the <see cref="CharacterController"/>, updating position/yaw,
        /// resetting pitch and velocity, and re-enabling the controller.
        /// </summary>
        public void TeleportTo(Vector3 position, float yawDegrees)
        {
            if (_controller == null)
            {
                _controller = GetComponent<CharacterController>();
            }

            bool wasEnabled = _controller.enabled;
            _controller.enabled = false;

            transform.position = position;
            _yaw = yawDegrees;
            transform.rotation = Quaternion.Euler(0f, _yaw, 0f);

            _pitch = 0f;
            _horizontalVelocity = Vector3.zero;
            _verticalVelocity = 0f;
            _strideAccumulator = 0f;
            _bobTimer = 0f;
            _currentBobOffset = Vector2.zero;

            UpdateCameraTransform();

            _controller.enabled = wasEnabled;
        }

        /// <summary>
        /// Freezes or unfreezes player movement and look (useful for cutscenes and scripted scares).
        /// </summary>
        public void SetMovementFrozen(bool frozen)
        {
            _isMovementFrozen = frozen;
            if (frozen)
            {
                _horizontalVelocity = Vector3.zero;
                _strideAccumulator = 0f;
            }
        }

        private void UpdateLook()
        {
            if (cameraHolder == null)
            {
                return;
            }

            Vector2 look = _input.LookInput * lookSensitivityMultiplier;
            float ySign = invertY ? 1f : -1f;

            _yaw += look.x;
            _pitch = Mathf.Clamp(_pitch + look.y * ySign, minPitch, maxPitch);

            transform.rotation = Quaternion.Euler(0f, _yaw, 0f);
        }

        private void UpdateCrouch(float dt)
        {
            bool wantsCrouch = _input.IsCrouching;
            if (wantsCrouch)
            {
                _isCrouching = true;
            }
            else if (_isCrouching && HasCeilingClearance())
            {
                _isCrouching = false;
            }

            float targetHeight = _isCrouching ? crouchingHeight : standingHeight;
            float targetCameraY = _isCrouching ? crouchingCameraY : standingCameraY;
            float blend = 1f - Mathf.Exp(-crouchTransitionSpeed * dt);

            _currentHeight = Mathf.Lerp(_currentHeight, targetHeight, blend);
            _currentCameraY = Mathf.Lerp(_currentCameraY, targetCameraY, blend);

            _controller.height = _currentHeight;
            _controller.center = new Vector3(0f, _currentHeight * 0.5f, 0f);
        }

        private bool HasCeilingClearance()
        {
            float radius = Mathf.Max(0.05f, _controller.radius - _controller.skinWidth);
            float castDistance = standingHeight - _currentHeight + ceilingCheckPadding;
            if (castDistance <= 0f)
            {
                return true;
            }

            Vector3 origin = transform.position + Vector3.up * (_currentHeight - radius);
            int hitCount = Physics.SphereCastNonAlloc(
                origin,
                radius,
                Vector3.up,
                _ceilingHitBuffer,
                castDistance,
                ceilingCheckMask,
                QueryTriggerInteraction.Ignore);

            for (int i = 0; i < hitCount; i++)
            {
                Collider col = _ceilingHitBuffer[i].collider;
                if (col != null && col.gameObject != gameObject)
                {
                    return false;
                }
            }

            return true;
        }

        private bool UpdateStamina(float dt, out bool isSprinting)
        {
            Vector2 move = _input.MoveInput;
            bool isMoving = move.sqrMagnitude > 0.01f;
            bool wantsSprint = _input.IsSprinting && !_isCrouching && isMoving;

            isSprinting = wantsSprint && !_isExhausted && _currentStamina > 0.01f;

            if (isSprinting)
            {
                _currentStamina = Mathf.Max(0f, _currentStamina - sprintDrainPerSecond * dt);
                _regenDelayTimer = regenDelay;

                if (_currentStamina <= 0f)
                {
                    _isExhausted = true;
                    isSprinting = false;
                }
            }
            else
            {
                if (_regenDelayTimer > 0f)
                {
                    _regenDelayTimer -= dt;
                }
                else if (_currentStamina < maxStamina)
                {
                    _currentStamina = Mathf.Min(maxStamina, _currentStamina + regenPerSecond * dt);
                    if (_isExhausted && _currentStamina >= exhaustRecoveryThreshold)
                    {
                        _isExhausted = false;
                    }
                }
            }

            NotifyStaminaChanged(force: false);
            return !_isExhausted;
        }

        private void NotifyStaminaChanged(bool force)
        {
            float normalized = NormalizedStamina;
            if (force || !Mathf.Approximately(normalized, _lastReportedNormalizedStamina))
            {
                _lastReportedNormalizedStamina = normalized;
                OnStaminaNormalizedChanged?.Invoke(normalized);
            }
        }

        private void UpdateMovement(float dt, bool isSprinting, out float actualHorizontalSpeed)
        {
            Vector2 input = _input.MoveInput;
            Vector3 moveDirection = (transform.right * input.x + transform.forward * input.y);
            if (moveDirection.sqrMagnitude > 1f)
            {
                moveDirection.Normalize();
            }

            float targetSpeed = _isCrouching
                ? crouchSpeed
                : (isSprinting ? sprintSpeed : walkSpeed);

            Vector3 targetVelocity = moveDirection * targetSpeed;
            float blend = 1f - Mathf.Exp(-acceleration * dt);
            _horizontalVelocity = Vector3.Lerp(_horizontalVelocity, targetVelocity, blend);

            if (_controller.isGrounded && _verticalVelocity < 0f)
            {
                _verticalVelocity = groundedStickForce;
            }
            else
            {
                _verticalVelocity += gravity * dt;
            }

            Vector3 displacement = (_horizontalVelocity + Vector3.up * _verticalVelocity) * dt;
            _controller.Move(displacement);

            Vector3 actualVelocity = _controller.velocity;
            actualVelocity.y = 0f;
            actualHorizontalSpeed = actualVelocity.magnitude;
        }

        private void ApplyGravityOnly(float dt)
        {
            if (_controller.isGrounded && _verticalVelocity < 0f)
            {
                _verticalVelocity = groundedStickForce;
            }
            else
            {
                _verticalVelocity += gravity * dt;
            }

            _controller.Move(Vector3.up * (_verticalVelocity * dt));
        }

        private void UpdateHeadbob(float dt, float horizontalSpeed, bool isSprinting)
        {
            Vector2 targetOffset = Vector2.zero;

            if (enableHeadbob && _controller.isGrounded && horizontalSpeed > 0.15f)
            {
                float frequency = _isCrouching
                    ? crouchBobFrequency
                    : (isSprinting ? sprintBobFrequency : walkBobFrequency);

                float ampMultiplier = _isCrouching
                    ? crouchBobMultiplier
                    : (isSprinting ? sprintBobMultiplier : 1f);

                _bobTimer += dt * frequency * Mathf.PI * 2f;

                targetOffset.x = Mathf.Cos(_bobTimer * 0.5f) * walkBobAmplitudeX * ampMultiplier;
                targetOffset.y = Mathf.Sin(_bobTimer) * walkBobAmplitudeY * ampMultiplier;
            }
            else
            {
                _bobTimer = 0f;
            }

            float blend = 1f - Mathf.Exp(-bobSmoothing * dt);
            _currentBobOffset = Vector2.Lerp(_currentBobOffset, targetOffset, blend);
        }

        private void UpdateFootsteps(float dt, float horizontalSpeed, bool isSprinting)
        {
            if (!_controller.isGrounded || horizontalSpeed < 0.25f)
            {
                return;
            }

            _strideAccumulator += horizontalSpeed * dt;
            float strideThreshold = _isCrouching
                ? crouchStrideDistance
                : (isSprinting ? sprintStrideDistance : walkStrideDistance);

            if (_strideAccumulator >= strideThreshold)
            {
                _strideAccumulator -= strideThreshold;
                string surfaceTag = DetectSurfaceTag();
                OnFootstep?.Invoke(surfaceTag, isSprinting);
            }
        }

        private string DetectSurfaceTag()
        {
            Vector3 origin = transform.position + Vector3.up * 0.25f;
            if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit, surfaceRayDistance, groundLayerMask, QueryTriggerInteraction.Ignore))
            {
                // Use switch on tag string so missing tags in Tag Manager never throw UnityException.
                switch (hit.collider.tag)
                {
                    case "Wood":
                        return "Wood";
                    case "Carpet":
                        return "Carpet";
                    case "Stone":
                        return "Stone";
                    case "Tile":
                        return "Tile";
                }
            }

            return "Default";
        }

        private void UpdateCameraTransform()
        {
            if (cameraHolder == null)
            {
                return;
            }

            cameraHolder.localPosition = new Vector3(
                _baseCameraLocalXZ.x + _currentBobOffset.x,
                _currentCameraY + _currentBobOffset.y,
                _baseCameraLocalXZ.z);

            cameraHolder.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
        }
    }
}
