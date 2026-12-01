using System.Collections.Generic;

namespace RaidRobot.Data.Entities
{
    /// <summary>
    /// A WoW Forever class and the raid roles a character of that class can sign up as.
    /// </summary>
    public class WowClass
    {
        public string Name { get; set; }
        public string EmojiCode { get; set; }
        public List<RaidRoles> Roles { get; set; } = new List<RaidRoles>();
    }
}
