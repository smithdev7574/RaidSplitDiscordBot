using RaidRobot.Data;
using RaidRobot.Data.Entities;
using System.Collections.Concurrent;

namespace RaidRobot.Tests.Fakes
{
    /// <summary>
    /// An in-memory data store that never touches disk.
    /// </summary>
    public class FakeSplitDataStore : ISplitDataStore
    {
        public ConcurrentDictionary<Guid, RaidEvent> Events { get; } = new ConcurrentDictionary<Guid, RaidEvent>();
        public ConcurrentDictionary<string, GuildMember> Roster { get; } = new ConcurrentDictionary<string, GuildMember>();
        public ConcurrentDictionary<ulong, UnknownMessage> UnknownMessages { get; } = new ConcurrentDictionary<ulong, UnknownMessage>();
        public ConcurrentDictionary<string, PreSplit> PreSplits { get; } = new ConcurrentDictionary<string, PreSplit>();
        public ConcurrentDictionary<ulong, MessageDetail> WowManagerMessages { get; } = new ConcurrentDictionary<ulong, MessageDetail>();

        public string UpdateRoster(List<GuildMember> roster) => string.Empty;
        public void SaveChanges() { }
    }
}
