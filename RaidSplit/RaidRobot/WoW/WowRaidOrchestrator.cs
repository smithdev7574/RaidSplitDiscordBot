using Discord;
using RaidRobot.Data;
using RaidRobot.Data.Entities;
using RaidRobot.Infrastructure;
using RaidRobot.Messaging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace RaidRobot.WoW
{
    /// <summary>
    /// Runs the WoW raid lifecycle after signups: preview, admin moves and swaps, finalize, reopen and cancel.
    /// Keeps every post for the event current: admin copies of each raid and the bench, with buttons, from the preview on;
    /// public announcements in the split channel once the event is finalized; and the event's control panel.
    /// </summary>
    public class WowRaidOrchestrator : IWowRaidOrchestrator
    {
        private readonly IRaidSplitConfiguration config;
        private readonly ISplitDataStore splitDataStore;
        private readonly IWowRaidSplitter splitter;
        private readonly IWowRaidEditor raidEditor;
        private readonly IWowSignupService signupService;
        private readonly IWowEventCreator eventCreator;
        private readonly IWowMessageBuilder messageBuilder;
        private readonly IWowAdminMessageBuilder adminMessageBuilder;
        private readonly ITextCommunicator textCommunicator;

        public WowRaidOrchestrator(
            IRaidSplitConfiguration config,
            ISplitDataStore splitDataStore,
            IWowRaidSplitter splitter,
            IWowRaidEditor raidEditor,
            IWowSignupService signupService,
            IWowEventCreator eventCreator,
            IWowMessageBuilder messageBuilder,
            IWowAdminMessageBuilder adminMessageBuilder,
            ITextCommunicator textCommunicator)
        {
            this.config = config;
            this.splitDataStore = splitDataStore;
            this.splitter = splitter;
            this.raidEditor = raidEditor;
            this.signupService = signupService;
            this.eventCreator = eventCreator;
            this.messageBuilder = messageBuilder;
            this.adminMessageBuilder = adminMessageBuilder;
            this.textCommunicator = textCommunicator;
        }

        public async Task<(bool WasSuccessful, string Message)> Preview(RaidEvent raidEvent)
        {
            if (raidEvent.FinalizedDT != null)
                return (false, $"{raidEvent.EventName} is finalized. Reopen it before re-splitting.");

            var wasPreviewed = raidEvent.WowPreviewDT != null;
            var oldMessages = raidPosts(raidEvent);

            var result = splitter.Split(buildRequest(raidEvent));
            raidEditor.ApplySplit(raidEvent, result);
            raidEvent.WowBenchMessage = null;
            raidEvent.WowBenchAdminMessage = null;

            await deleteMessages(raidEvent, oldMessages);
            await postAdminCopies(raidEvent);
            splitDataStore.SaveChanges();
            await refreshPanel(raidEvent);

            var message = result.Message + benchNote(result);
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

        public async Task<(bool WasSuccessful, string Message)> SetRaidSettings(RaidEvent raidEvent, int raidSize, int minTanks, int minHealers)
        {
            var result = signupService.SetRaidSettings(raidEvent, raidSize, minTanks, minHealers);
            if (!result.WasSuccessful)
                return result;

            await eventCreator.UpdateRegistrationMessage(raidEvent);
            await eventCreator.UpdateAttendeeMessage(raidEvent);
            await RefreshAnnouncements(raidEvent);

            var message = new StringBuilder(result.Message);
            foreach (var line in describeNextSplit(raidEvent))
                message.Append($" {line}");

            if (raidEvent.WowPreviewDT != null)
                message.Append(" Re-split the raids to use the new settings.");

            return (true, message.ToString());
        }

        public async Task<(bool WasSuccessful, string Message)> Finalize(RaidEvent raidEvent)
        {
            if (raidEvent.WowPreviewDT == null)
                return (false, "There are no raids to finalize. Preview the raids first.");

            if (raidEvent.FinalizedDT != null)
                return (false, $"{raidEvent.EventName} is already finalized.");

            raidEvent.FinalizedDT = DateTime.Now;
            await postPublicRaids(raidEvent);

            var warnings = raidEvent.WowRaids.SelectMany(x => raidEditor.Warnings(raidEvent, x)).ToList();
            var message = $"{raidEvent.EventName} is finalized and the raids are posted in #{config.Settings.SplitChannel}. " +
                "Signups are locked, but you can still move, swap or bench people.";
            if (warnings.Any())
                message += $"{Environment.NewLine}Heads up: {string.Join(" ", warnings)}";

            return await saveAndRefreshIfSuccessful(raidEvent, (true, message));
        }

        // The public raid posts come down so a re-split can't leave stale FINAL raids up; finalizing again reposts them.
        public async Task<(bool WasSuccessful, string Message)> Open(RaidEvent raidEvent)
        {
            if (raidEvent.FinalizedDT == null)
                return (false, $"{raidEvent.EventName} isn't finalized.");

            raidEvent.FinalizedDT = null;
            await deleteMessages(raidEvent, publicRaidPosts(raidEvent));
            foreach (var raid in raidEvent.WowRaids)
            {
                raid.Message = null;
            }
            raidEvent.WowBenchMessage = null;

            return await saveAndRefreshIfSuccessful(raidEvent,
                (true, $"{raidEvent.EventName} is open for signups again. Its raids were taken down from #{config.Settings.SplitChannel} until you finalize again."));
        }

        public async Task<(bool WasSuccessful, string Message)> Cancel(RaidEvent raidEvent)
        {
            var messages = raidEvent.Messages.Values.Concat(raidPosts(raidEvent)).ToList();

            await deleteMessages(raidEvent, messages);
            splitDataStore.Events.TryRemove(raidEvent.EventID, out _);
            splitDataStore.SaveChanges();

            return (true, $"{raidEvent.EventName} has been cancelled and its messages removed.");
        }

        public async Task RefreshAnnouncements(RaidEvent raidEvent)
        {
            foreach (var raid in raidEvent.WowRaids)
            {
                var content = buildRaidMessage(raidEvent, raid);
                await updateIfPosted(raidEvent, raid.Message, string.Empty, content);
                await updateIfPosted(raidEvent, raid.AdminMessage, string.Empty, content);
            }

            var bench = messageBuilder.BuildBenchMessage(raidEvent, raidEditor.BenchOf(raidEvent));
            await updateIfPosted(raidEvent, raidEvent.WowBenchMessage, string.Empty, bench);
            await updateIfPosted(raidEvent, raidEvent.WowBenchAdminMessage, string.Empty, bench);

            await refreshPanel(raidEvent);
        }

        // A new raid size changes how many raids form, so admins see the outcome and any pre-splits it affects before they re-split.
        private List<string> describeNextSplit(RaidEvent raidEvent)
        {
            var lines = new List<string>();
            if (!raidEvent.WowSignups.Any())
                return lines;

            var request = buildRequest(raidEvent);
            var result = splitter.Split(request);
            lines.Add($"A split of the current signups would give: {result.Message}{benchNote(result)}");

            var preSplitsUsed = request.PreSplits.OrderBy(x => x.Name).Take(result.Raids.Count).ToList();
            if (request.PreSplits.Count > preSplitsUsed.Count)
                lines.Add($"Only {preSplitsUsed.Count} of the {request.PreSplits.Count} pre-splits are used, one per raid in name order.");

            var signedUpNames = request.Signups.Select(x => x.CharacterName).ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (var preSplit in preSplitsUsed)
            {
                var signedUpCount = preSplit.Characters.Count(signedUpNames.Contains);
                if (signedUpCount > request.RaidSize)
                    lines.Add($"Pre-split {preSplit.Name} has {signedUpCount} signed-up characters, more than a raid of {request.RaidSize} holds.");
            }

            return lines;
        }

        // The splitter only benches people when the minimums can't fit in a raid at all.
        private string benchNote(WowSplitResult result)
        {
            return result.Bench.Any() ? $" {result.Bench.Count} on the bench." : "";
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

        // A preview only goes to the admin channel: a copy of each raid and the bench, with buttons.
        private async Task postAdminCopies(RaidEvent raidEvent)
        {
            foreach (var raid in raidEvent.WowRaids)
            {
                raid.AdminMessage = await post(raidEvent, config.Settings.AdminChannel, string.Empty,
                    adminMessageBuilder.BuildRaidPostButtons(raidEvent, raid.RaidNumber), buildRaidMessage(raidEvent, raid));
            }

            var bench = messageBuilder.BuildBenchMessage(raidEvent, raidEditor.BenchOf(raidEvent));
            raidEvent.WowBenchAdminMessage = await post(raidEvent, config.Settings.AdminChannel, string.Empty,
                adminMessageBuilder.BuildRaidPostButtons(raidEvent, WowRaidEditor.BENCH), bench);
        }

        // Players only see the raids once they're finalized.
        private async Task postPublicRaids(RaidEvent raidEvent)
        {
            foreach (var raid in raidEvent.WowRaids)
            {
                raid.Message = await post(raidEvent, config.Settings.SplitChannel, string.Empty, embed: buildRaidMessage(raidEvent, raid));
            }

            raidEvent.WowBenchMessage = await post(raidEvent, config.Settings.SplitChannel, string.Empty,
                embed: messageBuilder.BuildBenchMessage(raidEvent, raidEditor.BenchOf(raidEvent)));
        }

        private List<MessageDetail> publicRaidPosts(RaidEvent raidEvent)
        {
            return raidEvent.WowRaids.Select(x => x.Message).Append(raidEvent.WowBenchMessage).Where(x => x != null).ToList();
        }

        private async Task<MessageDetail> post(RaidEvent raidEvent, string channelName, string content, ComponentBuilder buttons = null, Embed embed = null)
        {
            var posted = await textCommunicator.SendMessageByChannelName(raidEvent.GuildID, channelName, content, buttons, embed);
            return posted.ConvertToMessageDetail();
        }

        private async Task refreshPanel(RaidEvent raidEvent)
        {
            if (raidEvent.Messages.TryGetValue(MessageContexts.AdminPanelMessage, out var panel))
                await textCommunicator.UpdateMessage(raidEvent.GuildID, panel.ChannelID, panel.MessageID,
                    adminMessageBuilder.BuildEventPanel(raidEvent), adminMessageBuilder.BuildEventPanelButtons(raidEvent));
        }

        private async Task updateIfPosted(RaidEvent raidEvent, MessageDetail message, string content, Embed embed = null)
        {
            if (message != null)
                await textCommunicator.UpdateMessage(raidEvent.GuildID, message.ChannelID, message.MessageID, content, embed: embed);
        }

        private List<MessageDetail> raidPosts(RaidEvent raidEvent)
        {
            return raidEvent.WowRaids.SelectMany(x => new[] { x.Message, x.AdminMessage })
                .Append(raidEvent.WowBenchMessage)
                .Append(raidEvent.WowBenchAdminMessage)
                .Where(x => x != null)
                .ToList();
        }

        private Embed buildRaidMessage(RaidEvent raidEvent, WowRaidAssignment raid)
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
