using HotelOblivion.Player;
using UnityEngine;
using UnityEngine.Events;

namespace HotelOblivion.Core
{
    /// <summary>
    /// World pickup component implementing <see cref="IInteractable"/>.
    /// Attempts to add its assigned <see cref="ItemData"/> to the player's <see cref="InventorySystem"/>.
    /// </summary>
    public class PickupInteractable : MonoBehaviour, IInteractable
    {
        [Header("Pickup Configuration")]
        [Tooltip("Item asset granted to the player when picked up.")]
        [SerializeField] private ItemData itemData;

        [Tooltip("Prefix shown before the item's display name in the interaction prompt.")]
        [SerializeField] private string promptPrefix = "Pick Up";

        [Tooltip("If true, destroys this GameObject on pickup. If false, deactivates it instead.")]
        [SerializeField] private bool destroyOnPickup = true;

        [Header("Events")]
        [Tooltip("Invoked immediately after the item is successfully added to the player's inventory.")]
        [SerializeField] private UnityEvent onPickedUp;

        private bool _isPickedUp;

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

            if (destroyOnPickup)
            {
                Destroy(gameObject);
            }
            else
            {
                gameObject.SetActive(false);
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
