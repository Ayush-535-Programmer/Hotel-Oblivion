using UnityEngine;

namespace HotelOblivion.Core
{
    /// <summary>
    /// ScriptableObject definition for collectable items and hotel keys in Hotel Oblivion: 3 AM.
    /// </summary>
    [CreateAssetMenu(fileName = "NewItemData", menuName = "Hotel Oblivion/Item Data")]
    public class ItemData : ScriptableObject
    {
        [Header("Identity")]
        [Tooltip("Unique stable identifier used for inventory checks and checkpoint serialization.")]
        public string itemId;

        [Tooltip("Human-readable name displayed in interaction prompts and UI.")]
        public string displayName;

        [Header("Presentation")]
        [Tooltip("Optional icon sprite for diegetic or minimal HUD slots.")]
        public Sprite icon;

        [Tooltip("Optional prefab representing this item in the 3D world.")]
        public GameObject worldPrefab;

        [Header("Behavior")]
        [Tooltip("If true, the item is removed from inventory when used (e.g., single-use hotel keys).")]
        public bool consumeOnUse = true;

        [Tooltip("Marks this item as a hotel key for filtering or lock logic.")]
        public bool isKey;
    }
}
