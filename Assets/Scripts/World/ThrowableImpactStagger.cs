using System.Collections;
using HotelOblivion.Player;
using HotelOblivion.Story;
using UnityEngine;

namespace HotelOblivion.World
{
    /// <summary>
    /// Throwable furniture prop used by Bad Bhoota rooms.
    /// Applies a brief movement stagger if it strikes the player while armed and resets cleanly on rewind.
    /// </summary>
    [DefaultExecutionOrder(-20)]
    [RequireComponent(typeof(Rigidbody))]
    public class ThrowableImpactStagger : MonoBehaviour
    {
        [Header("Stagger Settings")]
        [Tooltip("Armed by BadBhootaRoomController immediately before launching this prop.")]
        public bool isArmedForStagger;

        [SerializeField, Min(0.5f)] private float minImpactVelocity = 2.5f;
        [SerializeField, Min(0.1f)] private float staggerDuration = 1.2f;

        private Rigidbody _rigidbody;
        private Vector3 _initialLocalPosition;
        private Quaternion _initialLocalRotation;
        private bool _initialIsKinematic;
        private Coroutine _staggerCoroutine;
        private PlayerMotor _staggeredMotor;
        private bool _subscribedToRewind;

        private void Awake()
        {
            _rigidbody = GetComponent<Rigidbody>();
            _initialLocalPosition = transform.localPosition;
            _initialLocalRotation = transform.localRotation;
            _initialIsKinematic = _rigidbody.isKinematic;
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
            CancelStaggerAndRestoreMotor();
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (!isArmedForStagger || collision.relativeVelocity.magnitude <= minImpactVelocity)
            {
                return;
            }

            PlayerMotor motor = collision.collider.GetComponentInParent<PlayerMotor>();
            if (motor == null && !collision.collider.CompareTag("Player"))
            {
                return;
            }

            isArmedForStagger = false;
            GreyboxOutcomeUI.Instance?.TriggerHitFlash();

            if (motor != null)
            {
                CancelStaggerAndRestoreMotor();
                _staggerCoroutine = StartCoroutine(ApplyStaggerRoutine(motor));
            }
        }

        /// <summary>
        /// Arms this prop and launches it toward the target world position using an impulse force.
        /// </summary>
        public void LaunchToward(Vector3 targetWorldPosition, float impulseStrength = 10f)
        {
            if (_rigidbody == null)
            {
                _rigidbody = GetComponent<Rigidbody>();
            }

            _rigidbody.isKinematic = false;
            isArmedForStagger = true;

            Vector3 direction = (targetWorldPosition - transform.position).normalized;
            if (direction.sqrMagnitude < 0.01f)
            {
                direction = Vector3.forward;
            }

            direction = (direction + Vector3.up * 0.22f).normalized;
            _rigidbody.AddForce(direction * impulseStrength, ForceMode.Impulse);
            _rigidbody.AddTorque(UnityEngine.Random.insideUnitSphere * (impulseStrength * 0.4f), ForceMode.Impulse);
        }

        /// <summary>
        /// Restores the prop's exact initial transform, zeros Unity 6 linear/angular velocity, and clears stagger state.
        /// </summary>
        public void ResetProp()
        {
            CancelStaggerAndRestoreMotor();
            isArmedForStagger = false;

            if (_rigidbody == null)
            {
                _rigidbody = GetComponent<Rigidbody>();
            }

            if (!_rigidbody.isKinematic)
            {
                _rigidbody.linearVelocity = Vector3.zero;
                _rigidbody.angularVelocity = Vector3.zero;
            }

            transform.localPosition = _initialLocalPosition;
            transform.localRotation = _initialLocalRotation;
            _rigidbody.isKinematic = _initialIsKinematic;
        }

        private IEnumerator ApplyStaggerRoutine(PlayerMotor motor)
        {
            _staggeredMotor = motor;
            motor.SetMovementFrozen(true);

            yield return new WaitForSeconds(staggerDuration);

            if (_staggeredMotor != null)
            {
                _staggeredMotor.SetMovementFrozen(false);
                _staggeredMotor = null;
            }

            _staggerCoroutine = null;
        }

        private void CancelStaggerAndRestoreMotor()
        {
            if (_staggerCoroutine != null)
            {
                StopCoroutine(_staggerCoroutine);
                _staggerCoroutine = null;
            }

            if (_staggeredMotor != null)
            {
                _staggeredMotor.SetMovementFrozen(false);
                _staggeredMotor = null;
            }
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
            ResetProp();
        }
    }
}
