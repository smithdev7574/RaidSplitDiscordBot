using RaidRobot.Data.Entities;
using System;
using System.Collections.Generic;
using System.Linq;

namespace RaidRobot.WoW
{
    /// <summary>
    /// The outcome of splitting a WoW Forever event: the full and partial raids, anyone benched because the minimums can't fit a raid, and a note saying what each partial raid is short.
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

        // Holy Paladin and Holy Priest are different specs, so the class has to match too.
        // A spec that can fill two roles, like a melee or ranged Survival Hunter, only counts in the same role.
        public int CountOfSameSpec(WowSignup signup)
        {
            if (string.IsNullOrEmpty(signup.Spec))
                return 0;

            return Members.Count(x => x.Role == signup.Role
                && string.Equals(x.Spec, signup.Spec, StringComparison.OrdinalIgnoreCase)
                && string.Equals(x.ClassName, signup.ClassName, StringComparison.OrdinalIgnoreCase));
        }
    }
}
