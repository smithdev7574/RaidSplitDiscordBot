using RaidRobot.Data.Entities;
using System;
using System.Collections.Generic;
using System.Linq;

namespace RaidRobot.WoW
{
    /// <summary>
    /// Turns WoW Forever signups into as many full raids as they can fill. Everyone left over goes into partial raids,
    /// in signup order and with tanks and healers held first, so the guild can see what each one needs to PUG.
    /// Priority, strongest first: raid size and role minimums, pre-splits, buddies, item needs, role balance, spreading out matching specs.
    /// </summary>
    public class WowRaidSplitter : IWowRaidSplitter
    {
        // Tanks and healers first so every raid gets its minimums before DPS takes the remaining room.
        private static readonly RaidRoles[] PLACEMENT_ORDER = { RaidRoles.Tank, RaidRoles.Healer, RaidRoles.MeleeDps, RaidRoles.RangedDps };

        public WowSplitResult Split(WowSplitRequest request)
        {
            var inSignupOrder = request.Signups.OrderBy(x => x.SignupDT).ThenBy(x => x.UserID).ToList();
            var context = new SplitContext(request);

            if (!inSignupOrder.Any())
                return new WowSplitResult() { Message = "No one has signed up yet." };
            if (request.RaidSize <= 0 || request.MinTanks + request.MinHealers > request.RaidSize)
                return new WowSplitResult() { Bench = inSignupOrder, Message = $"{request.MinTanks} tanks and {request.MinHealers} healers won't fit in a raid of {request.RaidSize}." };

            var fullRaids = buildFullRaids(inSignupOrder, request, context);
            var messages = new List<string>();
            if (fullRaids.Any())
                messages.Add($"{fullRaids.Count} full raid(s) of {request.RaidSize}.");
            else
                messages.Add("Not enough for a full raid.");

            // Leftovers go into partial raids instead of a bench, so the guild can see what each one needs to PUG.
            var raids = new List<WowRaid>(fullRaids);
            var leftovers = inSignupOrder.Where(x => !isSeated(raids, x)).ToList();
            while (leftovers.Any())
            {
                var partialRaid = fillRaids(1, raids.Count + 1, leftovers, request, context, allowShort: true)[0];
                raids.Add(partialRaid);
                messages.Add(describePartialRaid(partialRaid, request));
                leftovers = leftovers.Where(x => !partialRaid.Members.Contains(x)).ToList();
            }

            return new WowSplitResult() { Raids = raids, Message = string.Join(" ", messages) };
        }

        // Pre-split tanks or healers locked into one raid can leave too few for the others, so fewer raids may be needed.
        private List<WowRaid> buildFullRaids(List<WowSignup> inSignupOrder, WowSplitRequest request, SplitContext context)
        {
            for (var raidCount = countFullRaids(inSignupOrder, request); raidCount > 0; raidCount--)
            {
                var raids = fillRaids(raidCount, 1, inSignupOrder, request, context, allowShort: false);
                if (raids != null)
                    return raids;
            }
            return new List<WowRaid>();
        }

        // Returns null when the raids can't all meet their minimums, unless allowShort seats whoever is available.
        private List<WowRaid> fillRaids(int raidCount, int firstRaidNumber, List<WowSignup> inSignupOrder, WowSplitRequest request, SplitContext context, bool allowShort)
        {
            var raids = Enumerable.Range(firstRaidNumber, raidCount).Select(x => new WowRaid() { RaidNumber = x }).ToList();
            lockPreSplits(raids, inSignupOrder, request);

            var unseated = inSignupOrder.Where(x => !isSeated(raids, x)).ToList();
            var reservedTanks = reserveForMinimum(raids, unseated, RaidRoles.Tank, request.MinTanks, allowShort);
            var reservedHealers = reserveForMinimum(raids, unseated, RaidRoles.Healer, request.MinHealers, allowShort);
            if (reservedTanks == null || reservedHealers == null)
                return null;

            var openSeats = raidCount * request.RaidSize - raids.Sum(x => x.Members.Count) - reservedTanks.Count - reservedHealers.Count;
            var fillers = unseated.Except(reservedTanks).Except(reservedHealers).Take(openSeats).ToList();

            fillMinimums(raids, reservedTanks, RaidRoles.Tank, request.MinTanks, context);
            fillMinimums(raids, reservedHealers, RaidRoles.Healer, request.MinHealers, context);
            fillRemainingSeats(raids, fillers, request.RaidSize, context);
            return raids;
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
            // Pre-splits pair with raids in name order: the first goes to Raid 1, the second to Raid 2, and so on.
            var preSplits = request.PreSplits.OrderBy(x => x.Name).ToList();
            foreach (var raid in raids.Where(x => x.RaidNumber <= preSplits.Count))
            {
                foreach (var characterName in preSplits[raid.RaidNumber - 1].Characters)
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
        // With allowShort, returns as many as there are instead of null.
        private List<WowSignup> reserveForMinimum(List<WowRaid> raids, List<WowSignup> unseated, RaidRoles role, int minimum, bool allowShort)
        {
            var needed = raids.Sum(x => Math.Max(0, minimum - x.CountOf(role)));
            var available = unseated.Where(x => x.Role == role).Take(needed).ToList();
            return available.Count == needed || allowShort ? available : null;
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
                .ThenBy(x => x.CountOfSameSpec(signup))
                .ThenBy(x => x.Members.Count)
                .ThenBy(x => x.RaidNumber)
                .First();
        }

        private bool isSeated(List<WowRaid> raids, WowSignup signup)
        {
            return raids.Any(x => x.Members.Contains(signup));
        }

        private string describePartialRaid(WowRaid raid, WowSplitRequest request)
        {
            var missing = new List<string>();
            var tanks = raid.CountOf(RaidRoles.Tank);
            var healers = raid.CountOf(RaidRoles.Healer);

            if (raid.Members.Count < request.RaidSize)
                missing.Add($"{request.RaidSize - raid.Members.Count} more people");
            if (tanks < request.MinTanks)
                missing.Add($"{request.MinTanks - tanks} more tank(s)");
            if (healers < request.MinHealers)
                missing.Add($"{request.MinHealers - healers} more healer(s)");

            // Pre-splits can cost a full raid, which leaves enough over for a later raid to fill on its own.
            if (!missing.Any())
                return $"Raid {raid.RaidNumber} is full too.";
            return $"Raid {raid.RaidNumber} is short {string.Join(", ", missing)}.";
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
