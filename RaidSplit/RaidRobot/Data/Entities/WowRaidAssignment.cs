using System.Collections.Generic;

namespace RaidRobot.Data.Entities
{
    /// <summary>
    /// One WoW Forever raid as stored on its event: who is in it (by Discord user, so their signup stays the one source of character and role) and where its announcement and its admin post with buttons are posted.
    /// </summary>
    public class WowRaidAssignment
    {
        public int RaidNumber { get; set; }
        public List<ulong> UserIDs { get; set; } = new List<ulong>();
        public MessageDetail Message { get; set; }
        public MessageDetail AdminMessage { get; set; }
    }
}
