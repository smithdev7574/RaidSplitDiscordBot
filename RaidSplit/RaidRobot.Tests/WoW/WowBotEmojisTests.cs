using Discord;
using RaidRobot.Data.Entities;
using RaidRobot.Tests.Fakes;
using RaidRobot.WoW;

namespace RaidRobot.Tests.WoW
{
    /// <summary>
    /// Emoji names must match the PNG file names in Images, and anything without an image falls back to the old emojis.
    /// </summary>
    public class WowBotEmojisTests
    {
        private const string FERAL_TANK_ICON = "<:druid_feraltank:1234567890123456789>";

        private readonly FakeConfiguration config = new FakeConfiguration();
        private readonly WowBotEmojis botEmojis;

        public WowBotEmojisTests()
        {
            botEmojis = new WowBotEmojis(null, config);
            botEmojis.Remember("druid_feraltank", FERAL_TANK_ICON);
        }

        [Theory]
        [InlineData("Druid", "Feral Tank", "druid_feraltank")]
        [InlineData("Druid", "Feral DPS", "druid_feraldps")]
        [InlineData("Hunter", "Beast Mastery", "hunter_beastmastery")]
        [InlineData("Warrior", "Protection", "warrior_protection")]
        public void SpecEmojiName_MatchesTheImageFileNames(string className, string specName, string expected)
        {
            Assert.Equal(expected, WowBotEmojis.SpecEmojiName(className, specName));
        }

        [Fact]
        public void EverySpecInTheConfig_HasAValidEmojiName()
        {
            var names = config.WowForever.Classes.SelectMany(c => c.Specs.Select(s => WowBotEmojis.SpecEmojiName(c.Name, s.Name))).ToList();

            Assert.All(names, name => Assert.Matches("^[a-z0-9_]{2,32}$", name));
            Assert.Equal(names.Count, names.Distinct().Count());
        }

        [Fact]
        public void RoleEmojiName_MatchesTheReadme()
        {
            Assert.Equal("role_meleedps", WowBotEmojis.RoleEmojiName(RaidRoles.MeleeDps));
        }

        [Fact]
        public void ForSpec_UsesTheImage_OrNothingWhenThereIsNone()
        {
            Assert.Equal(FERAL_TANK_ICON, botEmojis.ForSpec("Druid", "Feral Tank"));
            Assert.Equal(FERAL_TANK_ICON, botEmojis.ForSpec("druid", "feral tank"));
            Assert.Null(botEmojis.ForSpec("Druid", "Balance"));
            Assert.Null(botEmojis.ForSpec("Druid", null));
        }

        [Fact]
        public void ClassesAndRoles_FallBackToTheConfiguredEmojis()
        {
            config.WowForever.Classes.Single(x => x.Name == "Warrior").EmojiCode = "🤎";

            Assert.Equal("🤎", botEmojis.ForClass("Warrior"));
            Assert.Null(botEmojis.ForClass("Mage"));
            Assert.Equal("🛡️", botEmojis.ForRole(RaidRoles.Tank));
        }

        [Fact]
        public void RaidPosts_AndSpecPicker_ShowTheSpecIcon()
        {
            var builder = new WowMessageBuilder(config, botEmojis);
            var raidEvent = new RaidEvent() { EventName = "MC", RaidSize = 10, MinTanks = 1, MinHealers = 1 };
            var members = new List<WowSignup>()
            {
                new WowSignup() { UserID = 1, CharacterName = "Bear", ClassName = "Druid", Spec = "Feral Tank", Role = RaidRoles.Tank },
                new WowSignup() { UserID = 2, CharacterName = "Moon", ClassName = "Druid", Spec = "Balance", Role = RaidRoles.RangedDps },
            };

            var message = EmbedText.Of(builder.BuildRaidMessage(raidEvent, 1, members, new List<string>()));
            var menu = (SelectMenuComponent)builder.BuildSpecPicker(raidEvent, new GuildMember() { CharacterName = "Bear", ClassName = "Druid" }, config.WowForever.Classes.Single(x => x.Name == "Druid").Specs)
                .Build().Components.OfType<ActionRowComponent>().Single().Components.Single();

            Assert.Contains($"{FERAL_TANK_ICON} Bear", message);
            Assert.DoesNotContain("(Feral Tank)", message);
            Assert.Contains("Moon (Balance Druid)", message);
            Assert.Equal("druid_feraltank", menu.Options.Single(x => x.Value == "Feral Tank").Emote.Name);
            Assert.Equal("🏹", menu.Options.Single(x => x.Value == "Balance").Emote.Name);
        }
    }
}
