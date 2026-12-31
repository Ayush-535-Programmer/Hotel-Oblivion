using HotelOblivion.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HotelOblivion.Player
{
    /// <summary>
    /// Casts a center-camera ray each frame to detect <see cref="IInteractable"/> targets,
    /// updates the minimal reticle/prompt HUD, notifies mobile UI, and invokes interaction on input.
    /// </summary>
    public class InteractionDetector : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private DualInputProvider inputProvider;
        [SerializeField] private Camera playerCamera;
        [Tooltip("Optional mobile touch UI used to highlight the Interact button when a target is in range.")]
        [SerializeField] private MobileTouchControlsUI mobileControlsUI;

        [Header("Raycast Settings")]
        [SerializeField, Min(0.5f)] private float interactRange = 2.2f;
        [SerializeField] private LayerMask interactLayerMask = ~0;
        [SerializeField] private QueryTriggerInteraction triggerInteraction = QueryTriggerInteraction.Collide;

        [Header("Minimal Zero-UI HUD")]
        [SerializeField] private Image reticleDot;
        [SerializeField] private TMP_Text promptText;
        [SerializeField] private float idleReticleScale = 1f;
        [SerializeField] private float activeReticleScale = 1.6f;
        [SerializeField] private Color idleReticleColor = new Color(1f, 1f, 1f, 0.45f);
        [SerializeField] private Color activeReticleColor = new Color(1f, 1f, 1f, 0.95f);
        [SerializeField] private float reticleLerpSpeed = 14f;

        /// <summary>
        /// Currently targeted interactable, or null when nothing valid is under the reticle.
        /// </summary>
        public IInteractable CurrentTarget => _currentTarget;

        /// <summary>
        /// True when a valid interactable is currently targeted.
        /// </summary>
        public bool HasTarget => _currentTarget != null;

        private IInteractable _currentTarget;
        private bool _lastHadTarget;
        private string _lastPrompt = string.Empty;

        private void Awake()
        {
            if (inputProvider == null)
            {
                inputProvider = GetComponent<DualInputProvider>() ?? FindFirstObjectByType<DualInputProvider>();
            }

            if (playerCamera == null)
            {
                playerCamera = GetComponentInChildren<Camera>() ?? Camera.main;
            }

            if (promptText == null)
            {
                TMP_Text[] allTexts = FindObjectsByType<TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                for (int i = 0; i < allTexts.Length; i++)
                {
                    if (allTexts[i] != null && allTexts[i].name == "InteractPromptText")
                    {
                        promptText = allTexts[i];
                        break;
                    }
                }
            }

            ApplyPromptUI(false, string.Empty, force: true);
        }

        private void OnEnable()
        {
            if (inputProvider != null)
            {
                inputProvider.OnInteractPressed += HandleInteractPressed;
            }
        }

        private void OnDisable()
        {
            if (inputProvider != null)
            {
                inputProvider.OnInteractPressed -= HandleInteractPressed;
            }

            _currentTarget = null;
            ApplyPromptUI(false, string.Empty, force: true);
        }

        private void Update()
        {
            if (inputProvider != null && inputProvider.InputLocked)
            {
                _currentTarget = null;
                ApplyPromptUI(false, string.Empty, force: false);
                UpdateReticle(false, Time.deltaTime);
                return;
            }

            DetectTarget();

            bool hasTarget = _currentTarget != null;
            string prompt = hasTarget ? _currentTarget.InteractionPrompt : string.Empty;

            ApplyPromptUI(hasTarget, prompt, force: false);
            UpdateReticle(hasTarget, Time.deltaTime);
        }

        private void DetectTarget()
        {
            _currentTarget = null;

            if (playerCamera == null)
            {
                return;
            }

            Transform camTransform = playerCamera.transform;
            Ray ray = new Ray(camTransform.position, camTransform.forward);

            if (Physics.Raycast(ray, out RaycastHit hit, interactRange, interactLayerMask, triggerInteraction))
            {
                IInteractable candidate = hit.collider.GetComponentInParent<IInteractable>();
                if (candidate != null && candidate.CanInteract(gameObject))
                {
                    _currentTarget = candidate;
                }
            }
        }

        private void ApplyPromptUI(bool hasTarget, string prompt, bool force)
        {
            if (promptText != null && hasTarget && !promptText.gameObject.activeSelf)
            {
                promptText.gameObject.SetActive(true);
            }

            if (!force && hasTarget == _lastHadTarget && string.Equals(prompt, _lastPrompt, System.StringComparison.Ordinal))
            {
                return;
            }

            _lastHadTarget = hasTarget;
            _lastPrompt = prompt;

            if (promptText != null)
            {
                promptText.text = hasTarget ? prompt : string.Empty;
                promptText.gameObject.SetActive(hasTarget);
            }

            if (mobileControlsUI != null)
            {
                mobileControlsUI.SetInteractButtonVisible(hasTarget, prompt);
            }
        }

        private void UpdateReticle(bool hasTarget, float dt)
        {
            if (reticleDot == null)
            {
                return;
            }

            float blend = 1f - Mathf.Exp(-reticleLerpSpeed * dt);
            float targetScale = hasTarget ? activeReticleScale : idleReticleScale;
            Color targetColor = hasTarget ? activeReticleColor : idleReticleColor;

            RectTransform rect = reticleDot.rectTransform;
            rect.localScale = Vector3.Lerp(rect.localScale, Vector3.one * targetScale, blend);
            reticleDot.color = Color.Lerp(reticleDot.color, targetColor, blend);
        }

        private void HandleInteractPressed()
        {
            if (_currentTarget != null && _currentTarget.CanInteract(gameObject))
            {
                _currentTarget.Interact(gameObject);
            }
        }
    }
}
