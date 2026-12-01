using RaidRobot.Data.Entities;
using System.Collections.Generic;

namespace RaidRobot.WoW
{
    public interface IWowSignupService
    {
        WowClass FindClass(string className);
        List<GuildMember> GetCharacters(ulong userID);
        List<GuildMember> GetCharactersForRole(ulong userID, RaidRoles role);
        (bool WasSuccessful, string Message) AddCharacter(ulong userID, string characterName, string className);
        (bool WasSuccessful, string Message) SignUp(RaidEvent raidEvent, ulong userID, string characterName, RaidRoles role);
        (bool WasSuccessful, string Message) Withdraw(RaidEvent raidEvent, ulong userID);
        (bool WasSuccessful, string Message) SetRoleMinimums(RaidEvent raidEvent, int minTanks, int minHealers);
    }
}
