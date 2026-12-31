using System;
using System.Collections;
using HotelOblivion.Core;
using HotelOblivion.Player;
using HotelOblivion.Story;
using HotelOblivion.World;
using UnityEngine;

namespace HotelOblivion.AI
{
    /// <summary>
    /// Reusable territorial Bad Bhoota room controller supporting standard 3-stage traps (Rooms 102 &amp; 107)
    /// and the hardcore 12-second Room 106 Protective Ward gauntlet.
    /// </summary>
    [DefaultExecutionOrder(10)]
    public class BadBhootaRoomController : MonoBehaviour
    {
        /// <summary>
        /// Escalation mode for this room.
        /// </summary>
        public enum BhootaRoomMode
        {
            StandardTrap_102_107,
            HardcoreGauntlet_106
        }

        [Header("Room Configuration")]
        [SerializeField] private BhootaRoomMode roomMode = BhootaRoomMode.StandardTrap_102_107;
        [SerializeField] private DeathFateId lethalFateId = DeathFateId.UninvitedGuest;
        [SerializeField] private string deathFateTitle = "Uninvited Guest";
        [SerializeField] private string deathFateReason = "You lingered too long in a room that wasn't yours.";

        [Header("Shared Visuals & Props")]
        [SerializeField] private Transform bhootaPlaceholderVisual;
        [SerializeField] private ThrowableImpactStagger[] throwableProps;
        [SerializeField] private Light[] roomLights;
        [SerializeField] private float throwImpulse = 11f;

        [Header("Standard Mode Timers (102 & 107)")]
        [SerializeField] private float stage1End = 3.5f;
        [SerializeField] private float stage2End = 7.5f;
        [SerializeField] private float stage3KillTime = 8.5f;

        [Header("Hardcore Gauntlet (Room 106)")]
        [SerializeField] private bool requireAct3WarTableRead = true;
        [SerializeField] private float gauntletTotalSeconds = 12.0f;
        [SerializeField] private SimpleStoryInteractable room106WardReliquary;
        [Tooltip("Optional separate Ward mesh hidden immediately when collected and restored on rewind.")]
        [SerializeField] private GameObject wardVisualObject;
        [SerializeField] private Transform southGapWardrobeBlocker;
        [SerializeField] private Vector3 wardrobeOpenLocalPos;
        [SerializeField] private Vector3 wardrobeBlockedLocalPos;
        [SerializeField] private float wardrobeSlamSpeed = 14f;
        [SerializeField] private float wardGrabBlackoutDuration = 1.5f;
        [SerializeField] private ItemData brassWardItemData;

        /// <summary>
        /// Fired in Room 106 gauntlet mode when the player escapes the trigger alive with the Brass Ward.
        /// </summary>
        public event Action OnWardEscapedSafely;

        private bool _playerInside;
        private float _roomTimer;
        private bool _stage1Triggered;
        private bool _stage2Triggered;
        private bool _stage3Triggered;

        private bool _gauntletLightsCut;
        private bool _gauntletWarningThrown;
        private bool _wardGrabbedInThisRun;
        private bool _gauntletEscaped;
        private bool _reliquarySubscribed;

        private bool[] _initialLightStates;
        private float[] _initialLightIntensities;
        private Coroutine _flickerCoroutine;
        private Coroutine _flashlightBlackoutCoroutine;
        private Coroutine _wardrobeSlamCoroutine;
        private bool _subscribedToRewind;

        private PlayerMotor _playerMotor;
        private FlashlightController _flashlight;
        private InventorySystem _inventory;

        private void Awake()
        {
            CacheInitialLights();
            ResolvePlayerReferences();
            ResetRoomState();
        }

        private void OnEnable()
        {
            TrySubscribeReliquary();
            TrySubscribeRewind();
        }

        private void Start()
        {
            TrySubscribeReliquary();
            TrySubscribeRewind();
        }

        private void OnDisable()
        {
            UnsubscribeReliquary();
            UnsubscribeRewind();
            StopActiveCoroutines();
        }

        private void Update()
        {
            if (!_playerInside || (GreyboxOutcomeUI.Instance != null && GreyboxOutcomeUI.Instance.IsOutcomeScreenOpen))
            {
                return;
            }

            if (roomMode == BhootaRoomMode.StandardTrap_102_107)
            {
                UpdateStandardTrap();
            }
            else
            {
                UpdateHardcoreGauntlet106();
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (!IsPlayerCollider(other))
            {
                return;
            }

            ResolvePlayerReferences();

            if (roomMode == BhootaRoomMode.HardcoreGauntlet_106)
            {
                if (_gauntletEscaped)
                {
                    return;
                }

                if (requireAct3WarTableRead &&
                    HotelStateManager.Instance != null &&
                    !HotelStateManager.Instance.CurrentState.isAct3WarTableRead)
                {
                    return;
                }

                _playerInside = true;
                if (_roomTimer <= 0f)
                {
                    CheckpointRewindManager.Instance?.SaveCheckpoint(BeatCheckpointId.Room106Dash);
                    GreyboxOutcomeUI.Instance?.ShowSubtitle(
                        "Room 106",
                        "Smash the glass case and grab the Brass Ward! You have 12 seconds!",
                        new Color(1f, 0.4f, 0.3f),
                        3.5f);
                }

                return;
            }

            _playerInside = true;
        }

        private void OnTriggerExit(Collider other)
        {
            if (!IsPlayerCollider(other))
            {
                return;
            }

            _playerInside = false;

            if (roomMode == BhootaRoomMode.HardcoreGauntlet_106)
            {
                if (_wardGrabbedInThisRun && !_gauntletEscaped)
                {
                    _gauntletEscaped = true;
                    StopActiveCoroutines();
                    HideBhoota();
                    OnWardEscapedSafely?.Invoke();
                    GreyboxOutcomeUI.Instance?.ShowSubtitle(
                        "Ryan",
                        "You made it out with the Ward! A metallic crash echoed from the Lobby below!",
                        new Color(0.6f, 0.9f, 1f),
                        4f);
                }
            }
            else
            {
                ResetStandardTrapTimers();
                RestoreLights();
                HideBhoota();
            }
        }

        /// <summary>
        /// Resets all room timers, visuals, lights, wardrobe blocker, reliquary, and throwable props.
        /// </summary>
        public void ResetRoomState()
        {
            StopActiveCoroutines();
            _playerInside = false;
            ResetStandardTrapTimers();

            _gauntletLightsCut = false;
            _gauntletWarningThrown = false;
            _wardGrabbedInThisRun = false;
            _gauntletEscaped = false;

            if (southGapWardrobeBlocker != null)
            {
                southGapWardrobeBlocker.localPosition = wardrobeOpenLocalPos;
            }

            if (wardVisualObject != null)
            {
                wardVisualObject.SetActive(true);
            }

            if (room106WardReliquary != null)
            {
                room106WardReliquary.gameObject.SetActive(true);
                room106WardReliquary.ResetInteractable();
            }

            if (throwableProps != null)
            {
                for (int i = 0; i < throwableProps.Length; i++)
                {
                    throwableProps[i]?.ResetProp();
                }
            }

            _flashlight?.SetForcedOff(false);
            RestoreLights();
            HideBhoota();
        }

        private void UpdateStandardTrap()
        {
            _roomTimer += Time.deltaTime;

            if (!_stage1Triggered)
            {
                _stage1Triggered = true;
                ShowBhoota();
                StartLightFlicker(stage2End);
                GreyboxOutcomeUI.Instance?.ShowSubtitle(
                    "Entity",
                    "LEAVE.",
                    new Color(0.85f, 0.25f, 0.25f),
                    3f);
            }

            if (!_stage2Triggered && _roomTimer >= stage1End)
            {
                _stage2Triggered = true;
                LaunchAllAvailableProps(startIndex: 0, count: throwableProps != null ? throwableProps.Length : 0);
                GreyboxOutcomeUI.Instance?.ShowSubtitle(
                    "Room",
                    "Furniture whips across the room! Get out!",
                    new Color(1f, 0.55f, 0.35f),
                    3f);
            }

            if (!_stage3Triggered && _roomTimer >= stage3KillTime)
            {
                _stage3Triggered = true;
                TriggerLethalFate();
            }
        }

        private void UpdateHardcoreGauntlet106()
        {
            _roomTimer += Time.deltaTime;

            if (!_gauntletLightsCut && _roomTimer >= 1.5f)
            {
                _gauntletLightsCut = true;
                SetLightsEnabled(false);
                ShowBhoota();
                GreyboxOutcomeUI.Instance?.ShowSubtitle(
                    "Entity",
                    "GET OUT. THAT IS NOT YOURS.",
                    new Color(0.95f, 0.2f, 0.2f),
                    2.8f);
            }

            if (!_gauntletWarningThrown && _roomTimer >= 3.5f)
            {
                _gauntletWarningThrown = true;
                LaunchAllAvailableProps(startIndex: 0, count: 1);
            }

            if (_roomTimer >= gauntletTotalSeconds && !_stage3Triggered)
            {
                _stage3Triggered = true;
                TriggerLethalFate();
            }
        }

        private void HandleWardReliquaryCompleted(SimpleStoryInteractable _)
        {
            // Intentionally NOT gated by _playerInside so grabbing the Ward near the doorway edge still succeeds.
            if (roomMode != BhootaRoomMode.HardcoreGauntlet_106 || _wardGrabbedInThisRun)
            {
                return;
            }

            _wardGrabbedInThisRun = true;
            ResolvePlayerReferences();

            if (brassWardItemData != null && _inventory != null)
            {
                _inventory.TryAddItem(brassWardItemData);
            }

            HotelStateManager.Instance?.SetWardCollected();

            if (wardVisualObject != null)
            {
                wardVisualObject.SetActive(false);
            }

            if (room106WardReliquary != null)
            {
                room106WardReliquary.gameObject.SetActive(false);
            }

            if (southGapWardrobeBlocker != null)
            {
                if (Vector3.Distance(wardrobeOpenLocalPos, wardrobeBlockedLocalPos) < 0.05f)
                {
                    Debug.LogWarning("[BadBhootaRoomController] wardrobeOpenLocalPos and wardrobeBlockedLocalPos are almost identical — verify Room 106 wardrobe blocker positions in Inspector.", this);
                }

                if (_wardrobeSlamCoroutine != null)
                {
                    StopCoroutine(_wardrobeSlamCoroutine);
                }

                _wardrobeSlamCoroutine = StartCoroutine(WardrobeSlamRoutine());
            }

            GreyboxOutcomeUI.Instance?.ShowSubtitle(
                "Room 106",
                "South Gap slammed shut! Crouch under the fallen beam to the North!",
                new Color(1f, 0.35f, 0.25f),
                3.5f);

            if (_flashlightBlackoutCoroutine != null)
            {
                StopCoroutine(_flashlightBlackoutCoroutine);
            }

            _flashlightBlackoutCoroutine = StartCoroutine(WardGrabFlashlightRoutine());
            LaunchAllAvailableProps(startIndex: 1, count: 2);
        }

        private IEnumerator WardrobeSlamRoutine()
        {
            while (southGapWardrobeBlocker != null &&
                   Vector3.Distance(southGapWardrobeBlocker.localPosition, wardrobeBlockedLocalPos) > 0.005f)
            {
                float blend = 1f - Mathf.Exp(-wardrobeSlamSpeed * Time.deltaTime);
                southGapWardrobeBlocker.localPosition = Vector3.Lerp(
                    southGapWardrobeBlocker.localPosition,
                    wardrobeBlockedLocalPos,
                    blend);
                yield return null;
            }

            if (southGapWardrobeBlocker != null)
            {
                southGapWardrobeBlocker.localPosition = wardrobeBlockedLocalPos;
            }

            _wardrobeSlamCoroutine = null;
        }

        private IEnumerator WardGrabFlashlightRoutine()
        {
            if (_flashlight != null)
            {
                _flashlight.SetForcedOff(true);
            }

            yield return new WaitForSeconds(wardGrabBlackoutDuration);

            if (_flashlight != null)
            {
                _flashlight.SetForcedOff(false);
                _flashlight.SetOn(true);
                _flashlight.TriggerFlicker(2.5f, 0.05f);
            }

            _flashlightBlackoutCoroutine = null;
        }

        private void TriggerLethalFate()
        {
            StopActiveCoroutines();
            GreyboxOutcomeUI.Instance?.ShowDeathFate(lethalFateId, deathFateTitle, deathFateReason);
        }

        private void LaunchAllAvailableProps(int startIndex, int count)
        {
            if (throwableProps == null || throwableProps.Length == 0 || count <= 0)
            {
                return;
            }

            Vector3 targetPos = _playerMotor != null
                ? _playerMotor.transform.position + Vector3.up * 1.1f
                : transform.position;

            int end = Mathf.Min(throwableProps.Length, startIndex + count);
            for (int i = startIndex; i < end; i++)
            {
                if (throwableProps[i] != null)
                {
                    throwableProps[i].LaunchToward(targetPos, throwImpulse);
                }
            }
        }

        private void StartLightFlicker(float duration)
        {
            if (roomLights == null || roomLights.Length == 0)
            {
                return;
            }

            if (_flickerCoroutine != null)
            {
                StopCoroutine(_flickerCoroutine);
            }

            _flickerCoroutine = StartCoroutine(LightFlickerRoutine(duration));
        }

        private IEnumerator LightFlickerRoutine(float duration)
        {
            float elapsed = 0f;
            while (elapsed < duration)
            {
                for (int i = 0; i < roomLights.Length; i++)
                {
                    if (roomLights[i] != null)
                    {
                        roomLights[i].intensity = _initialLightIntensities[i] * UnityEngine.Random.Range(0.05f, 1.1f);
                    }
                }

                float wait = UnityEngine.Random.Range(0.05f, 0.14f);
                elapsed += wait;
                yield return new WaitForSeconds(wait);
            }

            _flickerCoroutine = null;
        }

        private void CacheInitialLights()
        {
            if (roomLights == null)
            {
                return;
            }

            _initialLightStates = new bool[roomLights.Length];
            _initialLightIntensities = new float[roomLights.Length];
            for (int i = 0; i < roomLights.Length; i++)
            {
                if (roomLights[i] != null)
                {
                    _initialLightStates[i] = roomLights[i].enabled;
                    _initialLightIntensities[i] = roomLights[i].intensity;
                }
            }
        }

        private void RestoreLights()
        {
            if (roomLights == null || _initialLightStates == null)
            {
                return;
            }

            for (int i = 0; i < roomLights.Length; i++)
            {
                if (roomLights[i] != null)
                {
                    roomLights[i].enabled = _initialLightStates[i];
                    roomLights[i].intensity = _initialLightIntensities[i];
                }
            }
        }

        private void SetLightsEnabled(bool enabledState)
        {
            if (roomLights == null)
            {
                return;
            }

            for (int i = 0; i < roomLights.Length; i++)
            {
                if (roomLights[i] != null)
                {
                    roomLights[i].enabled = enabledState;
                }
            }
        }

        private void ShowBhoota()
        {
            if (bhootaPlaceholderVisual != null)
            {
                bhootaPlaceholderVisual.gameObject.SetActive(true);
            }
        }

        private void HideBhoota()
        {
            if (bhootaPlaceholderVisual != null)
            {
                bhootaPlaceholderVisual.gameObject.SetActive(false);
            }
        }

        private void ResetStandardTrapTimers()
        {
            _roomTimer = 0f;
            _stage1Triggered = false;
            _stage2Triggered = false;
            _stage3Triggered = false;
        }

        private void StopActiveCoroutines()
        {
            if (_flickerCoroutine != null)
            {
                StopCoroutine(_flickerCoroutine);
                _flickerCoroutine = null;
            }

            if (_flashlightBlackoutCoroutine != null)
            {
                StopCoroutine(_flashlightBlackoutCoroutine);
                _flashlightBlackoutCoroutine = null;
            }

            if (_wardrobeSlamCoroutine != null)
            {
                StopCoroutine(_wardrobeSlamCoroutine);
                _wardrobeSlamCoroutine = null;
            }
        }

        private void TrySubscribeReliquary()
        {
            if (_reliquarySubscribed || room106WardReliquary == null)
            {
                return;
            }

            room106WardReliquary.OnCompleted += HandleWardReliquaryCompleted;
            _reliquarySubscribed = true;
        }

        private void UnsubscribeReliquary()
        {
            if (!_reliquarySubscribed)
            {
                return;
            }

            if (room106WardReliquary != null)
            {
                room106WardReliquary.OnCompleted -= HandleWardReliquaryCompleted;
            }

            _reliquarySubscribed = false;
        }

        private static bool IsPlayerCollider(Collider other)
        {
            return other.GetComponentInParent<PlayerMotor>() != null || other.CompareTag("Player");
        }

        private void ResolvePlayerReferences()
        {
            if (_playerMotor == null) _playerMotor = FindFirstObjectByType<PlayerMotor>();
            if (_flashlight == null) _flashlight = FindFirstObjectByType<FlashlightController>();
            if (_inventory == null) _inventory = FindFirstObjectByType<InventorySystem>();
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
            ResetRoomState();
        }
    }
}
