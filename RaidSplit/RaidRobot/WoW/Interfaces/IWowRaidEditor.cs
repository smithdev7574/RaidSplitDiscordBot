using RaidRobot.Data.Entities;
using System.Collections.Generic;

namespace RaidRobot.WoW
{
    public interface IWowRaidEditor
    {
        void ApplySplit(RaidEvent raidEvent, WowSplitResult result);
        (bool WasSuccessful, string Message) Move(RaidEvent raidEvent, string characterName, int raidNumber);
        (bool WasSuccessful, string Message) Swap(RaidEvent raidEvent, string firstCharacterName, string secondCharacterName);
        void AddToBench(RaidEvent raidEvent, ulong userID);
        void Remove(RaidEvent raidEvent, ulong userID);
        List<WowSignup> MembersOf(RaidEvent raidEvent, WowRaidAssignment raid);
        List<WowSignup> BenchOf(RaidEvent raidEvent);
        List<string> Warnings(RaidEvent raidEvent, WowRaidAssignment raid);
    }
}
