using RaidRobot.Data.Entities;
using RaidRobot.WoW;

namespace RaidRobot.Tests.WoW
{
    public class WowRaidSplitterTests
    {
        private const RaidRoles T = RaidRoles.Tank;
        private const RaidRoles H = RaidRoles.Healer;
        private const RaidRoles M = RaidRoles.MeleeDps;
        private const RaidRoles R = RaidRoles.RangedDps;

        private readonly WowRaidSplitter splitter = new WowRaidSplitter();

        [Fact]
        public void NotEnoughTanks_StillMakesOneRaidAndSaysATankIsMissing()
        {
            var signups = signupsInOrder(T, H, H, M, M, M, R, R, R, R);

            var result = split(signups, 10, 2, 2);

            var raid = Assert.Single(result.Raids);
            Assert.Equal(10, raid.Members.Count);
            Assert.Empty(result.Bench);
            Assert.Contains("1 more tank", result.Message);
        }

        [Fact]
        public void NotEnoughPeople_SeatsEveryoneInAShortRaid()
        {
            var signups = signupsInOrder(T, T, H, H, M);

            var result = split(signups, 10, 2, 2);

            var raid = Assert.Single(result.Raids);
            Assert.Equal(signups, raid.Members.OrderBy(x => x.SignupDT));
            Assert.Contains("5 more people", result.Message);
        }

        [Fact]
        public void HealerShortWithMorePeopleThanSeats_SeatsEveryHealerAndPutsLateDpsInRaid2()
        {
            // 4 healers against a minimum of 5: every healer gets in, then DPS fill the rest in signup order.
            var signups = signupsInOrder(T, T, M, M, M, M, R, R, R, R, H, H, H, H);

            var result = split(signups, 10, 2, 5);

            Assert.Equal(2, result.Raids.Count);
            var raid = result.Raids[0];
            Assert.Equal(10, raid.Members.Count);
            Assert.Equal(4, raid.CountOf(H));
            Assert.Equal(new[] { signups[6], signups[7], signups[8], signups[9] }, membersOf(result, 2));
            Assert.Empty(result.Bench);
            Assert.Contains("1 more healer", result.Message);
        }

        [Fact]
        public void NoSignups_MakesNoRaids()
        {
            var result = split(new List<WowSignup>(), 10, 2, 2);

            Assert.Empty(result.Raids);
            Assert.Empty(result.Bench);
        }

        [Fact]
        public void ExactlyOneRaid_EveryoneGetsIn()
        {
            var signups = signupsInOrder(T, T, H, H, M, M, M, R, R, R);

            var result = split(signups, 10, 2, 2);

            var raid = Assert.Single(result.Raids);
            Assert.Equal(10, raid.Members.Count);
            Assert.Empty(result.Bench);
        }

        [Fact]
        public void SameSignups_AtHalfTheSize_MakeTwiceTheRaids()
        {
            var signups = signupsInOrder(T, T, H, H, T, T, H, H, M, M, M, M, M, M, R, R, R, R, R, R, M, M, R, R, M);

            var asTwenty = split(signups, 20, 2, 2);
            var asTen = split(signups, 10, 2, 2);

            Assert.Equal(2, asTwenty.Raids.Count);
            Assert.Equal(5, membersOf(asTwenty, 2).Count);
            Assert.Equal(3, asTen.Raids.Count);
            Assert.All(asTen.Raids.Take(2), x => Assert.Equal(10, x.Members.Count));
            Assert.Equal(signups.Skip(20), membersOf(asTen, 3));
        }

        [Fact]
        public void LateSignups_GoToAPartialRaid()
        {
            var signups = signupsInOrder(T, T, H, H, M, M, M, R, R, R, M, R);

            var result = split(signups, 10, 2, 2);

            Assert.Equal(2, result.Raids.Count);
            Assert.Equal(new[] { signups[10], signups[11] }, membersOf(result, 2));
            Assert.Empty(result.Bench);
            Assert.Contains("Raid 2 is short 8 more people, 2 more tank(s), 2 more healer(s)", result.Message);
        }

        [Fact]
        public void LateTankNeededForMinimum_GetsInAheadOfEarlierDps()
        {
            // Only one tank signed up early; the second tank signed up last but the raid needs two.
            var signups = signupsInOrder(T, H, H, M, M, M, M, R, R, R, R, T);

            var result = split(signups, 10, 2, 2);

            var raid = result.Raids[0];
            Assert.Contains(signups[11], raid.Members);
            Assert.Equal(2, raid.CountOf(T));
            Assert.Equal(new[] { signups[9], signups[10] }, membersOf(result, 2));
        }

        [Fact]
        public void ExtraTanksBeyondMinimum_CompeteForSeatsBySignupOrder()
        {
            var signups = signupsInOrder(T, T, T, H, H, M, M, M, R, R, M);

            var result = split(signups, 10, 2, 2);

            var raid = result.Raids[0];
            Assert.Equal(3, raid.CountOf(T));
            Assert.Equal(new[] { signups[10] }, membersOf(result, 2));
        }

        [Fact]
        public void RaidCount_IsLimitedByHealers()
        {
            // Enough people and tanks for three raids of 10, but only enough healers for two.
            var signups = signupsInOrder(Enumerable.Repeat(T, 6).Concat(Enumerable.Repeat(H, 5)).Concat(Enumerable.Repeat(R, 19)).ToArray());

            var result = split(signups, 10, 2, 2);

            Assert.Equal(3, result.Raids.Count);
            Assert.Equal(10, membersOf(result, 3).Count);
            Assert.Contains("Raid 3 is short 2 more tank(s), 2 more healer(s).", result.Message);
            Assert.Contains("2 full raid(s)", result.Message);
        }

        [Fact]
        public void TwoRaids_SpreadEachRoleEvenly()
        {
            var signups = signupsInOrder(T, T, T, T, T, H, H, H, H, H, M, M, M, M, M, R, R, R, R, R);

            var result = split(signups, 10, 2, 2);

            Assert.Equal(2, result.Raids.Count);
            foreach (var role in Enum.GetValues<RaidRoles>())
            {
                var counts = result.Raids.Select(x => x.CountOf(role)).ToList();
                Assert.True(counts.Max() - counts.Min() <= 1, $"{role} counts were {string.Join("/", counts)}");
            }
        }

        [Fact]
        public void ZeroMinimums_FillsRaidsWithAnyRoles()
        {
            var signups = signupsInOrder(R, R, R, R, R);

            var result = split(signups, 5, 0, 0);

            Assert.Single(result.Raids);
            Assert.Empty(result.Bench);
        }

        [Fact]
        public void MinimumsBiggerThanRaid_MakesNoRaids()
        {
            var signups = signupsInOrder(T, T, T, H, H, H);

            var result = split(signups, 5, 3, 3);

            Assert.Empty(result.Raids);
            Assert.Contains("won't fit", result.Message);
        }

        [Fact]
        public void SameSignups_AlwaysSplitTheSameWay()
        {
            var signups = randomSignups(new Random(7), 47);

            var first = split(signups, 10, 2, 2);
            var second = split(signups.AsEnumerable().Reverse(), 10, 2, 2);

            Assert.Equal(first.Raids.Select(x => x.Members.Select(m => m.UserID)), second.Raids.Select(x => x.Members.Select(m => m.UserID)));
        }

        [Theory]
        [InlineData(10, 2, 2)]
        [InlineData(20, 2, 4)]
        [InlineData(25, 3, 5)]
        [InlineData(40, 4, 8)]
        public void RandomSignups_MakeFullValidBalancedRaids_ThenPartialRaids(int raidSize, int minTanks, int minHealers)
        {
            var random = new Random(raidSize * 100 + minTanks * 10 + minHealers);
            for (var run = 0; run < 500; run++)
            {
                var signups = randomSignups(random, random.Next(0, raidSize * 5));

                var result = split(signups, raidSize, minTanks, minHealers);

                var fullRaidPossible = signups.Count >= raidSize && signups.Count(x => x.Role == T) >= minTanks && signups.Count(x => x.Role == H) >= minHealers;
                Assert.Equal(signups.Any() && !fullRaidPossible, result.Message.StartsWith("Not enough"));
                var fullRaids = assertFullRaidsThenPartialRaids(result, signups, raidSize, minTanks, minHealers);

                foreach (var role in Enum.GetValues<RaidRoles>())
                {
                    var counts = fullRaids.Select(x => x.CountOf(role)).DefaultIfEmpty().ToList();
                    Assert.True(counts.Max() - counts.Min() <= 1, $"Run {run}: {role} counts were {string.Join("/", counts)}");
                }

                assertPartialRaidsAreLastInLine(result, fullRaids);
            }
        }

        // Nobody in a partial raid signed up before someone in a full raid, except the reserved tanks and healers who were needed for minimums.
        private void assertPartialRaidsAreLastInLine(WowSplitResult result, List<WowRaid> fullRaids)
        {
            var inFullRaids = fullRaids.SelectMany(x => x.Members).ToList();
            foreach (var leftover in result.Raids.Except(fullRaids).SelectMany(x => x.Members))
            {
                var laterInFullRaid = inFullRaids.Where(x => x.SignupDT > leftover.SignupDT);
                Assert.All(laterInFullRaid, x => Assert.True(x.Role == T || x.Role == H,
                    $"{leftover.CharacterName} ({leftover.Role}) went to a partial raid but later {x.CharacterName} ({x.Role}) got a full raid seat."));
            }
        }

        [Fact]
        public void Buddies_AreSeatedInTheSameRaid()
        {
            // Balance alone would put Player5 and Player6 (both melee) in different raids.
            var signups = signupsInOrder(T, T, H, H, M, M, M, R, R, R);

            var result = split(signups, 5, 1, 1, buddies: new() { ["Player5"] = "Friends", ["Player6"] = "Friends" });

            Assert.Equal(raidOf(result, "Player5"), raidOf(result, "Player6"));
        }

        [Fact]
        public void Buddies_DontChangeWhoGetsASeat()
        {
            var signups = signupsInOrder(T, T, H, H, M, M, M, R, R, R, M);

            var result = split(signups, 10, 2, 2, buddies: new() { ["Player1"] = "Friends", ["Player11"] = "Friends" });

            Assert.Equal(new[] { signups[10] }, membersOf(result, 2));
        }

        [Fact]
        public void ItemNeeds_SplitPeopleWhoNeedTheSameItem()
        {
            // Balance alone would put Player5 and Player7 (both melee) in raid 1.
            var signups = signupsInOrder(T, T, H, H, M, M, M, R, R, R);
            var itemNeeds = new List<ItemNeed>()
            {
                new ItemNeed() { CharacterName = "Player5", Item = "Earthshaker" },
                new ItemNeed() { CharacterName = "player7", Item = "earthshaker" },
            };

            var result = split(signups, 5, 1, 1, itemNeeds: itemNeeds);

            Assert.NotEqual(raidOf(result, "Player5"), raidOf(result, "Player7"));
        }

        [Fact]
        public void Buddies_WinOverItemNeeds()
        {
            var signups = signupsInOrder(T, T, H, H, M, M, M, R, R, R);
            var itemNeeds = new List<ItemNeed>()
            {
                new ItemNeed() { CharacterName = "Player5", Item = "Earthshaker" },
                new ItemNeed() { CharacterName = "Player6", Item = "Earthshaker" },
            };

            var result = split(signups, 5, 1, 1, buddies: new() { ["Player5"] = "Friends", ["Player6"] = "Friends" }, itemNeeds: itemNeeds);

            Assert.Equal(raidOf(result, "Player5"), raidOf(result, "Player6"));
        }

        [Fact]
        public void PreSplit_SeatsItsCharactersEvenIfTheySignedUpLate()
        {
            var signups = signupsInOrder(T, T, H, H, M, M, M, R, R, R, M);
            var preSplit = new PreSplit() { Name = "Core", Characters = new() { "player11" } };

            var result = split(signups, 10, 2, 2, preSplits: new() { preSplit });

            Assert.Equal(1, raidOf(result, "Player11"));
            Assert.Equal(new[] { signups[9] }, membersOf(result, 2));
        }

        [Fact]
        public void PreSplits_FillRaidsInNameOrder()
        {
            var signups = signupsInOrder(T, T, H, H, M, M, M, R, R, R);
            var preSplits = new List<PreSplit>()
            {
                new PreSplit() { Name = "Bravo", Characters = new() { "Player5", "Player6" } },
                new PreSplit() { Name = "Alpha", Characters = new() { "Player8", "Player9" } },
            };

            var result = split(signups, 5, 1, 1, preSplits: preSplits);

            Assert.Equal(1, raidOf(result, "Player8"));
            Assert.Equal(1, raidOf(result, "Player9"));
            Assert.Equal(2, raidOf(result, "Player5"));
            Assert.Equal(2, raidOf(result, "Player6"));
        }

        [Fact]
        public void PreSplit_IgnoresCharactersWhoDidntSignUp()
        {
            var signups = signupsInOrder(T, T, H, H, M, M, M, R, R, R);
            var preSplit = new PreSplit() { Name = "Core", Characters = new() { "Nobody", "Player10" } };

            var result = split(signups, 10, 2, 2, preSplits: new() { preSplit });

            Assert.Equal(1, raidOf(result, "Player10"));
            Assert.Empty(result.Bench);
        }

        [Fact]
        public void PreSplit_CantCrowdOutRoleMinimums()
        {
            var signups = signupsInOrder(M, M, M, M, M, T, H);
            var preSplit = new PreSplit() { Name = "Melee", Characters = new() { "Player1", "Player2", "Player3", "Player4", "Player5" } };

            var result = split(signups, 5, 1, 1, preSplits: new() { preSplit });

            var raid = result.Raids[0];
            Assert.Equal(1, raid.CountOf(T));
            Assert.Equal(1, raid.CountOf(H));
            Assert.Equal(new[] { signups[3], signups[4] }, membersOf(result, 2));
        }

        [Fact]
        public void PreSplit_HoldingEveryTank_MeansFewerRaids()
        {
            // Enough for two raids of 5, but the pre-split locks both tanks into raid 1, so raid 2 has to PUG a tank.
            var signups = signupsInOrder(T, T, H, H, M, M, M, R, R, R);
            var preSplit = new PreSplit() { Name = "Tanks", Characters = new() { "Player1", "Player2" } };

            var result = split(signups, 5, 1, 1, preSplits: new() { preSplit });

            Assert.Equal(2, result.Raids[0].CountOf(T));
            Assert.Equal(0, result.Raids[1].CountOf(T));
            Assert.Contains("Raid 2 is short 1 more tank(s)", result.Message);
        }

        [Fact]
        public void ExtraPreSplits_BeyondTheRaidCountAreIgnored()
        {
            var signups = signupsInOrder(T, T, H, H, M, M, M, R, R, R);
            var preSplits = new List<PreSplit>()
            {
                new PreSplit() { Name = "Alpha", Characters = new() { "Player5" } },
                new PreSplit() { Name = "Bravo", Characters = new() { "Player6" } },
            };

            var result = split(signups, 10, 2, 2, preSplits: preSplits);

            Assert.Single(result.Raids);
            Assert.Empty(result.Bench);
        }

        [Theory]
        [InlineData(10, 2, 2)]
        [InlineData(25, 3, 5)]
        [InlineData(40, 4, 8)]
        public void RandomSignupsWithBuddiesItemsAndPreSplits_MakeFullValidRaids_ThenPartialRaids(int raidSize, int minTanks, int minHealers)
        {
            var random = new Random(raidSize + minTanks + minHealers);
            for (var run = 0; run < 500; run++)
            {
                var signups = randomSignups(random, random.Next(0, raidSize * 5));
                var names = signups.Select(x => x.CharacterName).ToList();

                var buddies = names.Where(x => random.Next(4) == 0).ToDictionary(x => x, x => $"Group{random.Next(5)}");
                var itemNeeds = names.Where(x => random.Next(4) == 0).Select(x => new ItemNeed() { CharacterName = x, Item = $"Item{random.Next(5)}" }).ToList();
                var preSplits = Enumerable.Range(0, random.Next(0, 4)).Select(x => new PreSplit()
                {
                    Name = $"PreSplit{x}",
                    Characters = names.Where(n => random.Next(10) == 0).Append("Nobody").ToList(),
                }).ToList();

                var result = split(signups, raidSize, minTanks, minHealers, buddies, itemNeeds, preSplits);

                assertFullRaidsThenPartialRaids(result, signups, raidSize, minTanks, minHealers);
            }
        }

        // Everyone gets a seat: full raids first, then partial raids that each seat as many people, tanks and healers as they can.
        // Returns the full raids.
        private static List<WowRaid> assertFullRaidsThenPartialRaids(WowSplitResult result, List<WowSignup> signups, int raidSize, int minTanks, int minHealers)
        {
            var seated = result.Raids.SelectMany(x => x.Members).ToList();
            Assert.Empty(result.Bench);
            Assert.Equal(signups.Count, seated.Count);
            Assert.Equal(signups.Count, seated.Distinct().Count());
            Assert.Equal(Enumerable.Range(1, result.Raids.Count), result.Raids.Select(x => x.RaidNumber));

            var fullRaidCount = !signups.Any() || result.Message.StartsWith("Not enough") ? 0 : int.Parse(result.Message.Split(' ')[0]);
            var fullRaids = result.Raids.Take(fullRaidCount).ToList();
            foreach (var raid in fullRaids)
            {
                Assert.Equal(raidSize, raid.Members.Count);
                Assert.True(raid.CountOf(T) >= minTanks, $"Raid {raid.RaidNumber} had {raid.CountOf(T)} tanks");
                Assert.True(raid.CountOf(H) >= minHealers, $"Raid {raid.RaidNumber} had {raid.CountOf(H)} healers");
            }

            var leftovers = signups.Except(fullRaids.SelectMany(x => x.Members)).ToList();
            foreach (var raid in result.Raids.Skip(fullRaidCount))
            {
                Assert.Equal(Math.Min(leftovers.Count, raidSize), raid.Members.Count);
                Assert.Equal(Math.Min(leftovers.Count(x => x.Role == T), minTanks), Math.Min(raid.CountOf(T), minTanks));
                Assert.Equal(Math.Min(leftovers.Count(x => x.Role == H), minHealers), Math.Min(raid.CountOf(H), minHealers));
                Assert.Contains($"Raid {raid.RaidNumber} is ", result.Message);
                leftovers = leftovers.Except(raid.Members).ToList();
            }

            return fullRaids;
        }

        [Fact]
        public void MatchingSpecs_AreSpreadAcrossRaids()
        {
            // Without spec spreading, the 1st and 3rd melee would share raid 1.
            var signups = signupsInOrder(T, T, T, T, H, H, H, H, M, M, M, M, M, M, R, R, R, R, R, R);
            var melee = signups.Where(x => x.Role == M).ToList();
            melee.ForEach(x => withSpec(x, "Rogue", "Combat"));
            withSpec(melee[0], "Warrior", "Fury");
            withSpec(melee[2], "Warrior", "Fury");

            var result = split(signups, 10, 2, 2);

            Assert.Equal(2, result.Raids.Count);
            Assert.NotEqual(raidOf(result, melee[0].CharacterName), raidOf(result, melee[2].CharacterName));
            Assert.All(result.Raids, raid => Assert.Equal(3, raid.CountOf(M)));
        }

        [Fact]
        public void SameSpecName_InDifferentClasses_IsNotTheSameSpec()
        {
            var raid = new WowRaid();
            raid.Members.Add(withSpec(signupsInOrder(H)[0], "Paladin", "Holy"));

            Assert.Equal(0, raid.CountOfSameSpec(withSpec(signupsInOrder(H)[0], "Priest", "Holy")));
            Assert.Equal(1, raid.CountOfSameSpec(withSpec(signupsInOrder(H)[0], "Paladin", "holy")));
            Assert.Equal(0, raid.CountOfSameSpec(signupsInOrder(H)[0]));
        }

        [Fact]
        public void SameSpec_InADifferentRole_IsNotTheSameSpec()
        {
            var raid = new WowRaid();
            raid.Members.Add(withSpec(signupsInOrder(R)[0], "Hunter", "Survival"));

            Assert.Equal(0, raid.CountOfSameSpec(withSpec(signupsInOrder(M)[0], "Hunter", "Survival")));
            Assert.Equal(1, raid.CountOfSameSpec(withSpec(signupsInOrder(R)[0], "Hunter", "Survival")));
        }

        private static WowSignup withSpec(WowSignup signup, string className, string spec)
        {
            signup.ClassName = className;
            signup.Spec = spec;
            return signup;
        }

        private WowSplitResult split(IEnumerable<WowSignup> signups, int raidSize, int minTanks, int minHealers,
            Dictionary<string, string> buddies = null, List<ItemNeed> itemNeeds = null, List<PreSplit> preSplits = null)
        {
            return splitter.Split(new WowSplitRequest()
            {
                Signups = signups.ToList(),
                RaidSize = raidSize,
                MinTanks = minTanks,
                MinHealers = minHealers,
                BuddyGroups = buddies ?? new(),
                ItemNeeds = itemNeeds ?? new(),
                PreSplits = preSplits ?? new(),
            });
        }

        private static List<WowSignup> membersOf(WowSplitResult result, int raidNumber)
        {
            return result.Raids.Single(x => x.RaidNumber == raidNumber).Members.OrderBy(x => x.SignupDT).ToList();
        }

        private static int raidOf(WowSplitResult result, string characterName)
        {
            return result.Raids.Single(x => x.Members.Any(m => m.CharacterName == characterName)).RaidNumber;
        }

        private static List<WowSignup> signupsInOrder(params RaidRoles[] roles)
        {
            var start = new DateTime(2026, 12, 1, 18, 0, 0);
            return roles.Select((role, index) => new WowSignup()
            {
                UserID = (ulong)index + 1,
                CharacterName = $"Player{index + 1}",
                ClassName = "Any",
                Role = role,
                SignupDT = start.AddMinutes(index),
            }).ToList();
        }

        private static List<WowSignup> randomSignups(Random random, int count)
        {
            var roles = Enumerable.Range(0, count).Select(x => (RaidRoles)random.Next(1, 5)).ToArray();
            return signupsInOrder(roles);
        }
    }
}
