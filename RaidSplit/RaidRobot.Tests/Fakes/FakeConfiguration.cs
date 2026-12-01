using RaidRobot.Data.Entities;
using RaidRobot.Infrastructure;

namespace RaidRobot.Tests.Fakes
{
    /// <summary>
    /// WoW Forever configuration with the same class table as appsettings.json.
    /// </summary>
    public class FakeConfiguration : IRaidSplitConfiguration
    {
        public Settings Settings { get; } = new Settings() { Game = Games.WowForever, MessagePrefix = "!rr" };
        public List<RaidType> RaidTypes { get; } = new List<RaidType>();
        public List<GameClass> Classes { get; } = new List<GameClass>();
        public WowForeverSettings WowForever { get; } = new WowForeverSettings()
        {
            Classes = new List<WowClass>()
            {
                wowClass("Druid", RaidRoles.Tank, RaidRoles.Healer, RaidRoles.MeleeDps, RaidRoles.RangedDps),
                wowClass("Hunter", RaidRoles.MeleeDps, RaidRoles.RangedDps),
                wowClass("Mage", RaidRoles.RangedDps),
                wowClass("Paladin", RaidRoles.Tank, RaidRoles.Healer, RaidRoles.MeleeDps),
                wowClass("Priest", RaidRoles.Healer, RaidRoles.RangedDps),
                wowClass("Rogue", RaidRoles.MeleeDps),
                wowClass("Shaman", RaidRoles.Healer, RaidRoles.MeleeDps, RaidRoles.RangedDps),
                wowClass("Warlock", RaidRoles.RangedDps),
                wowClass("Warrior", RaidRoles.Tank, RaidRoles.MeleeDps),
            },
        };

        private static WowClass wowClass(string name, params RaidRoles[] roles)
        {
            return new WowClass() { Name = name, Roles = roles.ToList() };
        }
    }
}
