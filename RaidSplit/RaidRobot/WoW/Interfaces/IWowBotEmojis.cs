using RaidRobot.Data.Entities;

namespace RaidRobot.WoW
{
    public interface IWowBotEmojis
    {
        void Initialize();
        string ForSpec(string className, string specName);
        string ForClass(string className);
        string ForRole(RaidRoles role);
    }
}
