using System;

namespace RaidRobot.Data.Entities
{
    /// <summary>
    /// One person's signup for a WoW Forever raid event: the character they're bringing, the role and spec they'll play, and when they first signed up.
    /// </summary>
    public class WowSignup
    {
        public ulong UserID { get; set; }
        public string CharacterName { get; set; }
        public string ClassName { get; set; }
        public RaidRoles Role { get; set; }
        public string Spec { get; set; }
        public DateTime SignupDT { get; set; }
    }
}
