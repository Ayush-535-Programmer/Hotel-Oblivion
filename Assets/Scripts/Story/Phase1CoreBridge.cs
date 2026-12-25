using System.Text;
using HotelOblivion.Player;
using UnityEngine;

namespace HotelOblivion.Story
{
    /// <summary>
    /// Connects Batch 2 story/clock/checkpoint managers to Batch 1's <see cref="DiegeticGearController"/>
    /// and exposes Inspector ContextMenu helpers for quick Play Mode verification.
    /// </summary>
    public class Phase1CoreBridge : MonoBehaviour
    {
        [Header("References (Auto-Resolved If Empty)")]
        [SerializeField] private DiegeticGearController diegeticGear;
        [SerializeField] private HotelStateManager stateManager;
        [SerializeField] private GlobalClockManager clockManager;
        [SerializeField] private CheckpointRewindManager checkpointManager;

        private readonly StringBuilder _sb = new StringBuilder(256);

        private void Awake()
        {
            ResolveReferences();
        }

        private void OnEnable()
        {
            ResolveReferences();

            if (clockManager != null)
            {
                clockManager.OnFormattedTimeChanged += HandleFormattedTimeChanged;
            }

            if (stateManager != null)
            {
                stateManager.OnStateChanged += HandleStateChanged;
            }
        }

        private void Start()
        {
            RefreshAllDisplays();
        }

        private void OnDisable()
        {
            if (clockManager != null)
            {
                clockManager.OnFormattedTimeChanged -= HandleFormattedTimeChanged;
            }

            if (stateManager != null)
            {
                stateManager.OnStateChanged -= HandleStateChanged;
            }
        }

        /// <summary>
        /// Immediately pushes current clock time and notepad text to the diegetic gear.
        /// </summary>
        public void RefreshAllDisplays()
        {
            ResolveReferences();

            if (clockManager != null)
            {
                HandleFormattedTimeChanged(clockManager.GetFormattedTime());
            }

            if (stateManager != null)
            {
                HandleStateChanged();
            }
        }

        private void HandleFormattedTimeChanged(string formattedTime)
        {
            if (diegeticGear != null)
            {
                diegeticGear.SetWatchText(formattedTime);
            }
        }

        private void HandleStateChanged()
        {
            if (diegeticGear == null || stateManager == null)
            {
                return;
            }

            StoryStateSnapshot state = stateManager.CurrentState;
            if (state == null)
            {
                return;
            }

            string objective = state.currentObjectiveText ?? string.Empty;
            string cluesBlock = BuildCluesBlock(state);
            string act3PathsBlock = BuildAct3PathsBlock(state);

            diegeticGear.SetNotepadText(objective, cluesBlock, act3PathsBlock);
        }

        private string BuildCluesBlock(StoryStateSnapshot state)
        {
            _sb.Clear();

            if (state.knowsMantra && state.ritualOrder != null && state.ritualOrder.Length == 3)
            {
                _sb.Append("Bell Chant Order: ");
                _sb.Append(state.ritualOrder[0]);
                _sb.Append(" -> ");
                _sb.Append(state.ritualOrder[1]);
                _sb.Append(" -> ");
                _sb.Append(state.ritualOrder[2]);
            }

            if (state.followedRek && !string.IsNullOrEmpty(state.rekCodeWord))
            {
                if (_sb.Length > 0)
                {
                    _sb.AppendLine();
                }

                _sb.Append("Rek's Secret Word: ");
                _sb.Append(state.rekCodeWord);
            }

            return _sb.ToString();
        }

        private string BuildAct3PathsBlock(StoryStateSnapshot state)
        {
            if (!state.isAct3WarTableRead)
            {
                return string.Empty;
            }

            bool bellBlocked = !state.clerkTrust || state.bellShatteredByWard;
            bool room106Blocked = !state.clerkTrust || state.clerkSummoned;
            bool cellarBlocked = state.cellarSealedByBypass;

            _sb.Clear();
            AppendPathLine(_sb, "Lobby Bell (Night Manager)", bellBlocked);
            _sb.AppendLine();
            AppendPathLine(_sb, "Room 106 (Protective Ward)", room106Blocked);
            _sb.AppendLine();
            AppendPathLine(_sb, "Cellar (Rescue Rek)", cellarBlocked);

            return _sb.ToString();
        }

        private static void AppendPathLine(StringBuilder sb, string label, bool struckThrough)
        {
            if (struckThrough)
            {
                sb.Append("<s>");
                sb.Append(label);
                sb.Append("</s>");
            }
            else
            {
                sb.Append(label);
            }
        }

        private void ResolveReferences()
        {
            if (diegeticGear == null)
            {
                diegeticGear = FindFirstObjectByType<DiegeticGearController>();
            }

            if (stateManager == null)
            {
                stateManager = HotelStateManager.Instance ?? FindFirstObjectByType<HotelStateManager>();
            }

            if (clockManager == null)
            {
                clockManager = GlobalClockManager.Instance ?? FindFirstObjectByType<GlobalClockManager>();
            }

            if (checkpointManager == null)
            {
                checkpointManager = CheckpointRewindManager.Instance ?? FindFirstObjectByType<CheckpointRewindManager>();
            }
        }

        #region Play Mode Inspector Tests

        [ContextMenu("Test: Start New Run & Log Randomizers")]
        private void TestStartNewRun()
        {
            ResolveReferences();
            if (stateManager == null)
            {
                Debug.LogWarning("[Phase1CoreBridge] HotelStateManager not found.");
                return;
            }

            stateManager.StartNewRun();
            clockManager?.ResetClock(autoStart: true);
            checkpointManager?.ResetRunRewinds();

            StoryStateSnapshot s = stateManager.CurrentState;
            string order = s.ritualOrder != null && s.ritualOrder.Length == 3
                ? $"{s.ritualOrder[0]} -> {s.ritualOrder[1]} -> {s.ritualOrder[2]}"
                : "Invalid";

            Debug.Log($"[Phase1Test] New Run Started | Ritual Order: {order} | Alcove: {s.rekAlcoveSide} | Code Word: {s.rekCodeWord} | Clock: {clockManager?.GetFormattedTime()}");
        }

        [ContextMenu("Test: Simulate Room 103 Phone Answered")]
        private void TestPhoneAnswered()
        {
            ResolveReferences();
            if (stateManager == null)
            {
                Debug.LogWarning("[Phase1CoreBridge] HotelStateManager not found.");
                return;
            }

            stateManager.SetPhoneAnswered();
            Debug.Log("[Phase1Test] Room 103 phone answered: knowsMantra = true (check notepad for Bell Chant Order).");
        }

        [ContextMenu("Test: Simulate Rek Ate Candy (Breaks Clerk Trust)")]
        private void TestRekAteCandy()
        {
            ResolveReferences();
            if (stateManager == null)
            {
                Debug.LogWarning("[Phase1CoreBridge] HotelStateManager not found.");
                return;
            }

            stateManager.SetRekAteCandy();
            Debug.Log($"[Phase1Test] Rek ate candy: rekTainted = {stateManager.CurrentState.rekTainted}, clerkTrust = {stateManager.CurrentState.clerkTrust}.");
        }

        [ContextMenu("Test: Simulate Room 105 Preta Penalty (+35 Mins)")]
        private void TestPretaPenalty()
        {
            ResolveReferences();
            if (clockManager == null)
            {
                Debug.LogWarning("[Phase1CoreBridge] GlobalClockManager not found.");
                return;
            }

            clockManager.AddPenaltyMinutes(35f);
            Debug.Log($"[Phase1Test] Preta +35m penalty applied. Clock is now {clockManager.GetFormattedTime()} ({clockManager.GetElapsedMinutes():F1} elapsed mins).");
        }

        [ContextMenu("Test: Save Checkpoint")]
        private void TestSaveCheckpoint()
        {
            ResolveReferences();
            if (checkpointManager == null)
            {
                Debug.LogWarning("[Phase1CoreBridge] CheckpointRewindManager not found.");
                return;
            }

            checkpointManager.SaveCheckpoint(BeatCheckpointId.Room103Crisis);
            Debug.Log($"[Phase1Test] Saved checkpoint ({BeatCheckpointId.Room103Crisis}) at {clockManager?.GetFormattedTime()}.");
        }

        [ContextMenu("Test: Rewind To Last Checkpoint")]
        private void TestRewindCheckpoint()
        {
            ResolveReferences();
            if (checkpointManager == null)
            {
                Debug.LogWarning("[Phase1CoreBridge] CheckpointRewindManager not found.");
                return;
            }

            checkpointManager.RewindToLastCheckpoint(consumeFreeRewind: true);
            Debug.Log($"[Phase1Test] Rewound to last checkpoint. Clock: {clockManager?.GetFormattedTime()} | Free Rewinds Left: {checkpointManager.FreeRewindsRemaining}.");
        }

        #endregion
    }
}
