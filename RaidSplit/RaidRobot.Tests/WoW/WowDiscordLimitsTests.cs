using RaidRobot.Data.Entities;
using RaidRobot.Tests.Fakes;
using RaidRobot.WoW;

namespace RaidRobot.Tests.WoW
{
    /// <summary>
    /// Discord rejects oversized messages and malformed commands at runtime; these catch that before the bot is run.
    /// </summary>
    public class WowDiscordLimitsTests
    {
        private const int DISCORD_MESSAGE_LIMIT = 2000;

        private readonly WowMessageBuilder builder = new WowMessageBuilder(new FakeConfiguration());
        private readonly RaidEvent raidEvent = new RaidEvent()
        {
            EventName = "Naxxramas",
            EventDT = new DateTime(2026, 12, 5, 20, 0, 0),
            RaidSize = 40,
            MinTanks = 4,
            MinHealers = 8,
        };

        [Fact]
        public void SlashCommandDefinitions_AreValid()
        {
            // Discord.Net validates names, descriptions and option order when building.
            var commands = WowSlashCommandDefinitions.Build();

            Assert.Equal(12, commands.Length);
        }

        [Fact]
        public void ClassEmoji_ReplacesTheClassNameWhenConfigured()
        {
            var config = new FakeConfiguration();
            config.WowForever.Classes.Single(x => x.Name == "Warrior").EmojiCode = "🤎";
            var emojiBuilder = new WowMessageBuilder(config);
            var members = new List<WowSignup>()
            {
                new WowSignup() { UserID = 1, CharacterName = "Tankalot", ClassName = "Warrior", Role = RaidRoles.Tank },
                new WowSignup() { UserID = 2, CharacterName = "Leafy", ClassName = "Druid", Role = RaidRoles.Healer },
            };

            var message = emojiBuilder.BuildRaidMessage(raidEvent, 1, members, new List<string>());

            Assert.Contains("🤎 Tankalot", message);
            Assert.Contains("Leafy (Druid)", message);
            Assert.Contains("🛡️ **Tank**", message);
        }

        [Fact]
        public void CustomServerEmojis_StillFitAFortyPersonRaid()
        {
            var config = new FakeConfiguration();
            foreach (var wowClass in config.WowForever.Classes)
            {
                wowClass.EmojiCode = $"<:{wowClass.Name.ToLower()}classicon:556197385554886677>";
            }

            var message = new WowMessageBuilder(config).BuildRaidMessage(raidEvent, 1, signups(40), new List<string>());

            Assert.True(message.Length <= DISCORD_MESSAGE_LIMIT, $"{message.Length} characters");
        }

        [Theory]
        [InlineData("<:warrior:556197385643098118>", typeof(Discord.Emote))]
        [InlineData("🤎", typeof(Discord.Emoji))]
        public void WowEmotes_ReadCustomAndStandardEmojis(string code, Type expected)
        {
            Assert.IsType(expected, WowEmotes.Parse(code));
        }

        [Fact]
        public void WowEmotes_BlankCodeMeansNoEmoji()
        {
            Assert.Null(WowEmotes.Parse(" "));
        }

        [Fact]
        public void SignupComponents_AreValid()
        {
            builder.BuildRegistrationButtons(raidEvent).Build();
            builder.BuildCharacterForm(raidEvent, RaidRoles.Tank);
            builder.BuildCharacterPicker(raidEvent, RaidRoles.Tank, new List<GuildMember>()
            {
                new GuildMember() { CharacterName = "Tankalot", ClassName = "Warrior" },
                new GuildMember() { CharacterName = "Leafy", ClassName = "Druid" },
            }).Build();
        }

        [Fact]
        public void ComponentIDs_RoundTripAndFitDiscordsLimit()
        {
            var id = WowComponentID.Build(WowComponentID.ACTION_PICK_CHARACTER, raidEvent.EventID, RaidRoles.RangedDps);

            Assert.True(id.Length <= 100);
            Assert.True(WowComponentID.TryParse(id, out var parsed));
            Assert.Equal(WowComponentID.ACTION_PICK_CHARACTER, parsed.Action);
            Assert.Equal(raidEvent.EventID, parsed.EventID);
            Assert.Equal(RaidRoles.RangedDps, parsed.Role);
            Assert.False(WowComponentID.TryParse("Warrior", out _));
        }

        [Fact]
        public void FullFortyPersonRaidMessage_FitsInOneMessage()
        {
            var members = signups(40);

            var message = builder.BuildRaidMessage(raidEvent, 1, members, new List<string>() { "Raid 1 has 3 of 4 tanks." });

            Assert.True(message.Length <= DISCORD_MESSAGE_LIMIT, $"{message.Length} characters");
            Assert.Contains("(40/40)", message);
        }

        [Fact]
        public void HugeBench_IsCutShortToFitOneMessage()
        {
            var message = builder.BuildBenchMessage(raidEvent, signups(200));

            Assert.True(message.Length <= DISCORD_MESSAGE_LIMIT, $"{message.Length} characters");
            Assert.Contains("more.", message);
        }

        [Fact]
        public void HugeAttendeeList_FitsInOneMessage()
        {
            raidEvent.WowSignups = signups(100).ToDictionary(x => x.UserID, x => x);

            var message = builder.BuildAttendeeMessage(raidEvent);

            Assert.True(message.Length <= DISCORD_MESSAGE_LIMIT, $"{message.Length} characters");
        }

        private static List<WowSignup> signups(int count)
        {
            return Enumerable.Range(1, count).Select(x => new WowSignup()
            {
                UserID = (ulong)x,
                CharacterName = $"Character{x:D3}",
                ClassName = "Paladin",
                Role = (RaidRoles)(x % 4 + 1),
                SignupDT = new DateTime(2026, 12, 1).AddMinutes(x),
            }).ToList();
        }
    }
}
