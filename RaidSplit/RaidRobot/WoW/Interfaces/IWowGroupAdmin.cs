using System.Collections.Generic;

namespace RaidRobot.WoW
{
    public interface IWowGroupAdmin
    {
        (bool WasSuccessful, string Message) SetBuddies(string characterNames);
        (bool WasSuccessful, string Message) RemoveBuddies(string characterNames);
        (bool WasSuccessful, string Message) ViewBuddies();
        (bool WasSuccessful, string Message) CreatePreSplit(string name);
        (bool WasSuccessful, string Message) DeletePreSplit(string name);
        (bool WasSuccessful, string Message) AddToPreSplit(string name, string characterNames);
        (bool WasSuccessful, string Message) RemoveFromPreSplit(string name, string characterNames);
        (bool WasSuccessful, string Message) ViewPreSplits();
        List<string> PreSplitNames();
    }
}
