using System;

namespace RaidRobot.WoW
{
    /// <summary>
    /// Builds and reads the custom IDs on WoW signup buttons, menus and forms, so a click can be traced back to its event and role.
    /// Format: wow|Action|EventID|Role
    /// </summary>
    public class WowComponentID
    {
        public const string ACTION_SIGN_UP = "SignUp";
        public const string ACTION_WITHDRAW = "Withdraw";
        public const string ACTION_ADD_CHARACTER = "AddCharacter";
        public const string ACTION_PICK_CHARACTER = "PickCharacter";
        public const string ACTION_CHARACTER_FORM = "CharacterForm";

        private const string PREFIX = "wow";
        private const char SEPARATOR = '|';

        public string Action { get; set; }
        public Guid EventID { get; set; }
        public RaidRoles? Role { get; set; }

        public static string Build(string action, Guid eventID, RaidRoles? role = null)
        {
            return string.Join(SEPARATOR, PREFIX, action, eventID, role?.ToString() ?? string.Empty);
        }

        public static bool TryParse(string customID, out WowComponentID componentID)
        {
            componentID = null;
            var parts = customID?.Split(SEPARATOR);
            if (parts == null || parts.Length != 4 || parts[0] != PREFIX || !Guid.TryParse(parts[2], out var eventID))
                return false;

            RaidRoles? role = null;
            if (Enum.TryParse<RaidRoles>(parts[3], out var parsedRole))
                role = parsedRole;

            componentID = new WowComponentID() { Action = parts[1], EventID = eventID, Role = role };
            return true;
        }
    }
}
