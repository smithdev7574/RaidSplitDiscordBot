using RaidRobot.Data.Entities;
using System.Collections.Generic;

namespace RaidRobot.WoW
{
    /// <summary>
    /// Everything the WoW splitter needs to build raids for one event.
    /// </summary>
    public class WowSplitRequest
    {
        public List<WowSignup> Signups { get; set; } = new List<WowSignup>();
        public int RaidSize { get; set; }
        public int MinTanks { get; set; }
        public int MinHealers { get; set; }

        // Character name to buddy group, for characters who have one.
        public Dictionary<string, string> BuddyGroups { get; set; } = new Dictionary<string, string>();
        public List<ItemNeed> ItemNeeds { get; set; } = new List<ItemNeed>();
        public List<PreSplit> PreSplits { get; set; } = new List<PreSplit>();
    }
}
