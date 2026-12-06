using RaidRobot.Data.Entities;
using System.Collections.Generic;

namespace RaidRobot.WoW
{
    public interface IWowItemNeeds
    {
        (bool WasSuccessful, string Message) Add(RaidEvent raidEvent, string item, string characterNames);
        (bool WasSuccessful, string Message) Remove(RaidEvent raidEvent, string item, string characterNames);
        List<string> ItemsFor(RaidEvent raidEvent);
    }
}
