namespace RaidRobot.WoW
{
    /// <summary>
    /// Friendly names for raid roles in Discord messages and buttons.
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
    }
}
