using System.Collections.Generic;

namespace RaidRobot.Data.Entities
{
    /// <summary>
    /// A WoW Forever class and its specs. A character signs up by picking one of its class's specs.
    /// </summary>
    public class WowClass
    {
        public string Name { get; set; }
        public string EmojiCode { get; set; }
        public List<WowSpec> Specs { get; set; } = new List<WowSpec>();
    }
}
