using Discord;
using RaidRobot.Data.Entities;
using System.Collections.Generic;

namespace RaidRobot.WoW
{
    public interface IWowAdminMessageBuilder
    {
        string BuildManagerMessage();
        ComponentBuilder BuildManagerButtons();
        Modal BuildCreateEventForm();
        string BuildEventPanel(RaidEvent raidEvent);
        ComponentBuilder BuildEventPanelButtons(RaidEvent raidEvent);
        ComponentBuilder BuildRaidPostButtons(RaidEvent raidEvent, int raidNumber);
        ComponentBuilder BuildConfirmButton(string action, RaidEvent raidEvent, string label);
        string BuildPickerPrompt(string step, int raidNumber, string firstCharacterName, int candidateCount);
        ComponentBuilder BuildSwapRaidPicker(RaidEvent raidEvent, int fromRaidNumber, string firstCharacterName, List<(int RaidNumber, int Count)> raids);
        ComponentBuilder BuildRolePicker(RaidEvent raidEvent, string step, int raidNumber, string firstCharacterName, List<WowAdminCandidate> candidates);
        ComponentBuilder BuildCharacterPicker(RaidEvent raidEvent, string step, int raidNumber, string firstCharacterName, List<WowAdminCandidate> candidates);
        Modal BuildRaidSettingsForm(RaidEvent raidEvent);
        Modal BuildItemNeedForm(RaidEvent raidEvent, bool isRemoving);
        ComponentBuilder BuildBuddiesButtons();
        ComponentBuilder BuildPreSplitButtons();
        Modal BuildGroupForm(string action);
    }
}
