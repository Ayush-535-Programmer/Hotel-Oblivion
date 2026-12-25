using System;
using UnityEngine;

namespace HotelOblivion.Story
{
    /// <summary>
    /// Tracks the global survival clock from 11:30 PM (0 elapsed mins) to 3:00 AM (210 elapsed mins),
    /// emitting formatted watch updates and one-shot hour/warning/deadline events.
    /// </summary>
    public class GlobalClockManager : MonoBehaviour
    {
        /// <summary>
        /// Starting offset relative to midnight (-30 = 11:30 PM).
        /// </summary>
        public const float StartMinutesFromMidnight = -30f;

        /// <summary>
        /// Elapsed in-game minutes representing the 3:00 AM deadline.
        /// </summary>
        public const float DeadlineElapsedMinutes = 210f;

        private const float Chime12Elapsed = 30f;
        private const float Chime1Elapsed = 90f;
        private const float Chime2Elapsed = 150f;
        private const float FinalStretchElapsed = 195f;

        /// <summary>
        /// Active singleton instance of <see cref="GlobalClockManager"/>.
        /// </summary>
        public static GlobalClockManager Instance { get; private set; }

        [Header("Clock Settings")]
        [Tooltip("How many in-game minutes pass per 1 real-world minute (7.5 = ~28 minute survival run).")]
        [SerializeField, Min(0.1f)] private float inGameMinutesPerRealMinute = 7.5f;

        [Tooltip("If true, the clock advances each frame during Play Mode.")]
        [SerializeField] private bool clockRunning;

        /// <summary>
        /// Fired whenever the formatted display string changes (e.g., "11:30 PM" -> "11:31 PM").
        /// </summary>
        public event Action<string> OnFormattedTimeChanged;

        /// <summary>
        /// Fired once per hour chime crossed (12, 1, or 2).
        /// </summary>
        public event Action<int> OnHourChime;

        /// <summary>
        /// Fired once when the clock reaches 2:45 AM (195 elapsed minutes).
        /// </summary>
        public event Action OnFinalStretch245AM;

        /// <summary>
        /// Fired once when the clock reaches 3:00 AM (210 elapsed minutes). Automatically stops the clock.
        /// </summary>
        public event Action OnThreeAMReached;

        private float _elapsedMinutes;
        private string _lastFormattedTime = string.Empty;

        private bool _chime12Fired;
        private bool _chime1Fired;
        private bool _chime2Fired;
        private bool _finalStretchFired;
        private bool _threeAMFired;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            _lastFormattedTime = GetFormattedTime();
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void Update()
        {
            if (!clockRunning || _threeAMFired)
            {
                return;
            }

            float deltaMinutes = (Time.deltaTime / 60f) * inGameMinutesPerRealMinute;
            if (deltaMinutes <= 0f)
            {
                return;
            }

            AdvanceClock(deltaMinutes);
        }

        /// <summary>
        /// Resets the clock back to 11:30 PM, clears all milestone flags, and optionally starts ticking.
        /// </summary>
        public void ResetClock(bool autoStart = true)
        {
            _elapsedMinutes = 0f;
            clockRunning = autoStart;
            ResetMilestoneFlags();
            EmitFormattedTime(force: true);
        }

        /// <summary>
        /// Pauses or resumes clock progression.
        /// </summary>
        public void SetClockPaused(bool paused)
        {
            clockRunning = !paused && !_threeAMFired;
        }

        /// <summary>
        /// Immediately adds penalty minutes (e.g., +35 to +40 for Preta Room 105 sleep trap),
        /// clamping to 3:00 AM and firing any crossed chime/warning/deadline events immediately.
        /// </summary>
        public void AddPenaltyMinutes(float penaltyMins)
        {
            if (penaltyMins <= 0f || _threeAMFired)
            {
                return;
            }

            AdvanceClock(penaltyMins);
        }

        /// <summary>
        /// Returns elapsed in-game minutes since 11:30 PM (0 to 210).
        /// </summary>
        public float GetElapsedMinutes()
        {
            return _elapsedMinutes;
        }

        /// <summary>
        /// Restores elapsed minutes from a checkpoint and recalculates milestone flags cleanly
        /// so future chimes fire again after a rewind without re-firing already-passed chimes.
        /// </summary>
        public void RestoreElapsedMinutes(float savedElapsed)
        {
            _elapsedMinutes = Mathf.Clamp(savedElapsed, 0f, DeadlineElapsedMinutes);

            _chime12Fired = _elapsedMinutes >= Chime12Elapsed;
            _chime1Fired = _elapsedMinutes >= Chime1Elapsed;
            _chime2Fired = _elapsedMinutes >= Chime2Elapsed;
            _finalStretchFired = _elapsedMinutes >= FinalStretchElapsed;
            _threeAMFired = _elapsedMinutes >= DeadlineElapsedMinutes;

            if (_threeAMFired)
            {
                clockRunning = false;
            }

            EmitFormattedTime(force: true);
        }

        /// <summary>
        /// Formats the current clock time as a 12-hour string (e.g., "11:30 PM", "12:00 AM", "3:00 AM").
        /// </summary>
        public string GetFormattedTime()
        {
            int totalDisplayedMinutes = Mathf.FloorToInt(StartMinutesFromMidnight + _elapsedMinutes + 0.0001f);
            int minsInDay = totalDisplayedMinutes < 0
                ? 1440 + (totalDisplayedMinutes % 1440)
                : totalDisplayedMinutes % 1440;

            int hour24 = minsInDay / 60;
            int minute = minsInDay % 60;
            string period = hour24 >= 12 ? "PM" : "AM";
            int hour12 = hour24 % 12;
            if (hour12 == 0)
            {
                hour12 = 12;
            }

            return $"{hour12}:{minute:00} {period}";
        }

        private void AdvanceClock(float deltaMinutes)
        {
            _elapsedMinutes = Mathf.Clamp(_elapsedMinutes + deltaMinutes, 0f, DeadlineElapsedMinutes);

            EmitFormattedTime(force: false);
            EvaluateMilestones();
        }

        private void EvaluateMilestones()
        {
            if (!_chime12Fired && _elapsedMinutes >= Chime12Elapsed)
            {
                _chime12Fired = true;
                OnHourChime?.Invoke(12);
            }

            if (!_chime1Fired && _elapsedMinutes >= Chime1Elapsed)
            {
                _chime1Fired = true;
                OnHourChime?.Invoke(1);
            }

            if (!_chime2Fired && _elapsedMinutes >= Chime2Elapsed)
            {
                _chime2Fired = true;
                OnHourChime?.Invoke(2);
            }

            if (!_finalStretchFired && _elapsedMinutes >= FinalStretchElapsed)
            {
                _finalStretchFired = true;
                OnFinalStretch245AM?.Invoke();
            }

            if (!_threeAMFired && _elapsedMinutes >= DeadlineElapsedMinutes)
            {
                _threeAMFired = true;
                clockRunning = false;
                OnThreeAMReached?.Invoke();
            }
        }

        private void EmitFormattedTime(bool force)
        {
            string formatted = GetFormattedTime();
            if (force || !string.Equals(formatted, _lastFormattedTime, StringComparison.Ordinal))
            {
                _lastFormattedTime = formatted;
                OnFormattedTimeChanged?.Invoke(formatted);
            }
        }

        private void ResetMilestoneFlags()
        {
            _chime12Fired = false;
            _chime1Fired = false;
            _chime2Fired = false;
            _finalStretchFired = false;
            _threeAMFired = false;
        }
    }
}
