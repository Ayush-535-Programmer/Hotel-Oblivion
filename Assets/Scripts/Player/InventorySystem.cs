using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using HotelOblivion.Core;
using UnityEngine;

namespace HotelOblivion.Player
{
    /// <summary>
    /// Strictly 4-slot player inventory supporting duplicate prevention, conditional key consumption,
    /// change notifications, and ID-based serialization for checkpoint save/restore.
    /// </summary>
    public class InventorySystem : MonoBehaviour
    {
        /// <summary>
        /// Maximum number of items the player can carry simultaneously.
        /// </summary>
        public const int MaxSlots = 4;

        /// <summary>
        /// Fired whenever items are added, removed, consumed, or restored.
        /// </summary>
        public event Action<IReadOnlyList<ItemData>> OnInventoryChanged;

        /// <summary>
        /// Fired when <see cref="TryAddItem"/> fails because all 4 slots are occupied.
        /// </summary>
        public event Action OnInventoryFull;

        private readonly List<ItemData> _items = new List<ItemData>(MaxSlots);
        private ReadOnlyCollection<ItemData> _readOnlyItems;

        private void Awake()
        {
            EnsureReadOnlyWrapper();
        }

        /// <summary>
        /// Attempts to add an item to the inventory. Rejects nulls and duplicate <see cref="ItemData.itemId"/> values.
        /// Fires <see cref="OnInventoryFull"/> if all 4 slots are already occupied.
        /// </summary>
        public bool TryAddItem(ItemData item)
        {
            if (item == null || string.IsNullOrEmpty(item.itemId))
            {
                return false;
            }

            if (HasItem(item.itemId))
            {
                return false;
            }

            if (_items.Count >= MaxSlots)
            {
                OnInventoryFull?.Invoke();
                return false;
            }

            _items.Add(item);
            NotifyChanged();
            return true;
        }

        /// <summary>
        /// Returns true if an item with the specified ID is currently in the inventory.
        /// </summary>
        public bool HasItem(string itemId)
        {
            return FindIndexById(itemId) >= 0;
        }

        /// <summary>
        /// Checks ownership of the item. Removes it ONLY if <see cref="ItemData.consumeOnUse"/> is true;
        /// still returns true whenever the player owns the item.
        /// </summary>
        public bool TryConsumeItem(string itemId)
        {
            int index = FindIndexById(itemId);
            if (index < 0)
            {
                return false;
            }

            if (_items[index].consumeOnUse)
            {
                _items.RemoveAt(index);
                NotifyChanged();
            }

            return true;
        }

        /// <summary>
        /// Unconditionally removes the item with the specified ID if present.
        /// </summary>
        public bool RemoveItem(string itemId)
        {
            int index = FindIndexById(itemId);
            if (index < 0)
            {
                return false;
            }

            _items.RemoveAt(index);
            NotifyChanged();
            return true;
        }

        /// <summary>
        /// Returns a read-only view of the currently held items.
        /// </summary>
        public IReadOnlyList<ItemData> GetItems()
        {
            EnsureReadOnlyWrapper();
            return _readOnlyItems;
        }

        /// <summary>
        /// Exports the list of held item IDs for checkpoint JSON serialization.
        /// </summary>
        public List<string> ExportItemIds()
        {
            List<string> ids = new List<string>(_items.Count);
            for (int i = 0; i < _items.Count; i++)
            {
                if (_items[i] != null && !string.IsNullOrEmpty(_items[i].itemId))
                {
                    ids.Add(_items[i].itemId);
                }
            }

            return ids;
        }

        /// <summary>
        /// Clears all slots and restores exact <see cref="ItemData"/> references matching the provided IDs.
        /// </summary>
        public void RestoreItemsFromIds(List<string> itemIds, List<ItemData> itemDatabase)
        {
            _items.Clear();

            if (itemIds != null && itemDatabase != null)
            {
                for (int i = 0; i < itemIds.Count && _items.Count < MaxSlots; i++)
                {
                    string id = itemIds[i];
                    if (string.IsNullOrEmpty(id) || HasItem(id))
                    {
                        continue;
                    }

                    ItemData match = FindInDatabase(id, itemDatabase);
                    if (match != null)
                    {
                        _items.Add(match);
                    }
                }
            }

            NotifyChanged();
        }

        private int FindIndexById(string itemId)
        {
            if (string.IsNullOrEmpty(itemId))
            {
                return -1;
            }

            for (int i = 0; i < _items.Count; i++)
            {
                if (_items[i] != null && string.Equals(_items[i].itemId, itemId, StringComparison.Ordinal))
                {
                    return i;
                }
            }

            return -1;
        }

        private static ItemData FindInDatabase(string itemId, List<ItemData> itemDatabase)
        {
            for (int i = 0; i < itemDatabase.Count; i++)
            {
                ItemData candidate = itemDatabase[i];
                if (candidate != null && string.Equals(candidate.itemId, itemId, StringComparison.Ordinal))
                {
                    return candidate;
                }
            }

            return null;
        }

        private void EnsureReadOnlyWrapper()
        {
            if (_readOnlyItems == null)
            {
                _readOnlyItems = _items.AsReadOnly();
            }
        }

        private void NotifyChanged()
        {
            EnsureReadOnlyWrapper();
            OnInventoryChanged?.Invoke(_readOnlyItems);
        }
    }
}
