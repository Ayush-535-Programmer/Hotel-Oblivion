using System;
using TMPro;
using UnityEngine;

namespace HotelOblivion.Player
{
    /// <summary>
    /// Smoothly raises and lowers the diegetic 3D wristwatch and pocket notepad attached to the player camera,
    /// exposing public update methods for Story/Clock managers in later batches.
    /// </summary>
    public class DiegeticGearController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private DualInputProvider inputProvider;
        [SerializeField] private Transform leftHandWatchPivot;
        [SerializeField] private Transform rightHandNotepadPivot;

        [Header("Watch Pivot Pose (Local)")]
        [SerializeField] private Vector3 watchHiddenLocalPosition = new Vector3(-0.35f, -0.55f, 0.20f);
        [SerializeField] private Vector3 watchHiddenLocalEuler = new Vector3(35f, 15f, -20f);
        [SerializeField] private Vector3 watchRaisedLocalPosition = new Vector3(-0.18f, -0.14f, 0.42f);
        [SerializeField] private Vector3 watchRaisedLocalEuler = new Vector3(-10f, 18f, -5f);

        [Header("Notepad Pivot Pose (Local)")]
        [SerializeField] private Vector3 notepadHiddenLocalPosition = new Vector3(0.38f, -0.60f, 0.22f);
        [SerializeField] private Vector3 notepadHiddenLocalEuler = new Vector3(40f, -20f, 15f);
        [SerializeField] private Vector3 notepadRaisedLocalPosition = new Vector3(0.18f, -0.12f, 0.46f);
        [SerializeField] private Vector3 notepadRaisedLocalEuler = new Vector3(-5f, -16f, 3f);

        [Header("Animation")]
        [SerializeField, Min(1f)] private float lerpSpeed = 8f;
        [Tooltip("Deactivates pivot GameObjects once fully lowered to save mobile rendering cost.")]
        [SerializeField] private bool deactivatePivotsWhenHidden = true;

        [Header("World-Space Diegetic Text")]
        [SerializeField] private TMP_Text watchTimeText;
        [SerializeField] private TMP_Text notepadObjectiveText;
        [SerializeField] private TMP_Text notepadCluesText;
        [SerializeField] private TMP_Text notepadPathsText;

        /// <summary>
        /// True while the wristwatch and notepad are raised in front of the player camera.
        /// </summary>
        public bool IsGearRaised => _isGearRaised;

        /// <summary>
        /// Fired whenever gear is toggled raised (true) or lowered (false).
        /// </summary>
        public event Action<bool> OnGearToggled;

        private bool _isGearRaised;
        private float _blend;

        private Quaternion _watchHiddenRot;
        private Quaternion _watchRaisedRot;
        private Quaternion _notepadHiddenRot;
        private Quaternion _notepadRaisedRot;

        private void Awake()
        {
            if (inputProvider == null)
            {
                inputProvider = GetComponent<DualInputProvider>() ?? FindFirstObjectByType<DualInputProvider>();
            }

            CacheRotations();
            _blend = 0f;
            _isGearRaised = false;
            ApplyPose(0f);
            UpdatePivotActiveState(0f);
        }

        private void OnEnable()
        {
            if (inputProvider != null)
            {
                inputProvider.OnGearTogglePressed += HandleGearTogglePressed;
            }
        }

        private void OnDisable()
        {
            if (inputProvider != null)
            {
                inputProvider.OnGearTogglePressed -= HandleGearTogglePressed;
            }
        }

        private void Update()
        {
            float target = _isGearRaised ? 1f : 0f;
            if (Mathf.Abs(_blend - target) < 0.0005f)
            {
                _blend = target;
                ApplyPose(_blend);
                UpdatePivotActiveState(_blend);
                return;
            }

            float step = 1f - Mathf.Exp(-lerpSpeed * Time.deltaTime);
            _blend = Mathf.Lerp(_blend, target, step);

            if (Mathf.Abs(_blend - target) < 0.001f)
            {
                _blend = target;
            }

            ApplyPose(_blend);
            UpdatePivotActiveState(_blend);
        }

        /// <summary>
        /// Updates the world-space wristwatch display text.
        /// </summary>
        public void SetWatchText(string formattedTime)
        {
            if (watchTimeText != null)
            {
                watchTimeText.text = formattedTime ?? string.Empty;
            }
        }

        /// <summary>
        /// Updates the world-space pocket notepad sections.
        /// </summary>
        public void SetNotepadText(string currentObjective, string earnedCluesBlock, string act3PathsBlock)
        {
            if (notepadObjectiveText != null)
            {
                notepadObjectiveText.text = currentObjective ?? string.Empty;
            }

            if (notepadCluesText != null)
            {
                notepadCluesText.text = earnedCluesBlock ?? string.Empty;
            }

            if (notepadPathsText != null)
            {
                notepadPathsText.text = act3PathsBlock ?? string.Empty;
            }
        }

        /// <summary>
        /// Forces the wristwatch and notepad down immediately (e.g., during jumpscares or cutscenes).
        /// </summary>
        public void ForceLowerGear()
        {
            bool wasRaised = _isGearRaised;
            _isGearRaised = false;

            if (wasRaised)
            {
                OnGearToggled?.Invoke(false);
            }
        }

        private void HandleGearTogglePressed()
        {
            _isGearRaised = !_isGearRaised;
            if (_isGearRaised)
            {
                SetPivotsActive(true);
            }

            OnGearToggled?.Invoke(_isGearRaised);
        }

        private void CacheRotations()
        {
            _watchHiddenRot = Quaternion.Euler(watchHiddenLocalEuler);
            _watchRaisedRot = Quaternion.Euler(watchRaisedLocalEuler);
            _notepadHiddenRot = Quaternion.Euler(notepadHiddenLocalEuler);
            _notepadRaisedRot = Quaternion.Euler(notepadRaisedLocalEuler);
        }

        private void ApplyPose(float t)
        {
            if (leftHandWatchPivot != null)
            {
                leftHandWatchPivot.localPosition = Vector3.Lerp(watchHiddenLocalPosition, watchRaisedLocalPosition, t);
                leftHandWatchPivot.localRotation = Quaternion.Slerp(_watchHiddenRot, _watchRaisedRot, t);
            }

            if (rightHandNotepadPivot != null)
            {
                rightHandNotepadPivot.localPosition = Vector3.Lerp(notepadHiddenLocalPosition, notepadRaisedLocalPosition, t);
                rightHandNotepadPivot.localRotation = Quaternion.Slerp(_notepadHiddenRot, _notepadRaisedRot, t);
            }
        }

        private void UpdatePivotActiveState(float t)
        {
            if (!deactivatePivotsWhenHidden)
            {
                return;
            }

            bool shouldBeActive = _isGearRaised || t > 0.002f;
            SetPivotsActive(shouldBeActive);
        }

        private void SetPivotsActive(bool active)
        {
            if (leftHandWatchPivot != null && leftHandWatchPivot.gameObject.activeSelf != active)
            {
                leftHandWatchPivot.gameObject.SetActive(active);
            }

            if (rightHandNotepadPivot != null && rightHandNotepadPivot.gameObject.activeSelf != active)
            {
                rightHandNotepadPivot.gameObject.SetActive(active);
            }
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            CacheRotations();
        }
#endif
    }
}
