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

        // Folder of PNGs the bot uploads as its emojis. Blank means the Images folder next to the bot.
        public string ImagesFolder { get; set; }
    }
}
