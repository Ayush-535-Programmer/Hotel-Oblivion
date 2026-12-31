using System.Collections;
using HotelOblivion.AI;
using HotelOblivion.Core;
using HotelOblivion.Player;
using HotelOblivion.World;
using UnityEngine;

namespace HotelOblivion.Story
{
    /// <summary>
    /// Master Phase 2 orchestrator wiring Beats 1-7, diegetic timers, checkpoints,
    /// the 3:00 AM deadline (Ending 6), and Lobby Front Door exits (Endings 1-5).
    /// </summary>
    [DefaultExecutionOrder(25)]
    public class BeatDirector : MonoBehaviour
    {
        private const float OneThirtyAMElapsed = 120f;

        /// <summary>
        /// Active singleton instance of <see cref="BeatDirector"/>.
        /// </summary>
        public static BeatDirector Instance { get; private set; }

        [Header("Subsystem Controllers")]
        [SerializeField] private ServiceRoomPowerPuzzle serviceRoomPowerPuzzle;
        [SerializeField] private Act3WarTableAndLocks act3WarTableAndLocks;
        [SerializeField] private BasementClimaxController basementClimaxController;
        [SerializeField] private PretaTranceController pretaTranceController;
        [SerializeField] private BadBhootaRoomController room102Controller;
        [SerializeField] private BadBhootaRoomController room106Controller;
        [SerializeField] private BadBhootaRoomController room107Controller;

        [Header("Beat 1 — Lobby")]
        [SerializeField] private SimpleStoryInteractable guestRegisterInteractable;
        [SerializeField] private SimpleStoryInteractable lobbyBellInteractable;
        [SerializeField] private Collider clerkProvokeZoneTrigger;
        [SerializeField] private DoorInteractable managersOfficeDoor;
        [SerializeField] private DoorInteractable lobbyFrontDoors;
        [SerializeField] private GameObject lobbyClerkPlaceholder;

        [Header("Beat 2 — Corridor 102 / 103")]
        [SerializeField] private Collider corridorStartTrigger;
        [SerializeField] private DoorInteractable room102Door;
        [SerializeField] private DoorInteractable room103Door;
        [SerializeField] private GameObject rekPlaceholder;
        [SerializeField] private GameObject ryanPlaceholder;

        [Header("Beat 3 — Room 103 Crisis")]
        [SerializeField] private Collider room103EntryTrigger;
        [SerializeField] private SimpleStoryInteractable rotaryPhoneInteractable;
        [SerializeField] private SimpleStoryInteractable candyBowlEatInteractable;
        [SerializeField] private SimpleStoryInteractable stopRekCandyInteractable;
        [SerializeField] private GameObject torn3AMNoteObject;

        [Header("Beat 4 — Blackout & 15s Split")]
        [SerializeField] private Light[] level2CorridorAndRoomLights;
        [SerializeField] private DoorInteractable staircaseIronGate;
        [SerializeField] private DoorInteractable room108Door;
        [SerializeField] private Collider room108EntryTrigger;
        [Tooltip("Set destroyOnPickup = false on this pickup.")]
        [SerializeField] private GameObject spareOfficeKeyPickup;
        [Tooltip("Set destroyOnPickup = false on this pickup.")]
        [SerializeField] private GameObject tornRedCuffPickup;
        [SerializeField] private Light room107DecoyLanternLight;

        [Header("Item Assets")]
        [SerializeField] private ItemData key103Item;
        [SerializeField] private ItemData spareOfficeKeyItem;
        [SerializeField] private ItemData tornRedCuffItem;

        [Header("Diegetic Timers")]
        [SerializeField] private float beat2CorridorDelay = 12f;
        [SerializeField] private float beat3PhoneTimerDuration = 10f;
        [SerializeField] private float beat4SplitTimerDuration = 15f;

        private PlayerMotor _playerMotor;
        private InventorySystem _inventory;
        private GreyboxCompanionFollower _rekFollower;
        private GreyboxCompanionFollower _ryanFollower;

        private bool _isAct1LobbyActive = true;
        private bool _beat2Entered;
        private bool _beat3Entered;
        private bool _beat3Resolved;
        private bool _beat4Started;
        private bool _beat4SplitResolved;
        private bool _act3Started;
        private bool _deskProvokeCooldown;

        private bool[] _initialLevel2LightStates;

        private Coroutine _beat2Coroutine;
        private Coroutine _beat3Coroutine;
        private Coroutine _beat4Coroutine;
        private Coroutine _deskProvokeCooldownCoroutine;
        private Coroutine _delayedBeat4Coroutine;
        private Coroutine _delayedRestoreCoroutine;

        private bool _subscribedToRewind;
        private bool _subscribedToClock;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            _playerMotor = FindFirstObjectByType<PlayerMotor>();
            _inventory = FindFirstObjectByType<InventorySystem>();
            if (rekPlaceholder != null) _rekFollower = rekPlaceholder.GetComponent<GreyboxCompanionFollower>();
            if (ryanPlaceholder != null) _ryanFollower = ryanPlaceholder.GetComponent<GreyboxCompanionFollower>();
            CacheLevel2Lights();
        }

        private void OnEnable()
        {
            if (guestRegisterInteractable != null) guestRegisterInteractable.OnCompleted += HandleGuestRegisterSigned;
            if (lobbyBellInteractable != null) lobbyBellInteractable.OnCompleted += HandleLobbyBellPressed;
            if (rotaryPhoneInteractable != null) rotaryPhoneInteractable.OnCompleted += HandlePhoneAnswered;
            if (candyBowlEatInteractable != null) candyBowlEatInteractable.OnCompleted += HandleEatCandy;
            if (stopRekCandyInteractable != null) stopRekCandyInteractable.OnCompleted += HandleStopRekCandy;
            if (serviceRoomPowerPuzzle != null) serviceRoomPowerPuzzle.OnPowerRestored += HandlePowerRestored;
            if (basementClimaxController != null) basementClimaxController.OnBasementRekRescued += HandleBasementRekRescued;

            TrySubscribeClock();
            TrySubscribeRewind();
        }

        private void Start()
        {
            TrySubscribeClock();
            TrySubscribeRewind();
            StartFreshRun();
        }

        private void OnDisable()
        {
            if (guestRegisterInteractable != null) guestRegisterInteractable.OnCompleted -= HandleGuestRegisterSigned;
            if (lobbyBellInteractable != null) lobbyBellInteractable.OnCompleted -= HandleLobbyBellPressed;
            if (rotaryPhoneInteractable != null) rotaryPhoneInteractable.OnCompleted -= HandlePhoneAnswered;
            if (candyBowlEatInteractable != null) candyBowlEatInteractable.OnCompleted -= HandleEatCandy;
            if (stopRekCandyInteractable != null) stopRekCandyInteractable.OnCompleted -= HandleStopRekCandy;
            if (serviceRoomPowerPuzzle != null) serviceRoomPowerPuzzle.OnPowerRestored -= HandlePowerRestored;
            if (basementClimaxController != null) basementClimaxController.OnBasementRekRescued -= HandleBasementRekRescued;

            UnsubscribeClock();
            UnsubscribeRewind();
            StopAllBeatCoroutines();
            if (_delayedRestoreCoroutine != null)
            {
                StopCoroutine(_delayedRestoreCoroutine);
                _delayedRestoreCoroutine = null;
            }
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
            if (GreyboxOutcomeUI.Instance != null && GreyboxOutcomeUI.Instance.IsOutcomeScreenOpen)
            {
                return;
            }

            if (_playerMotor == null)
            {
                _playerMotor = FindFirstObjectByType<PlayerMotor>();
                if (_playerMotor == null)
                {
                    return;
                }
            }

            Vector3 pos = _playerMotor.transform.position;

            // Beat 1: stepping behind the desk provokes the Clerk ONLY while Act 1 Lobby is active.
            if (_isAct1LobbyActive && !_deskProvokeCooldown && clerkProvokeZoneTrigger != null && clerkProvokeZoneTrigger.bounds.Contains(pos))
            {
                TriggerClerkProvocation("stepping behind the Reception Desk");
                _deskProvokeCooldownCoroutine = StartCoroutine(DeskProvokeCooldownRoutine());
            }

            // Beat 2: corridor trigger.
            if (!_beat2Entered && corridorStartTrigger != null && corridorStartTrigger.bounds.Contains(pos))
            {
                BeginBeat2Corridor();
            }

            // Beat 2 completion: unlocking Room 103 cancels hesitation timer.
            if (_beat2Entered && !_beat3Entered && room103Door != null && !room103Door.IsLocked && _beat2Coroutine != null)
            {
                StopCoroutine(_beat2Coroutine);
                _beat2Coroutine = null;
            }

            // Beat 3: entering Room 103 starts simultaneous 10s Phone vs. Candy crisis.
            if (!_beat3Entered && room103EntryTrigger != null && room103EntryTrigger.bounds.Contains(pos))
            {
                BeginBeat3Room103(saveCheckpoint: true);
            }

            // Beat 4: entering Room 108 during the 15s split window.
            if (_beat4Started && !_beat4SplitResolved && !_act3Started && room108EntryTrigger != null && room108EntryTrigger.bounds.Contains(pos))
            {
                ResolveBeat4Split(followedRek: true);
            }
        }

        /// <summary>
        /// Public hook for Inspector UnityEvents (e.g., rattling Manager's Office Door in Act 1).
        /// </summary>
        public void NotifyClerkProvoked()
        {
            if (!_isAct1LobbyActive)
            {
                GreyboxOutcomeUI.Instance?.ShowSubtitle(
                    "Krish",
                    "Locked. I need the Spare Office Key from Room 108.",
                    new Color(0.95f, 0.9f, 0.7f),
                    3f);
                return;
            }

            TriggerClerkProvocation("disturbing the Clerk");
        }

        /// <summary>
        /// Public hook for Lobby Front Doors UnityEvent (onOpened) to evaluate Endings 1-5 before 3:00 AM.
        /// </summary>
        public void NotifyFrontDoorExited()
        {
            StoryStateSnapshot state = HotelStateManager.Instance?.CurrentState;
            if (state == null || !state.frontDoorsUnlocked)
            {
                return;
            }

            EndingId ending = HotelStateManager.Instance.EvaluateEscapeEnding();
            ShowEndingCard(ending);
        }

        private void StartFreshRun()
        {
            StopAllBeatCoroutines();
            _isAct1LobbyActive = true;
            _beat2Entered = false;
            _beat3Entered = false;
            _beat3Resolved = false;
            _beat4Started = false;
            _beat4SplitResolved = false;
            _act3Started = false;
            _deskProvokeCooldown = false;

            HotelStateManager.Instance?.StartNewRun();
            GlobalClockManager.Instance?.ResetClock(autoStart: true);
            CheckpointRewindManager.Instance?.ResetRunRewinds();

            if (torn3AMNoteObject != null) torn3AMNoteObject.SetActive(false);
            if (spareOfficeKeyPickup != null) spareOfficeKeyPickup.SetActive(false);
            if (tornRedCuffPickup != null) tornRedCuffPickup.SetActive(false);
            if (room107DecoyLanternLight != null) room107DecoyLanternLight.enabled = false;
            if (lobbyClerkPlaceholder != null) lobbyClerkPlaceholder.SetActive(true);
            if (rekPlaceholder != null) rekPlaceholder.SetActive(true);

            pretaTranceController?.SetCozyLightsActive(false);
            RestoreLevel2Lights();
            SetBeat3InteractablesActive(false);

            CheckpointRewindManager.Instance?.SaveCheckpoint(BeatCheckpointId.LobbyCheckIn);

            GreyboxOutcomeUI.Instance?.ShowSubtitle(
                "Night Manager",
                "Room 103 is upstairs. Do not wander into other rooms, do not take what isn't yours, and never step behind my desk.",
                new Color(0.95f, 0.72f, 0.4f),
                6.5f);
        }

        private void HandleGuestRegisterSigned(SimpleStoryInteractable _)
        {
            if (key103Item != null && _inventory != null)
            {
                _inventory.TryAddItem(key103Item);
            }

            HotelStateManager.Instance?.SetCurrentObjective("Take Key 103 upstairs and unlock Room 103.");
            GreyboxOutcomeUI.Instance?.ShowSubtitle(
                "Night Manager",
                "Key 103 is yours. Straight up the stairs—ignore the cracked doors.",
                new Color(0.95f, 0.72f, 0.4f),
                4.5f);
        }

        private void HandleLobbyBellPressed(SimpleStoryInteractable _)
        {
            if (!_isAct1LobbyActive)
            {
                // Act 3 Bell summoning is handled by Act3WarTableAndLocks.
                return;
            }

            TriggerClerkProvocation("ringing the Lobby Bell repeatedly");
        }

        private void TriggerClerkProvocation(string reason)
        {
            if (HotelStateManager.Instance == null)
            {
                return;
            }

            int count = HotelStateManager.Instance.RecordClerkProvocation();

            if (count == 1)
            {
                GreyboxOutcomeUI.Instance?.ShowSubtitle(
                    "Night Manager",
                    "\"Stop that. My patience is thinner than your check-in ink.\"",
                    new Color(0.95f, 0.65f, 0.35f),
                    4f);
            }
            else if (count == 2)
            {
                GreyboxOutcomeUI.Instance?.ShowSubtitle(
                    "Night Manager",
                    "\"Enough. You have forfeited my help tonight. Do not test me a third time.\"",
                    new Color(1f, 0.4f, 0.3f),
                    4.5f);
            }
            else if (count >= 3)
            {
                GreyboxOutcomeUI.Instance?.ShowDeathFate(
                    DeathFateId.RudeGuest,
                    "Rude Guest",
                    $"You provoked the Night Manager three times ({reason}).");
            }
        }

        private void BeginBeat2Corridor()
        {
            _isAct1LobbyActive = false;
            if (lobbyClerkPlaceholder != null) lobbyClerkPlaceholder.SetActive(false);

            _beat2Entered = true;
            CheckpointRewindManager.Instance?.SaveCheckpoint(BeatCheckpointId.Corridor102);
            HotelStateManager.Instance?.SetCurrentObjective("Unlock Room 103. Ignore Room 102.");

            GreyboxOutcomeUI.Instance?.ShowSubtitle(
                "Rek / Ryan",
                "Rek: \"Dude, Room 102 is cracked open—look!\"  |  Ryan: \"No! Just unlock 103!\"",
                new Color(0.85f, 0.9f, 1f),
                5f);

            _beat2Coroutine = StartCoroutine(Beat2TimerRoutine());
        }

        private IEnumerator Beat2TimerRoutine()
        {
            yield return new WaitForSeconds(beat2CorridorDelay);
            if (!_beat3Entered && room102Door != null)
            {
                room102Door.ForceOpen(40f);
                GreyboxOutcomeUI.Instance?.ShowSubtitle(
                    "Room 102",
                    "Slow scratching pushes Room 102 wider open... get into Room 103!",
                    new Color(0.9f, 0.45f, 0.4f),
                    4f);
            }

            _beat2Coroutine = null;
        }

        private void BeginBeat3Room103(bool saveCheckpoint)
        {
            _isAct1LobbyActive = false;
            if (lobbyClerkPlaceholder != null) lobbyClerkPlaceholder.SetActive(false);

            _beat3Entered = true;
            if (_beat2Coroutine != null)
            {
                StopCoroutine(_beat2Coroutine);
                _beat2Coroutine = null;
            }

            room103Door?.ForceSlamAndLock();
            if (saveCheckpoint)
            {
                CheckpointRewindManager.Instance?.SaveCheckpoint(BeatCheckpointId.Room103Crisis);
            }

            SetBeat3InteractablesActive(true);

            HotelStateManager.Instance?.SetCurrentObjective("Answer the ringing Phone OR stop Rek from eating the candy!");

            GreyboxOutcomeUI.Instance?.ShowSubtitle(
                "Room 103",
                "RING! RING! The rotary phone screams—while Rek reaches for the candy bowl! You have 10 seconds!",
                new Color(1f, 0.65f, 0.35f),
                5f);

            _beat3Coroutine = StartCoroutine(Beat3CrisisTimerRoutine());
        }

        private IEnumerator Beat3CrisisTimerRoutine()
        {
            yield return new WaitForSeconds(beat3PhoneTimerDuration);
            if (_beat3Resolved)
            {
                yield break;
            }

            // Player froze / did nothing: Phone dies and Rek eats candy (breaks Clerk trust!).
            _beat3Resolved = true;
            SetBeat3InteractablesActive(false);
            HotelStateManager.Instance?.SetRekAteCandy();

            GreyboxOutcomeUI.Instance?.ShowSubtitle(
                "Room 103",
                "A cold chime echoes as the phone dies. Rek swallowed a sweet... you feel the Night Manager turn cold below.",
                new Color(1f, 0.35f, 0.35f),
                5.5f);

            ScheduleBeat4Transition(4f);
            _beat3Coroutine = null;
        }

        private void HandlePhoneAnswered(SimpleStoryInteractable _)
        {
            if (_beat3Resolved)
            {
                return;
            }

            _beat3Resolved = true;
            if (_beat3Coroutine != null)
            {
                StopCoroutine(_beat3Coroutine);
                _beat3Coroutine = null;
            }

            SetBeat3InteractablesActive(false);
            HotelStateManager.Instance?.SetPhoneAnswered();

            StoryStateSnapshot s = HotelStateManager.Instance?.CurrentState;
            string order = s != null && s.ritualOrder != null && s.ritualOrder.Length == 3
                ? $"{s.ritualOrder[0]} -> {s.ritualOrder[1]} -> {s.ritualOrder[2]}"
                : "Agni -> Chandra -> Trishul";

            GreyboxOutcomeUI.Instance?.ShowSubtitle(
                "Phone Voice",
                $"\"Break the 3:00 AM curse: strike the Vault bells [{order}]. Trust NO voice without a shadow!\"",
                new Color(1f, 0.9f, 0.5f),
                6.5f);

            ScheduleBeat4Transition(4f);
        }

        private void HandleEatCandy(SimpleStoryInteractable _)
        {
            if (_beat3Resolved)
            {
                return;
            }

            _beat3Resolved = true;
            if (_beat3Coroutine != null)
            {
                StopCoroutine(_beat3Coroutine);
                _beat3Coroutine = null;
            }

            SetBeat3InteractablesActive(false);
            GreyboxOutcomeUI.Instance?.ShowDeathFate(
                DeathFateId.SweetOblivion,
                "Sweet Oblivion",
                "You tasted the hotel's offering in Room 103 and never woke up.");
        }

        private void HandleStopRekCandy(SimpleStoryInteractable _)
        {
            if (_beat3Resolved)
            {
                return;
            }

            _beat3Resolved = true;
            if (_beat3Coroutine != null)
            {
                StopCoroutine(_beat3Coroutine);
                _beat3Coroutine = null;
            }

            SetBeat3InteractablesActive(false);
            if (torn3AMNoteObject != null)
            {
                torn3AMNoteObject.SetActive(true);
            }

            GreyboxOutcomeUI.Instance?.ShowSubtitle(
                "Ryan",
                "You knocked the candy away in time! The phone died, but look—a torn 3:00 AM note fell out.",
                new Color(0.6f, 0.9f, 1f),
                5f);

            ScheduleBeat4Transition(4f);
        }

        private void ScheduleBeat4Transition(float delay)
        {
            if (_delayedBeat4Coroutine != null)
            {
                StopCoroutine(_delayedBeat4Coroutine);
            }

            _delayedBeat4Coroutine = StartCoroutine(DelayedBeat4Routine(delay));
        }

        private IEnumerator DelayedBeat4Routine(float delay)
        {
            yield return new WaitForSeconds(delay);
            _delayedBeat4Coroutine = null;
            BeginBeat4Blackout(saveCheckpoint: true);
        }

        private void BeginBeat4Blackout(bool saveCheckpoint)
        {
            _beat4Started = true;
            _beat4SplitResolved = false;

            if (spareOfficeKeyPickup != null) spareOfficeKeyPickup.SetActive(false);
            if (tornRedCuffPickup != null) tornRedCuffPickup.SetActive(false);
            if (rekPlaceholder != null) rekPlaceholder.SetActive(true);

            room103Door?.ForceOpen(85f);
            SetLevel2LightsEnabled(false);

            if (staircaseIronGate != null)
            {
                staircaseIronGate.SetGateRaised(false);
                staircaseIronGate.SetScriptLocked(true);
            }

            room108Door?.ForceOpen(95f);
            pretaTranceController?.SetCozyLightsActive(true);
            if (room107DecoyLanternLight != null) room107DecoyLanternLight.enabled = true;

            serviceRoomPowerPuzzle?.ActivatePuzzle();
            if (saveCheckpoint)
            {
                CheckpointRewindManager.Instance?.SaveCheckpoint(BeatCheckpointId.BlackoutSplit);
            }

            HotelStateManager.Instance?.SetCurrentObjective("Restore power in the Service Room — OR chase Rek into Room 108!");

            GreyboxOutcomeUI.Instance?.ShowSubtitle(
                "Blackout",
                "Power cut! Iron gate slammed shut! Rek sprinted toward Room 108—you have 15 seconds to follow or fix the fuse!",
                new Color(1f, 0.45f, 0.35f),
                5.5f);

            _beat4Coroutine = StartCoroutine(Beat4SplitTimerRoutine());
        }

        private IEnumerator Beat4SplitTimerRoutine()
        {
            yield return new WaitForSeconds(beat4SplitTimerDuration);
            if (!_beat4SplitResolved)
            {
                ResolveBeat4Split(followedRek: false);
            }

            _beat4Coroutine = null;
        }

        private void ResolveBeat4Split(bool followedRek)
        {
            _beat4SplitResolved = true;
            if (_beat4Coroutine != null)
            {
                StopCoroutine(_beat4Coroutine);
                _beat4Coroutine = null;
            }

            HotelStateManager.Instance?.SetFollowedRekIn108(followedRek);
            if (rekPlaceholder != null) rekPlaceholder.SetActive(false);

            if (spareOfficeKeyPickup != null)
            {
                spareOfficeKeyPickup.SetActive(true);
            }

            if (followedRek)
            {
                if (tornRedCuffPickup != null)
                {
                    tornRedCuffPickup.SetActive(true);
                }

                string codeWord = HotelStateManager.Instance?.CurrentState.rekCodeWord ?? "Goa";
                GreyboxOutcomeUI.Instance?.ShowSubtitle(
                    "Rek (Dragged Down Chute)",
                    $"\"Krish! Remember '{codeWord}'! Don't trust the other voice!\"",
                    new Color(0.65f, 1f, 0.75f),
                    6f);
            }
            else
            {
                if (tornRedCuffPickup != null)
                {
                    tornRedCuffPickup.SetActive(false);
                }

                GreyboxOutcomeUI.Instance?.ShowSubtitle(
                    "Corridor",
                    "Room 108 went dead silent. A Spare Office Key glints on the floor.",
                    new Color(0.85f, 0.85f, 0.9f),
                    4f);
            }
        }

        private void HandlePowerRestored()
        {
            _act3Started = true;
            if (!_beat4SplitResolved)
            {
                ResolveBeat4Split(followedRek: false);
            }

            RestoreLevel2Lights();
            pretaTranceController?.SetCozyLightsActive(false);
            if (room107DecoyLanternLight != null) room107DecoyLanternLight.enabled = false;

            if (staircaseIronGate != null)
            {
                staircaseIronGate.SetScriptLocked(false);
                staircaseIronGate.SetGateRaised(true);
            }

            GlobalClockManager clock = GlobalClockManager.Instance;
            if (clock != null)
            {
                float currentElapsed = clock.GetElapsedMinutes();
                if (currentElapsed < OneThirtyAMElapsed)
                {
                    clock.AddPenaltyMinutes(OneThirtyAMElapsed - currentElapsed);
                }
            }

            act3WarTableAndLocks?.PrepareOfficeForAct3();
            HotelStateManager.Instance?.SetCurrentObjective("Unlock the Manager's Back Office in the Lobby.");
            CheckpointRewindManager.Instance?.SaveCheckpoint(BeatCheckpointId.OfficeWarTable);
        }

        private void HandleBasementRekRescued(bool isRealRek)
        {
            if (isRealRek && rekPlaceholder != null)
            {
                rekPlaceholder.SetActive(true);
                WarpCompanionNearPlayer(_rekFollower, rekPlaceholder, new Vector3(-0.85f, 0f, -1.25f));
            }
        }

        private void WarpCompanionNearPlayer(GreyboxCompanionFollower follower, GameObject placeholder, Vector3 localOffset)
        {
            if (placeholder == null || _playerMotor == null)
            {
                return;
            }

            Vector3 targetPos = _playerMotor.transform.TransformPoint(localOffset);
            if (follower != null)
            {
                follower.ClearOverrideTarget();
                follower.WarpTo(targetPos);
            }
            else
            {
                placeholder.transform.position = targetPos;
            }
        }

        private void HandleThreeAMReached()
        {
            ShowEndingCard(EndingId.PermanentCheckIn);
        }

        private void ShowEndingCard(EndingId ending)
        {
            string title;
            string tier;
            string summary;

            switch (ending)
            {
                case EndingId.DawnBreaksOverOblivion:
                    title = "Dawn Breaks Over Oblivion";
                    tier = "Ending 1 of 6 — Best Ending";
                    summary = "With the Brass Ward pinned, the chant complete, and the Master Register reduced to ash, you and Rek step straight into the rising dawn.";
                    break;
                case EndingId.OutBeforeThree:
                    title = "Out Before Three";
                    tier = "Ending 2 of 6 — Good Ending";
                    summary = "You pulled Rek from the dark and sprinted out before 3:00 AM. Behind you, the hotel exhales—still hungry, still waiting.";
                    break;
                case EndingId.NightManagersDebt:
                    title = "Night Manager's Debt";
                    tier = "Ending 3 of 6 — Good Ending";
                    summary = "The Night Manager pinned the Pishacha so you and Rek could escape. You survived—but his ledger now carries your name.";
                    break;
                case EndingId.EmptyBackseat:
                    title = "Empty Backseat";
                    tier = "Ending 4 of 6 — Inaccurate Ending";
                    summary = "You escaped alone before 3:00 AM. The backseat stays empty all the way down the highway.";
                    break;
                case EndingId.PassengerWhoShouldntBeThere:
                    title = "Passenger Who Shouldn't Be There";
                    tier = "Ending 5 of 6 — Inaccurate Ending";
                    summary = "You escaped before 3:00 AM with 'Rek' beside you—until the sunrise hits the car mirror and casts only two shadows.";
                    break;
                default:
                    title = "Permanent Check-In";
                    tier = "Ending 6 of 6 — Time Up";
                    summary = "3:00 AM struck before you cleared the Lobby Front Doors. The register writes your name in fresh ink.";
                    break;
            }

            GreyboxOutcomeUI.Instance?.ShowEnding(ending, title, tier, summary);
        }

        private void SetBeat3InteractablesActive(bool active)
        {
            if (rotaryPhoneInteractable != null) { rotaryPhoneInteractable.ResetInteractable(); rotaryPhoneInteractable.SetInteractableActive(active); }
            if (candyBowlEatInteractable != null) { candyBowlEatInteractable.ResetInteractable(); candyBowlEatInteractable.SetInteractableActive(active); }
            if (stopRekCandyInteractable != null) { stopRekCandyInteractable.ResetInteractable(); stopRekCandyInteractable.SetInteractableActive(active); }
        }

        private void CacheLevel2Lights()
        {
            if (level2CorridorAndRoomLights == null)
            {
                return;
            }

            _initialLevel2LightStates = new bool[level2CorridorAndRoomLights.Length];
            for (int i = 0; i < level2CorridorAndRoomLights.Length; i++)
            {
                if (level2CorridorAndRoomLights[i] != null)
                {
                    _initialLevel2LightStates[i] = level2CorridorAndRoomLights[i].enabled;
                }
            }
        }

        private void RestoreLevel2Lights()
        {
            if (level2CorridorAndRoomLights == null || _initialLevel2LightStates == null)
            {
                return;
            }

            for (int i = 0; i < level2CorridorAndRoomLights.Length; i++)
            {
                if (level2CorridorAndRoomLights[i] != null)
                {
                    level2CorridorAndRoomLights[i].enabled = _initialLevel2LightStates[i];
                }
            }
        }

        private void SetLevel2LightsEnabled(bool enabledState)
        {
            if (level2CorridorAndRoomLights == null)
            {
                return;
            }

            for (int i = 0; i < level2CorridorAndRoomLights.Length; i++)
            {
                if (level2CorridorAndRoomLights[i] != null)
                {
                    level2CorridorAndRoomLights[i].enabled = enabledState;
                }
            }
        }

        private IEnumerator DeskProvokeCooldownRoutine()
        {
            _deskProvokeCooldown = true;
            yield return new WaitForSeconds(3.5f);
            _deskProvokeCooldown = false;
            _deskProvokeCooldownCoroutine = null;
        }

        private void StopAllBeatCoroutines()
        {
            if (_beat2Coroutine != null) { StopCoroutine(_beat2Coroutine); _beat2Coroutine = null; }
            if (_beat3Coroutine != null) { StopCoroutine(_beat3Coroutine); _beat3Coroutine = null; }
            if (_beat4Coroutine != null) { StopCoroutine(_beat4Coroutine); _beat4Coroutine = null; }
            if (_delayedBeat4Coroutine != null) { StopCoroutine(_delayedBeat4Coroutine); _delayedBeat4Coroutine = null; }
            if (_deskProvokeCooldownCoroutine != null) { StopCoroutine(_deskProvokeCooldownCoroutine); _deskProvokeCooldownCoroutine = null; }
            _deskProvokeCooldown = false;
        }

        private void TrySubscribeClock()
        {
            if (_subscribedToClock || GlobalClockManager.Instance == null)
            {
                return;
            }

            GlobalClockManager.Instance.OnThreeAMReached += HandleThreeAMReached;
            _subscribedToClock = true;
        }

        private void UnsubscribeClock()
        {
            if (!_subscribedToClock)
            {
                return;
            }

            if (GlobalClockManager.Instance != null)
            {
                GlobalClockManager.Instance.OnThreeAMReached -= HandleThreeAMReached;
            }

            _subscribedToClock = false;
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

        private void HandleCheckpointRestored(BeatCheckpointId restoredId)
        {
            StopAllBeatCoroutines();
            SetBeat3InteractablesActive(false);

            if (_delayedRestoreCoroutine != null)
            {
                StopCoroutine(_delayedRestoreCoroutine);
            }

            _delayedRestoreCoroutine = StartCoroutine(DelayedCheckpointRestoreRoutine(restoredId));
        }

        private IEnumerator DelayedCheckpointRestoreRoutine(BeatCheckpointId restoredId)
        {
            // Wait 1 frame so all DoorInteractable scripts finish their rewind resets first.
            yield return null;
            _delayedRestoreCoroutine = null;

            if (_playerMotor == null) _playerMotor = FindFirstObjectByType<PlayerMotor>();
            if (_inventory == null) _inventory = FindFirstObjectByType<InventorySystem>();

            switch (restoredId)
            {
                case BeatCheckpointId.LobbyCheckIn:
                    _isAct1LobbyActive = true;
                    _beat2Entered = false;
                    _beat3Entered = false;
                    _beat3Resolved = false;
                    _beat4Started = false;
                    _beat4SplitResolved = false;
                    _act3Started = false;
                    if (lobbyClerkPlaceholder != null) lobbyClerkPlaceholder.SetActive(true);
                    if (torn3AMNoteObject != null) torn3AMNoteObject.SetActive(false);
                    if (spareOfficeKeyPickup != null) spareOfficeKeyPickup.SetActive(false);
                    if (tornRedCuffPickup != null) tornRedCuffPickup.SetActive(false);
                    if (rekPlaceholder != null) rekPlaceholder.SetActive(true);
                    RestoreLevel2Lights();
                    pretaTranceController?.SetCozyLightsActive(false);
                    if (room107DecoyLanternLight != null) room107DecoyLanternLight.enabled = false;
                    WarpCompanionNearPlayer(_rekFollower, rekPlaceholder, new Vector3(-0.85f, 0f, -1.25f));
                    WarpCompanionNearPlayer(_ryanFollower, ryanPlaceholder, new Vector3(0.85f, 0f, -1.25f));
                    break;

                case BeatCheckpointId.Corridor102:
                    _isAct1LobbyActive = false;
                    _beat2Entered = false;
                    _beat3Entered = false;
                    _beat3Resolved = false;
                    _beat4Started = false;
                    _beat4SplitResolved = false;
                    _act3Started = false;
                    if (lobbyClerkPlaceholder != null) lobbyClerkPlaceholder.SetActive(false);
                    if (torn3AMNoteObject != null) torn3AMNoteObject.SetActive(false);
                    if (spareOfficeKeyPickup != null) spareOfficeKeyPickup.SetActive(false);
                    if (tornRedCuffPickup != null) tornRedCuffPickup.SetActive(false);
                    if (rekPlaceholder != null) rekPlaceholder.SetActive(true);
                    RestoreLevel2Lights();
                    WarpCompanionNearPlayer(_rekFollower, rekPlaceholder, new Vector3(-0.85f, 0f, -1.25f));
                    WarpCompanionNearPlayer(_ryanFollower, ryanPlaceholder, new Vector3(0.85f, 0f, -1.25f));
                    break;

                case BeatCheckpointId.Room103Crisis:
                    _isAct1LobbyActive = false;
                    _beat2Entered = true;
                    _beat3Entered = false;
                    _beat3Resolved = false;
                    _beat4Started = false;
                    _beat4SplitResolved = false;
                    _act3Started = false;
                    if (lobbyClerkPlaceholder != null) lobbyClerkPlaceholder.SetActive(false);
                    if (torn3AMNoteObject != null) torn3AMNoteObject.SetActive(false);
                    if (spareOfficeKeyPickup != null) spareOfficeKeyPickup.SetActive(false);
                    if (tornRedCuffPickup != null) tornRedCuffPickup.SetActive(false);
                    if (rekPlaceholder != null) rekPlaceholder.SetActive(true);
                    room103Door?.ForceUnlockAsStandard();
                    RestoreLevel2Lights();
                    WarpCompanionNearPlayer(_rekFollower, rekPlaceholder, new Vector3(-0.85f, 0f, -1.25f));
                    WarpCompanionNearPlayer(_ryanFollower, ryanPlaceholder, new Vector3(0.85f, 0f, -1.25f));
                    BeginBeat3Room103(saveCheckpoint: false);
                    break;

                case BeatCheckpointId.BlackoutSplit:
                    _isAct1LobbyActive = false;
                    _beat2Entered = true;
                    _beat3Entered = true;
                    _beat3Resolved = true;
                    _act3Started = false;
                    if (lobbyClerkPlaceholder != null) lobbyClerkPlaceholder.SetActive(false);
                    room103Door?.ForceUnlockAsStandard();
                    room103Door?.ForceOpen(85f);
                    BeginBeat4Blackout(saveCheckpoint: false);
                    WarpCompanionNearPlayer(_rekFollower, rekPlaceholder, new Vector3(-0.85f, 0f, -1.25f));
                    WarpCompanionNearPlayer(_ryanFollower, ryanPlaceholder, new Vector3(0.85f, 0f, -1.25f));
                    break;

                case BeatCheckpointId.OfficeWarTable:
                case BeatCheckpointId.Room106Dash:
                    _isAct1LobbyActive = false;
                    _beat2Entered = true;
                    _beat3Entered = true;
                    _beat3Resolved = true;
                    _beat4Started = true;
                    _beat4SplitResolved = true;
                    _act3Started = true;
                    if (lobbyClerkPlaceholder != null) lobbyClerkPlaceholder.SetActive(false);
                    if (rekPlaceholder != null) rekPlaceholder.SetActive(false);
                    room103Door?.ForceUnlockAsStandard();
                    room108Door?.ForceUnlockAsStandard();
                    RestoreLevel2Lights();
                    pretaTranceController?.SetCozyLightsActive(false);
                    if (room107DecoyLanternLight != null) room107DecoyLanternLight.enabled = false;
                    if (staircaseIronGate != null)
                    {
                        staircaseIronGate.SetScriptLocked(false);
                        staircaseIronGate.SetGateRaised(true);
                    }
                    bool showSpareOfficeKey = (_inventory == null || !_inventory.HasItem("Spare_Office_Key"))
                        && (managersOfficeDoor == null || managersOfficeDoor.IsLocked);
                    if (spareOfficeKeyPickup != null) spareOfficeKeyPickup.SetActive(showSpareOfficeKey);
                    WarpCompanionNearPlayer(_ryanFollower, ryanPlaceholder, new Vector3(0.85f, 0f, -1.25f));
                    act3WarTableAndLocks?.PrepareOfficeForAct3();
                    break;

                case BeatCheckpointId.BasementLanding:
                case BeatCheckpointId.VaultClimax:
                    _isAct1LobbyActive = false;
                    _beat2Entered = true;
                    _beat3Entered = true;
                    _beat3Resolved = true;
                    _beat4Started = true;
                    _beat4SplitResolved = true;
                    _act3Started = true;
                    if (lobbyClerkPlaceholder != null) lobbyClerkPlaceholder.SetActive(false);
                    room103Door?.ForceUnlockAsStandard();
                    room108Door?.ForceUnlockAsStandard();
                    managersOfficeDoor?.ForceUnlockAsStandard();
                    act3WarTableAndLocks?.ForceUnlockUnderStairCellarDoor();
                    RestoreLevel2Lights();
                    pretaTranceController?.SetCozyLightsActive(false);
                    if (room107DecoyLanternLight != null) room107DecoyLanternLight.enabled = false;
                    bool clerkSummoned = HotelStateManager.Instance != null && HotelStateManager.Instance.CurrentState.clerkSummoned;
                    if (staircaseIronGate != null)
                    {
                        staircaseIronGate.SetScriptLocked(clerkSummoned);
                        staircaseIronGate.SetGateRaised(!clerkSummoned);
                    }
                    WarpCompanionNearPlayer(_ryanFollower, ryanPlaceholder, new Vector3(0.85f, 0f, -1.25f));
                    bool rekSaved = HotelStateManager.Instance != null && HotelStateManager.Instance.CurrentState.rekRescued;
                    if (rekPlaceholder != null)
                    {
                        rekPlaceholder.SetActive(rekSaved);
                        if (rekSaved)
                        {
                            WarpCompanionNearPlayer(_rekFollower, rekPlaceholder, new Vector3(-0.85f, 0f, -1.25f));
                        }
                    }
                    basementClimaxController?.InitializeBasementOnRewind();
                    break;
            }
        }
    }
}
