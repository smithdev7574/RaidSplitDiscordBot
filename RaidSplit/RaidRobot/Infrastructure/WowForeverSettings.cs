using RaidRobot.Data.Entities;
using System.Collections.Generic;

namespace RaidRobot.Infrastructure
{
    /// <summary>
    /// The "WowForever" section of appsettings.json, used when Settings:Game is WowForever.
    /// </summary>
    public class WowForeverSettings
    {
        // Admins can override these minimums when they create an event.
        public int DefaultMinTanks { get; set; } = Constants.DEFAULT_MIN_TANKS;
        public int DefaultMinHealers { get; set; } = Constants.DEFAULT_MIN_HEALERS;
        public List<WowClass> Classes { get; set; } = new List<WowClass>();
    }
}
