using RaidRobot.Data.Entities;
using RaidRobot.WoW;

namespace RaidRobot.Tests.WoW
{
    public class WowRaidEditorTests
    {
        private readonly WowRaidEditor editor = new WowRaidEditor();
        private readonly RaidEvent raidEvent;

        // Two raids of 3 (1 tank, 1 healer minimum) and one person on the bench:
        // Raid 1: Tank1, Heal1, Dps1   Raid 2: Tank2, Heal2, Dps2   Bench: Dps3
        public WowRaidEditorTests()
        {
            raidEvent = new RaidEvent() { EventName = "MC", RaidSize = 3, MinTanks = 1, MinHealers = 1, ExpirationDT = DateTime.Now.AddHours(6) };
            addSignup(1, "Tank1", RaidRoles.Tank);
            addSignup(2, "Heal1", RaidRoles.Healer);
            addSignup(3, "Dps1", RaidRoles.MeleeDps);
            addSignup(4, "Tank2", RaidRoles.Tank);
            addSignup(5, "Heal2", RaidRoles.Healer);
            addSignup(6, "Dps2", RaidRoles.RangedDps);
            addSignup(7, "Dps3", RaidRoles.RangedDps);

            raidEvent.WowPreviewDT = DateTime.Now;
            raidEvent.WowRaids = new List<WowRaidAssignment>()
            {
                new WowRaidAssignment() { RaidNumber = 1, UserIDs = new List<ulong>() { 1, 2, 3 } },
                new WowRaidAssignment() { RaidNumber = 2, UserIDs = new List<ulong>() { 4, 5, 6 } },
            };
            raidEvent.WowBench = new List<ulong>() { 7 };
        }

        [Fact]
        public void ApplySplit_StoresRaidsAndBenchByUser()
        {
            var signups = raidEvent.WowSignups.Values.ToList();
            var result = new WowSplitResult()
            {
                Raids = new List<WowRaid>() { new WowRaid() { RaidNumber = 1, Members = signups.Take(3).ToList() } },
                Bench = signups.Skip(3).ToList(),
            };

            editor.ApplySplit(raidEvent, result);

            Assert.Equal(new ulong[] { 1, 2, 3 }, Assert.Single(raidEvent.WowRaids).UserIDs);
            Assert.Equal(new ulong[] { 4, 5, 6, 7 }, raidEvent.WowBench);
            Assert.NotNull(raidEvent.WowPreviewDT);
        }

        [Fact]
        public void Move_FromBenchIntoARaid_WarnsWhenTheRaidIsOverfull()
        {
            var result = editor.Move(raidEvent, "dps3", 1);

            Assert.True(result.WasSuccessful);
            Assert.Contains(7ul, raidEvent.WowRaids[0].UserIDs);
            Assert.Empty(raidEvent.WowBench);
            Assert.Contains("Raid 1 has 4 of 3 people", result.Message);
        }

        [Fact]
        public void Move_TankToTheBench_WarnsAboutTheMinimum()
        {
            var result = editor.Move(raidEvent, "Tank1", WowRaidEditor.BENCH);

            Assert.True(result.WasSuccessful);
            Assert.Contains(1ul, raidEvent.WowBench);
            Assert.Contains("Raid 1 has 0 of 1 tanks", result.Message);
        }

        [Fact]
        public void Move_ToWhereTheyAlreadyAre_IsRejected()
        {
            Assert.False(editor.Move(raidEvent, "Dps1", 1).WasSuccessful);
        }

        [Fact]
        public void Move_ToARaidThatDoesntExist_IsRejected()
        {
            Assert.False(editor.Move(raidEvent, "Dps1", 5).WasSuccessful);
        }

        [Fact]
        public void Move_SomeoneNotSignedUp_IsRejected()
        {
            Assert.False(editor.Move(raidEvent, "Nobody", 1).WasSuccessful);
        }

        [Fact]
        public void Swap_BetweenRaids_KeepsBothRaidsFullWithoutWarnings()
        {
            var result = editor.Swap(raidEvent, "Dps1", "Dps2");

            Assert.True(result.WasSuccessful);
            Assert.Equal(new ulong[] { 1, 2, 6 }, raidEvent.WowRaids[0].UserIDs);
            Assert.Equal(new ulong[] { 4, 5, 3 }, raidEvent.WowRaids[1].UserIDs);
            Assert.DoesNotContain("Heads up", result.Message);
        }

        [Fact]
        public void Swap_WithTheBench_PullsThemIntoTheRaid()
        {
            var result = editor.Swap(raidEvent, "Dps3", "Dps1");

            Assert.True(result.WasSuccessful);
            Assert.Contains(7ul, raidEvent.WowRaids[0].UserIDs);
            Assert.Equal(new ulong[] { 3 }, raidEvent.WowBench);
        }

        [Fact]
        public void Swap_HealerForDps_WarnsAboutTheHealerMinimum()
        {
            var result = editor.Swap(raidEvent, "Heal1", "Dps3");

            Assert.True(result.WasSuccessful);
            Assert.Contains("Raid 1 has 0 of 1 healers", result.Message);
        }

        [Fact]
        public void Swap_TwoPeopleInTheSameRaid_IsRejected()
        {
            Assert.False(editor.Swap(raidEvent, "Tank1", "Dps1").WasSuccessful);
        }

        [Fact]
        public void Edits_NeedAPreview()
        {
            raidEvent.WowPreviewDT = null;

            Assert.False(editor.Move(raidEvent, "Dps3", 1).WasSuccessful);
            Assert.False(editor.Swap(raidEvent, "Dps1", "Dps2").WasSuccessful);
        }

        [Fact]
        public void Edits_StillWorkAfterFinalizing()
        {
            raidEvent.FinalizedDT = DateTime.Now;

            Assert.True(editor.Swap(raidEvent, "Dps1", "Dps3").WasSuccessful);
            Assert.True(editor.Move(raidEvent, "Dps1", 2).WasSuccessful);
            Assert.Equal(new ulong[] { 1, 2, 7 }, raidEvent.WowRaids[0].UserIDs);
            Assert.Contains<ulong>(3, raidEvent.WowRaids[1].UserIDs);
        }

        [Fact]
        public void AddToBench_SkipsPeopleAlreadyPlaced()
        {
            editor.AddToBench(raidEvent, 3);
            editor.AddToBench(raidEvent, 8);

            Assert.Equal(new ulong[] { 7, 8 }, raidEvent.WowBench);
        }

        [Fact]
        public void BenchOf_IsInSignupOrder()
        {
            raidEvent.WowBench = new List<ulong>() { 7, 3 };

            Assert.Equal(new[] { "Dps1", "Dps3" }, editor.BenchOf(raidEvent).Select(x => x.CharacterName));
        }

        [Fact]
        public void MembersOf_SkipsPeopleWhoWithdrew()
        {
            raidEvent.WowSignups.Remove(3);

            Assert.Equal(2, editor.MembersOf(raidEvent, raidEvent.WowRaids[0]).Count);
        }

        private void addSignup(ulong userID, string name, RaidRoles role)
        {
            raidEvent.WowSignups[userID] = new WowSignup()
            {
                UserID = userID,
                CharacterName = name,
                ClassName = "Any",
                Role = role,
                SignupDT = new DateTime(2026, 12, 1, 18, 0, 0).AddMinutes(userID),
            };
        }
    }
}
