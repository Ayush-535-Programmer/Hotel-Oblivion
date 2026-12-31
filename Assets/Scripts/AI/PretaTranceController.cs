using HotelOblivion.Player;
using HotelOblivion.Story;
using HotelOblivion.World;
using UnityEngine;

namespace HotelOblivion.AI
{
    /// <summary>
    /// Controls the Room 105 Preta sleep trance trap.
    /// Once entered, drowsiness persists until washed off at Room 103's cold washbasin (stealing 35+ minutes).
    /// </summary>
    [DefaultExecutionOrder(10)]
    public class PretaTranceController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private SimpleStoryInteractable room103ColdWashbasin;
        [Tooltip("Warm bait lights inside Room 105 that stay lit during the blackout.")]
        [SerializeField] private Light[] cozyRoom105Lights;

        [Header("Trance Settings")]
        [SerializeField, Min(2f)] private float maxTranceDuration = 10.0f;
        [SerializeField, Min(1f)] private float penaltyClockMinutes = 35f;

        /// <summary>
        /// True while the player is currently afflicted by the Preta sleep trance.
        /// </summary>
        public bool IsTranceActive => _isTranceActive;

        private bool _isTranceActive;
        private float _tranceElapsed;
        private bool _whisper40Shown;
        private bool _whisper75Shown;
        private bool _subscribedToRewind;

        private void Awake()
        {
            if (room103ColdWashbasin != null)
            {
                room103ColdWashbasin.SetInteractableActive(false);
            }
        }

        private void OnEnable()
        {
            if (room103ColdWashbasin != null)
            {
                room103ColdWashbasin.OnCompleted += HandleWashbasinUsed;
            }

            TrySubscribeRewind();
        }

        private void Start()
        {
            TrySubscribeRewind();
        }

        private void OnDisable()
        {
            if (room103ColdWashbasin != null)
            {
                room103ColdWashbasin.OnCompleted -= HandleWashbasinUsed;
            }

            UnsubscribeRewind();
        }

        private void Update()
        {
            if (!_isTranceActive || (GreyboxOutcomeUI.Instance != null && GreyboxOutcomeUI.Instance.IsOutcomeScreenOpen))
            {
                return;
            }

            _tranceElapsed += Time.deltaTime;
            float normalized = Mathf.Clamp01(_tranceElapsed / maxTranceDuration);
            GreyboxOutcomeUI.Instance?.SetPretaDrowsiness(normalized);

            if (!_whisper40Shown && normalized >= 0.4f)
            {
                _whisper40Shown = true;
                GreyboxOutcomeUI.Instance?.ShowSubtitle(
                    "Preta",
                    "Close your eyes... the morning can wait...",
                    new Color(0.75f, 0.65f, 0.95f),
                    2.5f);
            }

            if (!_whisper75Shown && normalized >= 0.75f)
            {
                _whisper75Shown = true;
                GreyboxOutcomeUI.Instance?.ShowSubtitle(
                    "Ryan",
                    "Krish! Stay awake! Cold water—Room 103's washbasin NOW!",
                    new Color(0.6f, 0.9f, 1f),
                    2.5f);
            }

            if (_tranceElapsed >= maxTranceDuration)
            {
                _isTranceActive = false;
                GreyboxOutcomeUI.Instance?.ShowDeathFate(
                    DeathFateId.DeepSleep,
                    "Deep Sleep",
                    "The Preta's warmth pulled you under in Room 105 before you reached cold water.");
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (_isTranceActive || !IsPlayerCollider(other))
            {
                return;
            }

            _isTranceActive = true;
            _tranceElapsed = 0f;
            _whisper40Shown = false;
            _whisper75Shown = false;

            if (room103ColdWashbasin != null)
            {
                room103ColdWashbasin.ResetInteractable();
                room103ColdWashbasin.SetInteractableActive(true);
            }

            GreyboxOutcomeUI.Instance?.ShowSubtitle(
                "Preta",
                "It's so warm in here... rest just a minute...",
                new Color(0.75f, 0.65f, 0.95f),
                3f);
        }

        /// <summary>
        /// Toggles the warm bait lights inside Room 105.
        /// </summary>
        public void SetCozyLightsActive(bool active)
        {
            if (cozyRoom105Lights == null)
            {
                return;
            }

            for (int i = 0; i < cozyRoom105Lights.Length; i++)
            {
                if (cozyRoom105Lights[i] != null)
                {
                    cozyRoom105Lights[i].enabled = active;
                }
            }
        }

        /// <summary>
        /// Clears trance progress, resets vignette alpha, and disables the washbasin prompt until re-triggered.
        /// </summary>
        public void ResetTrance()
        {
            _isTranceActive = false;
            _tranceElapsed = 0f;
            _whisper40Shown = false;
            _whisper75Shown = false;
            GreyboxOutcomeUI.Instance?.SetPretaDrowsiness(0f);

            if (room103ColdWashbasin != null)
            {
                room103ColdWashbasin.ResetInteractable();
                room103ColdWashbasin.SetInteractableActive(false);
            }
        }

        private void HandleWashbasinUsed(SimpleStoryInteractable _)
        {
            if (!_isTranceActive)
            {
                return;
            }

            ResetTrance();
            GlobalClockManager.Instance?.AddPenaltyMinutes(penaltyClockMinutes);

            GreyboxOutcomeUI.Instance?.ShowSubtitle(
                "Krish",
                $"Cold water jolts you awake... {Mathf.RoundToInt(penaltyClockMinutes)} minutes just vanished! Check your watch!",
                new Color(0.55f, 0.9f, 1f),
                4.5f);
        }

        private static bool IsPlayerCollider(Collider other)
        {
            return other.GetComponentInParent<PlayerMotor>() != null || other.CompareTag("Player");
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
            ResetTrance();
        }
    }
}
