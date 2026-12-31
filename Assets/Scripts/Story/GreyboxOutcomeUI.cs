using System.Collections;
using HotelOblivion.Player;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace HotelOblivion.Story
{
    /// <summary>
    /// Lightweight Phase 2 overlay controller providing live subtitles, Preta drowsiness vignette,
    /// impact hit flash, Death Fate rewind screen, and Ending summary screen.
    /// </summary>
    public class GreyboxOutcomeUI : MonoBehaviour
    {
        /// <summary>
        /// Active singleton instance of <see cref="GreyboxOutcomeUI"/>.
        /// </summary>
        public static GreyboxOutcomeUI Instance { get; private set; }

        [Header("Diegetic Subtitle / Event Banner")]
        [SerializeField] private CanvasGroup subtitleGroup;
        [SerializeField] private TMP_Text subtitleText;

        [Header("Screen Effects")]
        [SerializeField] private Image pretaVignetteImage;
        [SerializeField] private Image impactFlashImage;
        [SerializeField, Min(0.05f)] private float hitFlashDuration = 0.25f;
        [SerializeField, Range(0f, 1f)] private float hitFlashMaxAlpha = 0.5f;

        [Header("Death Fate Panel")]
        [SerializeField] private GameObject deathFatePanel;
        [SerializeField] private TMP_Text deathFateTitleText;
        [SerializeField] private TMP_Text deathFateReasonText;
        [SerializeField] private Button rewindButton;
        [SerializeField] private TMP_Text rewindButtonLabel;
        [SerializeField] private Button restartFromFateButton;

        [Header("Ending Panel")]
        [SerializeField] private GameObject endingPanel;
        [SerializeField] private TMP_Text endingTierText;
        [SerializeField] private TMP_Text endingTitleText;
        [SerializeField] private TMP_Text endingSummaryText;
        [SerializeField] private TMP_Text endingMetaCounterText;
        [SerializeField] private Button playAgainButton;

        /// <summary>
        /// True while either the Death Fate screen or Ending screen is currently displayed.
        /// </summary>
        public bool IsOutcomeScreenOpen => _isOutcomeScreenOpen;

        private bool _isOutcomeScreenOpen;
        private Coroutine _subtitleCoroutine;
        private Coroutine _hitFlashCoroutine;
        private bool _subscribedToRewind;

        private DualInputProvider _inputProvider;
        private PlayerMotor _playerMotor;
        private DiegeticGearController _diegeticGear;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            ResolvePlayerReferences();
            HideAllOverlays();
        }

        private void OnEnable()
        {
            if (rewindButton != null) rewindButton.onClick.AddListener(HandleRewindClicked);
            if (restartFromFateButton != null) restartFromFateButton.onClick.AddListener(HandleRestartSceneClicked);
            if (playAgainButton != null) playAgainButton.onClick.AddListener(HandleRestartSceneClicked);
            TrySubscribeRewind();
        }

        private void Start()
        {
            TrySubscribeRewind();
        }

        private void OnDisable()
        {
            if (rewindButton != null) rewindButton.onClick.RemoveListener(HandleRewindClicked);
            if (restartFromFateButton != null) restartFromFateButton.onClick.RemoveListener(HandleRestartSceneClicked);
            if (playAgainButton != null) playAgainButton.onClick.RemoveListener(HandleRestartSceneClicked);
            UnsubscribeRewind();
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        /// <summary>
        /// Displays a timed speaker subtitle banner for playtest dialogue, cues, and clock chimes.
        /// </summary>
        public void ShowSubtitle(string speaker, string message, Color speakerColor, float duration = 4f)
        {
            if (subtitleText == null || subtitleGroup == null)
            {
                Debug.Log($"[{speaker}] {message}");
                return;
            }

            string hex = ColorUtility.ToHtmlStringRGB(speakerColor);
            subtitleText.text = string.IsNullOrEmpty(speaker)
                ? message
                : $"<color=#{hex}><b>{speaker}:</b></color> {message}";

            if (_subtitleCoroutine != null)
            {
                StopCoroutine(_subtitleCoroutine);
            }

            _subtitleCoroutine = StartCoroutine(SubtitleRoutine(Mathf.Max(0.5f, duration)));
        }

        /// <summary>
        /// Sets the Preta Room 105 drowsiness black vignette opacity (0 = awake, 1 = unconscious).
        /// </summary>
        public void SetPretaDrowsiness(float normalized01)
        {
            if (pretaVignetteImage == null)
            {
                return;
            }

            float clamped = Mathf.Clamp01(normalized01);
            Color c = pretaVignetteImage.color;
            c.a = clamped * 0.92f;
            pretaVignetteImage.color = c;
            pretaVignetteImage.gameObject.SetActive(clamped > 0.005f);
        }

        /// <summary>
        /// Triggers a brief red impact flash (used when a Room 106 throwable chair staggers the player).
        /// </summary>
        public void TriggerHitFlash()
        {
            if (impactFlashImage == null)
            {
                return;
            }

            if (_hitFlashCoroutine != null)
            {
                StopCoroutine(_hitFlashCoroutine);
            }

            _hitFlashCoroutine = StartCoroutine(HitFlashRoutine());
        }

        /// <summary>
        /// Displays a collectible rewindable Death Fate screen, freezing gameplay and recording meta progress.
        /// </summary>
        public void ShowDeathFate(DeathFateId fateId, string title, string reason)
        {
            if (_isOutcomeScreenOpen)
            {
                return;
            }

            _isOutcomeScreenOpen = true;
            FreezeForOutcome();

            MetaProgressSave.Instance?.DiscoverFate(fateId);

            if (deathFateTitleText != null) deathFateTitleText.text = title;
            if (deathFateReasonText != null) deathFateReasonText.text = reason;

            CheckpointRewindManager rewind = CheckpointRewindManager.Instance;
            bool hasCheckpoint = rewind != null && rewind.HasSavedCheckpoint();
            if (rewindButton != null)
            {
                rewindButton.interactable = hasCheckpoint;
            }

            if (rewindButtonLabel != null)
            {
                if (rewind != null && rewind.CanRewindForFree())
                {
                    rewindButtonLabel.text = $"Free Rewind ({rewind.FreeRewindsRemaining} left)";
                }
                else
                {
                    rewindButtonLabel.text = "Watch Ad / Rewind [Test]";
                }
            }

            if (deathFatePanel != null)
            {
                deathFatePanel.SetActive(true);
            }
        }

        /// <summary>
        /// Displays an Ending outcome screen, stops the clock, clears the active checkpoint, and unlocks meta progress.
        /// </summary>
        public void ShowEnding(EndingId endingId, string title, string tierLabel, string epilogueSummary)
        {
            if (_isOutcomeScreenOpen)
            {
                return;
            }

            _isOutcomeScreenOpen = true;
            FreezeForOutcome();

            CheckpointRewindManager.Instance?.ClearSavedCheckpointFile();
            MetaProgressSave meta = MetaProgressSave.Instance;
            meta?.UnlockEnding(endingId);

            if (endingTierText != null) endingTierText.text = tierLabel;
            if (endingTitleText != null) endingTitleText.text = title;
            if (endingSummaryText != null) endingSummaryText.text = epilogueSummary;

            if (endingMetaCounterText != null)
            {
                int endingsCount = meta != null ? meta.GetUnlockedEndingCount() : 0;
                int fatesCount = meta != null ? meta.GetDiscoveredFateCount() : 0;
                endingMetaCounterText.text = $"Endings Unlocked: {endingsCount}/6  |  Death Fates: {fatesCount}/8";
            }

            if (endingPanel != null)
            {
                endingPanel.SetActive(true);
            }
        }

        /// <summary>
        /// Immediately hides fate, ending, and vignette overlays and restores gameplay control.
        /// </summary>
        public void HideOutcomeScreens()
        {
            _isOutcomeScreenOpen = false;
            if (deathFatePanel != null) deathFatePanel.SetActive(false);
            if (endingPanel != null) endingPanel.SetActive(false);
            SetPretaDrowsiness(0f);

            ResolvePlayerReferences();
            _playerMotor?.SetMovementFrozen(false);
            _inputProvider?.SetInputLocked(false);
            GlobalClockManager.Instance?.SetClockPaused(false);
        }

        private void HideAllOverlays()
        {
            if (subtitleGroup != null)
            {
                subtitleGroup.alpha = 0f;
                subtitleGroup.gameObject.SetActive(false);
            }

            if (deathFatePanel != null) deathFatePanel.SetActive(false);
            if (endingPanel != null) endingPanel.SetActive(false);
            SetPretaDrowsiness(0f);

            if (impactFlashImage != null)
            {
                Color c = impactFlashImage.color;
                c.a = 0f;
                impactFlashImage.color = c;
                impactFlashImage.gameObject.SetActive(false);
            }
        }

        private void FreezeForOutcome()
        {
            ResolvePlayerReferences();
            GlobalClockManager.Instance?.SetClockPaused(true);
            _diegeticGear?.ForceLowerGear();
            _playerMotor?.SetMovementFrozen(true);
            _inputProvider?.SetInputLocked(true);
        }

        private void HandleRewindClicked()
        {
            CheckpointRewindManager rewind = CheckpointRewindManager.Instance;
            if (rewind == null || !rewind.HasSavedCheckpoint())
            {
                return;
            }

            bool consumeFree = rewind.CanRewindForFree();
            rewind.RewindToLastCheckpoint(consumeFreeRewind: consumeFree);
            HideOutcomeScreens();
        }

        private void HandleRestartSceneClicked()
        {
            Time.timeScale = 1f;
            ResolvePlayerReferences();

            bool isMobile = _inputProvider != null && _inputProvider.IsMobileMode;
            Cursor.lockState = isMobile ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = isMobile;

            Scene active = SceneManager.GetActiveScene();
            SceneManager.LoadScene(active.buildIndex);
        }

        private IEnumerator SubtitleRoutine(float duration)
        {
            subtitleGroup.gameObject.SetActive(true);
            subtitleGroup.alpha = 1f;

            yield return new WaitForSeconds(duration);

            float fade = 0.4f;
            float elapsed = 0f;
            while (elapsed < fade)
            {
                elapsed += Time.deltaTime;
                subtitleGroup.alpha = Mathf.Lerp(1f, 0f, elapsed / fade);
                yield return null;
            }

            subtitleGroup.alpha = 0f;
            subtitleGroup.gameObject.SetActive(false);
            _subtitleCoroutine = null;
        }

        private IEnumerator HitFlashRoutine()
        {
            impactFlashImage.gameObject.SetActive(true);
            float half = hitFlashDuration * 0.35f;
            float elapsed = 0f;

            Color c = impactFlashImage.color;
            while (elapsed < half)
            {
                elapsed += Time.deltaTime;
                c.a = Mathf.Lerp(0f, hitFlashMaxAlpha, elapsed / half);
                impactFlashImage.color = c;
                yield return null;
            }

            float fadeOut = hitFlashDuration - half;
            elapsed = 0f;
            while (elapsed < fadeOut)
            {
                elapsed += Time.deltaTime;
                c.a = Mathf.Lerp(hitFlashMaxAlpha, 0f, elapsed / fadeOut);
                impactFlashImage.color = c;
                yield return null;
            }

            c.a = 0f;
            impactFlashImage.color = c;
            impactFlashImage.gameObject.SetActive(false);
            _hitFlashCoroutine = null;
        }

        private void ResolvePlayerReferences()
        {
            if (_inputProvider == null) _inputProvider = FindFirstObjectByType<DualInputProvider>();
            if (_playerMotor == null) _playerMotor = FindFirstObjectByType<PlayerMotor>();
            if (_diegeticGear == null) _diegeticGear = FindFirstObjectByType<DiegeticGearController>();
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
            if (_isOutcomeScreenOpen)
            {
                HideOutcomeScreens();
            }
            else
            {
                SetPretaDrowsiness(0f);
            }
        }
    }
}
