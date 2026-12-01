namespace RaidRobot.WoW
{
    /// <summary>
    /// Friendly names and emojis for raid roles in Discord messages and buttons.
    /// </summary>
    public static class RaidRoleExtensions
    {
        public static string ToDisplayName(this RaidRoles role)
        {
            return role switch
            {
                RaidRoles.MeleeDps => "Melee DPS",
                RaidRoles.RangedDps => "Ranged DPS",
                _ => role.ToString(),
            };
        }

        public static string ToEmoji(this RaidRoles role)
        {
            return role switch
            {
                RaidRoles.Tank => "🛡️",
                RaidRoles.Healer => "🩹",
                RaidRoles.MeleeDps => "⚔️",
                RaidRoles.RangedDps => "🏹",
                _ => string.Empty,
            };
        }
    }
}
