using System.Collections;
using HotelOblivion.AI;
using HotelOblivion.Player;
using HotelOblivion.World;
using UnityEngine;

namespace HotelOblivion.Story
{
    /// <summary>
    /// Manages Act 3 Beat 5 (Manager's Office War-Table) and Beat 6 (physical route commitment locks).
    /// Zero popup menus: every route lock is triggered by physical interaction.
    /// </summary>
    [DefaultExecutionOrder(20)]
    public class Act3WarTableAndLocks : MonoBehaviour
    {
        private const float TwoAMElapsed = 150f;
        private const float TwoTwentyFiveAMElapsed = 175f;

        [Header("Office War-Table References")]
        [SerializeField] private SimpleStoryInteractable ledger1968Interactable;
        [SerializeField] private GameObject ledgerCleanVisual;
        [SerializeField] private GameObject ledgerSmudgedVisual;
        [Tooltip("Only activated when clerkTrust is true. Set destroyOnPickup = false.")]
        [SerializeField] private GameObject key106PickupObject;
        [Tooltip("Always activated for Act 3. Set destroyOnPickup = false.")]
        [SerializeField] private GameObject ironCellarKeyPickupObject;

        [Header("Commitment Lock References")]
        [SerializeField] private SimpleStoryInteractable lobbyBrassBell;
        [SerializeField] private GameObject intactBellMesh;
        [SerializeField] private GameObject shatteredBellMesh;
        [SerializeField] private SimpleStoryInteractable serviceChuteBypassCable;
        [SerializeField] private DoorInteractable staircaseIronGate;
        [SerializeField] private DoorInteractable underStairCellarDoor;
        [SerializeField] private DoorInteractable lobbyFrontDoors;
        [SerializeField] private DoorInteractable room106Door;
        [SerializeField] private BadBhootaRoomController room106Controller;
        [SerializeField] private GameObject clerkCellarPlaceholder;
        [SerializeField] private Collider directCellarEntryTrigger;

        [Header("Climax Handoff")]
        [SerializeField] private BasementClimaxController basementClimax;

        [Header("Hesitation Cue")]
        [SerializeField, Min(3f)] private float hesitationCueInterval = 10f;

        private bool _officePrepared;
        private bool _warTableTriggered;
        private int _act3BellRingCount;
        private bool _commitmentMade;
        private bool _directCellarTriggered;
        private Coroutine _hesitationCoroutine;
        private PlayerMotor _playerMotor;
        private InventorySystem _inventory;
        private bool _subscribedToRewind;

        private void Awake()
        {
            _playerMotor = FindFirstObjectByType<PlayerMotor>();
            _inventory = FindFirstObjectByType<InventorySystem>();
            ResetVisualsToDefault();
        }

        private void OnEnable()
        {
            if (ledger1968Interactable != null) ledger1968Interactable.OnCompleted += HandleLedgerInspected;
            if (lobbyBrassBell != null) lobbyBrassBell.OnCompleted += HandleLobbyBellRung;
            if (serviceChuteBypassCable != null) serviceChuteBypassCable.OnCompleted += HandleBypassCablePulled;
            if (room106Controller != null) room106Controller.OnWardEscapedSafely += HandleWardEscapedSafely;
            TrySubscribeRewind();
        }

        private void Start()
        {
            TrySubscribeRewind();
        }

        private void OnDisable()
        {
            if (ledger1968Interactable != null) ledger1968Interactable.OnCompleted -= HandleLedgerInspected;
            if (lobbyBrassBell != null) lobbyBrassBell.OnCompleted -= HandleLobbyBellRung;
            if (serviceChuteBypassCable != null) serviceChuteBypassCable.OnCompleted -= HandleBypassCablePulled;
            if (room106Controller != null) room106Controller.OnWardEscapedSafely -= HandleWardEscapedSafely;
            UnsubscribeRewind();
            StopHesitationLoop();
        }

        private void Update()
        {
            if (!_officePrepared)
            {
                return;
            }

            // Detect Iron Cellar Key pickup as an alternate trigger for the Office War-Table reveal.
            if (!_warTableTriggered && ironCellarKeyPickupObject != null && !ironCellarKeyPickupObject.activeSelf)
            {
                TriggerWarTableRead();
            }

            if (_warTableTriggered && !_directCellarTriggered && directCellarEntryTrigger != null)
            {
                if (_playerMotor == null)
                {
                    _playerMotor = FindFirstObjectByType<PlayerMotor>();
                }

                if (_playerMotor != null && directCellarEntryTrigger.bounds.Contains(_playerMotor.transform.position))
                {
                    HandleDirectCellarEntry();
                }
            }
        }

        /// <summary>
        /// Configures the Manager's Office for Act 3 based on whether Clerk trust is still intact.
        /// </summary>
        public void PrepareOfficeForAct3()
        {
            _officePrepared = true;
            _act3BellRingCount = 0;

            if (_inventory == null)
            {
                _inventory = FindFirstObjectByType<InventorySystem>();
            }

            StoryStateSnapshot state = HotelStateManager.Instance?.CurrentState;
            bool trust = state != null && state.clerkTrust;
            bool hasWard = state != null && state.hasWard;

            bool showIronKey = (_inventory == null || !_inventory.HasItem("Iron_Cellar_Key"))
                && (underStairCellarDoor == null || underStairCellarDoor.IsLocked);
            if (ironCellarKeyPickupObject != null)
            {
                ironCellarKeyPickupObject.SetActive(showIronKey);
            }

            bool showKey106 = trust
                && !hasWard
                && (_inventory == null || !_inventory.HasItem("Key_106"))
                && (room106Door == null || room106Door.IsLocked);
            if (key106PickupObject != null)
            {
                key106PickupObject.SetActive(showKey106);
            }

            if (ledgerCleanVisual != null) ledgerCleanVisual.SetActive(trust);
            if (ledgerSmudgedVisual != null) ledgerSmudgedVisual.SetActive(!trust);

            if (ledger1968Interactable != null)
            {
                ledger1968Interactable.ResetInteractable();
                ledger1968Interactable.SetInteractableActive(true);
            }

            if (serviceChuteBypassCable != null)
            {
                serviceChuteBypassCable.ResetInteractable();
                serviceChuteBypassCable.SetInteractableActive(true);
            }

            UpdateBellVisuals();
        }

        /// <summary>
        /// Resets Act 3 visuals, bell state, Clerk placeholder, and commitment flags cleanly.
        /// </summary>
        public void ResetAct3State()
        {
            StopHesitationLoop();
            _officePrepared = false;
            _warTableTriggered = false;
            _act3BellRingCount = 0;
            _commitmentMade = false;
            _directCellarTriggered = false;
            ResetVisualsToDefault();
        }

        /// <summary>
        /// Unlocks the Under-Stair Cellar door as a standard door (used during Basement/Vault checkpoint rewinds).
        /// </summary>
        public void ForceUnlockUnderStairCellarDoor()
        {
            underStairCellarDoor?.ForceUnlockAsStandard();
        }

        private void HandleLedgerInspected(SimpleStoryInteractable _)
        {
            TriggerWarTableRead();
        }

        private void TriggerWarTableRead()
        {
            if (_warTableTriggered)
            {
                return;
            }

            _warTableTriggered = true;

            HotelStateManager state = HotelStateManager.Instance;
            GlobalClockManager clock = GlobalClockManager.Instance;

            if (state != null)
            {
                state.SetWarTableRead(true);
                state.SetCurrentObjective("Commit to an Act 3 route and reach the Basement or escape.");
            }

            if (clock != null)
            {
                float currentElapsed = clock.GetElapsedMinutes();
                if (currentElapsed < TwoAMElapsed)
                {
                    clock.AddPenaltyMinutes(TwoAMElapsed - currentElapsed);
                }
            }

            CheckpointRewindManager.Instance?.SaveCheckpoint(BeatCheckpointId.OfficeWarTable);
            ShowContextualRyanDebate();
            StartHesitationLoop();
        }

        private void ShowContextualRyanDebate()
        {
            StoryStateSnapshot s = HotelStateManager.Instance?.CurrentState;
            float elapsed = GlobalClockManager.Instance != null ? GlobalClockManager.Instance.GetElapsedMinutes() : TwoAMElapsed;
            bool trust = s != null && s.clerkTrust;

            string message;
            if (trust && elapsed < TwoTwentyFiveAMElapsed)
            {
                message = "The ledger points to the Cellar. With the Clerk's trust, we can grab Room 106's Brass Ward OR ring the Lobby Bell 3 times for him—or head straight down.";
            }
            else if (trust)
            {
                message = "It's getting late! Grab the Ward in 106, ring the Lobby Bell 3x, take the Cellar—or pull the Service Chute Bypass Cable to bail out!";
            }
            else
            {
                message = "The Clerk's name is smudged out—he won't help us and Room 106 is sealed. It's the Cellar for Rek, or the Service Chute Bypass Cable to open the Front Doors.";
            }

            GreyboxOutcomeUI.Instance?.ShowSubtitle("Ryan", message, new Color(0.6f, 0.9f, 1f), 7f);
        }

        private void HandleWardEscapedSafely()
        {
            _commitmentMade = true;
            StopHesitationLoop();
            SetBellShatteredVisuals();

            if (lobbyBrassBell != null)
            {
                lobbyBrassBell.SetInteractableActive(false);
            }
        }

        private void HandleLobbyBellRung(SimpleStoryInteractable _)
        {
            StoryStateSnapshot state = HotelStateManager.Instance?.CurrentState;
            if (state == null || !state.isAct3WarTableRead || state.bellShatteredByWard)
            {
                return;
            }

            _act3BellRingCount++;

            if (_act3BellRingCount < 3)
            {
                GreyboxOutcomeUI.Instance?.ShowSubtitle(
                    "Lobby Bell",
                    $"Ring {_act3BellRingCount}/3...",
                    new Color(0.95f, 0.85f, 0.45f),
                    2f);
                return;
            }

            _act3BellRingCount = 0;

            if (HotelStateManager.Instance.TrySummonClerk())
            {
                _commitmentMade = true;
                StopHesitationLoop();

                if (clerkCellarPlaceholder != null)
                {
                    clerkCellarPlaceholder.SetActive(true);
                }

                if (staircaseIronGate != null)
                {
                    staircaseIronGate.ForceSlamAndLock();
                }

                if (underStairCellarDoor != null)
                {
                    underStairCellarDoor.ForceOpen(95f);
                }

                HotelStateManager.Instance.SetCurrentObjective("Follow the Night Manager down to the Basement.");

                GreyboxOutcomeUI.Instance?.ShowSubtitle(
                    "Night Manager",
                    "The debt is called. I've sealed the upper stairs—come down to the Cellar now.",
                    new Color(0.95f, 0.72f, 0.4f),
                    5.5f);
            }
            else
            {
                GreyboxOutcomeUI.Instance?.ShowSubtitle(
                    "Lobby Bell",
                    "The bell echoes into dead silence... he won't help you.",
                    new Color(0.8f, 0.75f, 0.7f),
                    4f);
            }
        }

        private void HandleBypassCablePulled(SimpleStoryInteractable _)
        {
            _commitmentMade = true;
            StopHesitationLoop();

            HotelStateManager.Instance?.SetBypassCablePulled();
            HotelStateManager.Instance?.SetCurrentObjective("Run out the unlocked Front Doors!");

            if (lobbyFrontDoors != null)
            {
                lobbyFrontDoors.SetScriptLocked(false);
            }

            if (underStairCellarDoor != null)
            {
                underStairCellarDoor.ForceSlamAndLock();
            }

            GreyboxOutcomeUI.Instance?.ShowSubtitle(
                "Hotel",
                "Bypass engaged! Front Doors unlocked—and the Under-Stair Cellar door slams dead shut.",
                new Color(1f, 0.55f, 0.35f),
                5f);
        }

        private void HandleDirectCellarEntry()
        {
            _directCellarTriggered = true;
            _commitmentMade = true;
            StopHesitationLoop();

            StoryStateSnapshot state = HotelStateManager.Instance?.CurrentState;
            if (state != null && !state.clerkSummoned && underStairCellarDoor != null)
            {
                underStairCellarDoor.ForceSlamAndLock();
            }

            if (basementClimax == null)
            {
                basementClimax = FindFirstObjectByType<BasementClimaxController>();
            }

            basementClimax?.InitializeBasementOnEntry();
        }

        private void StartHesitationLoop()
        {
            StopHesitationLoop();
            _hesitationCoroutine = StartCoroutine(HesitationRoutine());
        }

        private void StopHesitationLoop()
        {
            if (_hesitationCoroutine != null)
            {
                StopCoroutine(_hesitationCoroutine);
                _hesitationCoroutine = null;
            }
        }

        private IEnumerator HesitationRoutine()
        {
            while (!_commitmentMade)
            {
                yield return new WaitForSeconds(hesitationCueInterval);
                if (_commitmentMade)
                {
                    yield break;
                }

                GreyboxOutcomeUI.Instance?.ShowSubtitle(
                    "Under the Stairs",
                    "*Bang! Bang! Bang!* \"Krish! Hurry, it's getting closer!\"",
                    new Color(0.95f, 0.8f, 0.65f),
                    3.5f);
            }
        }

        private void UpdateBellVisuals()
        {
            bool shattered = HotelStateManager.Instance != null && HotelStateManager.Instance.CurrentState.bellShatteredByWard;
            if (shattered)
            {
                SetBellShatteredVisuals();
            }
            else
            {
                if (intactBellMesh != null) intactBellMesh.SetActive(true);
                if (shatteredBellMesh != null) shatteredBellMesh.SetActive(false);
            }
        }

        private void SetBellShatteredVisuals()
        {
            if (intactBellMesh != null) intactBellMesh.SetActive(false);
            if (shatteredBellMesh != null) shatteredBellMesh.SetActive(true);
        }

        private void ResetVisualsToDefault()
        {
            if (intactBellMesh != null) intactBellMesh.SetActive(true);
            if (shatteredBellMesh != null) shatteredBellMesh.SetActive(false);
            if (ledgerCleanVisual != null) ledgerCleanVisual.SetActive(true);
            if (ledgerSmudgedVisual != null) ledgerSmudgedVisual.SetActive(false);
            if (key106PickupObject != null) key106PickupObject.SetActive(false);
            if (ironCellarKeyPickupObject != null) ironCellarKeyPickupObject.SetActive(false);
            if (clerkCellarPlaceholder != null) clerkCellarPlaceholder.SetActive(false);

            if (serviceChuteBypassCable != null)
            {
                serviceChuteBypassCable.ResetInteractable();
                serviceChuteBypassCable.SetInteractableActive(false);
            }

            if (ledger1968Interactable != null)
            {
                ledger1968Interactable.ResetInteractable();
                ledger1968Interactable.SetInteractableActive(false);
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

        private void HandleCheckpointRestored(BeatCheckpointId restoredId)
        {
            ResetAct3State();

            if (restoredId == BeatCheckpointId.OfficeWarTable || restoredId == BeatCheckpointId.Room106Dash)
            {
                _officePrepared = true;
                _warTableTriggered = true;
                UpdateBellVisuals();
            }
            else if (restoredId == BeatCheckpointId.BasementLanding || restoredId == BeatCheckpointId.VaultClimax)
            {
                _officePrepared = true;
                _warTableTriggered = true;
                _commitmentMade = true;
                _directCellarTriggered = true;
                UpdateBellVisuals();
            }
        }
    }
}
