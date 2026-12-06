using Discord;
using Discord.Net;
using Discord.WebSocket;
using Microsoft.Extensions.DependencyInjection;
using RaidRobot.Data;
using RaidRobot.Data.Entities;
using RaidRobot.Logic;
using RaidRobot.Users;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace RaidRobot.WoW
{
    /// <summary>
    /// Registers the WoW Forever slash commands on each server when the bot connects, runs them, and fills in their autocomplete suggestions.
    /// </summary>
    public class WowSlashCommandHandler : IWowSlashCommandHandler
    {
        public const string CREATE_EVENT_COMMAND = "createevent";
        public const string SET_RAID_SETTINGS_COMMAND = "setraidsettings";
        public const string PREVIEW_EVENT_COMMAND = "previewevent";
        public const string MOVE_COMMAND = "move";
        public const string SWAP_COMMAND = "swap";
        public const string FINALIZE_EVENT_COMMAND = "finalizeevent";
        public const string OPEN_EVENT_COMMAND = "openevent";
        public const string CANCEL_EVENT_COMMAND = "cancelevent";
        public const string NEEDS_ITEM_COMMAND = "needsitem";
        public const string REMOVE_ITEM_NEED_COMMAND = "removeitemneed";
        public const string BUDDIES_COMMAND = "buddies";
        public const string PRESPLIT_COMMAND = "presplit";
        public const string SIMULATE_SIGNUPS_COMMAND = "simulatesignups";

        public const string CREATE_SUBCOMMAND = "create";
        public const string DELETE_SUBCOMMAND = "delete";
        public const string SET_SUBCOMMAND = "set";
        public const string ADD_SUBCOMMAND = "add";
        public const string REMOVE_SUBCOMMAND = "remove";
        public const string VIEW_SUBCOMMAND = "view";

        public const string EVENT_NAME_ARGUMENT = "eventname";
        public const string RAID_SIZE_ARGUMENT = "raidsize";
        public const string DATE_ARGUMENT = "date";
        public const string TANKS_ARGUMENT = "tanks";
        public const string HEALERS_ARGUMENT = "healers";
        public const string CHARACTER_ARGUMENT = "character";
        public const string OTHER_CHARACTER_ARGUMENT = "othercharacter";
        public const string CHARACTERS_ARGUMENT = "characters";
        public const string RAID_ARGUMENT = "raid";
        public const string ITEM_ARGUMENT = "item";
        public const string PRESPLIT_NAME_ARGUMENT = "name";
        public const string COUNT_ARGUMENT = "count";

        private const int MAX_AUTOCOMPLETE_RESULTS = 25;
        private const int MAX_REPLY_LENGTH = 1900;

        private readonly DiscordSocketClient client;
        private readonly IServiceScopeFactory scopeFactory;

        public WowSlashCommandHandler(DiscordSocketClient client, IServiceScopeFactory scopeFactory)
        {
            this.client = client;
            this.scopeFactory = scopeFactory;
        }

        public void Initialize()
        {
            client.Ready += registerCommandsEverywhere;
            // Ready only covers servers the bot was already in, so register on servers it joins while running too.
            client.JoinedGuild += registerCommands;
            client.SlashCommandExecuted += handleCommand;
            client.AutocompleteExecuted += handleAutocomplete;
        }

        private async Task registerCommandsEverywhere()
        {
            foreach (var guild in client.Guilds)
            {
                await registerCommands(guild);
            }
        }

        private async Task registerCommands(SocketGuild guild)
        {
            try
            {
                await guild.BulkOverwriteApplicationCommandAsync(WowSlashCommandDefinitions.Build());
                Console.WriteLine($"{DateTime.Now} - Registered WoW slash commands for {guild.Name}.");
            }
            catch (HttpException ex)
            {
                Console.WriteLine($"{DateTime.Now} - Error registering slash commands for {guild.Name}: {ex.Message}");
            }
        }

        private async Task handleCommand(SocketSlashCommand command)
        {
            try
            {
                await command.DeferAsync(ephemeral: true);

                using var scope = scopeFactory.CreateScope();
                var permission = scope.ServiceProvider.GetRequiredService<IPermissionChecker>().CheckManagerPermissions(command.User as IGuildUser, command.Data.Name);
                if (!permission.HasPremission)
                {
                    await command.FollowupAsync(permission.Message, ephemeral: true);
                    return;
                }

                var result = await runCommand(scope, command);
                await command.FollowupAsync(trimForDiscord(result.Message), ephemeral: true);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"{DateTime.Now} - Error running /{command.Data.Name}: {ex.Message}{Environment.NewLine}{ex.StackTrace}");
                await command.FollowupAsync("Something went wrong. Please let an admin know.", ephemeral: true);
            }
        }

        private async Task<(bool WasSuccessful, string Message)> runCommand(IServiceScope scope, SocketSlashCommand command)
        {
            switch (command.Data.Name)
            {
                case CREATE_EVENT_COMMAND:
                    return await createEvent(scope, command);
                case BUDDIES_COMMAND:
                    return buddies(scope, command);
                case PRESPLIT_COMMAND:
                    return preSplit(scope, command);
            }

            var raidEvent = scope.ServiceProvider.GetRequiredService<IWowEventCreator>().FindActiveEvent(command.GuildId ?? 0, getOption(command, EVENT_NAME_ARGUMENT));
            if (raidEvent == null)
                return (false, $"I can't find an active event named {getOption(command, EVENT_NAME_ARGUMENT)}.");

            var orchestrator = scope.ServiceProvider.GetRequiredService<IWowRaidOrchestrator>();
            var itemNeeds = scope.ServiceProvider.GetRequiredService<IWowItemNeeds>();
            return command.Data.Name switch
            {
                SET_RAID_SETTINGS_COMMAND => await orchestrator.SetRaidSettings(raidEvent, getNumber(command, RAID_SIZE_ARGUMENT), getNumber(command, TANKS_ARGUMENT), getNumber(command, HEALERS_ARGUMENT)),
                PREVIEW_EVENT_COMMAND => await orchestrator.Preview(raidEvent),
                MOVE_COMMAND => await orchestrator.Move(raidEvent, getOption(command, CHARACTER_ARGUMENT), getNumber(command, RAID_ARGUMENT)),
                SWAP_COMMAND => await orchestrator.Swap(raidEvent, getOption(command, CHARACTER_ARGUMENT), getOption(command, OTHER_CHARACTER_ARGUMENT)),
                FINALIZE_EVENT_COMMAND => await orchestrator.Finalize(raidEvent),
                OPEN_EVENT_COMMAND => await orchestrator.Open(raidEvent),
                CANCEL_EVENT_COMMAND => await orchestrator.Cancel(raidEvent),
                NEEDS_ITEM_COMMAND => itemNeeds.Add(raidEvent, getOption(command, ITEM_ARGUMENT), getOption(command, CHARACTERS_ARGUMENT)),
                REMOVE_ITEM_NEED_COMMAND => itemNeeds.Remove(raidEvent, getOption(command, ITEM_ARGUMENT), getOption(command, CHARACTERS_ARGUMENT)),
                SIMULATE_SIGNUPS_COMMAND => await simulateSignups(scope, raidEvent, getNumber(command, COUNT_ARGUMENT)),
                _ => (false, $"I don't know the command {command.Data.Name}."),
            };
        }

        private async Task<(bool WasSuccessful, string Message)> simulateSignups(IServiceScope scope, RaidEvent raidEvent, int count)
        {
            var result = scope.ServiceProvider.GetRequiredService<IWowSignupSimulator>().SimulateSignups(raidEvent, count);

            // Same refresh as a real signup: the attendee list, then the panel and any raid and bench posts.
            await scope.ServiceProvider.GetRequiredService<IWowEventCreator>().UpdateAttendeeMessage(raidEvent);
            await scope.ServiceProvider.GetRequiredService<IWowRaidOrchestrator>().RefreshAnnouncements(raidEvent);
            return result;
        }

        private async Task<(bool WasSuccessful, string Message)> createEvent(IServiceScope scope, SocketSlashCommand command)
        {
            var guild = client.GetGuild(command.GuildId ?? 0);
            if (guild == null)
                return (false, "Run this command in a server channel.");

            return await scope.ServiceProvider.GetRequiredService<IWowEventCreator>()
                .CreateEvent(guild, command.User as IGuildUser, getOption(command, EVENT_NAME_ARGUMENT), getOption(command, DATE_ARGUMENT), getNumber(command, RAID_SIZE_ARGUMENT));
        }

        private (bool WasSuccessful, string Message) buddies(IServiceScope scope, SocketSlashCommand command)
        {
            var groupAdmin = scope.ServiceProvider.GetRequiredService<IWowGroupAdmin>();
            var characters = getOption(command, CHARACTERS_ARGUMENT);

            return getSubCommand(command) switch
            {
                SET_SUBCOMMAND => groupAdmin.SetBuddies(characters),
                REMOVE_SUBCOMMAND => groupAdmin.RemoveBuddies(characters),
                _ => groupAdmin.ViewBuddies(),
            };
        }

        private (bool WasSuccessful, string Message) preSplit(IServiceScope scope, SocketSlashCommand command)
        {
            var groupAdmin = scope.ServiceProvider.GetRequiredService<IWowGroupAdmin>();
            var name = getOption(command, PRESPLIT_NAME_ARGUMENT);
            var characters = getOption(command, CHARACTERS_ARGUMENT);

            return getSubCommand(command) switch
            {
                VIEW_SUBCOMMAND => groupAdmin.ViewPreSplits(),
                CREATE_SUBCOMMAND => groupAdmin.CreatePreSplit(name),
                DELETE_SUBCOMMAND => groupAdmin.DeletePreSplit(name),
                ADD_SUBCOMMAND => groupAdmin.AddToPreSplit(name, characters),
                REMOVE_SUBCOMMAND => groupAdmin.RemoveFromPreSplit(name, characters),
                var subCommand => (false, $"I don't know /{PRESPLIT_COMMAND} {subCommand}."),
            };
        }

        private async Task handleAutocomplete(SocketAutocompleteInteraction interaction)
        {
            try
            {
                using var scope = scopeFactory.CreateScope();
                var typed = interaction.Data.Current.Value?.ToString() ?? string.Empty;
                var choices = interaction.Data.Current.Name switch
                {
                    EVENT_NAME_ARGUMENT => eventNames(scope, interaction.GuildId ?? 0),
                    CHARACTER_ARGUMENT or OTHER_CHARACTER_ARGUMENT => signedUpCharacters(scope, interaction),
                    ITEM_ARGUMENT => eventItems(scope, interaction),
                    PRESPLIT_NAME_ARGUMENT => scope.ServiceProvider.GetRequiredService<IWowGroupAdmin>().PreSplitNames(),
                    _ => Enumerable.Empty<string>(),
                };

                var matches = choices
                    .Where(x => x.Contains(typed, StringComparison.OrdinalIgnoreCase))
                    .OrderBy(x => x)
                    .Take(MAX_AUTOCOMPLETE_RESULTS)
                    .Select(x => new AutocompleteResult(x, x));

                await interaction.RespondAsync(matches);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"{DateTime.Now} - Error with autocomplete: {ex.Message}");
            }
        }

        private IEnumerable<string> eventNames(IServiceScope scope, ulong guildID)
        {
            return scope.ServiceProvider.GetRequiredService<IWowEventCreator>().GetActiveEvents(guildID).Select(x => x.EventName);
        }

        private IEnumerable<string> signedUpCharacters(IServiceScope scope, SocketAutocompleteInteraction interaction)
        {
            var raidEvent = autocompleteEvent(scope, interaction);
            return raidEvent?.WowSignups.Values.Select(x => x.CharacterName) ?? Enumerable.Empty<string>();
        }

        private IEnumerable<string> eventItems(IServiceScope scope, SocketAutocompleteInteraction interaction)
        {
            var raidEvent = autocompleteEvent(scope, interaction);
            return raidEvent == null ? Enumerable.Empty<string>() : scope.ServiceProvider.GetRequiredService<IWowItemNeeds>().ItemsFor(raidEvent);
        }

        // The event the admin already picked in this command, so suggestions can come from it.
        private RaidEvent autocompleteEvent(IServiceScope scope, SocketAutocompleteInteraction interaction)
        {
            var eventName = interaction.Data.Options.FirstOrDefault(x => x.Name == EVENT_NAME_ARGUMENT)?.Value?.ToString();
            return scope.ServiceProvider.GetRequiredService<IWowEventCreator>().FindActiveEvent(interaction.GuildId ?? 0, eventName);
        }

        // Subcommands nest their options one level down, so look there when the command has one.
        private IEnumerable<SocketSlashCommandDataOption> getOptions(SocketSlashCommand command)
        {
            var first = command.Data.Options.FirstOrDefault();
            if (first?.Type == ApplicationCommandOptionType.SubCommand)
                return first.Options;

            return command.Data.Options;
        }

        private string getSubCommand(SocketSlashCommand command)
        {
            var first = command.Data.Options.FirstOrDefault();
            return first?.Type == ApplicationCommandOptionType.SubCommand ? first.Name : null;
        }

        private string getOption(SocketSlashCommand command, string name)
        {
            return getOptions(command).FirstOrDefault(x => x.Name == name)?.Value?.ToString();
        }

        // Discord enforces whole numbers in range for integer options, so this only guards against a missing value.
        private int getNumber(SocketSlashCommand command, string name)
        {
            return int.TryParse(getOption(command, name), out var number) ? number : 0;
        }

        private string trimForDiscord(string message)
        {
            return message.Length <= MAX_REPLY_LENGTH ? message : message.Substring(0, MAX_REPLY_LENGTH) + "...";
        }
    }
}
