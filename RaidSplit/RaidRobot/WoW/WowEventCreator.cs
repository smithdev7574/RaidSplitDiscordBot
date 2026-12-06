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
    /// Creates WoW Forever raid events and posts their signup message, attendee list, announcement and admin control panel.
    /// </summary>
    public class WowEventCreator : IWowEventCreator
    {
        private readonly IRaidSplitConfiguration config;
        private readonly ISplitDataStore splitDataStore;
        private readonly ITextCommunicator textCommunicator;
        private readonly IWowMessageBuilder messageBuilder;
        private readonly IWowAdminMessageBuilder adminMessageBuilder;

        public WowEventCreator(
            IRaidSplitConfiguration config,
            ISplitDataStore splitDataStore,
            ITextCommunicator textCommunicator,
            IWowMessageBuilder messageBuilder,
            IWowAdminMessageBuilder adminMessageBuilder)
        {
            this.config = config;
            this.splitDataStore = splitDataStore;
            this.textCommunicator = textCommunicator;
            this.messageBuilder = messageBuilder;
            this.adminMessageBuilder = adminMessageBuilder;
        }

        public async Task<(bool WasSuccessful, string Message)> CreateEvent(SocketGuild guild, IGuildUser user, string eventName, string dateText, int raidSize)
        {
            eventName = eventName?.Trim();
            if (user == null || string.IsNullOrEmpty(eventName))
                return (false, "An event needs a name and someone to create it.");

            if (!DateTime.TryParse(dateText, out var raidTime))
                return (false, $"I can't read the date {dateText}. Try something like 12/5/26 8:00 PM.");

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

            var adminChannel = guild.TextChannels.FirstOrDefault(x => x.Name == config.Settings.AdminChannel);
            if (adminChannel == null)
                return (false, $"Could not find an Admin Channel Named {config.Settings.AdminChannel}. Please check your appsettings.json");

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

            var attendeeResult = await textCommunicator.SendMessage(guild.Id, channel.Id, string.Empty, embed: messageBuilder.BuildAttendeeMessage(raidEvent));
            raidEvent.Messages[MessageContexts.AttendeeMessage] = attendeeResult.ConvertToMessageDetail();

            var panelResult = await textCommunicator.SendMessage(guild.Id, adminChannel.Id,
                adminMessageBuilder.BuildEventPanel(raidEvent), adminMessageBuilder.BuildEventPanelButtons(raidEvent));
            raidEvent.Messages[MessageContexts.AdminPanelMessage] = panelResult.ConvertToMessageDetail();

            splitDataStore.Events.TryAdd(raidEvent.EventID, raidEvent);
            splitDataStore.SaveChanges();

            return (true, $"Created {eventName}: raids of {raidSize}, at least {minTanks} tanks and {minHealers} healers. Its control panel is in #{adminChannel.Name}.");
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

        public async Task UpdateRegistrationMessage(RaidEvent raidEvent)
        {
            if (!raidEvent.Messages.TryGetValue(MessageContexts.RegistrationMessage, out var registrationMessage))
                return;

            await textCommunicator.UpdateMessage(raidEvent.GuildID, registrationMessage.ChannelID, registrationMessage.MessageID,
                messageBuilder.BuildRegistrationMessage(raidEvent), messageBuilder.BuildRegistrationButtons(raidEvent));
        }

        public async Task UpdateAttendeeMessage(RaidEvent raidEvent)
        {
            if (!raidEvent.Messages.TryGetValue(MessageContexts.AttendeeMessage, out var attendeeMessage))
                return;

            // Empty text clears the old plain-text list from events posted before the list became an embed.
            await textCommunicator.UpdateMessage(raidEvent.GuildID, attendeeMessage.ChannelID, attendeeMessage.MessageID, string.Empty, embed: messageBuilder.BuildAttendeeMessage(raidEvent));
        }
    }
}
