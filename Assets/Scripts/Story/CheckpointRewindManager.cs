using System;
using System.Collections.Generic;
using System.IO;
using HotelOblivion.Core;
using HotelOblivion.Player;
using UnityEngine;

namespace HotelOblivion.Story
{
    /// <summary>
    /// Captures, persists, and restores full run checkpoints (story state, clock time,
    /// player transform, and inventory) with persistent JSON backup for Continue support.
    /// </summary>
    public class CheckpointRewindManager : MonoBehaviour
    {
        private const string CheckpointFileName = "hotel_oblivion_checkpoint.json";

        /// <summary>
        /// Active singleton instance of <see cref="CheckpointRewindManager"/>.
        /// </summary>
        public static CheckpointRewindManager Instance { get; private set; }

        [Header("Scene References")]
        [SerializeField] private PlayerMotor playerMotor;
        [SerializeField] private InventorySystem inventorySystem;
        [SerializeField] private DiegeticGearController diegeticGear;

        [Header("Item Lookup Database")]
        [Tooltip("Master list of all ItemData assets in the game used when restoring inventory from saved IDs.")]
        [SerializeField] private List<ItemData> masterItemDatabase = new List<ItemData>();

        [Header("Rewind Allowance")]
        [SerializeField, Min(0)] private int freeRewindsPerRun = 1;

        /// <summary>
        /// Remaining free rewinds available during the current run.
        /// </summary>
        public int FreeRewindsRemaining { get; private set; }

        /// <summary>
        /// Fired after a checkpoint has been fully restored.
        /// </summary>
        public event Action<BeatCheckpointId> OnCheckpointRestored;

        private CheckpointData _lastCheckpoint;
        private string _checkpointFilePath;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            _checkpointFilePath = Path.Combine(Application.persistentDataPath, CheckpointFileName);
            FreeRewindsRemaining = freeRewindsPerRun;

            ResolveSceneReferences();
            TryLoadCheckpointFromDisk();
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        /// <summary>
        /// Resets free rewind count back to <see cref="freeRewindsPerRun"/> at the start of a new run.
        /// </summary>
        public void ResetRunRewinds()
        {
            FreeRewindsRemaining = freeRewindsPerRun;
        }

        /// <summary>
        /// Captures the current story state, clock elapsed minutes, player transform, and inventory IDs,
        /// storing them in memory and writing a backup JSON file.
        /// </summary>
        public void SaveCheckpoint(BeatCheckpointId id)
        {
            ResolveSceneReferences();

            HotelStateManager stateManager = HotelStateManager.Instance ?? FindFirstObjectByType<HotelStateManager>();
            GlobalClockManager clockManager = GlobalClockManager.Instance ?? FindFirstObjectByType<GlobalClockManager>();

            if (stateManager == null || clockManager == null || playerMotor == null || inventorySystem == null)
            {
                Debug.LogWarning("[CheckpointRewindManager] Cannot save checkpoint because one or more required references are missing.", this);
                return;
            }

            _lastCheckpoint = new CheckpointData
            {
                checkpointId = id,
                storyState = stateManager.ExportSnapshot(),
                clockElapsedMinutes = clockManager.GetElapsedMinutes(),
                playerPosition = playerMotor.transform.position,
                playerYaw = playerMotor.transform.eulerAngles.y,
                inventoryItemIds = inventorySystem.ExportItemIds()
            };

            WriteCheckpointToDisk(_lastCheckpoint);
        }

        /// <summary>
        /// Returns true if a checkpoint exists in memory or on disk.
        /// </summary>
        public bool HasSavedCheckpoint()
        {
            if (_lastCheckpoint != null)
            {
                return true;
            }

            return !string.IsNullOrEmpty(_checkpointFilePath) && File.Exists(_checkpointFilePath);
        }

        /// <summary>
        /// Returns true when at least one free rewind remains for the current run.
        /// </summary>
        public bool CanRewindForFree()
        {
            return FreeRewindsRemaining > 0;
        }

        /// <summary>
        /// Restores story state, clock, inventory, and player transform from the last saved checkpoint.
        /// </summary>
        /// <param name="consumeFreeRewind">If true, decrements <see cref="FreeRewindsRemaining"/>.</param>
        public void RewindToLastCheckpoint(bool consumeFreeRewind)
        {
            if (_lastCheckpoint == null)
            {
                TryLoadCheckpointFromDisk();
            }

            if (_lastCheckpoint == null)
            {
                Debug.LogWarning("[CheckpointRewindManager] No saved checkpoint available to rewind.", this);
                return;
            }

            ResolveSceneReferences();

            HotelStateManager stateManager = HotelStateManager.Instance ?? FindFirstObjectByType<HotelStateManager>();
            GlobalClockManager clockManager = GlobalClockManager.Instance ?? FindFirstObjectByType<GlobalClockManager>();

            if (stateManager != null)
            {
                stateManager.ApplySnapshot(_lastCheckpoint.storyState);
            }

            if (clockManager != null)
            {
                clockManager.RestoreElapsedMinutes(_lastCheckpoint.clockElapsedMinutes);
            }

            if (inventorySystem != null)
            {
                inventorySystem.RestoreItemsFromIds(_lastCheckpoint.inventoryItemIds, masterItemDatabase);
            }

            if (playerMotor != null)
            {
                playerMotor.TeleportTo(_lastCheckpoint.playerPosition, _lastCheckpoint.playerYaw);
            }

            if (diegeticGear != null)
            {
                diegeticGear.ForceLowerGear();
            }

            if (consumeFreeRewind && FreeRewindsRemaining > 0)
            {
                FreeRewindsRemaining--;
            }

            OnCheckpointRestored?.Invoke(_lastCheckpoint.checkpointId);
        }

        /// <summary>
        /// Clears the in-memory checkpoint and deletes the backup JSON file (called when an Ending finishes).
        /// </summary>
        public void ClearSavedCheckpointFile()
        {
            _lastCheckpoint = null;

            if (string.IsNullOrEmpty(_checkpointFilePath) || !File.Exists(_checkpointFilePath))
            {
                return;
            }

            try
            {
                File.Delete(_checkpointFilePath);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[CheckpointRewindManager] Failed to delete checkpoint file: {ex.Message}", this);
            }
        }

        private void ResolveSceneReferences()
        {
            if (playerMotor == null)
            {
                playerMotor = FindFirstObjectByType<PlayerMotor>();
            }

            if (inventorySystem == null)
            {
                inventorySystem = FindFirstObjectByType<InventorySystem>();
            }

            if (diegeticGear == null)
            {
                diegeticGear = FindFirstObjectByType<DiegeticGearController>();
            }
        }

        private void WriteCheckpointToDisk(CheckpointData data)
        {
            if (string.IsNullOrEmpty(_checkpointFilePath) || data == null)
            {
                return;
            }

            try
            {
                string json = JsonUtility.ToJson(data, prettyPrint: true);
                File.WriteAllText(_checkpointFilePath, json);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[CheckpointRewindManager] Failed to save checkpoint JSON: {ex.Message}", this);
            }
        }

        private void TryLoadCheckpointFromDisk()
        {
            if (string.IsNullOrEmpty(_checkpointFilePath) || !File.Exists(_checkpointFilePath))
            {
                return;
            }

            try
            {
                string json = File.ReadAllText(_checkpointFilePath);
                if (!string.IsNullOrWhiteSpace(json))
                {
                    _lastCheckpoint = JsonUtility.FromJson<CheckpointData>(json);
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[CheckpointRewindManager] Failed to load checkpoint JSON: {ex.Message}", this);
                _lastCheckpoint = null;
            }
        }
    }
}
