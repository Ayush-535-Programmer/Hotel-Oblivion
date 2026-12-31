using System;
using UnityEngine;

namespace HotelOblivion.Story
{
    /// <summary>
    /// Central story brain holding all locked flags, anti-metagaming randomizers,
    /// rule-enforced mutators, ritual validation, and ending evaluation.
    /// </summary>
    public class HotelStateManager : MonoBehaviour
    {
        private const string DefaultObjective = "Check in at the Reception Desk";

        private static readonly string[] CodeWordPool =
        {
            "Goa",
            "Blue Bike",
            "Hostel Roof",
            "Maths Exam"
        };

        /// <summary>
        /// Active singleton instance of <see cref="HotelStateManager"/>.
        /// </summary>
        public static HotelStateManager Instance { get; private set; }

        /// <summary>
        /// Read-only access to the active story snapshot. Use mutator methods to change state safely.
        /// </summary>
        public StoryStateSnapshot CurrentState => _state;

        /// <summary>
        /// Fired whenever story flags, objective text, or randomizers change.
        /// </summary>
        public event Action OnStateChanged;

        [Header("Debug Snapshot (Read In Inspector)")]
        [SerializeField] private StoryStateSnapshot _state = new StoryStateSnapshot();

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;

            if (_state == null)
            {
                _state = new StoryStateSnapshot();
            }

            EnsureValidRitualOrder(_state);
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        /// <summary>
        /// Resets all story flags to their starting defaults and rolls all 3 fresh per-run randomizers.
        /// </summary>
        public void StartNewRun()
        {
            _state = new StoryStateSnapshot
            {
                clerkTrust = true,
                knowsMantra = false,
                rekTainted = false,
                followedRek = false,
                hasWard = false,
                clerkSummoned = false,
                rekRescued = false,
                rescuedWithMimic = false,
                frontDoorsUnlocked = false,
                cellarSealedByBypass = false,
                bellShatteredByWard = false,
                vaultSealed = false,
                clerkProvokeCount = 0,
                currentObjectiveText = DefaultObjective,
                isAct3WarTableRead = false,
                ritualOrder = GenerateShuffledRitualOrder(),
                rekAlcoveSide = (AlcoveSide)UnityEngine.Random.Range(0, 2),
                rekCodeWord = CodeWordPool[UnityEngine.Random.Range(0, CodeWordPool.Length)]
            };

            NotifyStateChanged();
        }

        /// <summary>
        /// Increments the Lobby Clerk provocation count. Breaks <c>clerkTrust</c> at 2; returns the new count
        /// so BeatDirector can trigger Fate #8 (<see cref="DeathFateId.RudeGuest"/>) at 3.
        /// </summary>
        public int RecordClerkProvocation()
        {
            _state.clerkProvokeCount++;
            if (_state.clerkProvokeCount >= 2)
            {
                _state.clerkTrust = false;
            }

            NotifyStateChanged();
            return _state.clerkProvokeCount;
        }

        /// <summary>
        /// Marks the Room 103 phone as answered before Ring 6, revealing the Bell ritual mantra order.
        /// </summary>
        public void SetPhoneAnswered()
        {
            _state.knowsMantra = true;
            NotifyStateChanged();
        }

        /// <summary>
        /// Marks Rek as tainted after eating candy in Room 103 and automatically breaks Clerk trust.
        /// </summary>
        public void SetRekAteCandy()
        {
            _state.rekTainted = true;
            _state.clerkTrust = false;
            NotifyStateChanged();
        }

        /// <summary>
        /// Records whether the player rushed into Room 108 to follow Rek before repairing the Fuse Box.
        /// </summary>
        public void SetFollowedRekIn108(bool followed)
        {
            _state.followedRek = followed;
            NotifyStateChanged();
        }

        /// <summary>
        /// Marks the Room 106 Protective Ward as collected and automatically shatters the Lobby Bell.
        /// </summary>
        public void SetWardCollected()
        {
            _state.hasWard = true;
            _state.bellShatteredByWard = true;
            NotifyStateChanged();
        }

        /// <summary>
        /// Attempts to summon the Clerk via the Lobby Bell (3x ring).
        /// Fails if Clerk trust is broken or the Bell was shattered by the Ward.
        /// </summary>
        public bool TrySummonClerk()
        {
            if (!_state.clerkTrust || _state.bellShatteredByWard)
            {
                return false;
            }

            _state.clerkSummoned = true;
            NotifyStateChanged();
            return true;
        }

        /// <summary>
        /// Records that the Service Chute bypass cable was pulled, sealing the Cellar and unlocking Front Doors.
        /// </summary>
        public void SetBypassCablePulled()
        {
            _state.cellarSealedByBypass = true;
            _state.frontDoorsUnlocked = true;
            NotifyStateChanged();
        }

        /// <summary>
        /// Records escaping the Basement with either the real Rek or the Pishacha Mimic.
        /// </summary>
        public void SetRekRescued(bool isRealRek)
        {
            if (isRealRek)
            {
                _state.rekRescued = true;
                _state.rescuedWithMimic = false;
            }
            else
            {
                _state.rescuedWithMimic = true;
                _state.rekRescued = false;
            }

            NotifyStateChanged();
        }

        /// <summary>
        /// Sets whether the hotel Front Doors are unlocked.
        /// </summary>
        public void SetFrontDoorsUnlocked(bool unlocked)
        {
            _state.frontDoorsUnlocked = unlocked;
            NotifyStateChanged();
        }

        /// <summary>
        /// Marks the Cracked Seal Vault as permanently sealed and unlocks the hotel Front Doors.
        /// </summary>
        public void SetVaultSealed()
        {
            _state.vaultSealed = true;
            _state.frontDoorsUnlocked = true;
            NotifyStateChanged();
        }

        /// <summary>
        /// Sets whether the Act 3 Office War Table has been read.
        /// </summary>
        public void SetWarTableRead(bool read)
        {
            _state.isAct3WarTableRead = read;
            NotifyStateChanged();
        }

        /// <summary>
        /// Updates the current objective line displayed on the player's pocket notepad.
        /// </summary>
        public void SetCurrentObjective(string text)
        {
            _state.currentObjectiveText = text ?? string.Empty;
            NotifyStateChanged();
        }

        /// <summary>
        /// Returns true when all locked prerequisites for the Best Ending Vault ritual are satisfied.
        /// </summary>
        public bool CanPerformBestVaultRitual()
        {
            return _state.knowsMantra
                && _state.hasWard
                && _state.followedRek
                && !_state.rekTainted
                && !_state.clerkSummoned;
        }

        /// <summary>
        /// Validates a single Vault Bell strike against the current run's randomized ritual order.
        /// </summary>
        public bool ValidateBellStrike(int stepIndex, RitualSymbol struckSymbol)
        {
            if (!_state.knowsMantra || _state.ritualOrder == null)
            {
                return false;
            }

            if (stepIndex < 0 || stepIndex >= _state.ritualOrder.Length)
            {
                return false;
            }

            return _state.ritualOrder[stepIndex] == struckSymbol;
        }

        /// <summary>
        /// Evaluates which survival ending (Endings 1-5) is earned upon exiting the Front Doors before 3:00 AM.
        /// </summary>
        public EndingId EvaluateEscapeEnding()
        {
            if (_state.vaultSealed && CanPerformBestVaultRitual())
            {
                return EndingId.DawnBreaksOverOblivion;
            }

            if (_state.clerkSummoned && _state.rekRescued)
            {
                return EndingId.NightManagersDebt;
            }

            if (_state.cellarSealedByBypass || (!_state.rekRescued && !_state.rescuedWithMimic))
            {
                return EndingId.EmptyBackseat;
            }

            if (_state.rescuedWithMimic || _state.rekTainted)
            {
                return EndingId.PassengerWhoShouldntBeThere;
            }

            return EndingId.OutBeforeThree;
        }

        /// <summary>
        /// Exports a deep copy of the active story state for checkpointing.
        /// </summary>
        public StoryStateSnapshot ExportSnapshot()
        {
            return _state.Clone();
        }

        /// <summary>
        /// Restores a previously exported snapshot and notifies listeners.
        /// </summary>
        public void ApplySnapshot(StoryStateSnapshot snapshot)
        {
            _state = snapshot != null ? snapshot.Clone() : new StoryStateSnapshot();
            EnsureValidRitualOrder(_state);
            NotifyStateChanged();
        }

        private void NotifyStateChanged()
        {
            OnStateChanged?.Invoke();
        }

        private static RitualSymbol[] GenerateShuffledRitualOrder()
        {
            RitualSymbol[] symbols = { RitualSymbol.Agni, RitualSymbol.Chandra, RitualSymbol.Trishul };

            // Fisher-Yates shuffle using UnityEngine.Random.
            for (int i = symbols.Length - 1; i > 0; i--)
            {
                int swapIndex = UnityEngine.Random.Range(0, i + 1);
                RitualSymbol temp = symbols[i];
                symbols[i] = symbols[swapIndex];
                symbols[swapIndex] = temp;
            }

            return symbols;
        }

        private static void EnsureValidRitualOrder(StoryStateSnapshot snapshot)
        {
            if (snapshot.ritualOrder == null || snapshot.ritualOrder.Length != 3)
            {
                snapshot.ritualOrder = new[] { RitualSymbol.Agni, RitualSymbol.Chandra, RitualSymbol.Trishul };
            }
        }
    }
}
