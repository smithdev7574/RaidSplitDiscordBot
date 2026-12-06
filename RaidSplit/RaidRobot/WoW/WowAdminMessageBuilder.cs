using Discord;
using RaidRobot.Data.Entities;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace RaidRobot.WoW
{
    /// <summary>
    /// Builds the WoW admin posts in the admin channel: the Raid Manager post, each event's control panel,
    /// the buttons on the admin raid posts, and the menus and forms those buttons open.
    /// </summary>
    public class WowAdminMessageBuilder : IWowAdminMessageBuilder
    {
        public const string NAME_INPUT_ID = "name";
        public const string RAID_SIZE_INPUT_ID = "size";
        public const string DATE_INPUT_ID = "date";
        public const string TANKS_INPUT_ID = "tanks";
        public const string HEALERS_INPUT_ID = "healers";
        public const string ITEM_INPUT_ID = "item";
        public const string CHARACTERS_INPUT_ID = "characters";

        // Discord menus hold at most 25 options.
        public const int MAX_MENU_OPTIONS = 25;

        private readonly IWowBotEmojis botEmojis;

        public WowAdminMessageBuilder(IWowBotEmojis botEmojis)
        {
            this.botEmojis = botEmojis;
        }

        public string BuildManagerMessage()
        {
            var sb = new StringBuilder();
            sb.AppendLine("**⚙️ Raid Manager**");
            sb.AppendLine("Start here. These buttons need the Manage Server permission.");
            sb.AppendLine("1. Press **Create event** to post a signup for a new raid. Its control panel appears below.");
            sb.AppendLine("2. Follow the control panel's steps: wait for signups, preview the raids, adjust them, then finalize.");
            sb.AppendLine("**Buddies** keeps friends in the same raid and **Pre-splits** seat a base group in a raid. Both apply to every event.");
            sb.AppendLine("The slash commands still work if you'd rather type.");
            return sb.ToString();
        }

        public ComponentBuilder BuildManagerButtons()
        {
            return new ComponentBuilder()
                .WithButton("Create event", WowAdminComponentID.Build(WowAdminComponentID.ACTION_CREATE_EVENT, Guid.Empty), ButtonStyle.Success)
                .WithButton("Buddies", WowAdminComponentID.Build(WowAdminComponentID.ACTION_BUDDIES, Guid.Empty), ButtonStyle.Secondary)
                .WithButton("Pre-splits", WowAdminComponentID.Build(WowAdminComponentID.ACTION_PRESPLITS, Guid.Empty), ButtonStyle.Secondary);
        }

        public Modal BuildCreateEventForm()
        {
            return new ModalBuilder()
                .WithTitle("Create an event")
                .WithCustomId(WowAdminComponentID.Build(WowAdminComponentID.ACTION_CREATE_EVENT_FORM, Guid.Empty))
                .AddTextInput("Event name", NAME_INPUT_ID, TextInputStyle.Short, "Molten Core", 1, 50, true)
                .AddTextInput("Raid size", RAID_SIZE_INPUT_ID, TextInputStyle.Short, "40", 1, 2, true)
                .AddTextInput("Date and time", DATE_INPUT_ID, TextInputStyle.Short, "12/5/26 8:00 PM", 1, 30, true)
                .Build();
        }

        public string BuildEventPanel(RaidEvent raidEvent)
        {
            var signups = raidEvent.WowSignups.Values.ToList();
            var sb = new StringBuilder();
            sb.AppendLine($"**⚙️ {raidEvent.EventName} on {raidEvent.EventDT.ToShortDateString()} at {raidEvent.EventDT.ToString("hh:mm tt")} - Control panel**");
            sb.AppendLine($"Raids of {raidEvent.RaidSize}, at least {raidEvent.MinTanks} tanks and {raidEvent.MinHealers} healers each.");
            sb.AppendLine($"Signed up: {signups.Count}  " +
                string.Join("  ", Enum.GetValues<RaidRoles>().Select(role => $"{botEmojis.ForRole(role)} {signups.Count(x => x.Role == role)}")));

            if (raidEvent.FinalizedDT != null)
            {
                sb.AppendLine("**Step 3 of 3: Finalized.**");
                sb.AppendLine("The raids are posted for everyone and signups are locked. You can still use **Move**, **Swap** and **Send to bench** on the raid posts. Press **Reopen** to open signups again; that takes the public raids down until you finalize again.");
            }
            else if (raidEvent.WowPreviewDT != null)
            {
                sb.AppendLine($"**Step 2 of 3: Raids previewed.** {raidEvent.WowRaids.Count} raid(s), {raidEvent.WowBench.Count} on the bench.");
                sb.AppendLine("Only admins can see this preview. Use **Move**, **Swap** and **Send to bench** on the raid posts below. Press **Re-split** to start over, or **Finalize** to post the raids for everyone.");
            }
            else
            {
                sb.AppendLine("**Step 1 of 3: Signups are open.**");
                sb.AppendLine("When signups are in, press **Preview raids**. Change the raid settings or add item needs first if you need to.");
            }

            return sb.ToString();
        }

        public ComponentBuilder BuildEventPanelButtons(RaidEvent raidEvent)
        {
            var isPreviewed = raidEvent.WowPreviewDT != null;
            var isFinalized = raidEvent.FinalizedDT != null;
            var eventID = raidEvent.EventID;

            return new ComponentBuilder()
                .WithButton("Raid settings", WowAdminComponentID.Build(WowAdminComponentID.ACTION_RAID_SETTINGS, eventID), ButtonStyle.Secondary, row: 0)
                .WithButton("Add item need", WowAdminComponentID.Build(WowAdminComponentID.ACTION_ADD_ITEM_NEED, eventID), ButtonStyle.Secondary, row: 0)
                .WithButton("Remove item need", WowAdminComponentID.Build(WowAdminComponentID.ACTION_REMOVE_ITEM_NEED, eventID), ButtonStyle.Secondary, row: 0)
                .WithButton(isPreviewed ? "Re-split" : "Preview raids", WowAdminComponentID.Build(WowAdminComponentID.ACTION_PREVIEW, eventID), ButtonStyle.Primary,
                    disabled: isFinalized, row: 1)
                .WithButton("Finalize", WowAdminComponentID.Build(WowAdminComponentID.ACTION_FINALIZE, eventID), ButtonStyle.Success,
                    disabled: !isPreviewed || isFinalized, row: 1)
                .WithButton("Reopen", WowAdminComponentID.Build(WowAdminComponentID.ACTION_REOPEN, eventID), ButtonStyle.Secondary,
                    disabled: !isFinalized, row: 1)
                .WithButton("Cancel event", WowAdminComponentID.Build(WowAdminComponentID.ACTION_CANCEL, eventID), ButtonStyle.Danger, row: 1);
        }

        public ComponentBuilder BuildRaidPostButtons(RaidEvent raidEvent, int raidNumber)
        {
            var eventID = raidEvent.EventID;
            var builder = new ComponentBuilder()
                .WithButton(raidNumber == WowRaidEditor.BENCH ? "Move someone to the bench" : "Move someone here",
                    WowAdminComponentID.Build(WowAdminComponentID.ACTION_MOVE_HERE, eventID, raidNumber), ButtonStyle.Primary)
                .WithButton("Swap", WowAdminComponentID.Build(WowAdminComponentID.ACTION_SWAP, eventID, raidNumber), ButtonStyle.Secondary);

            if (raidNumber != WowRaidEditor.BENCH)
                builder.WithButton("Send to bench", WowAdminComponentID.Build(WowAdminComponentID.ACTION_SEND_TO_BENCH, eventID, raidNumber), ButtonStyle.Secondary);

            return builder;
        }

        public ComponentBuilder BuildConfirmButton(string action, RaidEvent raidEvent, string label)
        {
            return new ComponentBuilder().WithButton(label, WowAdminComponentID.Build(action, raidEvent.EventID), ButtonStyle.Danger);
        }

        public string BuildPickerPrompt(string step, int raidNumber, string firstCharacterName, int candidateCount)
        {
            var where = raidNumber == WowRaidEditor.BENCH ? "the bench" : $"Raid {raidNumber}";
            var prompt = step switch
            {
                WowAdminComponentID.ACTION_MOVE_HERE => $"Who should move to {where}?",
                WowAdminComponentID.ACTION_SEND_TO_BENCH => $"Who in {where} should go to the bench?",
                WowAdminComponentID.ACTION_SWAP => $"Who in {where} is swapping out?",
                WowAdminComponentID.ACTION_SWAP_WITH => $"Who in {where} should {firstCharacterName} swap with?",
                _ => "Pick someone.",
            };

            if (candidateCount > MAX_MENU_OPTIONS)
                prompt += $" Showing the first {MAX_MENU_OPTIONS} of {candidateCount}; use the slash commands for the rest.";

            return prompt;
        }

        public ComponentBuilder BuildSwapRaidPicker(RaidEvent raidEvent, int fromRaidNumber, string firstCharacterName, List<(int RaidNumber, int Count)> raids)
        {
            var menu = new SelectMenuBuilder()
                .WithCustomId(WowAdminComponentID.Build(WowAdminComponentID.ACTION_SWAP_RAID, raidEvent.EventID, fromRaidNumber, firstCharacterName))
                .WithPlaceholder("Which raid are they in?")
                .WithMinValues(1)
                .WithMaxValues(1);

            foreach (var raid in raids.Take(MAX_MENU_OPTIONS))
            {
                var label = raid.RaidNumber == WowRaidEditor.BENCH ? "Bench" : $"Raid {raid.RaidNumber}";
                menu.AddOption(label, raid.RaidNumber.ToString(), $"{raid.Count} people");
            }

            return new ComponentBuilder().WithSelectMenu(menu);
        }

        public ComponentBuilder BuildRolePicker(RaidEvent raidEvent, string step, int raidNumber, string firstCharacterName, List<WowAdminCandidate> candidates)
        {
            var menu = new SelectMenuBuilder()
                .WithCustomId(WowAdminComponentID.BuildRoleMenu(step, raidEvent.EventID, raidNumber, firstCharacterName))
                .WithPlaceholder("Pick a role first")
                .WithMinValues(1)
                .WithMaxValues(1);

            foreach (var role in Enum.GetValues<RaidRoles>())
            {
                var count = candidates.Count(x => x.Signup.Role == role);
                if (count > 0)
                    menu.AddOption(role.ToDisplayName(), role.ToString(), $"{count} people", WowEmotes.Parse(botEmojis.ForRole(role)));
            }

            return new ComponentBuilder().WithSelectMenu(menu);
        }

        public ComponentBuilder BuildCharacterPicker(RaidEvent raidEvent, string step, int raidNumber, string firstCharacterName, List<WowAdminCandidate> candidates)
        {
            var menu = new SelectMenuBuilder()
                .WithCustomId(WowAdminComponentID.Build(step, raidEvent.EventID, raidNumber, firstCharacterName))
                .WithPlaceholder("Pick a character")
                .WithMinValues(1)
                .WithMaxValues(1);

            foreach (var candidate in candidates.Take(MAX_MENU_OPTIONS))
            {
                var where = candidate.RaidNumber == WowRaidEditor.BENCH ? "Bench" : $"Raid {candidate.RaidNumber}";
                var signup = candidate.Signup;
                menu.AddOption(signup.CharacterName, signup.CharacterName, $"{where} - {signup.Spec} {signup.ClassName}", WowEmotes.Parse(botEmojis.ForSpec(signup.ClassName, signup.Spec) ?? botEmojis.ForRole(signup.Role)));
            }

            return new ComponentBuilder().WithSelectMenu(menu);
        }

        public Modal BuildRaidSettingsForm(RaidEvent raidEvent)
        {
            return new ModalBuilder()
                .WithTitle("Raid settings")
                .WithCustomId(WowAdminComponentID.Build(WowAdminComponentID.ACTION_RAID_SETTINGS, raidEvent.EventID))
                .AddTextInput("Raid size", RAID_SIZE_INPUT_ID, TextInputStyle.Short, null, 1, 2, true, raidEvent.RaidSize.ToString())
                .AddTextInput("Minimum tanks", TANKS_INPUT_ID, TextInputStyle.Short, null, 1, 2, true, raidEvent.MinTanks.ToString())
                .AddTextInput("Minimum healers", HEALERS_INPUT_ID, TextInputStyle.Short, null, 1, 2, true, raidEvent.MinHealers.ToString())
                .Build();
        }

        public Modal BuildItemNeedForm(RaidEvent raidEvent, bool isRemoving)
        {
            var action = isRemoving ? WowAdminComponentID.ACTION_REMOVE_ITEM_NEED : WowAdminComponentID.ACTION_ADD_ITEM_NEED;
            var charactersHint = isRemoving ? "Leave empty to remove the item for everyone" : "Names separated by spaces";
            return new ModalBuilder()
                .WithTitle(isRemoving ? "Remove an item need" : "Add an item need")
                .WithCustomId(WowAdminComponentID.Build(action, raidEvent.EventID))
                .AddTextInput("Item", ITEM_INPUT_ID, TextInputStyle.Short, "Earthshaker", 1, 100, true)
                .AddTextInput("Characters", CHARACTERS_INPUT_ID, TextInputStyle.Paragraph, charactersHint, null, 1000, !isRemoving)
                .Build();
        }

        public ComponentBuilder BuildBuddiesButtons()
        {
            return new ComponentBuilder()
                .WithButton("Set buddies", WowAdminComponentID.Build(WowAdminComponentID.ACTION_SET_BUDDIES, Guid.Empty), ButtonStyle.Primary)
                .WithButton("Remove buddies", WowAdminComponentID.Build(WowAdminComponentID.ACTION_REMOVE_BUDDIES, Guid.Empty), ButtonStyle.Secondary);
        }

        public ComponentBuilder BuildPreSplitButtons()
        {
            return new ComponentBuilder()
                .WithButton("Create", WowAdminComponentID.Build(WowAdminComponentID.ACTION_CREATE_PRESPLIT, Guid.Empty), ButtonStyle.Primary)
                .WithButton("Add characters", WowAdminComponentID.Build(WowAdminComponentID.ACTION_ADD_TO_PRESPLIT, Guid.Empty), ButtonStyle.Secondary)
                .WithButton("Remove characters", WowAdminComponentID.Build(WowAdminComponentID.ACTION_REMOVE_FROM_PRESPLIT, Guid.Empty), ButtonStyle.Secondary)
                .WithButton("Delete", WowAdminComponentID.Build(WowAdminComponentID.ACTION_DELETE_PRESPLIT, Guid.Empty), ButtonStyle.Danger);
        }

        // One form serves every buddy and pre-split button; it only asks for what that button needs.
        public Modal BuildGroupForm(string action)
        {
            var needsName = action is WowAdminComponentID.ACTION_CREATE_PRESPLIT or WowAdminComponentID.ACTION_DELETE_PRESPLIT
                or WowAdminComponentID.ACTION_ADD_TO_PRESPLIT or WowAdminComponentID.ACTION_REMOVE_FROM_PRESPLIT;
            var needsCharacters = action is not (WowAdminComponentID.ACTION_CREATE_PRESPLIT or WowAdminComponentID.ACTION_DELETE_PRESPLIT);

            var builder = new ModalBuilder()
                .WithTitle(groupFormTitle(action))
                .WithCustomId(WowAdminComponentID.Build(action, Guid.Empty));

            if (needsName)
                builder.AddTextInput("Pre-split name", NAME_INPUT_ID, TextInputStyle.Short, "Group A", 1, 50, true);
            if (needsCharacters)
                builder.AddTextInput("Characters", CHARACTERS_INPUT_ID, TextInputStyle.Paragraph, "Names separated by spaces", 1, 1000, true);

            return builder.Build();
        }

        private string groupFormTitle(string action)
        {
            return action switch
            {
                WowAdminComponentID.ACTION_SET_BUDDIES => "Make these characters buddies",
                WowAdminComponentID.ACTION_REMOVE_BUDDIES => "Remove characters from buddies",
                WowAdminComponentID.ACTION_CREATE_PRESPLIT => "Create a pre-split",
                WowAdminComponentID.ACTION_DELETE_PRESPLIT => "Delete a pre-split",
                WowAdminComponentID.ACTION_ADD_TO_PRESPLIT => "Add characters to a pre-split",
                WowAdminComponentID.ACTION_REMOVE_FROM_PRESPLIT => "Remove characters from a pre-split",
                _ => "Raid Manager",
            };
        }
    }
}
