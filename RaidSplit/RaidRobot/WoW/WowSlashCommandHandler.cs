using Discord;
using Discord.Net;
using Discord.WebSocket;
using Microsoft.Extensions.DependencyInjection;
using RaidRobot.Users;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace RaidRobot.WoW
{
    /// <summary>
    /// Registers the WoW Forever slash commands on each server when the bot connects, and runs them.
    /// </summary>
    public class WowSlashCommandHandler : IWowSlashCommandHandler
    {
        public const string CREATE_EVENT_COMMAND = "createevent";
        public const string SET_ROLE_MINIMUMS_COMMAND = "setroleminimums";
        public const string EVENT_NAME_ARGUMENT = "eventname";
        public const string RAID_SIZE_ARGUMENT = "raidsize";
        public const string DATE_ARGUMENT = "date";
        public const string TANKS_ARGUMENT = "tanks";
        public const string HEALERS_ARGUMENT = "healers";

        private const int MAX_AUTOCOMPLETE_RESULTS = 25;

        private readonly DiscordSocketClient client;
        private readonly IServiceScopeFactory scopeFactory;

        public WowSlashCommandHandler(DiscordSocketClient client, IServiceScopeFactory scopeFactory)
        {
            this.client = client;
            this.scopeFactory = scopeFactory;
        }

        public void Initialize()
        {
            client.Ready += registerCommands;
            client.SlashCommandExecuted += handleCommand;
            client.AutocompleteExecuted += handleAutocomplete;
        }

        private async Task registerCommands()
        {
            var createEventCommand = new SlashCommandBuilder()
                .WithName(CREATE_EVENT_COMMAND)
                .WithDescription("Creates a raid event and posts the signup buttons.")
                .AddOption(EVENT_NAME_ARGUMENT, ApplicationCommandOptionType.String, "The event name, for example MC.", isRequired: true)
                .AddOption(new SlashCommandOptionBuilder()
                    .WithName(RAID_SIZE_ARGUMENT)
                    .WithDescription("How many people are in each raid.")
                    .WithRequired(true)
                    .WithType(ApplicationCommandOptionType.Integer)
                    .WithMinValue(1)
                    .WithMaxValue(Constants.MAX_RAID_SIZE))
                .AddOption(DATE_ARGUMENT, ApplicationCommandOptionType.String, "When the raid starts, for example 12/5/26 8:00 PM.", isRequired: true);

            var setRoleMinimumsCommand = new SlashCommandBuilder()
                .WithName(SET_ROLE_MINIMUMS_COMMAND)
                .WithDescription("Changes the minimum tanks and healers each raid needs for an event.")
                .AddOption(new SlashCommandOptionBuilder()
                    .WithName(EVENT_NAME_ARGUMENT)
                    .WithDescription("The event to change.")
                    .WithRequired(true)
                    .WithType(ApplicationCommandOptionType.String)
                    .WithAutocomplete(true))
                .AddOption(minimumOption(TANKS_ARGUMENT, "Minimum tanks per raid."))
                .AddOption(minimumOption(HEALERS_ARGUMENT, "Minimum healers per raid."));

            foreach (var guild in client.Guilds)
            {
                try
                {
                    await guild.BulkOverwriteApplicationCommandAsync(new ApplicationCommandProperties[]
                    {
                        createEventCommand.Build(),
                        setRoleMinimumsCommand.Build(),
                    });
                }
                catch (HttpException ex)
                {
                    Console.WriteLine($"{DateTime.Now} - Error registering slash commands for {guild.Name}: {ex.Message}");
                }
            }
        }

        private SlashCommandOptionBuilder minimumOption(string name, string description)
        {
            return new SlashCommandOptionBuilder()
                .WithName(name)
                .WithDescription(description)
                .WithRequired(true)
                .WithType(ApplicationCommandOptionType.Integer)
                .WithMinValue(0)
                .WithMaxValue(Constants.MAX_RAID_SIZE);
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

                (bool WasSuccessful, string Message) result = command.Data.Name switch
                {
                    CREATE_EVENT_COMMAND => await createEvent(scope, command),
                    SET_ROLE_MINIMUMS_COMMAND => await setRoleMinimums(scope, command),
                    _ => (false, $"I don't know the command {command.Data.Name}."),
                };

                await command.FollowupAsync(result.Message, ephemeral: true);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"{DateTime.Now} - Error running /{command.Data.Name}: {ex.Message}{Environment.NewLine}{ex.StackTrace}");
                await command.FollowupAsync("Something went wrong. Please let an admin know.", ephemeral: true);
            }
        }

        private async Task<(bool WasSuccessful, string Message)> createEvent(IServiceScope scope, SocketSlashCommand command)
        {
            var guild = client.GetGuild(command.GuildId ?? 0);
            if (guild == null)
                return (false, "Run this command in a server channel.");

            var eventName = getOption(command, EVENT_NAME_ARGUMENT);
            var dateText = getOption(command, DATE_ARGUMENT);
            if (!DateTime.TryParse(dateText, out var raidTime))
                return (false, $"I can't read the date {dateText}. Try something like 12/5/26 8:00 PM.");

            if (!int.TryParse(getOption(command, RAID_SIZE_ARGUMENT), out var raidSize))
                return (false, "Raid size must be a whole number.");

            return await scope.ServiceProvider.GetRequiredService<IWowEventCreator>().CreateEvent(guild, command.User as IGuildUser, eventName, raidTime, raidSize);
        }

        private async Task<(bool WasSuccessful, string Message)> setRoleMinimums(IServiceScope scope, SocketSlashCommand command)
        {
            var eventCreator = scope.ServiceProvider.GetRequiredService<IWowEventCreator>();
            var eventName = getOption(command, EVENT_NAME_ARGUMENT);
            var raidEvent = eventCreator.FindActiveEvent(command.GuildId ?? 0, eventName);
            if (raidEvent == null)
                return (false, $"I can't find an active event named {eventName}.");

            // Discord enforces whole numbers in range; this catches anything that gets past it.
            if (!int.TryParse(getOption(command, TANKS_ARGUMENT), out var minTanks) || !int.TryParse(getOption(command, HEALERS_ARGUMENT), out var minHealers))
                return (false, "Tanks and healers must be whole numbers.");

            var result = scope.ServiceProvider.GetRequiredService<IWowSignupService>().SetRoleMinimums(raidEvent, minTanks, minHealers);
            if (result.WasSuccessful)
                await eventCreator.UpdateAttendeeMessage(raidEvent);

            return result;
        }

        private async Task handleAutocomplete(SocketAutocompleteInteraction interaction)
        {
            try
            {
                if (interaction.Data.Current.Name != EVENT_NAME_ARGUMENT)
                    return;

                using var scope = scopeFactory.CreateScope();
                var typed = interaction.Data.Current.Value?.ToString() ?? string.Empty;
                var matches = scope.ServiceProvider.GetRequiredService<IWowEventCreator>().GetActiveEvents(interaction.GuildId ?? 0)
                    .Where(x => x.EventName.Contains(typed, StringComparison.OrdinalIgnoreCase))
                    .Take(MAX_AUTOCOMPLETE_RESULTS)
                    .Select(x => new AutocompleteResult(x.EventName, x.EventName));

                await interaction.RespondAsync(matches);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"{DateTime.Now} - Error with autocomplete: {ex.Message}");
            }
        }

        private string getOption(SocketSlashCommand command, string name)
        {
            return command.Data.Options.FirstOrDefault(x => x.Name == name)?.Value?.ToString();
        }
    }
}
