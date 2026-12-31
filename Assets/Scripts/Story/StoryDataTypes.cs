using System;
using System.Collections.Generic;
using UnityEngine;

namespace HotelOblivion.Story
{
    /// <summary>
    /// Symbols struck on the Vault Bell during the best-ending ritual sequence.
    /// </summary>
    public enum RitualSymbol
    {
        Agni,
        Chandra,
        Trishul
    }

    /// <summary>
    /// Randomized basement alcove holding the real Rek when followed in Room 108.
    /// </summary>
    public enum AlcoveSide
    {
        Left,
        Right
    }

    /// <summary>
    /// All 6 locked endings for Hotel Oblivion: 3 AM (5 escape endings + 1 time-up ending).
    /// </summary>
    public enum EndingId
    {
        DawnBreaksOverOblivion,
        OutBeforeThree,
        NightManagersDebt,
        EmptyBackseat,
        PassengerWhoShouldntBeThere,
        PermanentCheckIn
    }

    /// <summary>
    /// All 8 rewindable collectible death fates across the hotel.
    /// </summary>
    public enum DeathFateId
    {
        UninvitedGuest,
        SweetOblivion,
        DeepSleep,
        FalseLantern,
        TooSlowForWard,
        WrongVoiceInDark,
        BrokenChant,
        RudeGuest
    }

    /// <summary>
    /// Major story beat checkpoints supporting rewind and Main Menu Continue.
    /// </summary>
    public enum BeatCheckpointId
    {
        LobbyCheckIn,
        Corridor102,
        Room103Crisis,
        BlackoutSplit,
        OfficeWarTable,
        Room106Dash,
        BasementLanding,
        VaultClimax
    }

    /// <summary>
    /// Serializable snapshot of all narrative flags, objective text, and per-run randomizers.
    /// </summary>
    [Serializable]
    public class StoryStateSnapshot
    {
        [Header("Locked Story Flags")]
        public bool clerkTrust = true;
        public bool knowsMantra;
        public bool rekTainted;
        public bool followedRek;
        public bool hasWard;
        public bool clerkSummoned;
        public bool rekRescued;
        public bool rescuedWithMimic;
        public bool frontDoorsUnlocked;
        public bool cellarSealedByBypass;
        public bool bellShatteredByWard;
        public bool vaultSealed;

        [Header("Narrative Progress")]
        public int clerkProvokeCount;
        public string currentObjectiveText = "Check in at the Reception Desk";
        public bool isAct3WarTableRead;

        [Header("Per-Run Anti-Metagaming Randomizers")]
        public RitualSymbol[] ritualOrder = { RitualSymbol.Agni, RitualSymbol.Chandra, RitualSymbol.Trishul };
        public AlcoveSide rekAlcoveSide;
        public string rekCodeWord = string.Empty;

        /// <summary>
        /// Creates a deep copy of this snapshot so checkpoints are isolated from later state mutations.
        /// </summary>
        public StoryStateSnapshot Clone()
        {
            RitualSymbol[] orderCopy = ritualOrder != null
                ? (RitualSymbol[])ritualOrder.Clone()
                : new[] { RitualSymbol.Agni, RitualSymbol.Chandra, RitualSymbol.Trishul };

            return new StoryStateSnapshot
            {
                clerkTrust = clerkTrust,
                knowsMantra = knowsMantra,
                rekTainted = rekTainted,
                followedRek = followedRek,
                hasWard = hasWard,
                clerkSummoned = clerkSummoned,
                rekRescued = rekRescued,
                rescuedWithMimic = rescuedWithMimic,
                frontDoorsUnlocked = frontDoorsUnlocked,
                cellarSealedByBypass = cellarSealedByBypass,
                bellShatteredByWard = bellShatteredByWard,
                vaultSealed = vaultSealed,
                clerkProvokeCount = clerkProvokeCount,
                currentObjectiveText = currentObjectiveText,
                isAct3WarTableRead = isAct3WarTableRead,
                ritualOrder = orderCopy,
                rekAlcoveSide = rekAlcoveSide,
                rekCodeWord = rekCodeWord
            };
        }
    }

    /// <summary>
    /// Serializable checkpoint payload saved in memory and to persistent JSON for rewind/Continue.
    /// </summary>
    [Serializable]
    public class CheckpointData
    {
        public BeatCheckpointId checkpointId;
        public StoryStateSnapshot storyState;
        public float clockElapsedMinutes;
        public Vector3 playerPosition;
        public float playerYaw;
        public List<string> inventoryItemIds = new List<string>();
    }
}
