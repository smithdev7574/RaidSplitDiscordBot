namespace RaidRobot.Data.Entities
{
    /// <summary>
    /// A talent spec within a WoW Forever class and the raid role it plays. Picking a spec at signup picks the role.
    /// </summary>
    public class WowSpec
    {
        public string Name { get; set; }
        public RaidRoles Role { get; set; }
    }
}
