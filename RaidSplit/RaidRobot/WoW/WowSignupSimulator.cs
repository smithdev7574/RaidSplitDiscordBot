using RaidRobot.Data;
using RaidRobot.Data.Entities;
using RaidRobot.Infrastructure;
using RaidRobot.Logic;
using System;
using System.Collections.Generic;
using System.Linq;

namespace RaidRobot.WoW
{
    /// <summary>
    /// Signs up made-up characters with random classes and specs so admins can test splits without real players.
    /// Each raid-size block of signups has at least the event's minimum tanks and healers, so full raids can form.
    /// They go straight onto the event, not the character roster, and use small user IDs no real Discord account has.
    /// </summary>
    public class WowSignupSimulator : IWowSignupSimulator
    {
        public const int MAX_SIMULATED_SIGNUPS = 200;

        // Real Discord IDs are 17+ digits, so anything this low can't belong to a real person.
        private const ulong MAX_SIMULATED_USER_ID = 1_000_000;
        private const int MAX_NAME_ATTEMPTS = 1000;
        private static readonly string[] NAME_SYLLABLES =
        {
            "ar", "bel", "cor", "dra", "el", "fen", "gor", "hal", "is", "jor", "kel", "lor", "mor",
            "nar", "or", "pyr", "quel", "ra", "sil", "thal", "ul", "vor", "wyn", "xan", "yr", "zul",
        };

        private readonly IRaidSplitConfiguration config;
        private readonly ISplitDataStore splitDataStore;
        private readonly IWowRaidEditor raidEditor;
        private readonly IRandomizer randomizer;

        public WowSignupSimulator(IRaidSplitConfiguration config, ISplitDataStore splitDataStore, IWowRaidEditor raidEditor, IRandomizer randomizer)
        {
            this.config = config;
            this.splitDataStore = splitDataStore;
            this.raidEditor = raidEditor;
            this.randomizer = randomizer;
        }

        public (bool WasSuccessful, string Message) SimulateSignups(RaidEvent raidEvent, int count)
        {
            if (count < 1 || count > MAX_SIMULATED_SIGNUPS)
                return (false, $"Pick between 1 and {MAX_SIMULATED_SIGNUPS} people.");

            if (raidEvent.FinalizedDT != null || raidEvent.ExpirationDT < DateTime.Now)
                return (false, $"{raidEvent.EventName} isn't open for signups.");

            var specs = config.WowForever.Classes.SelectMany(c => c.Specs.Select(s => (wowClass: c, spec: s))).ToList();
            if (!specs.Any())
                return (false, "There are no WoW classes with specs in appsettings.json.");

            lock (raidEvent)
            {
                var takenNames = new HashSet<string>(
                    raidEvent.WowSignups.Values.Select(x => x.CharacterName).Concat(splitDataStore.Roster.Keys),
                    StringComparer.OrdinalIgnoreCase);
                var inSignupOrder = raidEvent.WowSignups.Values.OrderBy(x => x.SignupDT).ThenBy(x => x.UserID).ToList();
                // Starts after the latest signup so back-to-back runs can't interleave with the last run's millisecond steps.
                var startDT = DateTime.Now;
                var latestDT = inSignupOrder.LastOrDefault()?.SignupDT;
                if (latestDT >= startDT)
                    startDT = latestDT.Value.AddMilliseconds(1);

                for (var index = 0; index < count; index++)
                {
                    var userID = nextFreeUserID(raidEvent);
                    var name = uniqueName(takenNames);
                    if (userID == null || name == null)
                        return finish(raidEvent, index, "I ran out of fake names or IDs.");

                    var pick = randomSpec(specs, roleNeededNext(raidEvent, inSignupOrder));
                    var signup = new WowSignup()
                    {
                        UserID = userID.Value,
                        CharacterName = name,
                        ClassName = pick.wowClass.Name,
                        Spec = pick.spec.Name,
                        Role = pick.spec.Role,
                        // Keeps their signup order the same as the order they were made.
                        SignupDT = startDT.AddMilliseconds(index),
                    };
                    raidEvent.WowSignups[userID.Value] = signup;
                    inSignupOrder.Add(signup);
                    raidEditor.AddToBench(raidEvent, userID.Value);
                }

                return finish(raidEvent, count, null);
            }
        }

        // Every raid-size block of signups gets at least the event's minimum tanks and healers, counting real signups in it.
        // A needed role is picked with the odds of the open seats it still needs, so it lands at a random spot in the block
        // and is certain by the time only the needed seats are left. Null means any role.
        private RaidRoles? roleNeededNext(RaidEvent raidEvent, List<WowSignup> inSignupOrder)
        {
            var raidSize = Math.Max(1, raidEvent.RaidSize);
            var block = inSignupOrder.Skip(inSignupOrder.Count - inSignupOrder.Count % raidSize).ToList();
            var openSeats = raidSize - block.Count;
            var tanksNeeded = Math.Max(0, raidEvent.MinTanks - block.Count(x => x.Role == RaidRoles.Tank));
            var healersNeeded = Math.Max(0, raidEvent.MinHealers - block.Count(x => x.Role == RaidRoles.Healer));
            var stillNeeded = tanksNeeded + healersNeeded;

            if (stillNeeded == 0 || randomizer.GetRandomNumber(0, openSeats) >= stillNeeded)
                return null;

            return randomizer.GetRandomNumber(0, stillNeeded) < tanksNeeded ? RaidRoles.Tank : RaidRoles.Healer;
        }

        private (WowClass wowClass, WowSpec spec) randomSpec(List<(WowClass wowClass, WowSpec spec)> specs, RaidRoles? role)
        {
            var choices = role == null ? specs : specs.Where(x => x.spec.Role == role).ToList();
            if (!choices.Any())
                choices = specs;

            return choices[randomizer.GetRandomNumber(0, choices.Count)];
        }

        private (bool WasSuccessful, string Message) finish(RaidEvent raidEvent, int added, string problem)
        {
            splitDataStore.SaveChanges();
            var counts = string.Join(", ", Enum.GetValues<RaidRoles>()
                .Select(role => $"{raidEvent.WowSignups.Values.Count(x => x.Role == role)} {role.ToDisplayName()}"));
            var message = $"Signed up {added} made-up people for {raidEvent.EventName}. Now {raidEvent.WowSignups.Count} total: {counts}.";
            return problem == null ? (true, message) : (false, $"{problem} {message}");
        }

        private ulong? nextFreeUserID(RaidEvent raidEvent)
        {
            for (ulong userID = 1; userID <= MAX_SIMULATED_USER_ID; userID++)
            {
                if (!raidEvent.WowSignups.ContainsKey(userID))
                    return userID;
            }
            return null;
        }

        private string uniqueName(HashSet<string> takenNames)
        {
            for (var attempt = 0; attempt < MAX_NAME_ATTEMPTS; attempt++)
            {
                var syllables = Enumerable.Range(0, randomizer.GetRandomNumber(2, 4))
                    .Select(x => NAME_SYLLABLES[randomizer.GetRandomNumber(0, NAME_SYLLABLES.Length)]);
                var name = string.Concat(syllables);
                name = char.ToUpper(name[0]) + name.Substring(1);

                if (takenNames.Add(name))
                    return name;
            }
            return null;
        }
    }
}
