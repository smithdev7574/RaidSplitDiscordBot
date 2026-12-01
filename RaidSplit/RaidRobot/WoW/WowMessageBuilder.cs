using Discord;
using RaidRobot.Data.Entities;
using RaidRobot.Infrastructure;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace RaidRobot.WoW
{
    /// <summary>
    /// Builds the WoW Forever signup message, its buttons, the attendee list and the character picker and form.
    /// </summary>
    public class WowMessageBuilder : IWowMessageBuilder
    {
        public const string NAME_INPUT_ID = "name";
        public const string CLASS_INPUT_ID = "class";

        // Discord rejects messages over 2000 characters; leave room for the header.
        private const int MAX_LIST_LENGTH = 1800;

        private readonly IRaidSplitConfiguration config;

        public WowMessageBuilder(IRaidSplitConfiguration config)
        {
            this.config = config;
        }

        public string BuildRegistrationMessage(RaidEvent raidEvent)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"**New Raid {raidEvent.EventName} on {raidEvent.EventDT.ToShortDateString()} at {raidEvent.EventDT.ToString("hh:mm tt")} Sign Up Below**");
            sb.AppendLine("```md");
            sb.AppendLine("1. Click the role you'll play tonight. If you have more than one character that can play it, I'll ask which one.");
            sb.AppendLine("2. Click a different role or pick a different character any time; you keep your place in line.");
            sb.AppendLine("3. Use Add character to tell me about an alt.");
            sb.AppendLine("4. Use Withdraw if you can't make it.");
            sb.AppendLine($"* Raids are {raidEvent.RaidSize} people and are filled in signup order.");
            sb.AppendLine("```");
            return sb.ToString();
        }

        public ComponentBuilder BuildRegistrationButtons(RaidEvent raidEvent)
        {
            var builder = new ComponentBuilder();
            foreach (var role in Enum.GetValues<RaidRoles>())
            {
                builder.WithButton(role.ToDisplayName(), WowComponentID.Build(WowComponentID.ACTION_SIGN_UP, raidEvent.EventID, role), ButtonStyle.Primary, row: 0);
            }

            builder.WithButton("Add character", WowComponentID.Build(WowComponentID.ACTION_ADD_CHARACTER, raidEvent.EventID), ButtonStyle.Secondary, row: 1);
            builder.WithButton("Withdraw", WowComponentID.Build(WowComponentID.ACTION_WITHDRAW, raidEvent.EventID), ButtonStyle.Danger, row: 1);
            return builder;
        }

        public string BuildAttendeeMessage(RaidEvent raidEvent)
        {
            var signups = raidEvent.WowSignups.Values.OrderBy(x => x.SignupDT).ToList();

            var sb = new StringBuilder();
            sb.AppendLine($"**{raidEvent.EventName} on {raidEvent.EventDT.ToShortDateString()} at {raidEvent.EventDT.ToString("hh:mm tt")}**");
            sb.AppendLine($"Raid size {raidEvent.RaidSize}, needs at least {raidEvent.MinTanks} tanks and {raidEvent.MinHealers} healers per raid.");
            sb.AppendLine($"__Total ({signups.Count})  " +
                string.Join("  ", Enum.GetValues<RaidRoles>().Select(role => $"{role.ToDisplayName()} ({signups.Count(x => x.Role == role)})")) +
                "__");

            var fullList = buildRoleLists(signups, x => $"{x.CharacterName} ({x.ClassName})");
            if (fullList.Length <= MAX_LIST_LENGTH)
                sb.Append(fullList);
            else
                sb.Append(buildRoleLists(signups, x => x.CharacterName));

            return sb.ToString();
        }

        public ComponentBuilder BuildCharacterPicker(RaidEvent raidEvent, RaidRoles role, List<GuildMember> characters)
        {
            var menu = new SelectMenuBuilder()
                .WithCustomId(WowComponentID.Build(WowComponentID.ACTION_PICK_CHARACTER, raidEvent.EventID, role))
                .WithPlaceholder($"Which character is playing {role.ToDisplayName()}?")
                .WithMinValues(1)
                .WithMaxValues(1);

            foreach (var character in characters)
            {
                menu.AddOption(character.CharacterName, character.CharacterName, character.ClassName);
            }

            return new ComponentBuilder().WithSelectMenu(menu);
        }

        public Modal BuildCharacterForm(RaidEvent raidEvent, RaidRoles? role)
        {
            var classNames = string.Join(", ", config.WowForever.Classes.Select(x => x.Name));
            return new ModalBuilder()
                .WithTitle("Add a character")
                .WithCustomId(WowComponentID.Build(WowComponentID.ACTION_CHARACTER_FORM, raidEvent.EventID, role))
                .AddTextInput("Character name", NAME_INPUT_ID, TextInputStyle.Short, "Your in-game name", 2, 12, true)
                .AddTextInput("Class", CLASS_INPUT_ID, TextInputStyle.Short, classNames.Length <= 100 ? classNames : "Warrior, Mage, ...", 2, 20, true)
                .Build();
        }

        private string buildRoleLists(List<WowSignup> signups, Func<WowSignup, string> describe)
        {
            var sb = new StringBuilder();
            foreach (var role in Enum.GetValues<RaidRoles>())
            {
                var inRole = signups.Where(x => x.Role == role).Select(describe).ToList();
                sb.AppendLine($"**{role.ToDisplayName()}** ({inRole.Count}) {string.Join(", ", inRole)}");
            }
            return sb.ToString();
        }
    }
}
