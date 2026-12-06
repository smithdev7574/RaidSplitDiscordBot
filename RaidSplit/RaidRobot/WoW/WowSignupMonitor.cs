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
    /// Handles clicks on WoW signup buttons, the character and spec pickers, and the add-character form.
    /// Signing up goes: Sign up, then the character (if there's more than one), then the spec, which also sets the role.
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
            client.SelectMenuExecuted += menuPicked;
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
                    case WowComponentID.ACTION_SIGN_UP:
                        await startSignUp(component, raidEvent);
                        break;
                    case WowComponentID.ACTION_WITHDRAW:
                        var result = signupService.Withdraw(raidEvent, component.User.Id);
                        await component.RespondAsync(result.Message, ephemeral: true);
                        if (result.WasSuccessful)
                            await updateAttendeeMessage(raidEvent);
                        break;
                    case WowComponentID.ACTION_ADD_CHARACTER:
                        await component.RespondWithModalAsync(messageBuilder.BuildCharacterForm(raidEvent, false));
                        break;
                }
            }
            catch (Exception ex)
            {
                await reportError(component, "button click", ex);
            }
        }

        private async Task startSignUp(SocketMessageComponent component, RaidEvent raidEvent)
        {
            var characters = signupService.GetCharacters(component.User.Id);
            if (!characters.Any())
            {
                await component.RespondWithModalAsync(messageBuilder.BuildCharacterForm(raidEvent, true));
                return;
            }

            var picker = characters.Count == 1
                ? specPicker(raidEvent, characters[0])
                : messageBuilder.BuildCharacterPicker(raidEvent, characters);
            await component.RespondAsync(components: picker.Build(), ephemeral: true);
        }

        private async Task menuPicked(SocketMessageComponent component)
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
                    case WowComponentID.ACTION_PICK_CHARACTER:
                        await characterPicked(component, raidEvent);
                        break;
                    case WowComponentID.ACTION_PICK_SPEC:
                        await specPicked(component, raidEvent, componentID.CharacterName);
                        break;
                }
            }
            catch (Exception ex)
            {
                await reportError(component, "menu pick", ex);
            }
        }

        private async Task characterPicked(SocketMessageComponent component, RaidEvent raidEvent)
        {
            var characterName = component.Data.Values.FirstOrDefault();
            var character = findOwnCharacter(component.User.Id, characterName);
            if (character == null)
            {
                await replaceMenu(component, $"{characterName} isn't one of your characters.", new ComponentBuilder());
                return;
            }

            await replaceMenu(component, string.Empty, specPicker(raidEvent, character));
        }

        private async Task specPicked(SocketMessageComponent component, RaidEvent raidEvent, string characterName)
        {
            var result = signupService.SignUp(raidEvent, component.User.Id, characterName, component.Data.Values.FirstOrDefault());
            await replaceMenu(component, result.Message, new ComponentBuilder());

            if (result.WasSuccessful)
                await updateAttendeeMessage(raidEvent);
        }

        private async Task characterFormSubmitted(SocketModal modal)
        {
            if (!WowComponentID.TryParse(modal.Data.CustomId, out var componentID)
                || (componentID.Action != WowComponentID.ACTION_CHARACTER_FORM && componentID.Action != WowComponentID.ACTION_SIGN_UP_FORM))
                return;

            try
            {
                var raidEvent = findEvent(componentID.EventID);
                var name = modal.Data.Components.FirstOrDefault(x => x.CustomId == WowMessageBuilder.NAME_INPUT_ID)?.Value;
                var className = modal.Data.Components.FirstOrDefault(x => x.CustomId == WowMessageBuilder.CLASS_INPUT_ID)?.Value;

                var addResult = signupService.AddCharacter(modal.User.Id, name, className);
                var character = findOwnCharacter(modal.User.Id, name);
                if (!addResult.WasSuccessful || raidEvent == null || character == null || componentID.Action != WowComponentID.ACTION_SIGN_UP_FORM)
                {
                    await modal.RespondAsync(addResult.Message, ephemeral: true);
                    return;
                }

                // They opened the form from Sign up, so carry on to picking a spec.
                await modal.RespondAsync(addResult.Message, components: specPicker(raidEvent, character).Build(), ephemeral: true);
            }
            catch (Exception ex)
            {
                await reportError(modal, "character form", ex);
            }
        }

        private ComponentBuilder specPicker(RaidEvent raidEvent, GuildMember character)
        {
            return messageBuilder.BuildSpecPicker(raidEvent, character, signupService.GetSpecs(character.ClassName));
        }

        private GuildMember findOwnCharacter(ulong userID, string characterName)
        {
            return signupService.GetCharacters(userID).FirstOrDefault(x => string.Equals(x.CharacterName, characterName?.Trim(), StringComparison.OrdinalIgnoreCase));
        }

        // Swaps the menu in place so it can't be used twice.
        private async Task replaceMenu(SocketMessageComponent component, string content, ComponentBuilder components)
        {
            await component.UpdateAsync(message =>
            {
                message.Content = content;
                message.Components = components.Build();
            });
        }

        private async Task updateAttendeeMessage(RaidEvent raidEvent)
        {
            using var scope = scopeFactory.CreateScope();
            await scope.ServiceProvider.GetRequiredService<IWowEventCreator>().UpdateAttendeeMessage(raidEvent);

            // Signups also change the control panel's counts and, after a preview, the raid and bench posts.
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
