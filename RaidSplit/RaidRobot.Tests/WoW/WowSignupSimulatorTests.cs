using RaidRobot.Data.Entities;
using RaidRobot.Logic;
using RaidRobot.Tests.Fakes;
using RaidRobot.WoW;

namespace RaidRobot.Tests.WoW
{
    /// <summary>
    /// Made-up signups must look like real ones to the splitter without touching real players or the roster.
    /// </summary>
    public class WowSignupSimulatorTests
    {
        private readonly FakeConfiguration config = new FakeConfiguration();
        private readonly FakeSplitDataStore store = new FakeSplitDataStore();
        private readonly WowSignupSimulator simulator;
        private readonly RaidEvent raidEvent = new RaidEvent()
        {
            EventName = "MC",
            RaidSize = 20,
            MinTanks = 2,
            MinHealers = 4,
            ExpirationDT = DateTime.Now.AddHours(6),
        };

        public WowSignupSimulatorTests()
        {
            simulator = new WowSignupSimulator(config, store, new WowRaidEditor(), new Randomizer());
        }

        [Fact]
        public void SimulateSignups_AddsThatManyPeopleWithValidSpecsAndUniqueNames()
        {
            var result = simulator.SimulateSignups(raidEvent, WowSignupSimulator.MAX_SIMULATED_SIGNUPS);

            Assert.True(result.WasSuccessful, result.Message);
            var signups = raidEvent.WowSignups.Values.ToList();
            Assert.Equal(WowSignupSimulator.MAX_SIMULATED_SIGNUPS, signups.Count);
            Assert.Equal(signups.Count, signups.Select(x => x.CharacterName.ToLower()).Distinct().Count());
            Assert.All(signups, signup =>
            {
                Assert.Matches("^[A-Z][a-z]{3,11}$", signup.CharacterName);
                var spec = config.WowForever.Classes.Single(x => x.Name == signup.ClassName).Specs.Single(x => x.Name == signup.Spec);
                Assert.Equal(spec.Role, signup.Role);
            });
        }

        [Fact]
        public void SimulateSignups_KeepsRealSignupsAndStaysOffTheRoster()
        {
            var realPlayer = new WowSignup() { UserID = 123456789012345678, CharacterName = "Tankalot", ClassName = "Warrior", Spec = "Protection", Role = RaidRoles.Tank };
            raidEvent.WowSignups[realPlayer.UserID] = realPlayer;

            simulator.SimulateSignups(raidEvent, 10);
            simulator.SimulateSignups(raidEvent, 5);

            Assert.Equal(16, raidEvent.WowSignups.Count);
            Assert.Same(realPlayer, raidEvent.WowSignups[realPlayer.UserID]);
            Assert.Empty(store.Roster);
        }

        [Fact]
        public void SimulateSignups_AfterAPreview_GoToTheBenchLikeLateSignups()
        {
            raidEvent.WowPreviewDT = DateTime.Now;

            simulator.SimulateSignups(raidEvent, 7);

            Assert.Equal(7, raidEvent.WowBench.Count);
        }

        [Fact]
        public void SimulateSignups_FillAsManyRaidsAsThereArePeopleFor()
        {
            simulator.SimulateSignups(raidEvent, 60);

            var result = new WowRaidSplitter().Split(new WowSplitRequest()
            {
                RaidSize = raidEvent.RaidSize,
                MinTanks = raidEvent.MinTanks,
                MinHealers = raidEvent.MinHealers,
                Signups = raidEvent.WowSignups.Values.ToList(),
            });

            Assert.Equal(3, result.Raids.Count);
            Assert.Empty(result.Bench);
        }

        [Theory]
        [InlineData(5, 1, 1)]
        [InlineData(10, 2, 2)]
        [InlineData(20, 2, 4)]
        [InlineData(25, 3, 6)]
        [InlineData(40, 4, 8)]
        [InlineData(10, 0, 0)]
        public void EveryRaidSizeBlock_HasTheMinimumTanksAndHealers(int raidSize, int minTanks, int minHealers)
        {
            raidEvent.RaidSize = raidSize;
            raidEvent.MinTanks = minTanks;
            raidEvent.MinHealers = minHealers;

            simulator.SimulateSignups(raidEvent, raidSize * 5);

            Assert.All(blocksOf(raidSize), block =>
            {
                Assert.True(block.Count(x => x.Role == RaidRoles.Tank) >= minTanks, $"{block.Count(x => x.Role == RaidRoles.Tank)} tanks");
                Assert.True(block.Count(x => x.Role == RaidRoles.Healer) >= minHealers, $"{block.Count(x => x.Role == RaidRoles.Healer)} healers");
            });
        }

        [Fact]
        public void EveryRaidSizeBlock_CountsRealSignupsAndEarlierRuns()
        {
            raidEvent.RaidSize = 10;
            raidEvent.MinTanks = 2;
            raidEvent.MinHealers = 2;
            for (ulong userID = 1; userID <= 2; userID++)
            {
                var tank = new WowSignup() { UserID = 100000000000000000 + userID, CharacterName = $"Tank{(char)('a' + userID)}", ClassName = "Warrior", Spec = "Protection", Role = RaidRoles.Tank, SignupDT = DateTime.Now.AddHours(-1) };
                raidEvent.WowSignups[tank.UserID] = tank;
            }

            // Runs that end partway through a block must still leave every full block with its tanks and healers.
            simulator.SimulateSignups(raidEvent, 5);
            simulator.SimulateSignups(raidEvent, 7);
            simulator.SimulateSignups(raidEvent, 16);

            var blocks = blocksOf(10);
            Assert.Equal(3, blocks.Count);
            Assert.All(blocks, block =>
            {
                Assert.True(block.Count(x => x.Role == RaidRoles.Tank) >= 2);
                Assert.True(block.Count(x => x.Role == RaidRoles.Healer) >= 2);
            });
        }

        private List<List<WowSignup>> blocksOf(int raidSize)
        {
            return raidEvent.WowSignups.Values.OrderBy(x => x.SignupDT).ThenBy(x => x.UserID)
                .Select((signup, index) => (signup, index))
                .GroupBy(x => x.index / raidSize)
                .Select(x => x.Select(y => y.signup).ToList())
                .ToList();
        }

        [Theory]
        [InlineData(0)]
        [InlineData(WowSignupSimulator.MAX_SIMULATED_SIGNUPS + 1)]
        public void SimulateSignups_RejectsCountsOutOfRange(int count)
        {
            Assert.False(simulator.SimulateSignups(raidEvent, count).WasSuccessful);
        }

        [Fact]
        public void SimulateSignups_NeedsAnOpenEvent()
        {
            raidEvent.FinalizedDT = DateTime.Now;

            Assert.False(simulator.SimulateSignups(raidEvent, 5).WasSuccessful);
            Assert.Empty(raidEvent.WowSignups);
        }
    }
}
