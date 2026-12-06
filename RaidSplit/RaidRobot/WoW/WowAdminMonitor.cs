using Discord;
using Discord.WebSocket;
using Microsoft.Extensions.DependencyInjection;
using RaidRobot.Data;
using RaidRobot.Data.Entities;
using RaidRobot.Infrastructure;
using RaidRobot.Messaging;
using RaidRobot.Users;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace RaidRobot.WoW
{
    /// <summary>
    /// Keeps the Raid Manager post in each server's admin channel and handles every WoW admin button, menu and form:
    /// the Raid Manager post, each event's control panel, and the move, swap and bench buttons on the admin raid posts.
    /// Every click needs the Manage Server permission, and every reply is only visible to the admin who clicked.
    /// </summary>
    public class WowAdminMonitor : IWowAdminMonitor
    {
        private readonly DiscordSocketClient client;
        private readonly IRaidSplitConfiguration config;
        private readonly ISplitDataStore splitDataStore;
        private readonly IWowAdminMessageBuilder adminMessageBuilder;
        private readonly IServiceScopeFactory scopeFactory;

        public WowAdminMonitor(
            DiscordSocketClient client,
            IRaidSplitConfiguration config,
            ISplitDataStore splitDataStore,
            IWowAdminMessageBuilder adminMessageBuilder,
            IServiceScopeFactory scopeFactory)
        {
            this.client = client;
            this.config = config;
            this.splitDataStore = splitDataStore;
            this.adminMessageBuilder = adminMessageBuilder;
            this.scopeFactory = scopeFactory;
        }

        public void Initialize()
        {
            client.Ready += postManagerEverywhere;
            client.JoinedGuild += postManager;
            client.ButtonExecuted += buttonClicked;
            client.SelectMenuExecuted += menuPicked;
            client.ModalSubmitted += formSubmitted;
        }

        private async Task postManagerEverywhere()
        {
            foreach (var guild in client.Guilds)
            {
                await postManager(guild);
            }
        }

        // Refreshes the existing post so text and button changes reach it after an update; posts and pins a new one if it's gone.
        private async Task postManager(SocketGuild guild)
        {
            try
            {
                using var scope = scopeFactory.CreateScope();
                var textCommunicator = scope.ServiceProvider.GetRequiredService<ITextCommunicator>();
                if (splitDataStore.WowManagerMessages.TryGetValue(guild.Id, out var existing) && await tryUpdateManager(textCommunicator, guild, existing))
                    return;

                var channel = guild.TextChannels.FirstOrDefault(x => x.Name == config.Settings.AdminChannel);
                if (channel == null)
                {
                    Console.WriteLine($"{DateTime.Now} - No {config.Settings.AdminChannel} channel in {guild.Name}, so there's no Raid Manager post there.");
                    return;
                }

                var posted = await textCommunicator.SendMessage(guild.Id, channel.Id, adminMessageBuilder.BuildManagerMessage(), adminMessageBuilder.BuildManagerButtons());
                splitDataStore.WowManagerMessages[guild.Id] = posted.ConvertToMessageDetail();
                splitDataStore.SaveChanges();
                await tryPin(posted);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"{DateTime.Now} - Error posting the Raid Manager in {guild.Name}: {ex.Message}");
            }
        }

        private async Task<bool> tryUpdateManager(ITextCommunicator textCommunicator, SocketGuild guild, MessageDetail existing)
        {
            try
            {
                await textCommunicator.UpdateMessage(guild.Id, existing.ChannelID, existing.MessageID,
                    adminMessageBuilder.BuildManagerMessage(), adminMessageBuilder.BuildManagerButtons());
                return guild.GetTextChannel(existing.ChannelID) != null;
            }
            catch (Exception)
            {
                // Deleted by hand; a new one gets posted.
                return false;
            }
        }

        private async Task tryPin(IUserMessage message)
        {
            try
            {
                await message.PinAsync();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"{DateTime.Now} - Couldn't pin the Raid Manager post (the bot needs Manage Messages): {ex.Message}");
            }
        }

        private async Task buttonClicked(SocketMessageComponent component)
        {
            if (!WowAdminComponentID.TryParse(component.Data.CustomId, out var componentID))
                return;

            await runAsAdmin(component, componentID, async scope =>
            {
                switch (componentID.Action)
                {
                    case WowAdminComponentID.ACTION_CREATE_EVENT:
                        await component.RespondWithModalAsync(adminMessageBuilder.BuildCreateEventForm());
                        return;
                    case WowAdminComponentID.ACTION_BUDDIES:
                        var buddies = scope.ServiceProvider.GetRequiredService<IWowGroupAdmin>().ViewBuddies();
                        await component.RespondAsync(trim(buddies.Message), components: adminMessageBuilder.BuildBuddiesButtons().Build(), ephemeral: true);
                        return;
                    case WowAdminComponentID.ACTION_PRESPLITS:
                        var preSplits = scope.ServiceProvider.GetRequiredService<IWowGroupAdmin>().ViewPreSplits();
                        await component.RespondAsync(trim(preSplits.Message), components: adminMessageBuilder.BuildPreSplitButtons().Build(), ephemeral: true);
                        return;
                    case WowAdminComponentID.ACTION_SET_BUDDIES:
                    case WowAdminComponentID.ACTION_REMOVE_BUDDIES:
                    case WowAdminComponentID.ACTION_CREATE_PRESPLIT:
                    case WowAdminComponentID.ACTION_DELETE_PRESPLIT:
                    case WowAdminComponentID.ACTION_ADD_TO_PRESPLIT:
                    case WowAdminComponentID.ACTION_REMOVE_FROM_PRESPLIT:
                        await component.RespondWithModalAsync(adminMessageBuilder.BuildGroupForm(componentID.Action));
                        return;
                }

                var raidEvent = findEvent(componentID, component.GuildId);
                if (raidEvent == null)
                {
                    await component.RespondAsync("That event is over or was cancelled.", ephemeral: true);
                    return;
                }

                await eventButtonClicked(component, componentID, raidEvent, scope);
            });
        }

        private async Task eventButtonClicked(SocketMessageComponent component, WowAdminComponentID componentID, RaidEvent raidEvent, IServiceScope scope)
        {
            var orchestrator = scope.ServiceProvider.GetRequiredService<IWowRaidOrchestrator>();
            switch (componentID.Action)
            {
                case WowAdminComponentID.ACTION_RAID_SETTINGS:
                    await component.RespondWithModalAsync(adminMessageBuilder.BuildRaidSettingsForm(raidEvent));
                    break;
                case WowAdminComponentID.ACTION_ADD_ITEM_NEED:
                    await component.RespondWithModalAsync(adminMessageBuilder.BuildItemNeedForm(raidEvent, false));
                    break;
                case WowAdminComponentID.ACTION_REMOVE_ITEM_NEED:
                    await component.RespondWithModalAsync(adminMessageBuilder.BuildItemNeedForm(raidEvent, true));
                    break;
                case WowAdminComponentID.ACTION_PREVIEW when raidEvent.WowPreviewDT != null:
                    await confirm(component, raidEvent, WowAdminComponentID.ACTION_CONFIRM_PREVIEW, "Yes, re-split",
                        "Re-splitting rebuilds every raid from scratch and throws away any moves or swaps. Continue?");
                    break;
                case WowAdminComponentID.ACTION_PREVIEW:
                    await runAndReply(component, () => orchestrator.Preview(raidEvent));
                    break;
                case WowAdminComponentID.ACTION_CONFIRM_PREVIEW:
                    await runAndReplaceConfirm(component, () => orchestrator.Preview(raidEvent));
                    break;
                case WowAdminComponentID.ACTION_FINALIZE:
                    await runAndReply(component, () => orchestrator.Finalize(raidEvent));
                    break;
                case WowAdminComponentID.ACTION_REOPEN:
                    await runAndReply(component, () => orchestrator.Open(raidEvent));
                    break;
                case WowAdminComponentID.ACTION_CANCEL:
                    await confirm(component, raidEvent, WowAdminComponentID.ACTION_CONFIRM_CANCEL, "Yes, cancel it",
                        $"Cancelling {raidEvent.EventName} deletes the event and all of its posts. This can't be undone. Continue?");
                    break;
                case WowAdminComponentID.ACTION_CONFIRM_CANCEL:
                    await runAndReplaceConfirm(component, () => orchestrator.Cancel(raidEvent));
                    break;
                case WowAdminComponentID.ACTION_MOVE_HERE:
                case WowAdminComponentID.ACTION_SEND_TO_BENCH:
                case WowAdminComponentID.ACTION_SWAP:
                    var picker = buildPicker(raidEvent, componentID.Action, componentID.RaidNumber, null, null);
                    await component.RespondAsync(picker.Prompt, components: picker.Menu.Build(), ephemeral: true);
                    break;
            }
        }

        private async Task confirm(SocketMessageComponent component, RaidEvent raidEvent, string confirmAction, string label, string question)
        {
            await component.RespondAsync(question, components: adminMessageBuilder.BuildConfirmButton(confirmAction, raidEvent, label).Build(), ephemeral: true);
        }

        // Previews and refreshes edit several posts, which can take longer than Discord's three seconds to answer a click.
        private async Task runAndReply(SocketMessageComponent component, Func<Task<(bool WasSuccessful, string Message)>> action)
        {
            await component.DeferLoadingAsync(ephemeral: true);
            var result = await action();
            await component.FollowupAsync(trim(result.Message), ephemeral: true);
        }

        // Swaps the confirm question for the result, so the confirm button can't be pressed twice.
        private async Task runAndReplaceConfirm(SocketMessageComponent component, Func<Task<(bool WasSuccessful, string Message)>> action)
        {
            await component.DeferAsync();
            var result = await action();
            await component.ModifyOriginalResponseAsync(message =>
            {
                message.Content = trim(result.Message);
                message.Components = new ComponentBuilder().Build();
            });
        }

        private async Task menuPicked(SocketMessageComponent component)
        {
            if (!WowAdminComponentID.TryParse(component.Data.CustomId, out var componentID))
                return;

            await runAsAdmin(component, componentID, async scope =>
            {
                var raidEvent = findEvent(componentID, component.GuildId);
                if (raidEvent == null)
                {
                    await replaceMenu(component, "That event is over or was cancelled.", new ComponentBuilder());
                    return;
                }

                var picked = component.Data.Values.FirstOrDefault();
                if (componentID.Action == WowAdminComponentID.ACTION_SWAP_RAID)
                {
                    var partnerRaid = int.TryParse(picked, out var raidNumber) ? raidNumber : WowRaidEditor.BENCH;
                    var partnerPicker = buildPicker(raidEvent, WowAdminComponentID.ACTION_SWAP_WITH, partnerRaid, componentID.CharacterName, null);
                    await replaceMenu(component, partnerPicker.Prompt, partnerPicker.Menu);
                    return;
                }

                if (componentID.IsRoleMenu)
                {
                    var role = Enum.TryParse<RaidRoles>(picked, out var parsedRole) ? parsedRole : (RaidRoles?)null;
                    var picker = buildPicker(raidEvent, componentID.Step, componentID.RaidNumber, componentID.CharacterName, role);
                    await replaceMenu(component, picker.Prompt, picker.Menu);
                    return;
                }

                await characterPicked(component, componentID, raidEvent, picked, scope.ServiceProvider.GetRequiredService<IWowRaidOrchestrator>());
            });
        }

        private async Task characterPicked(SocketMessageComponent component, WowAdminComponentID componentID, RaidEvent raidEvent, string characterName,
            IWowRaidOrchestrator orchestrator)
        {
            if (componentID.Step == WowAdminComponentID.ACTION_SWAP)
            {
                var swapStep = buildSwapRaidPicker(raidEvent, componentID.RaidNumber, characterName);
                await replaceMenu(component, swapStep.Prompt, swapStep.Menu);
                return;
            }

            await component.DeferAsync();
            (bool WasSuccessful, string Message) result = componentID.Step switch
            {
                WowAdminComponentID.ACTION_MOVE_HERE => await orchestrator.Move(raidEvent, characterName, componentID.RaidNumber),
                WowAdminComponentID.ACTION_SEND_TO_BENCH => await orchestrator.Move(raidEvent, characterName, WowRaidEditor.BENCH),
                WowAdminComponentID.ACTION_SWAP_WITH => await orchestrator.Swap(raidEvent, componentID.CharacterName, characterName),
                _ => (false, "I don't know that step."),
            };

            await component.ModifyOriginalResponseAsync(message =>
            {
                message.Content = trim(result.Message);
                message.Components = new ComponentBuilder().Build();
            });
        }

        // Asks which raid the swap partner is in, or goes straight to the people when there's only one place they can be.
        private (string Prompt, ComponentBuilder Menu) buildSwapRaidPicker(RaidEvent raidEvent, int fromRaidNumber, string firstCharacterName)
        {
            var raids = WowAdminCandidates.SwapRaids(raidEvent, fromRaidNumber);
            if (!raids.Any())
                return ("There's no one in another raid or on the bench to swap with.", new ComponentBuilder());

            if (raids.Count == 1)
                return buildPicker(raidEvent, WowAdminComponentID.ACTION_SWAP_WITH, raids[0].RaidNumber, firstCharacterName, null);

            return ($"Which raid is {firstCharacterName}'s swap partner in?",
                adminMessageBuilder.BuildSwapRaidPicker(raidEvent, fromRaidNumber, firstCharacterName, raids));
        }

        // Discord menus hold 25 options, so a long list asks for a role first.
        private (string Prompt, ComponentBuilder Menu) buildPicker(RaidEvent raidEvent, string step, int raidNumber, string firstCharacterName, RaidRoles? role)
        {
            var candidates = WowAdminCandidates.For(raidEvent, step, raidNumber);
            if (role != null)
                candidates = candidates.Where(x => x.Signup.Role == role).ToList();

            if (!candidates.Any())
                return ("There's no one to pick.", new ComponentBuilder());

            if (role == null && candidates.Count > WowAdminMessageBuilder.MAX_MENU_OPTIONS)
                return ($"{adminMessageBuilder.BuildPickerPrompt(step, raidNumber, firstCharacterName, 0)} Pick a role first.",
                    adminMessageBuilder.BuildRolePicker(raidEvent, step, raidNumber, firstCharacterName, candidates));

            return (adminMessageBuilder.BuildPickerPrompt(step, raidNumber, firstCharacterName, candidates.Count),
                adminMessageBuilder.BuildCharacterPicker(raidEvent, step, raidNumber, firstCharacterName, candidates));
        }

        private async Task replaceMenu(SocketMessageComponent component, string content, ComponentBuilder menu)
        {
            await component.UpdateAsync(message =>
            {
                message.Content = content;
                message.Components = menu.Build();
            });
        }

        private async Task formSubmitted(SocketModal modal)
        {
            if (!WowAdminComponentID.TryParse(modal.Data.CustomId, out var componentID))
                return;

            await runAsAdmin(modal, componentID, async scope =>
            {
                await modal.DeferAsync(ephemeral: true);
                var result = await runForm(modal, componentID, scope);
                await modal.FollowupAsync(trim(result.Message), ephemeral: true);
            });
        }

        private async Task<(bool WasSuccessful, string Message)> runForm(SocketModal modal, WowAdminComponentID componentID, IServiceScope scope)
        {
            var groupAdmin = scope.ServiceProvider.GetRequiredService<IWowGroupAdmin>();
            var name = formValue(modal, WowAdminMessageBuilder.NAME_INPUT_ID);
            var characters = formValue(modal, WowAdminMessageBuilder.CHARACTERS_INPUT_ID);

            switch (componentID.Action)
            {
                case WowAdminComponentID.ACTION_CREATE_EVENT_FORM:
                    return await createEvent(modal, scope);
                case WowAdminComponentID.ACTION_SET_BUDDIES:
                    return groupAdmin.SetBuddies(characters);
                case WowAdminComponentID.ACTION_REMOVE_BUDDIES:
                    return groupAdmin.RemoveBuddies(characters);
                case WowAdminComponentID.ACTION_CREATE_PRESPLIT:
                    return groupAdmin.CreatePreSplit(name);
                case WowAdminComponentID.ACTION_DELETE_PRESPLIT:
                    return groupAdmin.DeletePreSplit(name);
                case WowAdminComponentID.ACTION_ADD_TO_PRESPLIT:
                    return groupAdmin.AddToPreSplit(name, characters);
                case WowAdminComponentID.ACTION_REMOVE_FROM_PRESPLIT:
                    return groupAdmin.RemoveFromPreSplit(name, characters);
            }

            var raidEvent = findEvent(componentID, modal.GuildId);
            if (raidEvent == null)
                return (false, "That event is over or was cancelled.");

            var item = formValue(modal, WowAdminMessageBuilder.ITEM_INPUT_ID);
            var itemNeeds = scope.ServiceProvider.GetRequiredService<IWowItemNeeds>();
            return componentID.Action switch
            {
                WowAdminComponentID.ACTION_RAID_SETTINGS => await setRaidSettings(modal, raidEvent, scope),
                WowAdminComponentID.ACTION_ADD_ITEM_NEED => itemNeeds.Add(raidEvent, item, characters),
                WowAdminComponentID.ACTION_REMOVE_ITEM_NEED => itemNeeds.Remove(raidEvent, item, string.IsNullOrWhiteSpace(characters) ? null : characters),
                _ => (false, "I don't know that form."),
            };
        }

        private async Task<(bool WasSuccessful, string Message)> createEvent(SocketModal modal, IServiceScope scope)
        {
            var guild = client.GetGuild(modal.GuildId ?? 0);
            if (guild == null)
                return (false, "Use this in a server channel.");

            var sizeText = formValue(modal, WowAdminMessageBuilder.RAID_SIZE_INPUT_ID);
            if (!int.TryParse(sizeText, out var raidSize))
                return (false, $"Raid size must be a number, not {sizeText}.");

            return await scope.ServiceProvider.GetRequiredService<IWowEventCreator>().CreateEvent(guild, modal.User as IGuildUser,
                formValue(modal, WowAdminMessageBuilder.NAME_INPUT_ID), formValue(modal, WowAdminMessageBuilder.DATE_INPUT_ID), raidSize);
        }

        private async Task<(bool WasSuccessful, string Message)> setRaidSettings(SocketModal modal, RaidEvent raidEvent, IServiceScope scope)
        {
            if (!int.TryParse(formValue(modal, WowAdminMessageBuilder.RAID_SIZE_INPUT_ID), out var raidSize)
                || !int.TryParse(formValue(modal, WowAdminMessageBuilder.TANKS_INPUT_ID), out var tanks)
                || !int.TryParse(formValue(modal, WowAdminMessageBuilder.HEALERS_INPUT_ID), out var healers))
                return (false, "Raid size, tanks and healers must be numbers.");

            return await scope.ServiceProvider.GetRequiredService<IWowRaidOrchestrator>().SetRaidSettings(raidEvent, raidSize, tanks, healers);
        }

        private string formValue(SocketModal modal, string inputID)
        {
            return modal.Data.Components.FirstOrDefault(x => x.CustomId == inputID)?.Value?.Trim();
        }

        private async Task runAsAdmin(SocketInteraction interaction, WowAdminComponentID componentID, Func<IServiceScope, Task> action)
        {
            try
            {
                using var scope = scopeFactory.CreateScope();
                var permission = scope.ServiceProvider.GetRequiredService<IPermissionChecker>().CheckManagerPermissions(interaction.User as IGuildUser, componentID.Action);
                if (!permission.HasPremission)
                {
                    await interaction.RespondAsync(permission.Message, ephemeral: true);
                    return;
                }

                await action(scope);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"{DateTime.Now} - Error handling WoW admin {componentID.Action}: {ex.Message}{Environment.NewLine}{ex.StackTrace}");
                var reply = "Something went wrong. Please check the bot's log.";
                if (interaction.HasResponded)
                    await interaction.FollowupAsync(reply, ephemeral: true);
                else
                    await interaction.RespondAsync(reply, ephemeral: true);
            }
        }

        // Only events on the server that was clicked, so one server's buttons can't touch another's events.
        private RaidEvent findEvent(WowAdminComponentID componentID, ulong? guildID)
        {
            if (splitDataStore.Events.TryGetValue(componentID.EventID, out var raidEvent) && raidEvent.GuildID == guildID && raidEvent.ExpirationDT >= DateTime.Now)
                return raidEvent;

            return null;
        }

        private static string trim(string message)
        {
            const int MAX_REPLY_LENGTH = 1900;
            return message.Length <= MAX_REPLY_LENGTH ? message : message.Substring(0, MAX_REPLY_LENGTH) + "...";
        }
    }
}
