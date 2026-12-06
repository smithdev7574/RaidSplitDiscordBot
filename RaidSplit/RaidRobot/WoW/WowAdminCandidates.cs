using RaidRobot.Data.Entities;
using System.Collections.Generic;
using System.Linq;

namespace RaidRobot.WoW
{
    /// <summary>
    /// Works out who an admin can pick at each step of moving, benching or swapping from a raid or bench post.
    /// Raid number 0 is the bench. For the swap partner, the raid number is the raid the admin picked for them.
    /// </summary>
    public static class WowAdminCandidates
    {
        public static List<WowAdminCandidate> For(RaidEvent raidEvent, string step, int raidNumber)
        {
            var everyone = placements(raidEvent);
            var inThisList = everyone.Where(x => x.RaidNumber == raidNumber);
            var elsewhere = everyone.Where(x => x.RaidNumber != raidNumber);

            var candidates = step switch
            {
                WowAdminComponentID.ACTION_MOVE_HERE => elsewhere,
                WowAdminComponentID.ACTION_SWAP_WITH => inThisList,
                WowAdminComponentID.ACTION_SEND_TO_BENCH => inThisList,
                WowAdminComponentID.ACTION_SWAP => inThisList,
                _ => Enumerable.Empty<WowAdminCandidate>(),
            };

            return candidates.OrderBy(x => x.RaidNumber).ThenBy(x => x.Signup.CharacterName).ToList();
        }

        // The raids, then the bench, that someone in fromRaidNumber could swap into, with how many people each has.
        public static List<(int RaidNumber, int Count)> SwapRaids(RaidEvent raidEvent, int fromRaidNumber)
        {
            return placements(raidEvent)
                .Where(x => x.RaidNumber != fromRaidNumber)
                .GroupBy(x => x.RaidNumber)
                .OrderBy(x => x.Key == WowRaidEditor.BENCH ? int.MaxValue : x.Key)
                .Select(x => (x.Key, x.Count()))
                .ToList();
        }

        private static List<WowAdminCandidate> placements(RaidEvent raidEvent)
        {
            var bench = raidEvent.WowBench.Select(userID => (userID, raidNumber: WowRaidEditor.BENCH));
            var raids = raidEvent.WowRaids.SelectMany(raid => raid.UserIDs.Select(userID => (userID, raidNumber: raid.RaidNumber)));

            return bench.Concat(raids)
                .Where(x => raidEvent.WowSignups.ContainsKey(x.userID))
                .Select(x => new WowAdminCandidate() { Signup = raidEvent.WowSignups[x.userID], RaidNumber = x.raidNumber })
                .ToList();
        }
    }

    /// <summary>
    /// A signed-up character and the raid they're in, or 0 for the bench.
    /// </summary>
    public class WowAdminCandidate
    {
        public WowSignup Signup { get; set; }
        public int RaidNumber { get; set; }
    }
}
