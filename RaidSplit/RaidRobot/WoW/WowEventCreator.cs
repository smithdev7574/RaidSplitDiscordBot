using Discord;
using Discord.WebSocket;
using RaidRobot.Data;
using RaidRobot.Data.Entities;
using RaidRobot.Infrastructure;
using RaidRobot.Messaging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace RaidRobot.WoW
{
    /// <summary>
    /// Creates WoW Forever raid events and posts their signup message, attendee list and announcement.
    /// </summary>
    public class WowEventCreator : IWowEventCreator
    {
        private readonly IRaidSplitConfiguration config;
        private readonly ISplitDataStore splitDataStore;
        private readonly ITextCommunicator textCommunicator;
        private readonly IWowMessageBuilder messageBuilder;

        public WowEventCreator(
            IRaidSplitConfiguration config,
            ISplitDataStore splitDataStore,
            ITextCommunicator textCommunicator,
            IWowMessageBuilder messageBuilder)
        {
            this.config = config;
            this.splitDataStore = splitDataStore;
            this.textCommunicator = textCommunicator;
            this.messageBuilder = messageBuilder;
        }

        public async Task<(bool WasSuccessful, string Message)> CreateEvent(SocketGuild guild, IGuildUser user, string eventName, DateTime raidTime, int raidSize)
        {
            if (user == null || string.IsNullOrEmpty(eventName))
                return (false, "An event needs a name and someone to create it.");

            if (FindActiveEvent(guild.Id, eventName) != null)
                return (false, $"There is already an active event named {eventName}. Cancel the existing event or choose another name.");

            var minTanks = config.WowForever.DefaultMinTanks;
            var minHealers = config.WowForever.DefaultMinHealers;
            if (raidSize < 1 || raidSize > Constants.MAX_RAID_SIZE)
                return (false, $"Raid size must be between 1 and {Constants.MAX_RAID_SIZE}.");

            if (minTanks + minHealers > raidSize)
                return (false, $"A raid of {raidSize} can't fit the default {minTanks} tanks and {minHealers} healers.");

            var channel = guild.TextChannels.FirstOrDefault(x => x.Name == config.Settings.RegistrationChannel);
            if (channel == null)
                return (false, $"Could not find a Registration Channel Named {config.Settings.RegistrationChannel}. Please check your appsettings.json");

            var raidEvent = new RaidEvent()
            {
                ExpirationDT = raidTime.AddHours(Constants.DEFAULT_EVENT_HOURS),
                EventName = eventName,
                UserID = user.Id,
                GuildID = guild.Id,
                EventDT = raidTime,
                UserName = user.Nickname ?? user.DisplayName,
                RaidSize = raidSize,
                MinTanks = minTanks,
                MinHealers = minHealers,
            };

            var registrationResult = await textCommunicator.SendMessage(guild.Id, channel.Id,
                messageBuilder.BuildRegistrationMessage(raidEvent), messageBuilder.BuildRegistrationButtons(raidEvent));
            raidEvent.Messages[MessageContexts.RegistrationMessage] = registrationResult.ConvertToMessageDetail();

            var attendeeResult = await textCommunicator.SendMessage(guild.Id, channel.Id, messageBuilder.BuildAttendeeMessage(raidEvent));
            raidEvent.Messages[MessageContexts.AttendeeMessage] = attendeeResult.ConvertToMessageDetail();

            var announceResult = await textCommunicator.SendMessage(guild.Id, channel.Id, $"{guild.EveryoneRole.Mention} Sign up for {raidEvent.EventName} above.");
            raidEvent.Messages[MessageContexts.EveryoneRegistrationMessage] = announceResult.ConvertToMessageDetail();

            splitDataStore.Events.TryAdd(raidEvent.EventID, raidEvent);
            splitDataStore.SaveChanges();

            return (true, $"Created {eventName}: raids of {raidSize}, at least {minTanks} tanks and {minHealers} healers. Use /{WowSlashCommandHandler.SET_ROLE_MINIMUMS_COMMAND} to change the minimums.");
        }

        public RaidEvent FindActiveEvent(ulong guildID, string eventName)
        {
            return GetActiveEvents(guildID).FirstOrDefault(x => string.Equals(x.EventName, eventName, StringComparison.OrdinalIgnoreCase));
        }

        public List<RaidEvent> GetActiveEvents(ulong guildID)
        {
            return splitDataStore.Events.Values
                .Where(x => x.GuildID == guildID && x.ExpirationDT >= DateTime.Now)
                .OrderBy(x => x.EventDT)
                .ToList();
        }

        public async Task UpdateAttendeeMessage(RaidEvent raidEvent)
        {
            if (!raidEvent.Messages.TryGetValue(MessageContexts.AttendeeMessage, out var attendeeMessage))
                return;

            await textCommunicator.UpdateMessage(raidEvent.GuildID, attendeeMessage.ChannelID, attendeeMessage.MessageID, messageBuilder.BuildAttendeeMessage(raidEvent));
        }
    }
}
