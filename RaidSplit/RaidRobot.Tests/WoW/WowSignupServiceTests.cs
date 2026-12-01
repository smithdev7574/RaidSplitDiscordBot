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

        [Fact]
        public void GetCharactersForRole_OnlyReturnsClassesThatCanPlayIt()
        {
            service.AddCharacter(ALICE, "Tankalot", "Warrior");
            service.AddCharacter(ALICE, "Leafy", "Druid");

            Assert.Equal(2, service.GetCharactersForRole(ALICE, RaidRoles.Tank).Count);
            Assert.Equal("Leafy", Assert.Single(service.GetCharactersForRole(ALICE, RaidRoles.Healer)).CharacterName);
        }

        [Fact]
        public void SignUp_RejectsARoleTheClassCantPlay()
        {
            service.AddCharacter(ALICE, "Tankalot", "Warrior");

            Assert.False(service.SignUp(raidEvent, ALICE, "Tankalot", RaidRoles.Healer).WasSuccessful);
        }

        [Fact]
        public void SignUp_RejectsSomeoneElsesCharacter()
        {
            service.AddCharacter(ALICE, "Tankalot", "Warrior");

            Assert.False(service.SignUp(raidEvent, BOB, "Tankalot", RaidRoles.Tank).WasSuccessful);
        }

        [Fact]
        public void SignUp_ChangingCharacterAndRole_KeepsTheOriginalSignupTime()
        {
            service.AddCharacter(ALICE, "Tankalot", "Warrior");
            service.AddCharacter(ALICE, "Leafy", "Druid");
            service.SignUp(raidEvent, ALICE, "Tankalot", RaidRoles.Tank);
            var firstSignupDT = raidEvent.WowSignups[ALICE].SignupDT;
            Thread.Sleep(20);

            var change = service.SignUp(raidEvent, ALICE, "Leafy", RaidRoles.Healer);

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

            service.SignUp(raidEvent, ALICE, "Arrows", RaidRoles.MeleeDps);

            Assert.Equal(new ulong[] { 99, ALICE }, raidEvent.WowBench);
        }

        [Fact]
        public void SignUp_BeforeAPreview_DoesntTouchTheBench()
        {
            service.AddCharacter(ALICE, "Arrows", "Hunter");

            service.SignUp(raidEvent, ALICE, "Arrows", RaidRoles.RangedDps);

            Assert.Empty(raidEvent.WowBench);
        }

        [Fact]
        public void Withdraw_TakesThemOutOfTheirRaid()
        {
            service.AddCharacter(ALICE, "Arrows", "Hunter");
            service.SignUp(raidEvent, ALICE, "Arrows", RaidRoles.RangedDps);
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
            Assert.False(service.SignUp(raidEvent, ALICE, "Leafy", RaidRoles.Healer).WasSuccessful);

            raidEvent.FinalizedDT = null;
            raidEvent.ExpirationDT = DateTime.Now.AddMinutes(-1);
            Assert.False(service.SignUp(raidEvent, ALICE, "Leafy", RaidRoles.Healer).WasSuccessful);
        }

        [Theory]
        [InlineData(15, 10, false)]
        [InlineData(-1, 2, false)]
        [InlineData(3, 5, true)]
        public void SetRoleMinimums_MustFitTheRaid(int tanks, int healers, bool shouldSucceed)
        {
            Assert.Equal(shouldSucceed, service.SetRoleMinimums(raidEvent, tanks, healers).WasSuccessful);
        }
    }
}
