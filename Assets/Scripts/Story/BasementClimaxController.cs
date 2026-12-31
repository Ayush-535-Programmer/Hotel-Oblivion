using System;
using HotelOblivion.Player;
using HotelOblivion.World;
using UnityEngine;
using UnityEngine.Rendering;

namespace HotelOblivion.Story
{
    /// <summary>
    /// Controls Level 3 Basement climax: Sub-Beat 7A alcove/illusion/mimic scenarios,
    /// Main Gate Release Lever, 3 Threshold Bells ritual validation, and the 25-second Cracked Seal Vault.
    /// </summary>
    [DefaultExecutionOrder(20)]
    public class BasementClimaxController : MonoBehaviour
    {
        [Header("Illusion Wall & Alcove Doors")]
        [SerializeField] private GameObject illusionWallSlab;
        [SerializeField] private DoorInteractable illusionGrateDoor;
        [SerializeField] private DoorInteractable leftAlcoveDoor;
        [SerializeField] private DoorInteractable rightAlcoveDoor;

        [Header("Character Positions & Placeholders")]
        [SerializeField] private Transform leftAlcoveRekPoint;
        [SerializeField] private Transform rightAlcoveRekPoint;
        [SerializeField] private Transform illusionNicheRekPoint;
        [SerializeField] private Transform stairsMimicPoint;
        [SerializeField] private GameObject realRekCapsule;
        [SerializeField] private GameObject mimicRekCapsule;
        [SerializeField] private GameObject clerkBasementPlaceholder;
        [SerializeField] private GameObject pishachaVaultPlaceholder;

        [Header("Alcove & Mimic Interactables")]
        [SerializeField] private SimpleStoryInteractable leftAlcoveInspectTrigger;
        [SerializeField] private SimpleStoryInteractable rightAlcoveInspectTrigger;
        [SerializeField] private SimpleStoryInteractable stairsMimicInteractable;

        [Header("Gate Lever & Threshold Bells (SingleUse = FALSE)")]
        [SerializeField] private SimpleStoryInteractable mainGateReleaseLever;
        [SerializeField] private SimpleStoryInteractable bellAgni;
        [SerializeField] private SimpleStoryInteractable bellChandra;
        [SerializeField] private SimpleStoryInteractable bellTrishul;

        [Header("Vault Ritual & Escape Doors")]
        [SerializeField] private Collider vaultInstantKillZone;
        [SerializeField] private SimpleStoryInteractable crackedSealAltar;
        [SerializeField] private SimpleStoryInteractable masterRegisterPedestal;
        [SerializeField] private DoorInteractable underStairCellarDoor;
        [SerializeField] private DoorInteractable lobbyFrontDoors;
        [SerializeField, Min(5f)] private float vaultWeakenedDuration = 25.0f;

        /// <summary>
        /// Fired when Rek (true) or the Pishacha Mimic (false) is freed in the Basement.
        /// </summary>
        public event Action<bool> OnBasementRekRescued;

        private bool _basementActive;
        private int _currentBellIndex;
        private bool _isVaultWeakened;
        private float _vaultWeakenedTimer;
        private bool _wardPlaced;
        private bool _isVaultSealed;
        private bool _realRekFreed;
        private bool _mimicChosen;
        private float _leftProximityCooldown;
        private float _rightProximityCooldown;
        private bool _subscribedToRewind;

        private PlayerMotor _playerMotor;
        private InventorySystem _inventory;

        private void Awake()
        {
            _playerMotor = FindFirstObjectByType<PlayerMotor>();
            _inventory = FindFirstObjectByType<InventorySystem>();
            EnforceShadowCastingRules();
            ResetBasementState();
        }

        private void OnEnable()
        {
            if (leftAlcoveInspectTrigger != null) leftAlcoveInspectTrigger.OnCompleted += HandleLeftAlcoveInspected;
            if (rightAlcoveInspectTrigger != null) rightAlcoveInspectTrigger.OnCompleted += HandleRightAlcoveInspected;
            if (stairsMimicInteractable != null) stairsMimicInteractable.OnCompleted += HandleStairsMimicInteracted;
            if (mainGateReleaseLever != null) mainGateReleaseLever.OnCompleted += HandleGateLeverPulled;

            if (bellAgni != null) bellAgni.OnCompleted += HandleBellAgni;
            if (bellChandra != null) bellChandra.OnCompleted += HandleBellChandra;
            if (bellTrishul != null) bellTrishul.OnCompleted += HandleBellTrishul;

            if (crackedSealAltar != null) crackedSealAltar.OnCompleted += HandleSealAltarCompleted;
            if (masterRegisterPedestal != null) masterRegisterPedestal.OnCompleted += HandleMasterRegisterCompleted;

            TrySubscribeRewind();
        }

        private void Start()
        {
            TrySubscribeRewind();
        }

        private void OnDisable()
        {
            if (leftAlcoveInspectTrigger != null) leftAlcoveInspectTrigger.OnCompleted -= HandleLeftAlcoveInspected;
            if (rightAlcoveInspectTrigger != null) rightAlcoveInspectTrigger.OnCompleted -= HandleRightAlcoveInspected;
            if (stairsMimicInteractable != null) stairsMimicInteractable.OnCompleted -= HandleStairsMimicInteracted;
            if (mainGateReleaseLever != null) mainGateReleaseLever.OnCompleted -= HandleGateLeverPulled;

            if (bellAgni != null) bellAgni.OnCompleted -= HandleBellAgni;
            if (bellChandra != null) bellChandra.OnCompleted -= HandleBellChandra;
            if (bellTrishul != null) bellTrishul.OnCompleted -= HandleBellTrishul;

            if (crackedSealAltar != null) crackedSealAltar.OnCompleted -= HandleSealAltarCompleted;
            if (masterRegisterPedestal != null) masterRegisterPedestal.OnCompleted -= HandleMasterRegisterCompleted;

            UnsubscribeRewind();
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
            }

            // Fallback auto-initialization if player bypassed DirectCellarEntryTrigger.
            if (!_basementActive)
            {
                if (_playerMotor != null && IsNearBasementFallback(_playerMotor.transform.position, 4.5f))
                {
                    InitializeBasementOnEntry();
                }

                return;
            }

            if (_leftProximityCooldown > 0f) _leftProximityCooldown -= Time.deltaTime;
            if (_rightProximityCooldown > 0f) _rightProximityCooldown -= Time.deltaTime;

            if (_isVaultWeakened && !_isVaultSealed)
            {
                _vaultWeakenedTimer -= Time.deltaTime;
                if (_vaultWeakenedTimer <= 0f)
                {
                    _isVaultWeakened = false;
                    _vaultWeakenedTimer = 0f;

                    if (IsPlayerInsideVault())
                    {
                        TriggerBrokenChant("The weakened Pishacha recovered while you were still inside the Vault.");
                        return;
                    }

                    GreyboxOutcomeUI.Instance?.ShowSubtitle(
                        "Vault",
                        "The chant faded! Strike the 3 bells again or escape via the Gate Lever!",
                        new Color(1f, 0.4f, 0.3f),
                        4f);
                }
            }

            if (!_isVaultSealed && !_isVaultWeakened && IsPlayerInsideVault())
            {
                TriggerBrokenChant("You stepped into the Cracked Seal Vault without weakening the Pishacha.");
                return;
            }

            CheckAlcoveProximityDialogue();
            CheckAlcoveDoorOutcomes();
        }

        /// <summary>
        /// Configures Level 3 Basement based on the run's locked Act 2/3 decisions and saves the landing checkpoint.
        /// </summary>
        public void InitializeBasementOnEntry()
        {
            ConfigureBasementFromState(saveCheckpoint: true);
        }

        /// <summary>
        /// Re-initializes Level 3 Basement during a checkpoint rewind without overwriting the saved checkpoint.
        /// </summary>
        public void InitializeBasementOnRewind()
        {
            ConfigureBasementFromState(saveCheckpoint: false);
        }

        /// <summary>
        /// Resets Basement alcove visuals, bells, weakened timer, and Vault props cleanly.
        /// </summary>
        public void ResetBasementState()
        {
            _basementActive = false;
            _currentBellIndex = 0;
            _isVaultWeakened = false;
            _vaultWeakenedTimer = 0f;
            _wardPlaced = false;
            _isVaultSealed = false;
            _realRekFreed = false;
            _mimicChosen = false;
            _leftProximityCooldown = 0f;
            _rightProximityCooldown = 0f;

            if (illusionWallSlab != null) illusionWallSlab.SetActive(true);
            if (realRekCapsule != null) realRekCapsule.SetActive(false);
            if (mimicRekCapsule != null) mimicRekCapsule.SetActive(false);
            if (clerkBasementPlaceholder != null) clerkBasementPlaceholder.SetActive(false);
            if (pishachaVaultPlaceholder != null) pishachaVaultPlaceholder.SetActive(true);

            if (leftAlcoveInspectTrigger != null)
            {
                leftAlcoveInspectTrigger.ResetInteractable();
                leftAlcoveInspectTrigger.SetInteractableActive(false);
            }

            if (rightAlcoveInspectTrigger != null)
            {
                rightAlcoveInspectTrigger.ResetInteractable();
                rightAlcoveInspectTrigger.SetInteractableActive(false);
            }

            if (stairsMimicInteractable != null)
            {
                stairsMimicInteractable.ResetInteractable();
                stairsMimicInteractable.SetInteractableActive(false);
            }

            if (crackedSealAltar != null)
            {
                crackedSealAltar.ResetInteractable();
                crackedSealAltar.SetInteractableActive(false);
            }

            if (masterRegisterPedestal != null)
            {
                masterRegisterPedestal.ResetInteractable();
                masterRegisterPedestal.SetInteractableActive(false);
            }
        }

        private void ConfigureBasementFromState(bool saveCheckpoint)
        {
            ResetBasementState();
            _basementActive = true;
            EnforceShadowCastingRules();

            StoryStateSnapshot state = HotelStateManager.Instance?.CurrentState;
            if (state == null)
            {
                return;
            }

            Debug.Log($"[Basement] Side={state.rekAlcoveSide}, followedRek={state.followedRek}, clerkSummoned={state.clerkSummoned}");

            if (saveCheckpoint)
            {
                CheckpointRewindManager.Instance?.SaveCheckpoint(BeatCheckpointId.BasementLanding);
            }

            if (mainGateReleaseLever != null)
            {
                mainGateReleaseLever.ResetInteractable();
                mainGateReleaseLever.SetInteractableActive(true);
            }

            ResetBellsActive(true);

            if (state.clerkSummoned)
            {
                // Scenario 3: Night Manager shatters Illusion Wall and pins Pishacha.
                if (illusionWallSlab != null) illusionWallSlab.SetActive(false);
                illusionGrateDoor?.ForceUnlockAsStandard();
                leftAlcoveDoor?.SetScriptLocked(true);
                rightAlcoveDoor?.SetScriptLocked(true);

                PlaceCharacter(realRekCapsule, illusionNicheRekPoint);
                if (clerkBasementPlaceholder != null) clerkBasementPlaceholder.SetActive(true);

                GreyboxOutcomeUI.Instance?.ShowSubtitle(
                    "Night Manager",
                    "I'm holding the beast inside the Vault! Free your friend behind the iron grate and run!",
                    new Color(0.95f, 0.72f, 0.4f),
                    5f);
            }
            else if (state.followedRek)
            {
                // Scenario 1: Real Rek vs. Mimic split across Left/Right alcoves.
                if (illusionWallSlab != null) illusionWallSlab.SetActive(true);
                illusionGrateDoor?.SetScriptLocked(true);

                bool realOnLeft = state.rekAlcoveSide == AlcoveSide.Left;
                DoorInteractable realDoor = realOnLeft ? leftAlcoveDoor : rightAlcoveDoor;
                DoorInteractable mimicDoor = realOnLeft ? rightAlcoveDoor : leftAlcoveDoor;

                // Force both alcove doors to Standard unlocked mode so neither ever refuses to open.
                realDoor?.ForceUnlockAsStandard();
                mimicDoor?.ForceUnlockAsStandard();

                PlaceCharacter(realRekCapsule, realOnLeft ? leftAlcoveRekPoint : rightAlcoveRekPoint);
                PlaceCharacter(mimicRekCapsule, realOnLeft ? rightAlcoveRekPoint : leftAlcoveRekPoint);

                leftAlcoveInspectTrigger?.SetInteractableActive(true);
                rightAlcoveInspectTrigger?.SetInteractableActive(true);

                GreyboxOutcomeUI.Instance?.ShowSubtitle(
                    "Basement",
                    "Two voices call from behind the Left and Right alcoves. Check their words—and their shadows.",
                    new Color(0.9f, 0.85f, 0.7f),
                    5f);
            }
            else
            {
                // Scenario 2: Player missed 108 split; Mimic awaits at the bottom of the stairs.
                if (illusionWallSlab != null) illusionWallSlab.SetActive(true);
                illusionGrateDoor?.SetScriptLocked(true);
                leftAlcoveDoor?.SetScriptLocked(true);
                rightAlcoveDoor?.SetScriptLocked(true);

                PlaceCharacter(mimicRekCapsule, stairsMimicPoint);
                stairsMimicInteractable?.SetInteractableActive(true);

                GreyboxOutcomeUI.Instance?.ShowSubtitle(
                    "Rek?",
                    "I broke free—hit the gate lever and run!",
                    new Color(0.9f, 0.65f, 0.55f),
                    4.5f);
            }
        }

        private void CheckAlcoveDoorOutcomes()
        {
            StoryStateSnapshot state = HotelStateManager.Instance?.CurrentState;
            if (state == null || _realRekFreed || _mimicChosen)
            {
                return;
            }

            if (state.clerkSummoned)
            {
                if (illusionGrateDoor != null && illusionGrateDoor.IsOpen)
                {
                    _realRekFreed = true;
                    HotelStateManager.Instance.SetRekRescued(true);
                    OnBasementRekRescued?.Invoke(true);
                    GreyboxOutcomeUI.Instance?.ShowSubtitle(
                        "Rek",
                        "Krish! You actually got the Night Manager to help! Let's get out of here!",
                        new Color(0.65f, 1f, 0.75f),
                        4f);
                }
            }
            else if (state.followedRek)
            {
                bool leftOpen = leftAlcoveDoor != null && leftAlcoveDoor.IsOpen;
                bool rightOpen = rightAlcoveDoor != null && rightAlcoveDoor.IsOpen;
                if (!leftOpen && !rightOpen)
                {
                    return;
                }

                bool openedLeft = leftOpen;
                bool realIsLeft = state.rekAlcoveSide == AlcoveSide.Left;

                if (openedLeft == realIsLeft)
                {
                    _realRekFreed = true;
                    HotelStateManager.Instance.SetRekRescued(true);
                    leftAlcoveDoor?.SetScriptLocked(true);
                    rightAlcoveDoor?.SetScriptLocked(true);
                    OnBasementRekRescued?.Invoke(true);
                    GreyboxOutcomeUI.Instance?.ShowSubtitle(
                        "Rek",
                        $"You remembered '{state.rekCodeWord}'! Now hit the Gate Lever—or seal the Vault if you can!",
                        new Color(0.65f, 1f, 0.75f),
                        5f);
                }
                else
                {
                    _mimicChosen = true;
                    GreyboxOutcomeUI.Instance?.ShowDeathFate(
                        DeathFateId.WrongVoiceInDark,
                        "Wrong Voice in the Dark",
                        "You opened the alcove with no shadow. The Pishacha Mimic dragged you into the dark.");
                }
            }
        }

        private void HandleLeftAlcoveInspected(SimpleStoryInteractable _)
        {
            InspectAlcove(AlcoveSide.Left);
        }

        private void HandleRightAlcoveInspected(SimpleStoryInteractable _)
        {
            InspectAlcove(AlcoveSide.Right);
        }

        private void InspectAlcove(AlcoveSide side)
        {
            StoryStateSnapshot state = HotelStateManager.Instance?.CurrentState;
            if (state == null)
            {
                return;
            }

            if (side == state.rekAlcoveSide)
            {
                GreyboxOutcomeUI.Instance?.ShowSubtitle(
                    "Real Voice",
                    $"\"It's me, Krish! {state.rekCodeWord}! Open the door!\" (Notice the shadow cast on the stone wall.)",
                    new Color(0.65f, 1f, 0.75f),
                    5f);
            }
            else
            {
                GreyboxOutcomeUI.Instance?.ShowSubtitle(
                    "Evasive Voice",
                    "\"Just open it, bro! Why are you stalling?! Don't look at the floor!\" (NO shadow on the stone wall.)",
                    new Color(1f, 0.45f, 0.4f),
                    5f);
            }
        }

        private void CheckAlcoveProximityDialogue()
        {
            StoryStateSnapshot state = HotelStateManager.Instance?.CurrentState;
            if (state == null || !state.followedRek || state.clerkSummoned || _realRekFreed || _mimicChosen || _playerMotor == null)
            {
                return;
            }

            Vector3 playerPos = _playerMotor.transform.position;

            if (leftAlcoveDoor != null && _leftProximityCooldown <= 0f &&
                Vector3.Distance(playerPos, leftAlcoveDoor.transform.position) <= 2.5f)
            {
                _leftProximityCooldown = 5f;
                ShowProximityLine(AlcoveSide.Left, state);
            }

            if (rightAlcoveDoor != null && _rightProximityCooldown <= 0f &&
                Vector3.Distance(playerPos, rightAlcoveDoor.transform.position) <= 2.5f)
            {
                _rightProximityCooldown = 5f;
                ShowProximityLine(AlcoveSide.Right, state);
            }
        }

        private static void ShowProximityLine(AlcoveSide side, StoryStateSnapshot state)
        {
            if (side == state.rekAlcoveSide)
            {
                GreyboxOutcomeUI.Instance?.ShowSubtitle(
                    "Real Voice",
                    $"Krish! It's really me—remember {state.rekCodeWord}! Check my shadow and open this door!",
                    new Color(0.65f, 1f, 0.75f),
                    4.5f);
            }
            else
            {
                GreyboxOutcomeUI.Instance?.ShowSubtitle(
                    "Evasive Voice",
                    "Krish, stop wasting time with stupid questions—just open the door!",
                    new Color(1f, 0.45f, 0.4f),
                    4.5f);
            }
        }

        private bool IsNearBasementFallback(Vector3 playerPos, float radius)
        {
            if (leftAlcoveDoor != null && Vector3.Distance(playerPos, leftAlcoveDoor.transform.position) <= radius)
            {
                return true;
            }

            if (rightAlcoveDoor != null && Vector3.Distance(playerPos, rightAlcoveDoor.transform.position) <= radius)
            {
                return true;
            }

            if (mainGateReleaseLever != null && Vector3.Distance(playerPos, mainGateReleaseLever.transform.position) <= radius)
            {
                return true;
            }

            return false;
        }

        private void HandleStairsMimicInteracted(SimpleStoryInteractable _)
        {
            _mimicChosen = true;
            HotelStateManager.Instance?.SetRekRescued(false);
            OnBasementRekRescued?.Invoke(false);
            GreyboxOutcomeUI.Instance?.ShowSubtitle(
                "Rek?",
                "Quick, pull the Main Gate Release Lever on the left pillar!",
                new Color(0.9f, 0.65f, 0.55f),
                4f);
        }

        private void HandleGateLeverPulled(SimpleStoryInteractable _)
        {
            HotelStateManager.Instance?.SetFrontDoorsUnlocked(true);
            HotelStateManager.Instance?.SetCurrentObjective("Escape through the Lobby Front Doors before 3:00 AM!");

            underStairCellarDoor?.ForceOpen(95f);
            lobbyFrontDoors?.SetScriptLocked(false);

            GreyboxOutcomeUI.Instance?.ShowSubtitle(
                "Hotel",
                "Main Gate unlocked! Both the Cellar exit and Lobby Front Doors are open—RUN!",
                new Color(1f, 0.9f, 0.5f),
                4.5f);
        }

        private void HandleBellAgni(SimpleStoryInteractable _) => ProcessBellStrike(RitualSymbol.Agni);
        private void HandleBellChandra(SimpleStoryInteractable _) => ProcessBellStrike(RitualSymbol.Chandra);
        private void HandleBellTrishul(SimpleStoryInteractable _) => ProcessBellStrike(RitualSymbol.Trishul);

        private void ProcessBellStrike(RitualSymbol struckSymbol)
        {
            if (_isVaultWeakened || _isVaultSealed)
            {
                return;
            }

            HotelStateManager stateManager = HotelStateManager.Instance;
            if (stateManager == null || !stateManager.ValidateBellStrike(_currentBellIndex, struckSymbol))
            {
                TriggerBrokenChant($"Wrong bell chant ({struckSymbol})! The Vault seal tore open.");
                return;
            }

            _currentBellIndex++;
            if (_currentBellIndex < 3)
            {
                GreyboxOutcomeUI.Instance?.ShowSubtitle(
                    "Threshold Bell",
                    $"{struckSymbol} resonates cleanly ({_currentBellIndex}/3).",
                    new Color(1f, 0.85f, 0.4f),
                    2.5f);
                return;
            }

            // 3rd correct strike weakens the Pishacha!
            _currentBellIndex = 0;
            _isVaultWeakened = true;
            _vaultWeakenedTimer = vaultWeakenedDuration;

            CheckpointRewindManager.Instance?.SaveCheckpoint(BeatCheckpointId.VaultClimax);

            if (crackedSealAltar != null)
            {
                crackedSealAltar.ResetInteractable();
                crackedSealAltar.SetInteractableActive(true);
            }

            GreyboxOutcomeUI.Instance?.ShowSubtitle(
                "Vault",
                "Om Bandhanam! The Pishacha recoils—25 seconds to seal the Vault!",
                new Color(1f, 0.92f, 0.5f),
                5f);
        }

        private void HandleSealAltarCompleted(SimpleStoryInteractable _)
        {
            if (_inventory == null)
            {
                _inventory = FindFirstObjectByType<InventorySystem>();
            }

            StoryStateSnapshot state = HotelStateManager.Instance?.CurrentState;
            bool hasWard = (state != null && state.hasWard) || (_inventory != null && _inventory.HasItem("Brass_Ward"));
            if (!hasWard)
            {
                crackedSealAltar?.ResetInteractable();
                crackedSealAltar?.SetInteractableActive(true);
                GreyboxOutcomeUI.Instance?.ShowSubtitle(
                    "Vault",
                    "You need the Brass Ward from Room 106 to pin the cracked seal!",
                    new Color(1f, 0.45f, 0.35f),
                    3.5f);
                return;
            }

            _wardPlaced = true;
            if (masterRegisterPedestal != null)
            {
                masterRegisterPedestal.ResetInteractable();
                masterRegisterPedestal.SetInteractableActive(true);
            }

            GreyboxOutcomeUI.Instance?.ShowSubtitle(
                "Vault",
                "Brass Ward slammed into the crack! Now burn the Master Register!",
                new Color(1f, 0.9f, 0.45f),
                3.5f);
        }

        private void HandleMasterRegisterCompleted(SimpleStoryInteractable _)
        {
            if (!_wardPlaced)
            {
                return;
            }

            _isVaultSealed = true;
            _isVaultWeakened = false;

            HotelStateManager.Instance?.SetVaultSealed();
            HotelStateManager.Instance?.SetCurrentObjective("The Vault is sealed! Exit through the Lobby Front Doors!");

            if (pishachaVaultPlaceholder != null)
            {
                pishachaVaultPlaceholder.SetActive(false);
            }

            underStairCellarDoor?.ForceOpen(95f);
            lobbyFrontDoors?.SetScriptLocked(false);

            GreyboxOutcomeUI.Instance?.ShowSubtitle(
                "Hotel Oblivion",
                "The Master Register turns to ash! Above you, the Lobby Front Doors burst open into dawn light!",
                new Color(1f, 0.95f, 0.65f),
                5.5f);
        }

        private bool IsPlayerInsideVault()
        {
            if (vaultInstantKillZone == null)
            {
                return false;
            }

            if (_playerMotor == null)
            {
                _playerMotor = FindFirstObjectByType<PlayerMotor>();
            }

            return _playerMotor != null && vaultInstantKillZone.bounds.Contains(_playerMotor.transform.position);
        }

        private void TriggerBrokenChant(string reason)
        {
            _isVaultWeakened = false;
            GreyboxOutcomeUI.Instance?.ShowDeathFate(
                DeathFateId.BrokenChant,
                "Broken Chant",
                reason);
        }

        private void ResetBellsActive(bool active)
        {
            if (bellAgni != null) { bellAgni.ResetInteractable(); bellAgni.SetInteractableActive(active); }
            if (bellChandra != null) { bellChandra.ResetInteractable(); bellChandra.SetInteractableActive(active); }
            if (bellTrishul != null) { bellTrishul.ResetInteractable(); bellTrishul.SetInteractableActive(active); }
        }

        private void EnforceShadowCastingRules()
        {
            SetShadowModeRecursive(realRekCapsule, ShadowCastingMode.On);
            SetShadowModeRecursive(mimicRekCapsule, ShadowCastingMode.Off);
        }

        private static void SetShadowModeRecursive(GameObject root, ShadowCastingMode mode)
        {
            if (root == null)
            {
                return;
            }

            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                renderers[i].shadowCastingMode = mode;
            }
        }

        private static void PlaceCharacter(GameObject obj, Transform point)
        {
            if (obj == null)
            {
                return;
            }

            if (point != null)
            {
                obj.transform.position = point.position;
                obj.transform.rotation = point.rotation;
            }

            obj.SetActive(true);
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
            // BeatDirector invokes InitializeBasementOnRewind() after its 1-frame delayed door reset.
            ResetBasementState();
        }
    }
}
