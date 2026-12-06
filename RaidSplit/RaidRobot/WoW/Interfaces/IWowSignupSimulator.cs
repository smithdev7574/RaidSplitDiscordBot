using RaidRobot.Data.Entities;

namespace RaidRobot.WoW
{
    public interface IWowSignupSimulator
    {
        (bool WasSuccessful, string Message) SimulateSignups(RaidEvent raidEvent, int count);
    }
}
