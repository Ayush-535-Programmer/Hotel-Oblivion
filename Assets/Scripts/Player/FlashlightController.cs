using System;
using System.Collections;
using UnityEngine;

namespace HotelOblivion.Player
{
    /// <summary>
    /// Controls the player's battery-free flashlight Spot Light, supporting forced blackout states
    /// and safe intensity flicker coroutines.
    /// </summary>
    public class FlashlightController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private DualInputProvider inputProvider;
        [SerializeField] private Light spotLight;

        [Header("Settings")]
        [SerializeField] private bool startOn;
        [Tooltip("Used only if the Spot Light reference has zero initial intensity at Awake.")]
        [SerializeField, Min(0.1f)] private float fallbackBaseIntensity = 2.5f;

        [Header("Flicker Defaults")]
        [SerializeField, Min(0.02f)] private float minFlickerInterval = 0.04f;
        [SerializeField, Min(0.03f)] private float maxFlickerInterval = 0.12f;

        /// <summary>
        /// True when the flashlight is currently turned on.
        /// </summary>
        public bool IsOn => _isOn;

        /// <summary>
        /// True when an external event (e.g., blackout or Pishacha encounter) has forced the flashlight off.
        /// </summary>
        public bool IsForcedOff => _isForcedOff;

        /// <summary>
        /// Fired whenever the flashlight switches on or off (for click audio SFX).
        /// </summary>
        public event Action<bool> OnFlashlightToggled;

        private bool _isOn;
        private bool _isForcedOff;
        private float _baseIntensity;
        private Coroutine _flickerCoroutine;

        private void Awake()
        {
            if (inputProvider == null)
            {
                inputProvider = GetComponent<DualInputProvider>() ?? FindFirstObjectByType<DualInputProvider>();
            }

            if (spotLight != null)
            {
                _baseIntensity = spotLight.intensity > 0f ? spotLight.intensity : fallbackBaseIntensity;
            }
            else
            {
                _baseIntensity = fallbackBaseIntensity;
                Debug.LogWarning("[FlashlightController] Spot Light reference is not assigned.", this);
            }

            _isOn = startOn && !_isForcedOff;
            ApplyLightState();
        }

        private void OnEnable()
        {
            if (inputProvider != null)
            {
                inputProvider.OnFlashlightPressed += HandleTogglePressed;
            }
        }

        private void OnDisable()
        {
            if (inputProvider != null)
            {
                inputProvider.OnFlashlightPressed -= HandleTogglePressed;
            }

            StopFlickerAndRestore();
        }

        /// <summary>
        /// Forces the flashlight off during blackouts or supernatural encounters, or lifts the lock.
        /// </summary>
        public void SetForcedOff(bool forcedOff)
        {
            _isForcedOff = forcedOff;

            if (forcedOff)
            {
                StopFlickerAndRestore();
                bool wasOn = _isOn;
                _isOn = false;
                ApplyLightState();

                if (wasOn)
                {
                    OnFlashlightToggled?.Invoke(false);
                }
            }
        }

        /// <summary>
        /// Explicitly sets the flashlight state (ignored when turning on while <see cref="IsForcedOff"/> is true).
        /// </summary>
        public void SetOn(bool on)
        {
            if (on && _isForcedOff)
            {
                return;
            }

            if (_isOn == on)
            {
                return;
            }

            _isOn = on;
            ApplyLightState();
            OnFlashlightToggled?.Invoke(_isOn);
        }

        /// <summary>
        /// Runs a temporary flicker effect on the Spot Light and cleanly restores its base intensity afterward.
        /// </summary>
        /// <param name="duration">Total flicker duration in seconds.</param>
        /// <param name="minIntensityMultiplier">Lowest intensity fraction (0-1) reached during flicker dips.</param>
        public void TriggerFlicker(float duration, float minIntensityMultiplier = 0.05f)
        {
            if (spotLight == null || duration <= 0f)
            {
                return;
            }

            StopFlickerAndRestore();
            float clampedMin = Mathf.Clamp01(minIntensityMultiplier);
            _flickerCoroutine = StartCoroutine(FlickerRoutine(duration, clampedMin));
        }

        private void HandleTogglePressed()
        {
            if (_isForcedOff)
            {
                return;
            }

            _isOn = !_isOn;
            ApplyLightState();
            OnFlashlightToggled?.Invoke(_isOn);
        }

        private IEnumerator FlickerRoutine(float duration, float minMultiplier)
        {
            float elapsed = 0f;
            float lowInterval = Mathf.Min(minFlickerInterval, maxFlickerInterval);
            float highInterval = Mathf.Max(minFlickerInterval, maxFlickerInterval);

            while (elapsed < duration)
            {
                if (spotLight == null)
                {
                    break;
                }

                bool active = _isOn && !_isForcedOff;
                spotLight.enabled = active;
                if (active)
                {
                    spotLight.intensity = _baseIntensity * UnityEngine.Random.Range(minMultiplier, 1f);
                }

                float wait = UnityEngine.Random.Range(lowInterval, highInterval);
                float step = Mathf.Min(wait, duration - elapsed);
                elapsed += step;
                yield return new WaitForSeconds(step);
            }

            _flickerCoroutine = null;
            RestoreBaseIntensity();
            ApplyLightState();
        }

        private void StopFlickerAndRestore()
        {
            if (_flickerCoroutine != null)
            {
                StopCoroutine(_flickerCoroutine);
                _flickerCoroutine = null;
            }

            RestoreBaseIntensity();
        }

        private void RestoreBaseIntensity()
        {
            if (spotLight != null)
            {
                spotLight.intensity = _baseIntensity;
            }
        }

        private void ApplyLightState()
        {
            if (spotLight != null)
            {
                spotLight.enabled = _isOn && !_isForcedOff;
                spotLight.intensity = _baseIntensity;
            }
        }
    }
}
