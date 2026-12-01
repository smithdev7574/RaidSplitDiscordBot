namespace RaidRobot.WoW
{
    public interface IWowRaidSplitter
    {
        WowSplitResult Split(WowSplitRequest request);
    }
}
