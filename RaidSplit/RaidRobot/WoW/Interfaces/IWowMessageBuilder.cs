using Discord;
using RaidRobot.Data.Entities;
using System.Collections.Generic;

namespace RaidRobot.WoW
{
    public interface IWowMessageBuilder
    {
        string BuildRegistrationMessage(RaidEvent raidEvent);
        ComponentBuilder BuildRegistrationButtons(RaidEvent raidEvent);
        string BuildAttendeeMessage(RaidEvent raidEvent);
        ComponentBuilder BuildCharacterPicker(RaidEvent raidEvent, RaidRoles role, List<GuildMember> characters);
        Modal BuildCharacterForm(RaidEvent raidEvent, RaidRoles? role);
        string BuildRaidMessage(RaidEvent raidEvent, int raidNumber, List<WowSignup> members, List<string> warnings);
        string BuildBenchMessage(RaidEvent raidEvent, List<WowSignup> bench);
    }
}
