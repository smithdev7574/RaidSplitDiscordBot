using Discord;
using static RaidRobot.WoW.WowSlashCommandHandler;

namespace RaidRobot.WoW
{
    /// <summary>
    /// Describes the WoW Forever slash commands and their options as Discord shows them.
    /// </summary>
    public static class WowSlashCommandDefinitions
    {
        public static ApplicationCommandProperties[] Build()
        {
            return new ApplicationCommandProperties[]
            {
                new SlashCommandBuilder()
                    .WithName(CREATE_EVENT_COMMAND)
                    .WithDescription("Creates a raid event and posts the signup buttons.")
                    .AddOption(EVENT_NAME_ARGUMENT, ApplicationCommandOptionType.String, "The event name, for example MC.", isRequired: true)
                    .AddOption(numberOption(RAID_SIZE_ARGUMENT, "How many people are in each raid.", 1))
                    .AddOption(DATE_ARGUMENT, ApplicationCommandOptionType.String, "When the raid starts, for example 12/5/26 8:00 PM.", isRequired: true)
                    .Build(),

                eventCommand(SET_RAID_SETTINGS_COMMAND, "Changes the raid size and the minimum tanks and healers per raid for an event.")
                    .AddOption(numberOption(RAID_SIZE_ARGUMENT, "How many people are in each raid.", 1))
                    .AddOption(numberOption(TANKS_ARGUMENT, "Minimum tanks per raid.", 0))
                    .AddOption(numberOption(HEALERS_ARGUMENT, "Minimum healers per raid.", 0))
                    .Build(),

                eventCommand(PREVIEW_EVENT_COMMAND, "Builds the raids and bench from the signups and posts them. Replaces any earlier preview.").Build(),

                eventCommand(MOVE_COMMAND, "Moves a signed-up character to another raid or the bench.")
                    .AddOption(autocompleteOption(CHARACTER_ARGUMENT, "The character to move."))
                    .AddOption(numberOption(RAID_ARGUMENT, "The raid number to move them to, or 0 for the bench.", 0))
                    .Build(),

                eventCommand(SWAP_COMMAND, "Swaps two characters between raids, or between a raid and the bench.")
                    .AddOption(autocompleteOption(CHARACTER_ARGUMENT, "The first character."))
                    .AddOption(autocompleteOption(OTHER_CHARACTER_ARGUMENT, "The second character."))
                    .Build(),

                eventCommand(FINALIZE_EVENT_COMMAND, "Locks the raids and signups for an event.").Build(),
                eventCommand(OPEN_EVENT_COMMAND, "Unlocks a finalized event for signups and changes.").Build(),
                eventCommand(CANCEL_EVENT_COMMAND, "Removes an event and deletes its messages.").Build(),

                eventCommand(NEEDS_ITEM_COMMAND, "Notes characters who need the same item so the split puts them in different raids.")
                    .AddOption(autocompleteOption(ITEM_ARGUMENT, "The item name. Suggests items already listed for this event."))
                    .AddOption(charactersOption())
                    .Build(),

                eventCommand(REMOVE_ITEM_NEED_COMMAND, "Removes item needs for an event.")
                    .AddOption(autocompleteOption(ITEM_ARGUMENT, "The item."))
                    .AddOption(new SlashCommandOptionBuilder()
                        .WithName(CHARACTERS_ARGUMENT)
                        .WithDescription("Character names, separated by spaces. Leave empty to remove the item for everyone.")
                        .WithRequired(false)
                        .WithType(ApplicationCommandOptionType.String))
                    .Build(),

                eventCommand(SIMULATE_SIGNUPS_COMMAND, "For testing: signs up made-up people with random classes and specs.")
                    .AddOption(new SlashCommandOptionBuilder()
                        .WithName(COUNT_ARGUMENT)
                        .WithDescription("How many people to sign up.")
                        .WithRequired(true)
                        .WithType(ApplicationCommandOptionType.Integer)
                        .WithMinValue(1)
                        .WithMaxValue(WowSignupSimulator.MAX_SIMULATED_SIGNUPS))
                    .Build(),

                new SlashCommandBuilder()
                    .WithName(BUDDIES_COMMAND)
                    .WithDescription("Keeps friends in the same raid when there's room.")
                    .AddOption(subCommand(SET_SUBCOMMAND, "Makes these characters buddies.").AddOption(charactersOption()))
                    .AddOption(subCommand(REMOVE_SUBCOMMAND, "Takes these characters out of their buddy groups.").AddOption(charactersOption()))
                    .AddOption(subCommand(VIEW_SUBCOMMAND, "Lists the buddy groups."))
                    .Build(),

                new SlashCommandBuilder()
                    .WithName(PRESPLIT_COMMAND)
                    .WithDescription("Sets a base group of characters for a raid. Pre-splits fill raids in name order.")
                    .AddOption(subCommand(CREATE_SUBCOMMAND, "Creates an empty pre-split.")
                        .AddOption(PRESPLIT_NAME_ARGUMENT, ApplicationCommandOptionType.String, "The pre-split name.", isRequired: true))
                    .AddOption(subCommand(DELETE_SUBCOMMAND, "Deletes a pre-split.")
                        .AddOption(autocompleteOption(PRESPLIT_NAME_ARGUMENT, "The pre-split to delete.")))
                    .AddOption(subCommand(ADD_SUBCOMMAND, "Adds characters to a pre-split.")
                        .AddOption(autocompleteOption(PRESPLIT_NAME_ARGUMENT, "The pre-split."))
                        .AddOption(charactersOption()))
                    .AddOption(subCommand(REMOVE_SUBCOMMAND, "Removes characters from a pre-split.")
                        .AddOption(autocompleteOption(PRESPLIT_NAME_ARGUMENT, "The pre-split."))
                        .AddOption(charactersOption()))
                    .AddOption(subCommand(VIEW_SUBCOMMAND, "Lists the pre-splits."))
                    .Build(),
            };
        }

        private static SlashCommandBuilder eventCommand(string name, string description)
        {
            return new SlashCommandBuilder()
                .WithName(name)
                .WithDescription(description)
                .AddOption(autocompleteOption(EVENT_NAME_ARGUMENT, "The event."));
        }

        private static SlashCommandOptionBuilder autocompleteOption(string name, string description)
        {
            return new SlashCommandOptionBuilder()
                .WithName(name)
                .WithDescription(description)
                .WithRequired(true)
                .WithType(ApplicationCommandOptionType.String)
                .WithAutocomplete(true);
        }

        private static SlashCommandOptionBuilder numberOption(string name, string description, int minValue)
        {
            return new SlashCommandOptionBuilder()
                .WithName(name)
                .WithDescription(description)
                .WithRequired(true)
                .WithType(ApplicationCommandOptionType.Integer)
                .WithMinValue(minValue)
                .WithMaxValue(Constants.MAX_RAID_SIZE);
        }

        private static SlashCommandOptionBuilder charactersOption()
        {
            return new SlashCommandOptionBuilder()
                .WithName(CHARACTERS_ARGUMENT)
                .WithDescription("Character names, separated by spaces.")
                .WithRequired(true)
                .WithType(ApplicationCommandOptionType.String);
        }

        private static SlashCommandOptionBuilder subCommand(string name, string description)
        {
            return new SlashCommandOptionBuilder()
                .WithName(name)
                .WithDescription(description)
                .WithType(ApplicationCommandOptionType.SubCommand);
        }
    }
}
