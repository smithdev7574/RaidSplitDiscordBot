using Microsoft.Extensions.Configuration;
using RaidRobot.Data.Entities;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace RaidRobot.Infrastructure
{
    public class Configuration : IRaidSplitConfiguration
    {
        private Settings settings;
        private List<RaidType> raidTypes;
        private List<GameClass> classes;
        private WowForeverSettings wowForever;
        public Settings Settings => settings;
        public List<RaidType> RaidTypes => raidTypes;
        public List<GameClass> Classes => classes;
        public WowForeverSettings WowForever => wowForever;


        public Configuration()
        {
            Console.WriteLine("Loading Configuration...");
            var builder = new ConfigurationBuilder()
                .AddJsonFile("appsettings.json", optional: false);

            var config = builder.Build();
            settings = config.GetSection("Settings").Get<Settings>();
            raidTypes = config.GetSection("RaidTypes").Get<List<RaidType>>() ?? new List<RaidType>();
            classes = config.GetSection("Classes").Get<List<GameClass>>() ?? new List<GameClass>();
            wowForever = config.GetSection("WowForever").Get<WowForeverSettings>() ?? new WowForeverSettings();
            wowForever.DefaultMinTanks = Math.Clamp(wowForever.DefaultMinTanks, 0, Constants.MAX_RAID_SIZE);
            wowForever.DefaultMinHealers = Math.Clamp(wowForever.DefaultMinHealers, 0, Constants.MAX_RAID_SIZE);

            if (settings.Game == Games.WowForever)
                warnIfWowForeverIsMissing();
            else
                warnIfEverQuestIsMissing();

            Console.WriteLine($"Configuration Loaded.  Game: {settings.Game}, Index: {settings.Index}, BackupPath: {settings.BackupPath}");
        }

        private void warnIfEverQuestIsMissing()
        {
            if (!raidTypes.Any())
                Console.WriteLine("***WARNING*** You have no raid types in your appsettings.json file. Look at the readme for help.");

            if (!classes.Any())
                Console.WriteLine("***WARNING*** You have no classes in your appsettings.json file. Look at the readme for help.");
        }

        private void warnIfWowForeverIsMissing()
        {
            if (!wowForever.Classes.Any())
                Console.WriteLine("***WARNING*** You have no WowForever classes in your appsettings.json file. Look at the readme for help.");

            var classesWithoutRoles = wowForever.Classes.Where(x => !x.Roles.Any()).Select(x => x.Name).ToList();
            if (classesWithoutRoles.Any())
                Console.WriteLine($"***WARNING*** These WowForever classes have no roles and can't sign up: {string.Join(", ", classesWithoutRoles)}");
        }
    }
}
