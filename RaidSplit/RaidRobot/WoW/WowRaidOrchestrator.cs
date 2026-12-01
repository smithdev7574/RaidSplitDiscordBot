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
    /// Runs the WoW raid lifecycle after signups: preview, admin moves and swaps, finalize, reopen and cancel,
    /// keeping one announcement per raid plus a bench announcement up to date in the split channel.
    /// </summary>
    public class WowRaidOrchestrator : IWowRaidOrchestrator
    {
        private readonly IRaidSplitConfiguration config;
        private readonly ISplitDataStore splitDataStore;
        private readonly IWowRaidSplitter splitter;
        private readonly IWowRaidEditor raidEditor;
        private readonly IWowMessageBuilder messageBuilder;
        private readonly ITextCommunicator textCommunicator;

        public WowRaidOrchestrator(
            IRaidSplitConfiguration config,
            ISplitDataStore splitDataStore,
            IWowRaidSplitter splitter,
            IWowRaidEditor raidEditor,
            IWowMessageBuilder messageBuilder,
            ITextCommunicator textCommunicator)
        {
            this.config = config;
            this.splitDataStore = splitDataStore;
            this.splitter = splitter;
            this.raidEditor = raidEditor;
            this.messageBuilder = messageBuilder;
            this.textCommunicator = textCommunicator;
        }

        public async Task<(bool WasSuccessful, string Message)> Preview(RaidEvent raidEvent)
        {
            if (raidEvent.FinalizedDT != null)
                return (false, $"{raidEvent.EventName} is finalized. Run /{WowSlashCommandHandler.OPEN_EVENT_COMMAND} first.");

            var wasPreviewed = raidEvent.WowPreviewDT != null;
            var oldMessages = raidEvent.WowRaids.Select(x => x.Message).Append(raidEvent.WowBenchMessage).Where(x => x != null).ToList();

            var result = splitter.Split(buildRequest(raidEvent));
            raidEditor.ApplySplit(raidEvent, result);
            raidEvent.WowBenchMessage = null;

            await deleteMessages(raidEvent, oldMessages);
            await postAnnouncements(raidEvent);
            splitDataStore.SaveChanges();

            var message = $"{result.Message} {result.Bench.Count} on the bench.";
            if (wasPreviewed)
                message += " This replaced the earlier preview, including any moves or swaps.";

            return (true, message);
        }

        public async Task<(bool WasSuccessful, string Message)> Move(RaidEvent raidEvent, string characterName, int raidNumber)
        {
            return await saveAndRefreshIfSuccessful(raidEvent, raidEditor.Move(raidEvent, characterName, raidNumber));
        }

        public async Task<(bool WasSuccessful, string Message)> Swap(RaidEvent raidEvent, string firstCharacterName, string secondCharacterName)
        {
            return await saveAndRefreshIfSuccessful(raidEvent, raidEditor.Swap(raidEvent, firstCharacterName, secondCharacterName));
        }

        public async Task<(bool WasSuccessful, string Message)> Finalize(RaidEvent raidEvent)
        {
            if (raidEvent.WowPreviewDT == null)
                return (false, $"There are no raids to finalize. Run /{WowSlashCommandHandler.PREVIEW_EVENT_COMMAND} first.");

            if (raidEvent.FinalizedDT != null)
                return (false, $"{raidEvent.EventName} is already finalized.");

            raidEvent.FinalizedDT = DateTime.Now;
            var warnings = raidEvent.WowRaids.SelectMany(x => raidEditor.Warnings(raidEvent, x)).ToList();
            var message = $"{raidEvent.EventName} is finalized. Signups and changes are locked.";
            if (warnings.Any())
                message += $"{Environment.NewLine}Heads up: {string.Join(" ", warnings)}";

            return await saveAndRefreshIfSuccessful(raidEvent, (true, message));
        }

        public async Task<(bool WasSuccessful, string Message)> Open(RaidEvent raidEvent)
        {
            if (raidEvent.FinalizedDT == null)
                return (false, $"{raidEvent.EventName} isn't finalized.");

            raidEvent.FinalizedDT = null;
            return await saveAndRefreshIfSuccessful(raidEvent, (true, $"{raidEvent.EventName} is open for signups and changes again."));
        }

        public async Task<(bool WasSuccessful, string Message)> Cancel(RaidEvent raidEvent)
        {
            var messages = raidEvent.Messages.Values
                .Concat(raidEvent.WowRaids.Select(x => x.Message))
                .Append(raidEvent.WowBenchMessage)
                .Where(x => x != null)
                .ToList();

            await deleteMessages(raidEvent, messages);
            splitDataStore.Events.TryRemove(raidEvent.EventID, out _);
            splitDataStore.SaveChanges();

            return (true, $"{raidEvent.EventName} has been cancelled and its messages removed.");
        }

        public async Task RefreshAnnouncements(RaidEvent raidEvent)
        {
            foreach (var raid in raidEvent.WowRaids.Where(x => x.Message != null))
            {
                await textCommunicator.UpdateMessage(raidEvent.GuildID, raid.Message.ChannelID, raid.Message.MessageID, buildRaidMessage(raidEvent, raid));
            }

            if (raidEvent.WowBenchMessage != null)
                await textCommunicator.UpdateMessage(raidEvent.GuildID, raidEvent.WowBenchMessage.ChannelID, raidEvent.WowBenchMessage.MessageID,
                    messageBuilder.BuildBenchMessage(raidEvent, raidEditor.BenchOf(raidEvent)));
        }

        private WowSplitRequest buildRequest(RaidEvent raidEvent)
        {
            var signups = raidEvent.WowSignups.Values.ToList();
            var signedUpNames = signups.Select(x => x.CharacterName).ToHashSet(StringComparer.OrdinalIgnoreCase);

            return new WowSplitRequest()
            {
                Signups = signups,
                RaidSize = raidEvent.RaidSize,
                MinTanks = raidEvent.MinTanks,
                MinHealers = raidEvent.MinHealers,
                BuddyGroups = splitDataStore.Roster.Values
                    .Where(x => signedUpNames.Contains(x.CharacterName) && !string.IsNullOrWhiteSpace(x.BuddieGroup))
                    .ToDictionary(x => x.CharacterName, x => x.BuddieGroup),
                ItemNeeds = raidEvent.ItemNeeds.ToList(),
                PreSplits = splitDataStore.PreSplits.Values.ToList(),
            };
        }

        private async Task postAnnouncements(RaidEvent raidEvent)
        {
            foreach (var raid in raidEvent.WowRaids)
            {
                var posted = await textCommunicator.SendMessageByChannelName(raidEvent.GuildID, config.Settings.SplitChannel, buildRaidMessage(raidEvent, raid));
                raid.Message = posted.ConvertToMessageDetail();
            }

            var bench = await textCommunicator.SendMessageByChannelName(raidEvent.GuildID, config.Settings.SplitChannel,
                messageBuilder.BuildBenchMessage(raidEvent, raidEditor.BenchOf(raidEvent)));
            raidEvent.WowBenchMessage = bench.ConvertToMessageDetail();
        }

        private string buildRaidMessage(RaidEvent raidEvent, WowRaidAssignment raid)
        {
            return messageBuilder.BuildRaidMessage(raidEvent, raid.RaidNumber, raidEditor.MembersOf(raidEvent, raid), raidEditor.Warnings(raidEvent, raid));
        }

        private async Task<(bool WasSuccessful, string Message)> saveAndRefreshIfSuccessful(RaidEvent raidEvent, (bool WasSuccessful, string Message) result)
        {
            if (!result.WasSuccessful)
                return result;

            splitDataStore.SaveChanges();
            await RefreshAnnouncements(raidEvent);
            return result;
        }

        private async Task deleteMessages(RaidEvent raidEvent, List<MessageDetail> messages)
        {
            foreach (var message in messages)
            {
                try
                {
                    await textCommunicator.DeleteMessage(raidEvent.GuildID, message.ChannelID, message.MessageID);
                }
                catch (Exception ex)
                {
                    // Someone may have deleted it by hand already; carry on with the rest.
                    Console.WriteLine($"{DateTime.Now} - Couldn't delete message {message.MessageID}: {ex.Message}");
                }
            }
        }
    }
}
