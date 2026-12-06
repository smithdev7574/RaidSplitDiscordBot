using RaidRobot.Data.Entities;
using RaidRobot.Tests.Fakes;
using RaidRobot.WoW;

namespace RaidRobot.Tests.WoW
{
    public class WowSignupServiceTests
    {
        private const ulong ALICE = 1;
        private const ulong BOB = 2;

        private readonly FakeSplitDataStore store = new FakeSplitDataStore();
        private readonly WowRaidEditor editor = new WowRaidEditor();
        private readonly WowSignupService service;
        private readonly RaidEvent raidEvent = new RaidEvent()
        {
            EventName = "MC",
            RaidSize = 20,
            MinTanks = 2,
            MinHealers = 2,
            ExpirationDT = DateTime.Now.AddHours(6),
        };

        public WowSignupServiceTests()
        {
            service = new WowSignupService(new FakeConfiguration(), store, editor);
        }

        [Theory]
        [InlineData("Thrall", "Necromancer")]
        [InlineData("Big Tank", "Warrior")]
        [InlineData("X", "Warrior")]
        [InlineData("Waytoolongname", "Warrior")]
        public void AddCharacter_RejectsBadNamesAndClasses(string name, string className)
        {
            Assert.False(service.AddCharacter(ALICE, name, className).WasSuccessful);
        }

        [Fact]
        public void AddCharacter_UsesTheConfiguredClassName()
        {
            service.AddCharacter(ALICE, "Tankalot", "warrior");

            Assert.Equal("Warrior", store.Roster["Tankalot"].ClassName);
        }

        [Fact]
        public void AddCharacter_RejectsANameSomeoneElseOwns()
        {
            service.AddCharacter(ALICE, "Tankalot", "Warrior");

            Assert.False(service.AddCharacter(BOB, "tankalot", "Mage").WasSuccessful);
        }

        [Theory]
        [InlineData("Tank|ish", "Warrior")]
        public void AddCharacter_RejectsNamesThatArentOneWordOfLetters(string name, string className)
        {
            Assert.False(service.AddCharacter(ALICE, name, className).WasSuccessful);
        }

        [Fact]
        public void GetSpecs_ListsEveryClassSpec()
        {
            Assert.Equal(new[] { "Balance", "Feral Tank", "Feral DPS", "Restoration" }, service.GetSpecs("druid").Select(x => x.Name));
            Assert.Empty(service.GetSpecs("Necromancer"));
        }

        [Theory]
        [InlineData("Warrior", "Protection", RaidRoles.Tank)]
        [InlineData("Druid", "Feral DPS", RaidRoles.MeleeDps)]
        [InlineData("Hunter", "Survival", RaidRoles.MeleeDps)]
        [InlineData("Hunter", "Marksmanship", RaidRoles.RangedDps)]
        [InlineData("Priest", "Holy", RaidRoles.Healer)]
        public void SignUp_TheSpecSetsTheRole(string className, string spec, RaidRoles expectedRole)
        {
            service.AddCharacter(ALICE, "Someone", className);

            var result = service.SignUp(raidEvent, ALICE, "Someone", spec);

            Assert.True(result.WasSuccessful);
            Assert.Equal(expectedRole, raidEvent.WowSignups[ALICE].Role);
            Assert.Contains($"as {spec} ({expectedRole.ToDisplayName()})", result.Message);
        }

        [Fact]
        public void SignUp_UsesTheSpecsConfiguredSpelling()
        {
            service.AddCharacter(ALICE, "Sparky", "Mage");

            Assert.True(service.SignUp(raidEvent, ALICE, "Sparky", "fire").WasSuccessful);
            Assert.Equal("Fire", raidEvent.WowSignups[ALICE].Spec);
        }

        [Theory]
        [InlineData("Fire")]
        [InlineData(null)]
        public void SignUp_RejectsAMissingSpecOrOneFromAnotherClass(string spec)
        {
            service.AddCharacter(ALICE, "Tankalot", "Warrior");

            var result = service.SignUp(raidEvent, ALICE, "Tankalot", spec);

            Assert.False(result.WasSuccessful);
            Assert.Contains("Pick a spec for Tankalot: Arms, Fury, Protection", result.Message);
            Assert.Empty(raidEvent.WowSignups);
        }

        [Fact]
        public void SignUp_ChangingSpec_ChangesTheRole()
        {
            service.AddCharacter(ALICE, "Tankalot", "Warrior");
            service.SignUp(raidEvent, ALICE, "Tankalot", "Protection");

            service.SignUp(raidEvent, ALICE, "Tankalot", "Fury");

            Assert.Equal("Fury", raidEvent.WowSignups[ALICE].Spec);
            Assert.Equal(RaidRoles.MeleeDps, raidEvent.WowSignups[ALICE].Role);
        }

        [Fact]
        public void SignUp_RejectsSomeoneElsesCharacter()
        {
            service.AddCharacter(ALICE, "Tankalot", "Warrior");

            Assert.False(service.SignUp(raidEvent, BOB, "Tankalot", "Protection").WasSuccessful);
        }

        [Fact]
        public void SignUp_ChangingCharacterAndSpec_KeepsTheOriginalSignupTime()
        {
            service.AddCharacter(ALICE, "Tankalot", "Warrior");
            service.AddCharacter(ALICE, "Leafy", "Druid");
            service.SignUp(raidEvent, ALICE, "Tankalot", "Protection");
            var firstSignupDT = raidEvent.WowSignups[ALICE].SignupDT;
            Thread.Sleep(20);

            var change = service.SignUp(raidEvent, ALICE, "Leafy", "Restoration");

            Assert.True(change.WasSuccessful);
            var signup = Assert.Single(raidEvent.WowSignups.Values);
            Assert.Equal("Leafy", signup.CharacterName);
            Assert.Equal(RaidRoles.Healer, signup.Role);
            Assert.Equal(firstSignupDT, signup.SignupDT);
        }

        [Fact]
        public void SignUp_AfterAPreview_GoesToTheEndOfTheBench()
        {
            raidEvent.WowPreviewDT = DateTime.Now;
            raidEvent.WowBench.Add(99);
            service.AddCharacter(ALICE, "Arrows", "Hunter");

            service.SignUp(raidEvent, ALICE, "Arrows", "Survival");

            Assert.Equal(new ulong[] { 99, ALICE }, raidEvent.WowBench);
        }

        [Fact]
        public void SignUp_BeforeAPreview_DoesntTouchTheBench()
        {
            service.AddCharacter(ALICE, "Arrows", "Hunter");

            service.SignUp(raidEvent, ALICE, "Arrows", "Marksmanship");

            Assert.Empty(raidEvent.WowBench);
        }

        [Fact]
        public void Withdraw_TakesThemOutOfTheirRaid()
        {
            service.AddCharacter(ALICE, "Arrows", "Hunter");
            service.SignUp(raidEvent, ALICE, "Arrows", "Marksmanship");
            raidEvent.WowPreviewDT = DateTime.Now;
            raidEvent.WowRaids.Add(new WowRaidAssignment() { RaidNumber = 1, UserIDs = new List<ulong>() { ALICE } });

            Assert.True(service.Withdraw(raidEvent, ALICE).WasSuccessful);
            Assert.Empty(raidEvent.WowRaids[0].UserIDs);
            Assert.False(service.Withdraw(raidEvent, ALICE).WasSuccessful);
        }

        [Fact]
        public void FinalizedOrExpiredEvents_RejectSignups()
        {
            service.AddCharacter(ALICE, "Leafy", "Druid");

            raidEvent.FinalizedDT = DateTime.Now;
            Assert.False(service.SignUp(raidEvent, ALICE, "Leafy", "Restoration").WasSuccessful);

            raidEvent.FinalizedDT = null;
            raidEvent.ExpirationDT = DateTime.Now.AddMinutes(-1);
            Assert.False(service.SignUp(raidEvent, ALICE, "Leafy", "Restoration").WasSuccessful);
        }

        [Theory]
        [InlineData(20, 15, 10, false)]
        [InlineData(20, -1, 2, false)]
        [InlineData(20, 3, 5, true)]
        [InlineData(10, 2, 2, true)]
        [InlineData(10, 6, 5, false)]
        [InlineData(0, 0, 0, false)]
        [InlineData(41, 2, 2, false)]
        public void SetRaidSettings_MinimumsMustFitTheNewSize(int raidSize, int tanks, int healers, bool shouldSucceed)
        {
            Assert.Equal(shouldSucceed, service.SetRaidSettings(raidEvent, raidSize, tanks, healers).WasSuccessful);
        }

        [Fact]
        public void SetRaidSettings_ChangesTheSizeAndMinimums()
        {
            service.SetRaidSettings(raidEvent, 10, 1, 3);

            Assert.Equal(10, raidEvent.RaidSize);
            Assert.Equal(1, raidEvent.MinTanks);
            Assert.Equal(3, raidEvent.MinHealers);
        }

        [Fact]
        public void SetRaidSettings_RefusesAFinalizedEvent()
        {
            raidEvent.FinalizedDT = DateTime.Now;

            Assert.False(service.SetRaidSettings(raidEvent, 10, 2, 2).WasSuccessful);
            Assert.Equal(20, raidEvent.RaidSize);
        }
    }
}
