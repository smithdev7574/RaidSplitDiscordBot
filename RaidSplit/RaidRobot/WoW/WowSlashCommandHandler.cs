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
        public const string SET_ROLE_MINIMUMS_COMMAND = "setroleminimums";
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
                SET_ROLE_MINIMUMS_COMMAND => await setRoleMinimums(scope, command, raidEvent),
                PREVIEW_EVENT_COMMAND => await orchestrator.Preview(raidEvent),
                MOVE_COMMAND => await orchestrator.Move(raidEvent, getOption(command, CHARACTER_ARGUMENT), getNumber(command, RAID_ARGUMENT)),
                SWAP_COMMAND => await orchestrator.Swap(raidEvent, getOption(command, CHARACTER_ARGUMENT), getOption(command, OTHER_CHARACTER_ARGUMENT)),
                FINALIZE_EVENT_COMMAND => await orchestrator.Finalize(raidEvent),
                OPEN_EVENT_COMMAND => await orchestrator.Open(raidEvent),
                CANCEL_EVENT_COMMAND => await orchestrator.Cancel(raidEvent),
                NEEDS_ITEM_COMMAND => itemNeeds.Add(raidEvent, getOption(command, ITEM_ARGUMENT), getOption(command, CHARACTERS_ARGUMENT)),
                REMOVE_ITEM_NEED_COMMAND => itemNeeds.Remove(raidEvent, getOption(command, ITEM_ARGUMENT), getOption(command, CHARACTERS_ARGUMENT)),
                _ => (false, $"I don't know the command {command.Data.Name}."),
            };
        }

        private async Task<(bool WasSuccessful, string Message)> createEvent(IServiceScope scope, SocketSlashCommand command)
        {
            var guild = client.GetGuild(command.GuildId ?? 0);
            if (guild == null)
                return (false, "Run this command in a server channel.");

            var dateText = getOption(command, DATE_ARGUMENT);
            if (!DateTime.TryParse(dateText, out var raidTime))
                return (false, $"I can't read the date {dateText}. Try something like 12/5/26 8:00 PM.");

            return await scope.ServiceProvider.GetRequiredService<IWowEventCreator>()
                .CreateEvent(guild, command.User as IGuildUser, getOption(command, EVENT_NAME_ARGUMENT), raidTime, getNumber(command, RAID_SIZE_ARGUMENT));
        }

        private async Task<(bool WasSuccessful, string Message)> setRoleMinimums(IServiceScope scope, SocketSlashCommand command, RaidEvent raidEvent)
        {
            var result = scope.ServiceProvider.GetRequiredService<IWowSignupService>()
                .SetRoleMinimums(raidEvent, getNumber(command, TANKS_ARGUMENT), getNumber(command, HEALERS_ARGUMENT));
            if (!result.WasSuccessful)
                return result;

            await scope.ServiceProvider.GetRequiredService<IWowEventCreator>().UpdateAttendeeMessage(raidEvent);
            if (raidEvent.WowPreviewDT != null)
            {
                await scope.ServiceProvider.GetRequiredService<IWowRaidOrchestrator>().RefreshAnnouncements(raidEvent);
                return (true, $"{result.Message} Run /{PREVIEW_EVENT_COMMAND} again to rebuild the raids with them.");
            }

            return result;
        }

        private (bool WasSuccessful, string Message) buddies(IServiceScope scope, SocketSlashCommand command)
        {
            var rosterOrchestrator = scope.ServiceProvider.GetRequiredService<IRosterOrchestrator>();
            var characters = getOption(command, CHARACTERS_ARGUMENT);

            switch (getSubCommand(command))
            {
                case SET_SUBCOMMAND:
                    var unknown = unknownCharacters(scope, characters);
                    if (unknown.Any())
                        return (false, $"I don't know these characters: {string.Join(", ", unknown)}.");

                    rosterOrchestrator.SetBuddies(characters);
                    break;
                case REMOVE_SUBCOMMAND:
                    rosterOrchestrator.RemoveBuddies(characters);
                    break;
            }

            var groups = rosterOrchestrator.GetBuddies();
            return (true, string.IsNullOrWhiteSpace(groups) ? "There are no buddy groups." : groups);
        }

        private (bool WasSuccessful, string Message) preSplit(IServiceScope scope, SocketSlashCommand command)
        {
            var preSplitOrchestrator = scope.ServiceProvider.GetRequiredService<IPreSplitOrchestrator>();
            var splitDataStore = scope.ServiceProvider.GetRequiredService<ISplitDataStore>();
            var name = getOption(command, PRESPLIT_NAME_ARGUMENT);
            var characters = getOption(command, CHARACTERS_ARGUMENT);
            var existing = splitDataStore.PreSplits.Values.FirstOrDefault(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase));

            var subCommand = getSubCommand(command);
            if (subCommand == VIEW_SUBCOMMAND)
            {
                var all = splitDataStore.PreSplits.Values.OrderBy(x => x.Name).Select(describePreSplit).ToList();
                return (true, all.Any() ? string.Join(Environment.NewLine, all) : "There are no pre-splits.");
            }

            if (subCommand == CREATE_SUBCOMMAND)
            {
                if (existing != null)
                    return (false, $"There is already a pre-split named {existing.Name}.");

                preSplitOrchestrator.CreatePreSplit(name);
                return (true, $"Created pre-split {name}. Use /{PRESPLIT_COMMAND} {ADD_SUBCOMMAND} to add characters.");
            }

            if (existing == null)
                return (false, $"I can't find a pre-split named {name}.");

            switch (subCommand)
            {
                case DELETE_SUBCOMMAND:
                    return (true, preSplitOrchestrator.RemovePreSplit(existing.Name));
                case ADD_SUBCOMMAND:
                    var unknown = unknownCharacters(scope, characters);
                    preSplitOrchestrator.AddCharacters(existing.Name, characters);
                    var added = describePreSplit(existing);
                    return (true, unknown.Any() ? $"{added}{Environment.NewLine}Skipped, not in the roster: {string.Join(", ", unknown)}" : added);
                case REMOVE_SUBCOMMAND:
                    preSplitOrchestrator.RemoveCharacters(existing.Name, characters);
                    return (true, describePreSplit(existing));
            }

            return (false, $"I don't know /{PRESPLIT_COMMAND} {subCommand}.");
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
                    PRESPLIT_NAME_ARGUMENT => scope.ServiceProvider.GetRequiredService<ISplitDataStore>().PreSplits.Values.Select(x => x.Name),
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

        private List<string> unknownCharacters(IServiceScope scope, string characterNames)
        {
            var roster = scope.ServiceProvider.GetRequiredService<ISplitDataStore>().Roster.Values;
            return (characterNames ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Where(name => !roster.Any(x => string.Equals(x.CharacterName, name, StringComparison.OrdinalIgnoreCase)))
                .ToList();
        }

        private string describePreSplit(PreSplit preSplit)
        {
            var characters = preSplit.Characters.Any() ? string.Join(", ", preSplit.Characters) : "no characters yet";
            return $"**{preSplit.Name}**: {characters}";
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
