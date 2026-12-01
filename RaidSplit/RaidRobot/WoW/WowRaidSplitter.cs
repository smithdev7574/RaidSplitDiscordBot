using RaidRobot.Data.Entities;
using System;
using System.Collections.Generic;
using System.Linq;

namespace RaidRobot.WoW
{
    /// <summary>
    /// Turns WoW Forever signups into as many full raids as they can fill. Everyone who doesn't fit a full raid is benched in signup order.
    /// Priority, strongest first: raid size and role minimums, pre-splits, buddies, item needs, role balance.
    /// </summary>
    public class WowRaidSplitter : IWowRaidSplitter
    {
        // Tanks and healers first so every raid gets its minimums before DPS takes the remaining room.
        private static readonly RaidRoles[] PLACEMENT_ORDER = { RaidRoles.Tank, RaidRoles.Healer, RaidRoles.MeleeDps, RaidRoles.RangedDps };

        public WowSplitResult Split(WowSplitRequest request)
        {
            var inSignupOrder = request.Signups.OrderBy(x => x.SignupDT).ThenBy(x => x.UserID).ToList();
            var context = new SplitContext(request);

            // Pre-split tanks or healers locked into one raid can leave too few for the others, so fewer raids may be needed.
            for (var raidCount = countFullRaids(inSignupOrder, request); raidCount > 0; raidCount--)
            {
                var raids = Enumerable.Range(1, raidCount).Select(x => new WowRaid() { RaidNumber = x }).ToList();
                lockPreSplits(raids, inSignupOrder, request);

                var unseated = inSignupOrder.Where(x => !isSeated(raids, x)).ToList();
                var reservedTanks = reserveForMinimum(raids, unseated, RaidRoles.Tank, request.MinTanks);
                var reservedHealers = reserveForMinimum(raids, unseated, RaidRoles.Healer, request.MinHealers);
                if (reservedTanks == null || reservedHealers == null)
                    continue;

                var openSeats = raidCount * request.RaidSize - raids.Sum(x => x.Members.Count) - reservedTanks.Count - reservedHealers.Count;
                var fillers = unseated.Except(reservedTanks).Except(reservedHealers).Take(openSeats).ToList();

                fillMinimums(raids, reservedTanks, RaidRoles.Tank, request.MinTanks, context);
                fillMinimums(raids, reservedHealers, RaidRoles.Healer, request.MinHealers, context);
                fillRemainingSeats(raids, fillers, request.RaidSize, context);

                return new WowSplitResult()
                {
                    Raids = raids,
                    Bench = inSignupOrder.Where(x => !isSeated(raids, x)).ToList(),
                    Message = $"{raidCount} full raid(s) of {request.RaidSize}.",
                };
            }

            return new WowSplitResult()
            {
                Bench = inSignupOrder,
                Message = explainShortfall(inSignupOrder, request),
            };
        }

        private int countFullRaids(List<WowSignup> signups, WowSplitRequest request)
        {
            if (request.RaidSize <= 0 || request.MinTanks + request.MinHealers > request.RaidSize)
                return 0;

            var count = signups.Count / request.RaidSize;
            if (request.MinTanks > 0)
                count = Math.Min(count, signups.Count(x => x.Role == RaidRoles.Tank) / request.MinTanks);
            if (request.MinHealers > 0)
                count = Math.Min(count, signups.Count(x => x.Role == RaidRoles.Healer) / request.MinHealers);

            return count;
        }

        private void lockPreSplits(List<WowRaid> raids, List<WowSignup> signups, WowSplitRequest request)
        {
            var preSplits = request.PreSplits.OrderBy(x => x.Name).Take(raids.Count).ToList();
            for (var index = 0; index < preSplits.Count; index++)
            {
                var raid = raids[index];
                foreach (var characterName in preSplits[index].Characters)
                {
                    var signup = signups.FirstOrDefault(x => string.Equals(x.CharacterName, characterName, StringComparison.OrdinalIgnoreCase));
                    if (signup == null || isSeated(raids, signup) || !stillMeetsMinimums(raid, signup, request))
                        continue;

                    raid.Members.Add(signup);
                }
            }
        }

        // A pre-split can't take seats the raid needs for its minimum tanks and healers.
        private bool stillMeetsMinimums(WowRaid raid, WowSignup signup, WowSplitRequest request)
        {
            var seatsLeft = request.RaidSize - raid.Members.Count - 1;
            var tanks = raid.CountOf(RaidRoles.Tank) + (signup.Role == RaidRoles.Tank ? 1 : 0);
            var healers = raid.CountOf(RaidRoles.Healer) + (signup.Role == RaidRoles.Healer ? 1 : 0);
            var stillNeeded = Math.Max(0, request.MinTanks - tanks) + Math.Max(0, request.MinHealers - healers);
            return seatsLeft >= stillNeeded;
        }

        // Returns the earliest unseated signups in the role that cover every raid's shortfall, or null if there aren't enough.
        private List<WowSignup> reserveForMinimum(List<WowRaid> raids, List<WowSignup> unseated, RaidRoles role, int minimum)
        {
            var needed = raids.Sum(x => Math.Max(0, minimum - x.CountOf(role)));
            var available = unseated.Where(x => x.Role == role).Take(needed).ToList();
            return available.Count == needed ? available : null;
        }

        private void fillMinimums(List<WowRaid> raids, List<WowSignup> reserved, RaidRoles role, int minimum, SplitContext context)
        {
            foreach (var signup in reserved)
            {
                var belowMinimum = raids.Where(x => x.CountOf(role) < minimum).ToList();
                pickRaid(belowMinimum, signup, context).Members.Add(signup);
            }
        }

        private void fillRemainingSeats(List<WowRaid> raids, List<WowSignup> fillers, int raidSize, SplitContext context)
        {
            foreach (var role in PLACEMENT_ORDER)
            {
                foreach (var signup in fillers.Where(x => x.Role == role))
                {
                    var withRoom = raids.Where(x => x.Members.Count < raidSize).ToList();
                    pickRaid(withRoom, signup, context).Members.Add(signup);
                }
            }
        }

        private WowRaid pickRaid(List<WowRaid> candidates, WowSignup signup, SplitContext context)
        {
            var buddyGroup = context.BuddyGroupOf(signup);
            if (buddyGroup != null)
            {
                var mostBuddies = candidates.Max(raid => raid.Members.Count(x => context.BuddyGroupOf(x) == buddyGroup));
                if (mostBuddies > 0)
                    candidates = candidates.Where(raid => raid.Members.Count(x => context.BuddyGroupOf(x) == buddyGroup) == mostBuddies).ToList();
            }

            var withoutItemConflict = candidates.Where(raid => !raid.Members.Any(x => context.ShareItemNeed(x, signup))).ToList();
            if (withoutItemConflict.Any())
                candidates = withoutItemConflict;

            return candidates
                .OrderBy(x => x.CountOf(signup.Role))
                .ThenBy(x => x.Members.Count)
                .ThenBy(x => x.RaidNumber)
                .First();
        }

        private bool isSeated(List<WowRaid> raids, WowSignup signup)
        {
            return raids.Any(x => x.Members.Contains(signup));
        }

        private string explainShortfall(List<WowSignup> signups, WowSplitRequest request)
        {
            if (request.MinTanks + request.MinHealers > request.RaidSize)
                return $"{request.MinTanks} tanks and {request.MinHealers} healers won't fit in a raid of {request.RaidSize}.";

            var missing = new List<string>();
            var tanks = signups.Count(x => x.Role == RaidRoles.Tank);
            var healers = signups.Count(x => x.Role == RaidRoles.Healer);

            if (signups.Count < request.RaidSize)
                missing.Add($"{request.RaidSize - signups.Count} more people");
            if (tanks < request.MinTanks)
                missing.Add($"{request.MinTanks - tanks} more tank(s)");
            if (healers < request.MinHealers)
                missing.Add($"{request.MinHealers - healers} more healer(s)");

            return $"Not enough for a full raid. Need {string.Join(", ", missing)}.";
        }

        /// <summary>
        /// Case-insensitive lookups for buddy groups and item needs, built once per split.
        /// </summary>
        private class SplitContext
        {
            private readonly Dictionary<string, string> buddyGroups;
            private readonly Dictionary<string, HashSet<string>> itemNeeds;

            public SplitContext(WowSplitRequest request)
            {
                buddyGroups = new Dictionary<string, string>(request.BuddyGroups.Where(x => !string.IsNullOrWhiteSpace(x.Value)), StringComparer.OrdinalIgnoreCase);
                itemNeeds = request.ItemNeeds
                    .GroupBy(x => x.CharacterName, StringComparer.OrdinalIgnoreCase)
                    .ToDictionary(x => x.Key, x => x.Select(y => y.Item).ToHashSet(StringComparer.OrdinalIgnoreCase), StringComparer.OrdinalIgnoreCase);
            }

            public string BuddyGroupOf(WowSignup signup)
            {
                return buddyGroups.GetValueOrDefault(signup.CharacterName);
            }

            public bool ShareItemNeed(WowSignup first, WowSignup second)
            {
                return itemNeeds.TryGetValue(first.CharacterName, out var firstItems)
                    && itemNeeds.TryGetValue(second.CharacterName, out var secondItems)
                    && firstItems.Overlaps(secondItems);
            }
        }
    }
}
