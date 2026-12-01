using RaidRobot.Data.Entities;
using System.Collections.Generic;
using System.Linq;

namespace RaidRobot.WoW
{
    /// <summary>
    /// The outcome of splitting a WoW Forever event: the full raids, who is benched, and a note explaining any shortfall.
    /// </summary>
    public class WowSplitResult
    {
        public List<WowRaid> Raids { get; set; } = new List<WowRaid>();
        public List<WowSignup> Bench { get; set; } = new List<WowSignup>();
        public string Message { get; set; }
    }

    /// <summary>
    /// One full raid built by the splitter.
    /// </summary>
    public class WowRaid
    {
        public int RaidNumber { get; set; }
        public List<WowSignup> Members { get; set; } = new List<WowSignup>();

        public int CountOf(RaidRoles role)
        {
            return Members.Count(x => x.Role == role);
        }
    }
}
