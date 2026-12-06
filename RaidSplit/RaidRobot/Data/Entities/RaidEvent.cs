using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace RaidRobot.Data.Entities
{
    public class RaidEvent
    {
        public Guid EventID { get; set; } = Guid.NewGuid();
        public string EventName { get; set; }
        public DateTime EventDT { get; set; }
        public DateTime ExpirationDT { get; set; }
        public ulong GuildID { get; set; }
        public ulong UserID { get; set; }
        public string UserName { get; set; }

        public RaidType RaidType { get; set; }
        public List<ItemNeed> ItemNeeds { get; set; } = new List<ItemNeed>();
        public int SubSplitCount { get; set; }

        public Dictionary<int, Split> Splits { get; set; } = new Dictionary<int, Split>();
        public Dictionary<string, SplitAttendee> LateMembers { get; set; } = new Dictionary<string, SplitAttendee>();

        public Dictionary<MessageContexts, MessageDetail> Messages { get; set; } = new Dictionary<MessageContexts, MessageDetail>();

        public DateTime? FinalizedDT { get; set; }

        public string SourceEventName { get; set; }
        public int SourceEventSplitNumber { get; set; }
        public bool IsASubSplit { get; set; }

        public Dictionary<DateTime, Dictionary<int, Split>> SplitHistory { get; set; } = new Dictionary<DateTime, Dictionary<int, Split>>();

        // WoW Forever only. EverQuest events leave these empty and use RaidType instead.
        public int RaidSize { get; set; }
        public int MinTanks { get; set; }
        public int MinHealers { get; set; }
        public Dictionary<ulong, WowSignup> WowSignups { get; set; } = new Dictionary<ulong, WowSignup>();
        public DateTime? WowPreviewDT { get; set; }
        public List<WowRaidAssignment> WowRaids { get; set; } = new List<WowRaidAssignment>();
        public List<ulong> WowBench { get; set; } = new List<ulong>();
        public MessageDetail WowBenchMessage { get; set; }
        public MessageDetail WowBenchAdminMessage { get; set; }


        public override string ToString()
        {
            return $"{EventName} {EventDT}";
        }
    }
}
