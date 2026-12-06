using System;

namespace RaidRobot.WoW
{
    /// <summary>
    /// Builds and reads the custom IDs on the WoW admin posts' buttons, menus and forms.
    /// Format: wowadmin|Action|EventID|RaidNumber|CharacterName. The Raid Manager post has no event, so its EventID is empty,
    /// and raid number 0 means the bench.
    /// </summary>
    public class WowAdminComponentID
    {
        // Raid Manager post
        public const string ACTION_CREATE_EVENT = "Create";
        public const string ACTION_CREATE_EVENT_FORM = "CreateForm";
        public const string ACTION_BUDDIES = "Buddies";
        public const string ACTION_SET_BUDDIES = "SetBuddies";
        public const string ACTION_REMOVE_BUDDIES = "RemoveBuddies";
        public const string ACTION_PRESPLITS = "PreSplits";
        public const string ACTION_CREATE_PRESPLIT = "NewPreSplit";
        public const string ACTION_DELETE_PRESPLIT = "DelPreSplit";
        public const string ACTION_ADD_TO_PRESPLIT = "AddPreSplit";
        public const string ACTION_REMOVE_FROM_PRESPLIT = "RemPreSplit";

        // Event control panel
        // The ID stays "Minimums" so control panels posted before raid size was added keep working.
        public const string ACTION_RAID_SETTINGS = "Minimums";
        public const string ACTION_ADD_ITEM_NEED = "AddItem";
        public const string ACTION_REMOVE_ITEM_NEED = "RemoveItem";
        public const string ACTION_PREVIEW = "Preview";
        public const string ACTION_CONFIRM_PREVIEW = "PreviewYes";
        public const string ACTION_FINALIZE = "Finalize";
        public const string ACTION_REOPEN = "Reopen";
        public const string ACTION_CANCEL = "Cancel";
        public const string ACTION_CONFIRM_CANCEL = "CancelYes";

        // Raid and bench posts
        public const string ACTION_MOVE_HERE = "Move";
        public const string ACTION_SEND_TO_BENCH = "Bench";
        public const string ACTION_SWAP = "Swap";
        public const string ACTION_SWAP_WITH = "SwapWith";
        // Picks the raid the swap partner is in; its RaidNumber is the first person's raid and the value picked is the partner's.
        public const string ACTION_SWAP_RAID = "SwapRaid";

        // A step's button and its character menu share the step's action; its role menu adds this suffix.
        private const string ROLE_MENU_SUFFIX = "Role";
        private const string PREFIX = "wowadmin";
        private const char SEPARATOR = '|';

        public string Action { get; set; }
        public Guid EventID { get; set; }
        public int RaidNumber { get; set; }
        public string CharacterName { get; set; }

        public bool IsRoleMenu => Action.EndsWith(ROLE_MENU_SUFFIX);
        public string Step => IsRoleMenu ? Action.Substring(0, Action.Length - ROLE_MENU_SUFFIX.Length) : Action;

        public static string Build(string action, Guid eventID, int raidNumber = 0, string characterName = null)
        {
            return string.Join(SEPARATOR, PREFIX, action, eventID, raidNumber, characterName ?? string.Empty);
        }

        public static string BuildRoleMenu(string step, Guid eventID, int raidNumber, string characterName = null)
        {
            return Build(step + ROLE_MENU_SUFFIX, eventID, raidNumber, characterName);
        }

        public static bool TryParse(string customID, out WowAdminComponentID componentID)
        {
            componentID = null;
            var parts = customID?.Split(SEPARATOR);
            if (parts == null || parts.Length != 5 || parts[0] != PREFIX
                || !Guid.TryParse(parts[2], out var eventID) || !int.TryParse(parts[3], out var raidNumber))
                return false;

            componentID = new WowAdminComponentID()
            {
                Action = parts[1],
                EventID = eventID,
                RaidNumber = raidNumber,
                CharacterName = string.IsNullOrEmpty(parts[4]) ? null : parts[4],
            };
            return true;
        }
    }
}
