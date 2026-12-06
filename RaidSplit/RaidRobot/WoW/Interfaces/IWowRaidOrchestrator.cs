using RaidRobot.Data.Entities;
using System.Threading.Tasks;

namespace RaidRobot.WoW
{
    public interface IWowRaidOrchestrator
    {
        Task<(bool WasSuccessful, string Message)> Preview(RaidEvent raidEvent);
        Task<(bool WasSuccessful, string Message)> Move(RaidEvent raidEvent, string characterName, int raidNumber);
        Task<(bool WasSuccessful, string Message)> Swap(RaidEvent raidEvent, string firstCharacterName, string secondCharacterName);
        Task<(bool WasSuccessful, string Message)> SetRaidSettings(RaidEvent raidEvent, int raidSize, int minTanks, int minHealers);
        Task<(bool WasSuccessful, string Message)> Finalize(RaidEvent raidEvent);
        Task<(bool WasSuccessful, string Message)> Open(RaidEvent raidEvent);
        Task<(bool WasSuccessful, string Message)> Cancel(RaidEvent raidEvent);
        Task RefreshAnnouncements(RaidEvent raidEvent);
    }
}
