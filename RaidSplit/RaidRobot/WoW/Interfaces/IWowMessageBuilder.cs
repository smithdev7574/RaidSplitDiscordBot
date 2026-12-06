using Discord;
using RaidRobot.Data.Entities;
using System.Collections.Generic;

namespace RaidRobot.WoW
{
    public interface IWowMessageBuilder
    {
        string BuildRegistrationMessage(RaidEvent raidEvent);
        ComponentBuilder BuildRegistrationButtons(RaidEvent raidEvent);
        Embed BuildAttendeeMessage(RaidEvent raidEvent);
        ComponentBuilder BuildCharacterPicker(RaidEvent raidEvent, List<GuildMember> characters);
        ComponentBuilder BuildSpecPicker(RaidEvent raidEvent, GuildMember character, List<WowSpec> specs);
        Modal BuildCharacterForm(RaidEvent raidEvent, bool continueToSignUp);
        Embed BuildRaidMessage(RaidEvent raidEvent, int raidNumber, List<WowSignup> members, List<string> warnings);
        Embed BuildBenchMessage(RaidEvent raidEvent, List<WowSignup> bench);
    }
}
