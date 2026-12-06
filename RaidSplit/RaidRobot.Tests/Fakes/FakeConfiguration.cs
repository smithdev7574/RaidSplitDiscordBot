using RaidRobot.Data.Entities;
using RaidRobot.Infrastructure;

namespace RaidRobot.Tests.Fakes
{
    /// <summary>
    /// WoW Forever configuration with the same class and spec table as appsettings.json.
    /// </summary>
    public class FakeConfiguration : IRaidSplitConfiguration
    {
        private const RaidRoles T = RaidRoles.Tank;
        private const RaidRoles H = RaidRoles.Healer;
        private const RaidRoles M = RaidRoles.MeleeDps;
        private const RaidRoles R = RaidRoles.RangedDps;

        public Settings Settings { get; } = new Settings() { Game = Games.WowForever, MessagePrefix = "!rr" };
        public List<RaidType> RaidTypes { get; } = new List<RaidType>();
        public List<GameClass> Classes { get; } = new List<GameClass>();
        public WowForeverSettings WowForever { get; } = new WowForeverSettings()
        {
            Classes = new List<WowClass>()
            {
                wowClass("Druid", spec("Balance", R), spec("Feral Tank", T), spec("Feral DPS", M), spec("Restoration", H)),
                wowClass("Hunter", spec("Beast Mastery", R), spec("Marksmanship", R), spec("Survival", M)),
                wowClass("Mage", spec("Arcane", R), spec("Fire", R), spec("Frost", R)),
                wowClass("Paladin", spec("Holy", H), spec("Protection", T), spec("Retribution", M)),
                wowClass("Priest", spec("Discipline", H), spec("Holy", H), spec("Shadow", R)),
                wowClass("Rogue", spec("Assassination", M), spec("Combat", M), spec("Subtlety", M)),
                wowClass("Shaman", spec("Elemental", R), spec("Enhancement", M), spec("Restoration", H)),
                wowClass("Warlock", spec("Affliction", R), spec("Demonology", R), spec("Destruction", R)),
                wowClass("Warrior", spec("Arms", M), spec("Fury", M), spec("Protection", T)),
            },
        };

        private static WowClass wowClass(string name, params WowSpec[] specs)
        {
            return new WowClass()
            {
                Name = name,
                Specs = specs.ToList(),
            };
        }

        private static WowSpec spec(string name, RaidRoles role)
        {
            return new WowSpec() { Name = name, Role = role };
        }
    }
}
