using Discord;
using Discord.Commands;
using Discord.WebSocket;
using Microsoft.Extensions.DependencyInjection;
using RaidRobot.Data;
using RaidRobot.Infrastructure;
using RaidRobot.Logic;
using RaidRobot.Logic.Interfaces;
using RaidRobot.Messaging;
using RaidRobot.Messaging.Interfaces;
using RaidRobot.Users;
using RaidRobot.WoW;
using System;
using System.Security.Authentication.ExtendedProtection;
using System.Text;
using System.Threading.Tasks;

namespace RaidRobot
{
    class Program
    {
        private Configuration config;
        private DiscordSocketClient client;
        private CommandService commands;
        private IServiceProvider services;
        static void Main(string[] args) => new Program().start().GetAwaiter().GetResult();

        private async Task start()
        {
            config = new Configuration();
            client = new DiscordSocketClient(new DiscordSocketConfig()
            {
                GatewayIntents = GatewayIntents.All
            });
            commands = new CommandService();

            configureServices();

            client.Log += handleLog;
            await registerCommands();


            await client.LoginAsync(TokenType.Bot, config.Settings.Token);
            await client.StartAsync();

            if (config.Settings.Game == Games.WowForever)
            {
                var wowBotEmojis = services.GetRequiredService<IWowBotEmojis>();
                wowBotEmojis.Initialize(); //Uploads the Images folder's PNGs as the bot's emojis...

                var wowSignupMonitor = services.GetRequiredService<IWowSignupMonitor>();
                wowSignupMonitor.Initialize(); //WoW signups use buttons instead of reactions...

                var wowSlashCommands = services.GetRequiredService<IWowSlashCommandHandler>();
                wowSlashCommands.Initialize(); //Registers and runs the WoW slash commands...

                var wowAdminMonitor = services.GetRequiredService<IWowAdminMonitor>();
                wowAdminMonitor.Initialize(); //Posts the Raid Manager and handles the admin buttons...
            }
            else
            {
                var reactionMonitor = services.GetRequiredService<IReactionMonitor>();
                reactionMonitor.Initialize(); //Starts the watcher...
            }

            var messageMonitor = services.GetRequiredService<IMessageMonitor>();
            messageMonitor.Initialize(); //Starts the watcher...

            await Task.Delay(-1);
        }

        private void configureServices()
        {
            var serviceCollection = new ServiceCollection()
                .AddSingleton<IRaidSplitConfiguration>(config) //Wrapper around appsettings.json to access the config data
                .AddSingleton(client) //The Discord.Net client that is maintaining the connection and interaction to discord
                .AddSingleton(commands) //A reference to the commands we wireup to accept command input from discord
                .AddScoped<IEventCreator, EventCreator>() // Creates Events and Sets up the Initial Announcements
                .AddScoped<IEventOrchestrator, EventOrchestrator>() //Handles Interactions for a given Raid Event
                .AddScoped<IGuildMemberConverter, GuildMemberConverter>() //Helper to convert a Guild Member into an Attendee (probably could have been an extension method)
                .AddScoped<IMessageBuilder, MessageBuilder>() //Lots of string manipulation to build output for the Raid Events and Splits
                .AddSingleton<IMessageMonitor, MessageMonitor>() //Watches Incoming Messages for the raid split and responds NOTE: Not Commands
                .AddScoped<IPermissionChecker, PermissionChecker>() //Checks Discord Permissions
                .AddScoped<IPreSplitOrchestrator, PreSplitOrchestrator>() //Commands to manipulate the PreSplit Data
                .AddScoped<IRaidSplitter, RaidSplitter>() //Logic class to actually perform the Split Logic
                .AddSingleton<IRandomizer, Randomizer>() //Wrapper around .Net Random so we can keep a singleton around for all random numbers
                .AddSingleton<IReactionMonitor, ReactionMonitor>() //Watches and responds to reactions
                .AddScoped<IRegistrantLoader, RegistrantLoader>() //Interacts with discord to see who has registered
                .AddScoped<IRosterOrchestrator, RosterOrchestrator>() //Handles Interactions for the Roster Management
                .AddScoped<IRosterParser, RosterParser>() //Parses an EQ Guid Dump to create all the characters and classes
                .AddScoped<ISplitCommandInterpreter, SplitCommandInterpreter>() //Provides parsing to understand split commands and execute them
                .AddScoped<ISplitAuditor, SplitAuditor>() //Helps output a Split Audit so we can see the logic
                .AddSingleton<ISplitDataStore, SplitDataStore>() //Wrapper around a JsonFile with all our data so we can pretend its a database
                .AddScoped<ISplitOrchestrator, SplitOrchestrator>() //Handles Interactions for a given Split
                .AddScoped<ITextCommunicator, TextCommunicator>() //Wrapper to send messages in discord
                .AddSingleton<IUploadMonitor, UploadMonitor>() //Monitors Discord for a file to be posted
                //WoW Forever
                .AddSingleton<IWowBotEmojis, WowBotEmojis>() //The bot's own spec, class and role emojis, uploaded from the Images folder
                .AddScoped<IWowEventCreator, WowEventCreator>() //Creates WoW events with a raid size and posts the signup buttons
                .AddSingleton<IWowMessageBuilder, WowMessageBuilder>() //Builds the WoW signup message, buttons, attendee list and character form
                .AddSingleton<IWowSignupService, WowSignupService>() //WoW character and signup rules (singleton so its lock covers every click)
                .AddSingleton<IWowSignupSimulator, WowSignupSimulator>() //Signs up made-up people for testing splits (singleton so it shares the signup lock)
                .AddSingleton<IWowSignupMonitor, WowSignupMonitor>() //Handles WoW signup button clicks, character picks and forms
                .AddSingleton<IWowSlashCommandHandler, WowSlashCommandHandler>() //Registers and runs the WoW slash commands
                .AddSingleton<IWowAdminMessageBuilder, WowAdminMessageBuilder>() //Builds the Raid Manager post, event control panels and admin raid post buttons
                .AddSingleton<IWowAdminMonitor, WowAdminMonitor>() //Handles the WoW admin buttons, menus and forms
                .AddScoped<IWowGroupAdmin, WowGroupAdmin>() //Buddy groups and pre-splits, shared by slash commands and buttons
                .AddSingleton<IWowRaidSplitter, WowRaidSplitter>() //Turns WoW signups into full raids and a bench
                .AddSingleton<IWowRaidEditor, WowRaidEditor>() //Moves and swaps people between WoW raids and the bench
                .AddSingleton<IWowItemNeeds, WowItemNeeds>() //Adds and removes item needs so the WoW splitter can separate people who want the same item
                .AddScoped<IWowRaidOrchestrator, WowRaidOrchestrator>(); //Previews, finalizes and cancels WoW events and keeps their announcements current

            services = serviceCollection.BuildServiceProvider();
        }

        private async Task registerCommands()
        {
            client.MessageReceived += HandleCommand;
            await commands.AddModuleAsync<Commands>(services);
        }

        private async Task HandleCommand(SocketMessage arg)
        {
            var message = arg as SocketUserMessage;
            var context = new SocketCommandContext(client, message);
            if (message.Author.IsBot)
                return;

            int y = 0;
            var x = message.HasStringPrefix("!rs", ref y);

            int argPos = 0;
            if (message.HasStringPrefix($"{config.Settings.MessagePrefix.ToUpper()} ", ref argPos) || message.HasStringPrefix($"{config.Settings.MessagePrefix.ToLower()} ", ref argPos))
            {
                try
                {
                    var result = await commands.ExecuteAsync(context, argPos, services);
                    if (!result.IsSuccess)
                    {
                        StringBuilder sb = new StringBuilder();
                        sb.AppendLine("I am sorry, I don't understand your request.");
                        sb.AppendLine($"Remember, you can always type {config.Settings.MessagePrefix} help for a list of commands.");
                        sb.AppendLine($"Here is the error message and reason incase it helps. {result.Error} {result.ErrorReason}");
                        await context.User.SendMessageAsync(sb.ToString());
                    }
                }
                catch (Exception ex)
                {
                    try
                    {
                        await context.Channel.SendMessageAsync($"Something bad happened. {ex.Message}");
                    }
                    catch (Exception ex2)
                    {
                        Console.WriteLine($"{DateTime.Now} - Exception: {ex2.Message}");
                    }
                    finally
                    {
                        Console.WriteLine($"{DateTime.Now} - Exception: {ex.Message}");
                    }
                }
            }
        }

        private Task handleLog(LogMessage arg)
        {
            Console.WriteLine($"{DateTime.Now} - Log Message: {arg}");
            return Task.CompletedTask;
        }

    }
}
