using RaidRobot.Data.Entities;
using System;
using System.Collections.Generic;
using System.Linq;

namespace RaidRobot.WoW
{
    /// <summary>
    /// Changes who is in which WoW raid or on the bench after a preview, and reports raids that are short, overfull or under their minimums.
    /// Holds no Discord code so the rules can be tested on their own.
    /// </summary>
    public class WowRaidEditor : IWowRaidEditor
    {
        public const int BENCH = 0;

        public void ApplySplit(RaidEvent raidEvent, WowSplitResult result)
        {
            // Locking the event keeps button clicks and admin commands from editing the same raids at once.
            lock (raidEvent)
            {
                raidEvent.WowRaids = result.Raids.Select(x => new WowRaidAssignment()
                {
                    RaidNumber = x.RaidNumber,
                    UserIDs = x.Members.Select(m => m.UserID).ToList(),
                }).ToList();
                raidEvent.WowBench = result.Bench.Select(x => x.UserID).ToList();
                raidEvent.WowPreviewDT = DateTime.Now;
            }
        }

        public (bool WasSuccessful, string Message) Move(RaidEvent raidEvent, string characterName, int raidNumber)
        {
            lock (raidEvent)
            {
                var check = checkCanEdit(raidEvent);
                if (!check.WasSuccessful)
                    return check;

                var signup = findSignup(raidEvent, characterName);
                if (signup == null)
                    return (false, $"{characterName} isn't signed up for {raidEvent.EventName}.");

                var target = listFor(raidEvent, raidNumber);
                if (target == null)
                    return (false, $"There is no Raid {raidNumber}. Use {BENCH} for the bench.");

                var fromRaid = raidOf(raidEvent, signup.UserID);
                if (target.Contains(signup.UserID))
                    return (false, $"{signup.CharacterName} is already in {describe(raidNumber)}.");

                Remove(raidEvent, signup.UserID);
                target.Add(signup.UserID);

                var affected = new[] { fromRaid, raidOf(raidEvent, signup.UserID) };
                return (true, withWarnings(raidEvent, $"Moved {signup.CharacterName} to {describe(raidNumber)}.", affected));
            }
        }

        public (bool WasSuccessful, string Message) Swap(RaidEvent raidEvent, string firstCharacterName, string secondCharacterName)
        {
            lock (raidEvent)
            {
                var check = checkCanEdit(raidEvent);
                if (!check.WasSuccessful)
                    return check;

                var first = findSignup(raidEvent, firstCharacterName);
                var second = findSignup(raidEvent, secondCharacterName);
                if (first == null || second == null)
                    return (false, $"{(first == null ? firstCharacterName : secondCharacterName)} isn't signed up for {raidEvent.EventName}.");

                var firstList = listContaining(raidEvent, first.UserID);
                var secondList = listContaining(raidEvent, second.UserID);
                if (firstList == null || secondList == null)
                    return (false, $"{(firstList == null ? first.CharacterName : second.CharacterName)} isn't in a raid or on the bench yet. Use /{WowSlashCommandHandler.MOVE_COMMAND} instead.");

                if (firstList == secondList)
                    return (false, $"{first.CharacterName} and {second.CharacterName} are already together.");

                // Swap in place so everyone else keeps their position.
                firstList[firstList.IndexOf(first.UserID)] = second.UserID;
                secondList[secondList.IndexOf(second.UserID)] = first.UserID;

                var affected = new[] { raidOf(raidEvent, first.UserID), raidOf(raidEvent, second.UserID) };
                return (true, withWarnings(raidEvent, $"Swapped {first.CharacterName} and {second.CharacterName}.", affected));
            }
        }

        public void AddToBench(RaidEvent raidEvent, ulong userID)
        {
            lock (raidEvent)
            {
                if (raidEvent.WowPreviewDT != null && listContaining(raidEvent, userID) == null)
                    raidEvent.WowBench.Add(userID);
            }
        }

        public void Remove(RaidEvent raidEvent, ulong userID)
        {
            lock (raidEvent)
            {
                raidEvent.WowBench.Remove(userID);
                foreach (var raid in raidEvent.WowRaids)
                {
                    raid.UserIDs.Remove(userID);
                }
            }
        }

        public List<WowSignup> MembersOf(RaidEvent raidEvent, WowRaidAssignment raid)
        {
            return resolve(raidEvent, raid.UserIDs);
        }

        public List<WowSignup> BenchOf(RaidEvent raidEvent)
        {
            return resolve(raidEvent, raidEvent.WowBench).OrderBy(x => x.SignupDT).ToList();
        }

        public List<string> Warnings(RaidEvent raidEvent, WowRaidAssignment raid)
        {
            var members = MembersOf(raidEvent, raid);
            var warnings = new List<string>();

            if (members.Count != raidEvent.RaidSize)
                warnings.Add($"Raid {raid.RaidNumber} has {members.Count} of {raidEvent.RaidSize} people.");

            var tanks = members.Count(x => x.Role == RaidRoles.Tank);
            if (tanks < raidEvent.MinTanks)
                warnings.Add($"Raid {raid.RaidNumber} has {tanks} of {raidEvent.MinTanks} tanks.");

            var healers = members.Count(x => x.Role == RaidRoles.Healer);
            if (healers < raidEvent.MinHealers)
                warnings.Add($"Raid {raid.RaidNumber} has {healers} of {raidEvent.MinHealers} healers.");

            return warnings;
        }

        private (bool WasSuccessful, string Message) checkCanEdit(RaidEvent raidEvent)
        {
            if (raidEvent.WowPreviewDT == null)
                return (false, $"There are no raids yet. Run /{WowSlashCommandHandler.PREVIEW_EVENT_COMMAND} first.");

            if (raidEvent.FinalizedDT != null)
                return (false, $"{raidEvent.EventName} is finalized. Run /{WowSlashCommandHandler.OPEN_EVENT_COMMAND} to make changes.");

            return (true, string.Empty);
        }

        private string withWarnings(RaidEvent raidEvent, string message, IEnumerable<WowRaidAssignment> affectedRaids)
        {
            var warnings = affectedRaids.Where(x => x != null).Distinct().SelectMany(x => Warnings(raidEvent, x)).ToList();
            if (!warnings.Any())
                return message;

            return $"{message}{Environment.NewLine}Heads up: {string.Join(" ", warnings)}";
        }

        private WowSignup findSignup(RaidEvent raidEvent, string characterName)
        {
            return raidEvent.WowSignups.Values.FirstOrDefault(x => string.Equals(x.CharacterName, characterName?.Trim(), StringComparison.OrdinalIgnoreCase));
        }

        private List<ulong> listFor(RaidEvent raidEvent, int raidNumber)
        {
            if (raidNumber == BENCH)
                return raidEvent.WowBench;

            return raidEvent.WowRaids.FirstOrDefault(x => x.RaidNumber == raidNumber)?.UserIDs;
        }

        private List<ulong> listContaining(RaidEvent raidEvent, ulong userID)
        {
            if (raidEvent.WowBench.Contains(userID))
                return raidEvent.WowBench;

            return raidOf(raidEvent, userID)?.UserIDs;
        }

        private WowRaidAssignment raidOf(RaidEvent raidEvent, ulong userID)
        {
            return raidEvent.WowRaids.FirstOrDefault(x => x.UserIDs.Contains(userID));
        }

        private List<WowSignup> resolve(RaidEvent raidEvent, IEnumerable<ulong> userIDs)
        {
            return userIDs.Where(raidEvent.WowSignups.ContainsKey).Select(x => raidEvent.WowSignups[x]).ToList();
        }

        private string describe(int raidNumber)
        {
            return raidNumber == BENCH ? "the bench" : $"Raid {raidNumber}";
        }
    }
}
