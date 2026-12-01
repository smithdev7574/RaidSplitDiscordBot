using Discord;
using Discord.WebSocket;
using RaidRobot.Data.Entities;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace RaidRobot.WoW
{
    public interface IWowEventCreator
    {
        Task<(bool WasSuccessful, string Message)> CreateEvent(SocketGuild guild, IGuildUser user, string eventName, DateTime raidTime, int raidSize);
        List<RaidEvent> GetActiveEvents(ulong guildID);
        RaidEvent FindActiveEvent(ulong guildID, string eventName);
        Task UpdateAttendeeMessage(RaidEvent raidEvent);
    }
}
