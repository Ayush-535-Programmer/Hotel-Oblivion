using System;
using System.IO;
using UnityEngine;

namespace HotelOblivion.Story
{
    /// <summary>
    /// Persistent cross-run meta progression tracking unlocked endings, discovered death fates,
    /// and ending hint unlocks saved via <see cref="JsonUtility"/>.
    /// </summary>
    public class MetaProgressSave : MonoBehaviour
    {
        private const string SaveFileName = "hotel_oblivion_meta.json";
        private const int EndingCount = 6;
        private const int FateCount = 8;

        /// <summary>
        /// Active persistent singleton instance of <see cref="MetaProgressSave"/>.
        /// </summary>
        public static MetaProgressSave Instance { get; private set; }

        /// <summary>
        /// Fired when an ending is unlocked for the very first time.
        /// </summary>
        public event Action<EndingId> OnEndingUnlocked;

        /// <summary>
        /// Fired when a death fate is discovered for the very first time.
        /// </summary>
        public event Action<DeathFateId> OnFateDiscovered;

        [Serializable]
        private class MetaProgressData
        {
            public bool[] unlockedEndings = new bool[EndingCount];
            public bool[] discoveredFates = new bool[FateCount];
            public bool[] unlockedEndingHints = new bool[EndingCount];
        }

        private MetaProgressData _data = new MetaProgressData();
        private string _saveFilePath;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            if (transform.parent == null)
            {
                DontDestroyOnLoad(gameObject);
            }
            else
            {
                Debug.LogWarning("[MetaProgressSave] Attach MetaProgressSave to a root GameObject so DontDestroyOnLoad persists across scenes.", this);
            }

            _saveFilePath = Path.Combine(Application.persistentDataPath, SaveFileName);
            LoadFromDisk();
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        /// <summary>
        /// Marks an ending as unlocked. Returns true only if it was newly unlocked; saves immediately.
        /// </summary>
        public bool UnlockEnding(EndingId id)
        {
            int index = (int)id;
            if (!IsValidIndex(index, EndingCount))
            {
                return false;
            }

            EnsureArrayLengths();
            if (_data.unlockedEndings[index])
            {
                return false;
            }

            _data.unlockedEndings[index] = true;
            SaveToDisk();
            OnEndingUnlocked?.Invoke(id);
            return true;
        }

        /// <summary>
        /// Marks a death fate as discovered. Returns true only if it was newly discovered; saves immediately.
        /// </summary>
        public bool DiscoverFate(DeathFateId id)
        {
            int index = (int)id;
            if (!IsValidIndex(index, FateCount))
            {
                return false;
            }

            EnsureArrayLengths();
            if (_data.discoveredFates[index])
            {
                return false;
            }

            _data.discoveredFates[index] = true;
            SaveToDisk();
            OnFateDiscovered?.Invoke(id);
            return true;
        }

        /// <summary>
        /// Unlocks the hint associated with a specific ending and saves immediately.
        /// </summary>
        public void UnlockEndingHint(EndingId id)
        {
            int index = (int)id;
            if (!IsValidIndex(index, EndingCount))
            {
                return;
            }

            EnsureArrayLengths();
            if (!_data.unlockedEndingHints[index])
            {
                _data.unlockedEndingHints[index] = true;
                SaveToDisk();
            }
        }

        /// <summary>
        /// Returns true if the given ending has been unlocked.
        /// </summary>
        public bool IsEndingUnlocked(EndingId id)
        {
            int index = (int)id;
            return IsValidIndex(index, EndingCount) && _data.unlockedEndings[index];
        }

        /// <summary>
        /// Returns true if the given death fate has been discovered.
        /// </summary>
        public bool IsFateDiscovered(DeathFateId id)
        {
            int index = (int)id;
            return IsValidIndex(index, FateCount) && _data.discoveredFates[index];
        }

        /// <summary>
        /// Returns true if the hint for the given ending has been unlocked.
        /// </summary>
        public bool IsEndingHintUnlocked(EndingId id)
        {
            int index = (int)id;
            return IsValidIndex(index, EndingCount) && _data.unlockedEndingHints[index];
        }

        /// <summary>
        /// Counts how many of the 6 endings have been unlocked.
        /// </summary>
        public int GetUnlockedEndingCount()
        {
            return CountTrue(_data.unlockedEndings);
        }

        /// <summary>
        /// Counts how many of the 8 death fates have been discovered.
        /// </summary>
        public int GetDiscoveredFateCount()
        {
            return CountTrue(_data.discoveredFates);
        }

        /// <summary>
        /// Clears all meta progression flags and overwrites the save file (for QA testing).
        /// </summary>
        public void ResetAllMetaProgress()
        {
            _data = new MetaProgressData();
            SaveToDisk();
        }

        private void LoadFromDisk()
        {
            if (string.IsNullOrEmpty(_saveFilePath) || !File.Exists(_saveFilePath))
            {
                _data = new MetaProgressData();
                return;
            }

            try
            {
                string json = File.ReadAllText(_saveFilePath);
                _data = string.IsNullOrWhiteSpace(json)
                    ? new MetaProgressData()
                    : JsonUtility.FromJson<MetaProgressData>(json) ?? new MetaProgressData();
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[MetaProgressSave] Failed to load meta save JSON: {ex.Message}", this);
                _data = new MetaProgressData();
            }

            EnsureArrayLengths();
        }

        private void SaveToDisk()
        {
            if (string.IsNullOrEmpty(_saveFilePath))
            {
                return;
            }

            EnsureArrayLengths();

            try
            {
                string json = JsonUtility.ToJson(_data, prettyPrint: true);
                File.WriteAllText(_saveFilePath, json);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[MetaProgressSave] Failed to save meta save JSON: {ex.Message}", this);
            }
        }

        private void EnsureArrayLengths()
        {
            if (_data == null)
            {
                _data = new MetaProgressData();
            }

            _data.unlockedEndings = ResizeIfNeeded(_data.unlockedEndings, EndingCount);
            _data.discoveredFates = ResizeIfNeeded(_data.discoveredFates, FateCount);
            _data.unlockedEndingHints = ResizeIfNeeded(_data.unlockedEndingHints, EndingCount);
        }

        private static bool[] ResizeIfNeeded(bool[] source, int expectedLength)
        {
            if (source != null && source.Length == expectedLength)
            {
                return source;
            }

            bool[] resized = new bool[expectedLength];
            if (source != null)
            {
                int copyCount = Mathf.Min(source.Length, expectedLength);
                Array.Copy(source, resized, copyCount);
            }

            return resized;
        }

        private static bool IsValidIndex(int index, int length)
        {
            return index >= 0 && index < length;
        }

        private static int CountTrue(bool[] flags)
        {
            if (flags == null)
            {
                return 0;
            }

            int count = 0;
            for (int i = 0; i < flags.Length; i++)
            {
                if (flags[i])
                {
                    count++;
                }
            }

            return count;
        }
    }
}
