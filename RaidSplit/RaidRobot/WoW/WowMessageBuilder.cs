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

        // The bench is one embed description, which can be 4096 characters; leave room for its intro line.
        private const int MAX_EMBED_LIST_LENGTH = 3800;

        // Discord's embed limits: 1024 characters per field, 25 fields, and 6000 characters in all (some kept spare).
        private const int MAX_FIELD_LENGTH = 1024;
        private const int MAX_FIELDS = 25;
        private const int MAX_EMBED_LENGTH = 5800;
        private const int ATTENDEE_TRIM_STEP = 10;
        // A field needs a name; this zero-width space makes a role's continuation look like part of the same list.
        private const string BLANK_FIELD_NAME = "​";

        private readonly IRaidSplitConfiguration config;
        private readonly IWowBotEmojis botEmojis;

        public WowMessageBuilder(IRaidSplitConfiguration config, IWowBotEmojis botEmojis)
        {
            this.config = config;
            this.botEmojis = botEmojis;
        }

        public string BuildRegistrationMessage(RaidEvent raidEvent)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"**New Raid {raidEvent.EventName} on {raidEvent.EventDT.ToShortDateString()} at {raidEvent.EventDT.ToString("hh:mm tt")} Sign Up Below**");
            sb.AppendLine("```md");
            sb.AppendLine("1. Click Sign up and pick the spec you'll play tonight. If you have more than one character, I'll ask which one first.");
            sb.AppendLine("2. Sign up again any time to change character or spec; you keep your place in line.");
            sb.AppendLine("3. Use Add character to tell me about an alt.");
            sb.AppendLine("4. Use Withdraw if you can't make it.");
            sb.AppendLine($"* Raids are {raidEvent.RaidSize} people and are filled in signup order.");
            sb.AppendLine("```");
            return sb.ToString();
        }

        public ComponentBuilder BuildRegistrationButtons(RaidEvent raidEvent)
        {
            return new ComponentBuilder()
                .WithButton("Sign up", WowComponentID.Build(WowComponentID.ACTION_SIGN_UP, raidEvent.EventID), ButtonStyle.Primary)
                .WithButton("Add character", WowComponentID.Build(WowComponentID.ACTION_ADD_CHARACTER, raidEvent.EventID), ButtonStyle.Secondary)
                .WithButton("Withdraw", WowComponentID.Build(WowComponentID.ACTION_WITHDRAW, raidEvent.EventID), ButtonStyle.Danger);
        }

        // One list per role, one character per line, numbered by overall signup order.
        // Big lists swap icons for written specs, then show names only, and past that only the earliest signups are listed.
        public Embed BuildAttendeeMessage(RaidEvent raidEvent)
        {
            var signups = raidEvent.WowSignups.Values.OrderBy(x => x.SignupDT).ThenBy(x => x.UserID).ToList();

            var describers = new List<Func<WowSignup, string>>() { characterLabel, nameWithSpec, x => x.CharacterName };
            foreach (var describe in describers)
            {
                var embed = buildAttendeeEmbed(raidEvent, signups, signups.Count, describe);
                if (fitsInAnEmbed(embed))
                    return embed.Build();
            }

            for (var shown = signups.Count - ATTENDEE_TRIM_STEP; shown > 0; shown -= ATTENDEE_TRIM_STEP)
            {
                var embed = buildAttendeeEmbed(raidEvent, signups, shown, x => x.CharacterName);
                if (fitsInAnEmbed(embed))
                    return embed.Build();
            }

            return buildAttendeeEmbed(raidEvent, signups, 0, x => x.CharacterName).Build();
        }

        public ComponentBuilder BuildCharacterPicker(RaidEvent raidEvent, List<GuildMember> characters)
        {
            var menu = new SelectMenuBuilder()
                .WithCustomId(WowComponentID.Build(WowComponentID.ACTION_PICK_CHARACTER, raidEvent.EventID))
                .WithPlaceholder("Which character are you bringing?")
                .WithMinValues(1)
                .WithMaxValues(1);

            foreach (var character in characters)
            {
                menu.AddOption(character.CharacterName, character.CharacterName, character.ClassName, WowEmotes.Parse(botEmojis.ForClass(character.ClassName)));
            }

            return new ComponentBuilder().WithSelectMenu(menu);
        }

        public ComponentBuilder BuildSpecPicker(RaidEvent raidEvent, GuildMember character, List<WowSpec> specs)
        {
            var menu = new SelectMenuBuilder()
                .WithCustomId(WowComponentID.Build(WowComponentID.ACTION_PICK_SPEC, raidEvent.EventID, character.CharacterName))
                .WithPlaceholder($"Which spec is {character.CharacterName} playing?")
                .WithMinValues(1)
                .WithMaxValues(1);

            foreach (var spec in specs)
            {
                menu.AddOption(spec.Name, spec.Name, spec.Role.ToDisplayName(), WowEmotes.Parse(botEmojis.ForSpec(character.ClassName, spec.Name) ?? botEmojis.ForRole(spec.Role)));
            }

            return new ComponentBuilder().WithSelectMenu(menu);
        }

        // A form opened from Sign up goes straight on to the spec picker once the character is added.
        public Modal BuildCharacterForm(RaidEvent raidEvent, bool continueToSignUp)
        {
            var classNames = string.Join(", ", config.WowForever.Classes.Select(x => x.Name));
            var action = continueToSignUp ? WowComponentID.ACTION_SIGN_UP_FORM : WowComponentID.ACTION_CHARACTER_FORM;
            return new ModalBuilder()
                .WithTitle("Add a character")
                .WithCustomId(WowComponentID.Build(action, raidEvent.EventID))
                .AddTextInput("Character name", NAME_INPUT_ID, TextInputStyle.Short, "Your in-game name", 2, 12, true)
                .AddTextInput("Class", CLASS_INPUT_ID, TextInputStyle.Short, classNames.Length <= 100 ? classNames : "Warrior, Mage, ...", 2, 20, true)
                .Build();
        }

        // One list per role, one character per line in name order; tanks and healers show their minimum, and warnings go on top.
        public Embed BuildRaidMessage(RaidEvent raidEvent, int raidNumber, List<WowSignup> members, List<string> warnings)
        {
            var title = $"{eventTitle(raidEvent)} - Raid {raidNumber} ({members.Count}/{raidEvent.RaidSize}){finalTag(raidEvent)}";
            var description = warnings.Any() ? string.Join(Environment.NewLine, warnings.Select(x => $"⚠️ {x}")) : null;
            var inNameOrder = members.OrderBy(x => x.CharacterName).ToList();

            var describers = new List<Func<WowSignup, string>>() { characterLabel, nameWithSpec, x => x.CharacterName };
            foreach (var describe in describers)
            {
                var embed = buildRoleEmbed(title, description, inNameOrder, describe, role => raidRoleTitle(raidEvent, role, members));
                if (fitsInAnEmbed(embed) || describe == describers.Last())
                    return embed.Build();
            }

            return null;
        }

        public Embed BuildBenchMessage(RaidEvent raidEvent, List<WowSignup> bench)
        {
            var embed = new EmbedBuilder().WithTitle($"{eventTitle(raidEvent)} - Bench ({bench.Count}){finalTag(raidEvent)}");
            if (!bench.Any())
                return embed.WithDescription("No one is on the bench.").Build();

            var sb = new StringBuilder();
            sb.AppendLine("In signup order. If you're here, look for a PUG or wait for a spot to open up.");
            for (var index = 0; index < bench.Count; index++)
            {
                var line = $"{index + 1}. {characterLabel(bench[index])} - {botEmojis.ForRole(bench[index].Role)} {bench[index].Role.ToDisplayName()}";
                if (sb.Length + line.Length > MAX_EMBED_LIST_LENGTH)
                {
                    sb.AppendLine($"...and {bench.Count - index} more.");
                    break;
                }
                sb.AppendLine(line);
            }

            return embed.WithDescription(sb.ToString()).Build();
        }

        private EmbedBuilder buildAttendeeEmbed(RaidEvent raidEvent, List<WowSignup> signups, int shown, Func<WowSignup, string> describe)
        {
            var description = new StringBuilder();
            description.AppendLine($"**{signups.Count} signed up.** Raid size {raidEvent.RaidSize}, needs at least {raidEvent.MinTanks} tanks and {raidEvent.MinHealers} healers per raid.");
            description.AppendLine("Numbers show signup order.");
            if (shown < signups.Count)
                description.AppendLine($"Showing the first {shown}; {signups.Count - shown} more signed up after them.");

            var positions = signups.Select((signup, index) => (signup.UserID, position: index + 1)).ToDictionary(x => x.UserID, x => x.position);
            return buildRoleEmbed(eventTitle(raidEvent), description.ToString(), signups.Take(shown).ToList(),
                // Escaped so Discord doesn't read "2." as a markdown list and renumber the gaps 2, 3, 4...
                signup => $"{positions[signup.UserID]}\\. {describe(signup)}",
                role => $"{botEmojis.ForRole(role)} {role.ToDisplayName()} ({signups.Count(x => x.Role == role)})");
        }

        private string raidRoleTitle(RaidEvent raidEvent, RaidRoles role, List<WowSignup> members)
        {
            var count = members.Count(x => x.Role == role);
            var minimum = role switch
            {
                RaidRoles.Tank => $"/{raidEvent.MinTanks} min",
                RaidRoles.Healer => $"/{raidEvent.MinHealers} min",
                _ => string.Empty,
            };
            return $"{botEmojis.ForRole(role)} {role.ToDisplayName()} ({count}{minimum})";
        }

        // A field per role, in role order. Null when the lists need more fields than Discord allows.
        private EmbedBuilder buildRoleEmbed(string title, string description, List<WowSignup> people, Func<WowSignup, string> line, Func<RaidRoles, string> roleTitle)
        {
            var embed = new EmbedBuilder().WithTitle(title).WithDescription(description);
            foreach (var role in Enum.GetValues<RaidRoles>())
            {
                var lines = people.Where(x => x.Role == role).Select(line).ToList();
                if (!addRoleFields(embed, roleTitle(role), lines))
                    return null;
            }
            return embed;
        }

        // Splits a long role list over as many fields as it needs; only the first one is titled.
        // Returns false when Discord's field limit runs out, since Discord.Net throws on the 26th field.
        private bool addRoleFields(EmbedBuilder embed, string title, List<string> lines)
        {
            if (!lines.Any())
                return tryAddField(embed, title, "None");

            var chunk = new StringBuilder();
            foreach (var line in lines)
            {
                if (chunk.Length + line.Length + Environment.NewLine.Length > MAX_FIELD_LENGTH)
                {
                    if (!tryAddField(embed, title, chunk.ToString()))
                        return false;
                    title = BLANK_FIELD_NAME;
                    chunk.Clear();
                }
                chunk.AppendLine(line);
            }
            return tryAddField(embed, title, chunk.ToString());
        }

        private bool tryAddField(EmbedBuilder embed, string name, string value)
        {
            if (embed.Fields.Count >= MAX_FIELDS)
                return false;

            embed.AddField(name, value);
            return true;
        }

        private bool fitsInAnEmbed(EmbedBuilder embed)
        {
            return embed != null && embed.Length <= MAX_EMBED_LENGTH;
        }

        private string eventTitle(RaidEvent raidEvent)
        {
            return $"{raidEvent.EventName} on {raidEvent.EventDT.ToShortDateString()} at {raidEvent.EventDT.ToString("hh:mm tt")}";
        }

        private string finalTag(RaidEvent raidEvent)
        {
            return raidEvent.FinalizedDT != null ? " - FINAL" : " - Preview";
        }

        // A spec icon says it all; a class emoji still needs the spec written out, and with no emoji the class is written too.
        private string characterLabel(WowSignup signup)
        {
            var specIcon = botEmojis.ForSpec(signup.ClassName, signup.Spec);
            if (!string.IsNullOrWhiteSpace(specIcon))
                return $"{specIcon} {signup.CharacterName}";

            var classEmoji = botEmojis.ForClass(signup.ClassName);
            if (string.IsNullOrWhiteSpace(classEmoji))
                return $"{signup.CharacterName} ({specAndClass(signup)})";

            return string.IsNullOrEmpty(signup.Spec) ? $"{classEmoji} {signup.CharacterName}" : $"{classEmoji} {signup.CharacterName} ({signup.Spec})";
        }

        private string nameWithSpec(WowSignup signup)
        {
            return string.IsNullOrEmpty(signup.Spec) ? signup.CharacterName : $"{signup.CharacterName} ({signup.Spec})";
        }

        private string specAndClass(WowSignup signup)
        {
            return string.IsNullOrEmpty(signup.Spec) ? signup.ClassName : $"{signup.Spec} {signup.ClassName}";
        }
    }
}
