using HotelOblivion.Player;
using HotelOblivion.Story;
using UnityEngine;
using UnityEngine.Events;

namespace HotelOblivion.Core
{
    /// <summary>
    /// World pickup component implementing <see cref="IInteractable"/>.
    /// Attempts to add its assigned <see cref="ItemData"/> to the player's <see cref="InventorySystem"/>.
    /// Always deactivates instead of destroying so checkpoint rewinds remain safe.
    /// </summary>
    public class PickupInteractable : MonoBehaviour, IInteractable
    {
        [Header("Pickup Configuration")]
        [Tooltip("Item asset granted to the player when picked up.")]
        [SerializeField] private ItemData itemData;

        [Tooltip("Prefix shown before the item's display name in the interaction prompt.")]
        [SerializeField] private string promptPrefix = "Pick Up";

        [Tooltip("Retained for backwards compatibility; pickups always deactivate instead of destroying.")]
        [SerializeField] private bool destroyOnPickup = false;

        [Tooltip("Enable ONLY for always-world-present pickups. Beat-gated pickups are re-enabled by their owning controllers.")]
        [SerializeField] private bool autoRespawnOnRewind = false;

        [Header("Events")]
        [Tooltip("Invoked immediately after the item is successfully added to the player's inventory.")]
        [SerializeField] private UnityEvent onPickedUp;

        private bool _isPickedUp;
        private bool _subscribedToRewind;

        private void Awake()
        {
            TrySubscribeRewind();
        }

        private void Start()
        {
            TrySubscribeRewind();
        }

        private void OnEnable()
        {
            // Allow deactivated pickups to be collected again whenever re-enabled by a controller or rewind.
            _isPickedUp = false;
        }

        private void OnDestroy()
        {
            UnsubscribeRewind();
        }

        /// <inheritdoc />
        public string InteractionPrompt
        {
            get
            {
                if (itemData == null || string.IsNullOrWhiteSpace(itemData.displayName))
                {
                    return promptPrefix;
                }

                return $"{promptPrefix} {itemData.displayName}";
            }
        }

        /// <summary>
        /// Gets the assigned <see cref="ItemData"/> asset.
        /// </summary>
        public ItemData ItemData => itemData;

        /// <inheritdoc />
        public bool CanInteract(GameObject interactor)
        {
            return !_isPickedUp && itemData != null && gameObject.activeInHierarchy && interactor != null;
        }

        /// <inheritdoc />
        public void Interact(GameObject interactor)
        {
            if (!CanInteract(interactor))
            {
                return;
            }

            InventorySystem inventory = ResolveInventory(interactor);
            if (inventory == null)
            {
                Debug.LogWarning($"[PickupInteractable] No InventorySystem found when picking up '{itemData.itemId}'.", this);
                return;
            }

            if (!inventory.TryAddItem(itemData))
            {
                return;
            }

            _isPickedUp = true;
            onPickedUp?.Invoke();

            // Always deactivate instead of destroying so checkpoint rewinds never lose references.
            gameObject.SetActive(false);
        }

        private void TrySubscribeRewind()
        {
            if (_subscribedToRewind || !autoRespawnOnRewind || CheckpointRewindManager.Instance == null)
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
            if (autoRespawnOnRewind)
            {
                gameObject.SetActive(true);
            }
        }

        private static InventorySystem ResolveInventory(GameObject interactor)
        {
            InventorySystem inventory = interactor.GetComponent<InventorySystem>();
            if (inventory != null)
            {
                return inventory;
            }

            inventory = interactor.GetComponentInParent<InventorySystem>();
            if (inventory != null)
            {
                return inventory;
            }

            return Object.FindFirstObjectByType<InventorySystem>();
        }
    }
}
