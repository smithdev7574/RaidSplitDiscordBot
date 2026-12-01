using Discord;
using Discord.WebSocket;
using Microsoft.Extensions.DependencyInjection;
using RaidRobot.Data;
using RaidRobot.Data.Entities;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace RaidRobot.WoW
{
    /// <summary>
    /// Handles clicks on WoW signup buttons, the character picker and the add-character form.
    /// Every reply is ephemeral, so only the person who clicked sees it.
    /// </summary>
    public class WowSignupMonitor : IWowSignupMonitor
    {
        private readonly DiscordSocketClient client;
        private readonly ISplitDataStore splitDataStore;
        private readonly IWowSignupService signupService;
        private readonly IWowMessageBuilder messageBuilder;
        private readonly IServiceScopeFactory scopeFactory;

        public WowSignupMonitor(
            DiscordSocketClient client,
            ISplitDataStore splitDataStore,
            IWowSignupService signupService,
            IWowMessageBuilder messageBuilder,
            IServiceScopeFactory scopeFactory)
        {
            this.client = client;
            this.splitDataStore = splitDataStore;
            this.signupService = signupService;
            this.messageBuilder = messageBuilder;
            this.scopeFactory = scopeFactory;
        }

        public void Initialize()
        {
            client.ButtonExecuted += buttonClicked;
            client.SelectMenuExecuted += characterPicked;
            client.ModalSubmitted += characterFormSubmitted;
        }

        private async Task buttonClicked(SocketMessageComponent component)
        {
            if (!WowComponentID.TryParse(component.Data.CustomId, out var componentID))
                return;

            try
            {
                var raidEvent = findEvent(componentID.EventID);
                if (raidEvent == null)
                {
                    await component.RespondAsync("That event is over.", ephemeral: true);
                    return;
                }

                switch (componentID.Action)
                {
                    case WowComponentID.ACTION_SIGN_UP when componentID.Role != null:
                        await signUpForRole(component, raidEvent, componentID.Role.Value);
                        break;
                    case WowComponentID.ACTION_WITHDRAW:
                        await respondAndRefresh(component, raidEvent, signupService.Withdraw(raidEvent, component.User.Id));
                        break;
                    case WowComponentID.ACTION_ADD_CHARACTER:
                        await component.RespondWithModalAsync(messageBuilder.BuildCharacterForm(raidEvent, null));
                        break;
                }
            }
            catch (Exception ex)
            {
                await reportError(component, "button click", ex);
            }
        }

        private async Task signUpForRole(SocketMessageComponent component, RaidEvent raidEvent, RaidRoles role)
        {
            var userID = component.User.Id;
            if (!signupService.GetCharacters(userID).Any())
            {
                await component.RespondWithModalAsync(messageBuilder.BuildCharacterForm(raidEvent, role));
                return;
            }

            var eligibleCharacters = signupService.GetCharactersForRole(userID, role);
            if (!eligibleCharacters.Any())
            {
                var characters = string.Join(", ", signupService.GetCharacters(userID).Select(x => $"{x.CharacterName} ({x.ClassName})"));
                await component.RespondAsync($"None of your characters can play {role.ToDisplayName()}: {characters}. Use Add character to add one that can.", ephemeral: true);
                return;
            }

            if (eligibleCharacters.Count == 1)
            {
                await respondAndRefresh(component, raidEvent, signupService.SignUp(raidEvent, userID, eligibleCharacters[0].CharacterName, role));
                return;
            }

            await component.RespondAsync(components: messageBuilder.BuildCharacterPicker(raidEvent, role, eligibleCharacters).Build(), ephemeral: true);
        }

        private async Task characterPicked(SocketMessageComponent component)
        {
            if (!WowComponentID.TryParse(component.Data.CustomId, out var componentID)
                || componentID.Action != WowComponentID.ACTION_PICK_CHARACTER || componentID.Role == null)
                return;

            try
            {
                var raidEvent = findEvent(componentID.EventID);
                if (raidEvent == null)
                {
                    await component.RespondAsync("That event is over.", ephemeral: true);
                    return;
                }

                var result = signupService.SignUp(raidEvent, component.User.Id, component.Data.Values.FirstOrDefault(), componentID.Role.Value);

                // Swap the picker for the result so it can't be used twice.
                await component.UpdateAsync(message =>
                {
                    message.Content = result.Message;
                    message.Components = new ComponentBuilder().Build();
                });

                if (result.WasSuccessful)
                    await updateAttendeeMessage(raidEvent);
            }
            catch (Exception ex)
            {
                await reportError(component, "character pick", ex);
            }
        }

        private async Task characterFormSubmitted(SocketModal modal)
        {
            if (!WowComponentID.TryParse(modal.Data.CustomId, out var componentID) || componentID.Action != WowComponentID.ACTION_CHARACTER_FORM)
                return;

            try
            {
                var raidEvent = findEvent(componentID.EventID);
                var name = modal.Data.Components.FirstOrDefault(x => x.CustomId == WowMessageBuilder.NAME_INPUT_ID)?.Value;
                var className = modal.Data.Components.FirstOrDefault(x => x.CustomId == WowMessageBuilder.CLASS_INPUT_ID)?.Value;

                var addResult = signupService.AddCharacter(modal.User.Id, name, className);
                if (!addResult.WasSuccessful || raidEvent == null || componentID.Role == null)
                {
                    await modal.RespondAsync(addResult.Message, ephemeral: true);
                    return;
                }

                // They opened the form by clicking a role, so finish signing them up as that role.
                var signupResult = signupService.SignUp(raidEvent, modal.User.Id, name, componentID.Role.Value);
                await modal.RespondAsync($"{addResult.Message} {signupResult.Message}", ephemeral: true);

                if (signupResult.WasSuccessful)
                    await updateAttendeeMessage(raidEvent);
            }
            catch (Exception ex)
            {
                await reportError(modal, "character form", ex);
            }
        }

        private async Task respondAndRefresh(SocketInteraction interaction, RaidEvent raidEvent, (bool WasSuccessful, string Message) result)
        {
            await interaction.RespondAsync(result.Message, ephemeral: true);
            if (result.WasSuccessful)
                await updateAttendeeMessage(raidEvent);
        }

        private async Task updateAttendeeMessage(RaidEvent raidEvent)
        {
            using var scope = scopeFactory.CreateScope();
            await scope.ServiceProvider.GetRequiredService<IWowEventCreator>().UpdateAttendeeMessage(raidEvent);

            // After a preview, signups and withdrawals also change the raid and bench announcements.
            if (raidEvent.WowPreviewDT != null)
                await scope.ServiceProvider.GetRequiredService<IWowRaidOrchestrator>().RefreshAnnouncements(raidEvent);
        }

        private RaidEvent findEvent(Guid eventID)
        {
            if (splitDataStore.Events.TryGetValue(eventID, out var raidEvent) && raidEvent.ExpirationDT >= DateTime.Now)
                return raidEvent;

            return null;
        }

        private async Task reportError(SocketInteraction interaction, string what, Exception ex)
        {
            Console.WriteLine($"{DateTime.Now} - Error handling WoW {what}: {ex.Message}{Environment.NewLine}{ex.StackTrace}");
            if (!interaction.HasResponded)
                await interaction.RespondAsync("Something went wrong. Please let an admin know.", ephemeral: true);
        }
    }
}
