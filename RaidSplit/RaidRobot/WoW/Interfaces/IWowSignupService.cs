using RaidRobot.Data.Entities;
using System.Collections.Generic;

namespace RaidRobot.WoW
{
    public interface IWowSignupService
    {
        WowClass FindClass(string className);
        List<WowSpec> GetSpecs(string className);
        List<GuildMember> GetCharacters(ulong userID);
        (bool WasSuccessful, string Message) AddCharacter(ulong userID, string characterName, string className);
        (bool WasSuccessful, string Message) SignUp(RaidEvent raidEvent, ulong userID, string characterName, string specName);
        (bool WasSuccessful, string Message) Withdraw(RaidEvent raidEvent, ulong userID);
        (bool WasSuccessful, string Message) SetRaidSettings(RaidEvent raidEvent, int raidSize, int minTanks, int minHealers);
    }
}
