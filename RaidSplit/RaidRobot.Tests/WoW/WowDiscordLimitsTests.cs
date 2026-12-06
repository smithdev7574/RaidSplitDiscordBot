using Discord;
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
        private const int EMBED_DESCRIPTION_LIMIT = 4096;
        private const int EMBED_TOTAL_LIMIT = 6000;
        private const int EMBED_FIELD_LIMIT = 25;
        private const int EMBED_FIELD_VALUE_LIMIT = 1024;

        private readonly WowMessageBuilder builder = builderFor(new FakeConfiguration());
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

            Assert.Equal(13, commands.Length);
        }

        [Fact]
        public void ClassEmoji_ReplacesTheClassNameWhenConfigured()
        {
            var config = new FakeConfiguration();
            config.WowForever.Classes.Single(x => x.Name == "Warrior").EmojiCode = "🤎";
            var emojiBuilder = builderFor(config);
            var members = new List<WowSignup>()
            {
                new WowSignup() { UserID = 1, CharacterName = "Tankalot", ClassName = "Warrior", Role = RaidRoles.Tank },
                new WowSignup() { UserID = 2, CharacterName = "Leafy", ClassName = "Druid", Role = RaidRoles.Healer },
            };

            var message = EmbedText.Of(emojiBuilder.BuildRaidMessage(raidEvent, 1, members, new List<string>()));

            Assert.Contains("🤎 Tankalot", message);
            Assert.Contains("Leafy (Druid)", message);
            Assert.Contains("🛡️ Tank (1/4 min)", message);
        }

        [Fact]
        public void Spec_IsShownNextToTheCharacter()
        {
            var config = new FakeConfiguration();
            config.WowForever.Classes.Single(x => x.Name == "Warrior").EmojiCode = "🤎";
            var members = new List<WowSignup>()
            {
                new WowSignup() { UserID = 1, CharacterName = "Tankalot", ClassName = "Warrior", Role = RaidRoles.Tank, Spec = "Protection" },
                new WowSignup() { UserID = 2, CharacterName = "Leafy", ClassName = "Druid", Role = RaidRoles.Healer, Spec = "Restoration" },
            };

            var message = EmbedText.Of(builderFor(config).BuildRaidMessage(raidEvent, 1, members, new List<string>()));

            Assert.Contains("🤎 Tankalot (Protection)", message);
            Assert.Contains("Leafy (Restoration Druid)", message);
        }

        [Fact]
        public void SpecPicker_ListsEverySpecWithItsRoleAndCarriesTheCharacter()
        {
            var config = new FakeConfiguration();
            var character = new GuildMember() { CharacterName = "Leafy", ClassName = "Druid" };
            var specs = config.WowForever.Classes.Single(x => x.Name == "Druid").Specs;

            var menu = (SelectMenuComponent)builder.BuildSpecPicker(raidEvent, character, specs).Build()
                .Components.OfType<ActionRowComponent>().Single().Components.Single();

            Assert.True(WowComponentID.TryParse(menu.CustomId, out var parsed));
            Assert.Equal(WowComponentID.ACTION_PICK_SPEC, parsed.Action);
            Assert.Equal("Leafy", parsed.CharacterName);
            Assert.Equal(new[] { "Balance", "Feral Tank", "Feral DPS", "Restoration" }, menu.Options.Select(x => x.Value));
            Assert.Equal(new[] { "Ranged DPS", "Tank", "Melee DPS", "Healer" }, menu.Options.Select(x => x.Description));
        }

        [Fact]
        public void RegistrationButtons_AreSignUpAddCharacterAndWithdraw()
        {
            var buttons = builder.BuildRegistrationButtons(raidEvent).Build()
                .Components.OfType<ActionRowComponent>().SelectMany(x => x.Components).Cast<ButtonComponent>();

            Assert.Equal(new[] { "Sign up", "Add character", "Withdraw" }, buttons.Select(x => x.Label));
        }

        [Fact]
        public void CustomServerEmojis_StillFitAFortyPersonRaid()
        {
            var config = new FakeConfiguration();
            foreach (var wowClass in config.WowForever.Classes)
            {
                wowClass.EmojiCode = $"<:{wowClass.Name.ToLower()}classicon:556197385554886677>";
            }

            var message = EmbedText.Of(builderFor(config).BuildRaidMessage(raidEvent, 1, signups(40), new List<string>()));

            Assert.True(message.Length <= EMBED_TOTAL_LIMIT, $"{message.Length} characters");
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
            builder.BuildCharacterForm(raidEvent, true);
            builder.BuildCharacterForm(raidEvent, false);
            builder.BuildCharacterPicker(raidEvent, new List<GuildMember>()
            {
                new GuildMember() { CharacterName = "Tankalot", ClassName = "Warrior" },
                new GuildMember() { CharacterName = "Leafy", ClassName = "Druid" },
            }).Build();
        }

        [Fact]
        public void ComponentIDs_RoundTripAndFitDiscordsLimit()
        {
            var id = WowComponentID.Build(WowComponentID.ACTION_PICK_SPEC, raidEvent.EventID, "Waytoolongnam");

            Assert.True(id.Length <= 100);
            Assert.True(WowComponentID.TryParse(id, out var parsed));
            Assert.Equal(WowComponentID.ACTION_PICK_SPEC, parsed.Action);
            Assert.Equal(raidEvent.EventID, parsed.EventID);
            Assert.Equal("Waytoolongnam", parsed.CharacterName);

            Assert.True(WowComponentID.TryParse(WowComponentID.Build(WowComponentID.ACTION_SIGN_UP, raidEvent.EventID), out var noCharacter));
            Assert.Null(noCharacter.CharacterName);
            Assert.False(WowComponentID.TryParse("Warrior", out _));
        }

        [Fact]
        public void FullFortyPersonRaidMessage_FitsInOneMessage()
        {
            var members = signups(40);

            var message = EmbedText.Of(builder.BuildRaidMessage(raidEvent, 1, members, new List<string>() { "Raid 1 has 3 of 4 tanks." }));

            Assert.True(message.Length <= EMBED_TOTAL_LIMIT, $"{message.Length} characters");
            Assert.Contains("(40/40)", message);
        }

        [Fact]
        public void HugeBench_IsCutShortToFitOneEmbed()
        {
            var embed = builderFor(new FakeConfiguration(), withSpecIcons: true).BuildBenchMessage(raidEvent, signups(200));

            Assert.True(embed.Description.Length <= EMBED_DESCRIPTION_LIMIT, $"{embed.Description.Length} characters");
            Assert.Contains("more.", embed.Description);
            Assert.Contains("Bench (200)", embed.Title);
        }

        [Theory]
        [InlineData(46)]
        [InlineData(150)]
        [InlineData(1000)]
        public void AttendeeList_FitsDiscordsEmbedLimits(int count)
        {
            raidEvent.WowSignups = signups(count).ToDictionary(x => x.UserID, x => x);

            var embed = builderFor(new FakeConfiguration(), withSpecIcons: true).BuildAttendeeMessage(raidEvent);

            Assert.True(embed.Length <= EMBED_TOTAL_LIMIT, $"{embed.Length} characters");
            Assert.True(embed.Fields.Length <= EMBED_FIELD_LIMIT, $"{embed.Fields.Length} fields");
            Assert.All(embed.Fields, field => Assert.True(field.Value.Length <= EMBED_FIELD_VALUE_LIMIT, $"{field.Value.Length} characters"));
        }

        // The case that prompted the embed: 46 signups lost their icons when the list was plain message text.
        [Fact]
        public void AttendeeList_KeepsSpecIconsForFortySixPeople_WithoutSpellingOutTheSpec()
        {
            raidEvent.WowSignups = signups(46).ToDictionary(x => x.UserID, x => x);

            var embed = builderFor(new FakeConfiguration(), withSpecIcons: true).BuildAttendeeMessage(raidEvent);
            var lines = embed.Fields.SelectMany(x => x.Value.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries));

            Assert.Contains("1\\. <:paladin_retribution:1234567890123456789> Character001", lines);
            Assert.DoesNotContain("(Retribution)", EmbedText.Of(embed));
            Assert.Contains("Naxxramas", embed.Title);
        }

        [Fact]
        public void RaidPost_HasOneListPerRole_WithMinimumsAndWarnings()
        {
            raidEvent.RaidSize = 10;
            raidEvent.MinTanks = 2;
            raidEvent.MinHealers = 2;
            var members = new List<WowSignup>()
            {
                new WowSignup() { UserID = 2, CharacterName = "Zed", ClassName = "Warrior", Spec = "Protection", Role = RaidRoles.Tank },
                new WowSignup() { UserID = 1, CharacterName = "Abe", ClassName = "Paladin", Spec = "Protection", Role = RaidRoles.Tank },
                new WowSignup() { UserID = 3, CharacterName = "Holly", ClassName = "Priest", Spec = "Holy", Role = RaidRoles.Healer },
            };

            var embed = builder.BuildRaidMessage(raidEvent, 2, members, new List<string>() { "Raid 2 has 1 of 2 healers." });

            Assert.EndsWith(" - Raid 2 (3/10) - Preview", embed.Title);
            Assert.Equal("⚠️ Raid 2 has 1 of 2 healers.", embed.Description);
            Assert.Equal(new[] { "🛡️ Tank (2/2 min)", "🩹 Healer (1/2 min)", "⚔️ Melee DPS (0)", "🏹 Ranged DPS (0)" }, embed.Fields.Select(x => x.Name));
            Assert.Equal(new[] { "Abe (Protection Paladin)", "Zed (Protection Warrior)" }, embed.Fields[0].Value.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries));
            Assert.Equal("None", embed.Fields[2].Value);
        }

        [Fact]
        public void AttendeeList_HasOneListPerRole_OneCharacterPerLine_NumberedBySignupOrder()
        {
            raidEvent.WowSignups = new List<WowSignup>()
            {
                new WowSignup() { UserID = 1, CharacterName = "Healy", ClassName = "Priest", Spec = "Holy", Role = RaidRoles.Healer, SignupDT = new DateTime(2026, 12, 1, 18, 0, 0) },
                new WowSignup() { UserID = 2, CharacterName = "Tanky", ClassName = "Warrior", Spec = "Protection", Role = RaidRoles.Tank, SignupDT = new DateTime(2026, 12, 1, 18, 5, 0) },
                new WowSignup() { UserID = 3, CharacterName = "Shieldy", ClassName = "Paladin", Spec = "Protection", Role = RaidRoles.Tank, SignupDT = new DateTime(2026, 12, 1, 18, 10, 0) },
            }.ToDictionary(x => x.UserID, x => x);

            var fields = builder.BuildAttendeeMessage(raidEvent).Fields;

            Assert.Equal(new[] { "🛡️ Tank (2)", "🩹 Healer (1)", "⚔️ Melee DPS (0)", "🏹 Ranged DPS (0)" }, fields.Select(x => x.Name));
            Assert.Equal(new[] { "2\\. Tanky (Protection Warrior)", "3\\. Shieldy (Protection Paladin)" }, fields[0].Value.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries));
            Assert.Equal("1\\. Healy (Holy Priest)", fields[1].Value.Trim());
            Assert.Equal("None", fields[2].Value);
        }

        [Fact]
        public void AttendeeList_ContinuesALongRoleInAnUntitledField()
        {
            raidEvent.WowSignups = signups(60).Select(x => { x.Role = RaidRoles.MeleeDps; return x; }).ToDictionary(x => x.UserID, x => x);

            var fields = builderFor(new FakeConfiguration(), withSpecIcons: true).BuildAttendeeMessage(raidEvent).Fields;
            var melee = fields.SkipWhile(x => !x.Name.Contains("Melee DPS")).TakeWhile(x => !x.Name.Contains("Ranged DPS")).ToList();

            Assert.True(melee.Count > 1);
            Assert.All(melee.Skip(1), x => Assert.Equal("​", x.Name));
            Assert.Equal(60, melee.Sum(x => x.Value.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries).Length));
        }

        [Fact]
        public void SpecIcons_FitAFortyPersonRaid()
        {
            var message = EmbedText.Of(builderFor(new FakeConfiguration(), withSpecIcons: true).BuildRaidMessage(raidEvent, 1, signups(40), new List<string>()));

            Assert.True(message.Length <= EMBED_TOTAL_LIMIT, $"{message.Length} characters");
        }

        [Fact]
        public void SpecIcons_StayOnATwentyFivePersonRaid()
        {
            raidEvent.RaidSize = 25;

            var message = EmbedText.Of(builderFor(new FakeConfiguration(), withSpecIcons: true).BuildRaidMessage(raidEvent, 1, signups(25), new List<string>()));

            Assert.True(message.Length <= EMBED_TOTAL_LIMIT, $"{message.Length} characters");
            Assert.Contains("<:paladin_retribution:1234567890123456789> Character001", message);
        }

        private static WowMessageBuilder builderFor(FakeConfiguration config, bool withSpecIcons = false)
        {
            var botEmojis = new WowBotEmojis(null, config);
            if (withSpecIcons)
            {
                foreach (var wowClass in config.WowForever.Classes)
                {
                    foreach (var spec in wowClass.Specs)
                    {
                        var name = WowBotEmojis.SpecEmojiName(wowClass.Name, spec.Name);
                        botEmojis.Remember(name, $"<:{name}:1234567890123456789>");
                    }
                }
            }
            return new WowMessageBuilder(config, botEmojis);
        }

        private static List<WowSignup> signups(int count)
        {
            return Enumerable.Range(1, count).Select(x => new WowSignup()
            {
                UserID = (ulong)x,
                CharacterName = $"Character{x:D3}",
                ClassName = "Paladin",
                Spec = "Retribution",
                Role = (RaidRoles)(x % 4 + 1),
                SignupDT = new DateTime(2026, 12, 1).AddMinutes(x),
            }).ToList();
        }
    }
}
