using System;
using HotelOblivion.AI;
using HotelOblivion.Core;
using HotelOblivion.Player;
using HotelOblivion.World;
using UnityEngine;

namespace HotelOblivion.Story
{
    /// <summary>
    /// Implements the locked 3-step, 2-person co-op power restoration puzzle in the Service &amp; Linen Room.
    /// Resets cleanly on checkpoint rewind.
    /// </summary>
    [DefaultExecutionOrder(20)]
    public class ServiceRoomPowerPuzzle : MonoBehaviour
    {
        /// <summary>
        /// Current step of the Service Room power restoration sequence.
        /// </summary>
        public enum PowerStep
        {
            Inactive,
            Step1_PullBlownFuse,
            Step2_FindAndInsertSpare,
            Step3_TwoPersonSyncHold,
            Restored
        }

        private const string SpareFuseItemId = "Spare_Ceramic_Fuse";

        [Header("Puzzle Interactables")]
        [SerializeField] private SimpleStoryInteractable westFusePanel;
        [SerializeField] private PickupInteractable spareCeramicFusePickup;
        [SerializeField] private SimpleStoryInteractable northEastAuxSwitch;

        [Header("Ryan Co-Op Placeholder")]
        [SerializeField] private Transform ryanPlaceholder;
        [SerializeField] private Transform ryanFuseHoldPoint;

        /// <summary>
        /// Fired once the Auxiliary Switch 2-second hold succeeds and power is restored.
        /// </summary>
        public event Action OnPowerRestored;

        /// <summary>
        /// Current active step of the puzzle.
        /// </summary>
        public PowerStep CurrentStep => _currentStep;

        private PowerStep _currentStep = PowerStep.Inactive;
        private Vector3 _initialRyanPos;
        private Quaternion _initialRyanRot;
        private bool _ryanPosCached;
        private bool _subscribedToRewind;
        private InventorySystem _inventory;
        private GreyboxCompanionFollower _ryanFollower;

        private void Awake()
        {
            _inventory = FindFirstObjectByType<InventorySystem>();
            if (ryanPlaceholder != null)
            {
                _ryanFollower = ryanPlaceholder.GetComponent<GreyboxCompanionFollower>();
                _initialRyanPos = ryanPlaceholder.position;
                _initialRyanRot = ryanPlaceholder.rotation;
                _ryanPosCached = true;
            }

            ResetPuzzle();
        }

        private void OnEnable()
        {
            if (westFusePanel != null) westFusePanel.OnCompleted += HandleWestFusePanelCompleted;
            if (northEastAuxSwitch != null) northEastAuxSwitch.OnCompleted += HandleAuxSwitchCompleted;
            TrySubscribeRewind();
        }

        private void Start()
        {
            TrySubscribeRewind();
        }

        private void OnDisable()
        {
            if (westFusePanel != null) westFusePanel.OnCompleted -= HandleWestFusePanelCompleted;
            if (northEastAuxSwitch != null) northEastAuxSwitch.OnCompleted -= HandleAuxSwitchCompleted;
            UnsubscribeRewind();
        }

        /// <summary>
        /// Activates Step 1 of the Service Room fuse puzzle (called by BeatDirector when Act 2 Blackout starts).
        /// </summary>
        public void ActivatePuzzle()
        {
            ResetPuzzle();
            _currentStep = PowerStep.Step1_PullBlownFuse;

            if (westFusePanel != null)
            {
                westFusePanel.ResetInteractable();
                westFusePanel.SetPromptOverride("Pull Blown Fuse");
                westFusePanel.SetInteractableActive(true);
            }
        }

        /// <summary>
        /// Resets all steps, interactables, spare fuse pickup visibility, and Ryan's position.
        /// </summary>
        public void ResetPuzzle()
        {
            _currentStep = PowerStep.Inactive;

            if (westFusePanel != null)
            {
                westFusePanel.ResetInteractable();
                westFusePanel.SetInteractableActive(false);
            }

            if (northEastAuxSwitch != null)
            {
                northEastAuxSwitch.ResetInteractable();
                northEastAuxSwitch.SetInteractableActive(false);
            }

            if (spareCeramicFusePickup != null)
            {
                spareCeramicFusePickup.gameObject.SetActive(false);
            }

            if (_ryanFollower != null)
            {
                _ryanFollower.ClearOverrideTarget();
            }
            else if (ryanPlaceholder != null && _ryanPosCached)
            {
                ryanPlaceholder.position = _initialRyanPos;
                ryanPlaceholder.rotation = _initialRyanRot;
            }
        }

        private void HandleWestFusePanelCompleted(SimpleStoryInteractable _)
        {
            if (_currentStep == PowerStep.Step1_PullBlownFuse)
            {
                _currentStep = PowerStep.Step2_FindAndInsertSpare;

                if (spareCeramicFusePickup != null)
                {
                    spareCeramicFusePickup.gameObject.SetActive(true);
                }

                if (westFusePanel != null)
                {
                    westFusePanel.ResetInteractable();
                    westFusePanel.SetPromptOverride("Insert Spare Fuse");
                    westFusePanel.SetInteractableActive(true);
                }

                GreyboxOutcomeUI.Instance?.ShowSubtitle(
                    "Ryan",
                    "Main fuse is fried! Check the supply shelves for a spare!",
                    new Color(0.6f, 0.9f, 1f),
                    4.5f);
            }
            else if (_currentStep == PowerStep.Step2_FindAndInsertSpare)
            {
                if (_inventory == null)
                {
                    _inventory = FindFirstObjectByType<InventorySystem>();
                }

                if (_inventory == null || !_inventory.TryConsumeItem(SpareFuseItemId))
                {
                    if (westFusePanel != null)
                    {
                        westFusePanel.ResetInteractable();
                        westFusePanel.SetPromptOverride("Insert Spare Fuse");
                        westFusePanel.SetInteractableActive(true);
                    }

                    GreyboxOutcomeUI.Instance?.ShowSubtitle(
                        "Krish",
                        "Need the Spare Ceramic Fuse from the NW supply shelf.",
                        new Color(0.95f, 0.9f, 0.7f),
                        3f);
                    return;
                }

                _currentStep = PowerStep.Step3_TwoPersonSyncHold;

                if (westFusePanel != null)
                {
                    westFusePanel.SetInteractableActive(false);
                }

                if (ryanFuseHoldPoint != null)
                {
                    if (_ryanFollower != null)
                    {
                        _ryanFollower.SetOverrideTarget(ryanFuseHoldPoint);
                    }
                    else if (ryanPlaceholder != null)
                    {
                        ryanPlaceholder.position = ryanFuseHoldPoint.position;
                        ryanPlaceholder.rotation = ryanFuseHoldPoint.rotation;
                    }
                }

                if (northEastAuxSwitch != null)
                {
                    northEastAuxSwitch.ResetInteractable();
                    northEastAuxSwitch.SetInteractableActive(true);
                }

                GreyboxOutcomeUI.Instance?.ShowSubtitle(
                    "Ryan",
                    "It won't stay up alone! I'm holding it—run to the back wall and crank the Auxiliary Switch NOW!",
                    new Color(0.6f, 0.9f, 1f),
                    5.5f);
            }
        }

        private void HandleAuxSwitchCompleted(SimpleStoryInteractable _)
        {
            if (_currentStep != PowerStep.Step3_TwoPersonSyncHold)
            {
                return;
            }

            _currentStep = PowerStep.Restored;

            if (northEastAuxSwitch != null)
            {
                northEastAuxSwitch.SetInteractableActive(false);
            }

            _ryanFollower?.ClearOverrideTarget();

            GreyboxOutcomeUI.Instance?.ShowSubtitle(
                "Hotel",
                "CLUNK! Breaker locks in. Emergency lights surge back online.",
                new Color(1f, 0.92f, 0.6f),
                4f);

            OnPowerRestored?.Invoke();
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
            ResetPuzzle();
        }
    }
}
