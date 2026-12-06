using Discord;
using RaidRobot.Data.Entities;
using RaidRobot.Tests.Fakes;
using RaidRobot.WoW;

namespace RaidRobot.Tests.WoW
{
    /// <summary>
    /// The admin posts' content, buttons, menus and forms, plus who each move, swap or bench step offers.
    /// Discord.Net checks component rules when they're built, so building them here catches mistakes before the bot runs.
    /// </summary>
    public class WowAdminTests
    {
        private readonly WowAdminMessageBuilder builder = new WowAdminMessageBuilder(new WowBotEmojis(null, new FakeConfiguration()));
        private readonly RaidEvent raidEvent;

        // Raid 1: Tank1, Heal1, Dps1   Raid 2: Tank2, Heal2, Dps2   Bench: Dps3
        public WowAdminTests()
        {
            raidEvent = new RaidEvent()
            {
                EventName = "MC",
                EventDT = new DateTime(2026, 12, 5, 20, 0, 0),
                RaidSize = 3,
                MinTanks = 1,
                MinHealers = 1,
                ExpirationDT = DateTime.Now.AddHours(6),
            };
            addSignup(1, "Tank1", RaidRoles.Tank);
            addSignup(2, "Heal1", RaidRoles.Healer);
            addSignup(3, "Dps1", RaidRoles.MeleeDps);
            addSignup(4, "Tank2", RaidRoles.Tank);
            addSignup(5, "Heal2", RaidRoles.Healer);
            addSignup(6, "Dps2", RaidRoles.RangedDps);
            addSignup(7, "Dps3", RaidRoles.RangedDps);
        }

        [Theory]
        [InlineData(WowAdminComponentID.ACTION_MOVE_HERE, 1, "Dps3,Dps2,Heal2,Tank2")]
        [InlineData(WowAdminComponentID.ACTION_SWAP_WITH, 2, "Dps2,Heal2,Tank2")]
        [InlineData(WowAdminComponentID.ACTION_SWAP_WITH, WowRaidEditor.BENCH, "Dps3")]
        [InlineData(WowAdminComponentID.ACTION_SEND_TO_BENCH, 1, "Dps1,Heal1,Tank1")]
        [InlineData(WowAdminComponentID.ACTION_SWAP, 1, "Dps1,Heal1,Tank1")]
        [InlineData(WowAdminComponentID.ACTION_SWAP, WowRaidEditor.BENCH, "Dps3")]
        [InlineData(WowAdminComponentID.ACTION_MOVE_HERE, WowRaidEditor.BENCH, "Dps1,Heal1,Tank1,Dps2,Heal2,Tank2")]
        public void Candidates_DependOnTheStepAndThePost(string step, int raidNumber, string expected)
        {
            preview();

            var candidates = WowAdminCandidates.For(raidEvent, step, raidNumber);

            Assert.Equal(expected, string.Join(",", candidates.Select(x => x.Signup.CharacterName)));
        }

        [Fact]
        public void SwapRaids_ListTheOtherRaidsThenTheBench_WithHowManyAreInEach()
        {
            preview();
            raidEvent.WowRaids.Add(new WowRaidAssignment() { RaidNumber = 3, UserIDs = new List<ulong>() });

            Assert.Equal(new[] { (2, 3), (WowRaidEditor.BENCH, 1) }, WowAdminCandidates.SwapRaids(raidEvent, 1));
            Assert.Equal(new[] { (1, 3), (2, 3) }, WowAdminCandidates.SwapRaids(raidEvent, WowRaidEditor.BENCH));
        }

        [Fact]
        public void SwapRaidPicker_OffersEachRaidAndCarriesTheFirstPerson()
        {
            preview();

            var menu = menuOf(builder.BuildSwapRaidPicker(raidEvent, 1, "Dps1", WowAdminCandidates.SwapRaids(raidEvent, 1)));

            Assert.Equal(new[] { "Raid 2", "Bench" }, menu.Options.Select(x => x.Label));
            Assert.Equal(new[] { "2", "0" }, menu.Options.Select(x => x.Value));
            Assert.Equal("3 people", menu.Options.First().Description);
            Assert.True(WowAdminComponentID.TryParse(menu.CustomId, out var parsed));
            Assert.Equal(WowAdminComponentID.ACTION_SWAP_RAID, parsed.Action);
            Assert.False(parsed.IsRoleMenu);
            Assert.Equal(1, parsed.RaidNumber);
            Assert.Equal("Dps1", parsed.CharacterName);
        }

        [Fact]
        public void ComponentIDs_RoundTripAndFitDiscordsLimit()
        {
            var id = WowAdminComponentID.BuildRoleMenu(WowAdminComponentID.ACTION_SWAP_WITH, raidEvent.EventID, 12, "Waytoolongnam");

            Assert.True(id.Length <= 100, $"{id.Length} characters");
            Assert.True(WowAdminComponentID.TryParse(id, out var parsed));
            Assert.True(parsed.IsRoleMenu);
            Assert.Equal(WowAdminComponentID.ACTION_SWAP_WITH, parsed.Step);
            Assert.Equal(raidEvent.EventID, parsed.EventID);
            Assert.Equal(12, parsed.RaidNumber);
            Assert.Equal("Waytoolongnam", parsed.CharacterName);

            Assert.True(WowAdminComponentID.TryParse(WowAdminComponentID.Build(WowAdminComponentID.ACTION_MOVE_HERE, raidEvent.EventID, 2), out var button));
            Assert.False(button.IsRoleMenu);
            Assert.Null(button.CharacterName);
        }

        [Fact]
        public void ComponentIDs_IgnoreSignupButtons()
        {
            Assert.False(WowAdminComponentID.TryParse(WowComponentID.Build(WowComponentID.ACTION_SIGN_UP, raidEvent.EventID), out _));
            Assert.False(WowComponentID.TryParse(WowAdminComponentID.Build(WowAdminComponentID.ACTION_PREVIEW, raidEvent.EventID), out _));
        }

        [Fact]
        public void EventPanel_BeforePreview_SaysToPreviewAndOnlyPreviewAndCancelWork()
        {
            var panel = builder.BuildEventPanel(raidEvent);
            var buttons = buttonsOf(builder.BuildEventPanelButtons(raidEvent));

            Assert.Contains("Step 1 of 3", panel);
            Assert.Contains("Signed up: 7", panel);
            Assert.False(buttons["Preview raids"].IsDisabled);
            Assert.True(buttons["Finalize"].IsDisabled);
            Assert.True(buttons["Reopen"].IsDisabled);
            Assert.False(buttons["Cancel event"].IsDisabled);
        }

        [Fact]
        public void EventPanel_AfterPreview_OffersReSplitAndFinalize()
        {
            preview();

            var panel = builder.BuildEventPanel(raidEvent);
            var buttons = buttonsOf(builder.BuildEventPanelButtons(raidEvent));

            Assert.Contains("Step 2 of 3", panel);
            Assert.Contains("2 raid(s), 1 on the bench", panel);
            Assert.Contains("Only admins can see this preview", panel);
            Assert.False(buttons["Re-split"].IsDisabled);
            Assert.False(buttons["Finalize"].IsDisabled);
            Assert.True(buttons["Reopen"].IsDisabled);
        }

        [Fact]
        public void EventPanel_AfterFinalizing_OnlyReopensAndStillAllowsMoves()
        {
            preview();
            raidEvent.FinalizedDT = DateTime.Now;

            var panel = builder.BuildEventPanel(raidEvent);
            var buttons = buttonsOf(builder.BuildEventPanelButtons(raidEvent));

            Assert.Contains("Step 3 of 3", panel);
            Assert.Contains("You can still use **Move**, **Swap** and **Send to bench**", panel);
            Assert.Contains("The raids are posted for everyone", panel);
            Assert.True(buttons["Re-split"].IsDisabled);
            Assert.True(buttons["Finalize"].IsDisabled);
            Assert.False(buttons["Reopen"].IsDisabled);
        }

        [Fact]
        public void RaidPosts_HaveMoveSwapAndBench_AndTheBenchPostHasNoBenchButton()
        {
            Assert.Equal(new[] { "Move someone here", "Swap", "Send to bench" }, buttonsOf(builder.BuildRaidPostButtons(raidEvent, 1)).Keys);
            Assert.Equal(new[] { "Move someone to the bench", "Swap" }, buttonsOf(builder.BuildRaidPostButtons(raidEvent, WowRaidEditor.BENCH)).Keys);
        }

        [Fact]
        public void ManagerPost_HasCreateBuddiesAndPreSplits()
        {
            Assert.Equal(new[] { "Create event", "Buddies", "Pre-splits" }, buttonsOf(builder.BuildManagerButtons()).Keys);
            Assert.Contains("Create event", builder.BuildManagerMessage());
        }

        [Fact]
        public void CharacterPicker_ShowsWhereEachPersonIsAndStopsAt25()
        {
            var candidates = Enumerable.Range(1, 30).Select(x => new WowAdminCandidate()
            {
                RaidNumber = x % 2,
                Signup = new WowSignup() { CharacterName = $"Person{x}", ClassName = "Warrior", Spec = "Fury", Role = RaidRoles.MeleeDps },
            }).ToList();

            var menu = menuOf(builder.BuildCharacterPicker(raidEvent, WowAdminComponentID.ACTION_MOVE_HERE, 1, null, candidates));

            Assert.Equal(25, menu.Options.Count);
            Assert.Equal("Raid 1 - Fury Warrior", menu.Options.First().Description);
            Assert.Equal("Bench - Fury Warrior", menu.Options.Skip(1).First().Description);
        }

        [Fact]
        public void RolePicker_OnlyListsRolesWithSomeoneToPick()
        {
            preview();
            var candidates = WowAdminCandidates.For(raidEvent, WowAdminComponentID.ACTION_SEND_TO_BENCH, 2);

            var menu = menuOf(builder.BuildRolePicker(raidEvent, WowAdminComponentID.ACTION_SEND_TO_BENCH, 2, null, candidates));

            Assert.Equal(new[] { "Tank", "Healer", "RangedDps" }, menu.Options.Select(x => x.Value));
            Assert.True(WowAdminComponentID.TryParse(menu.CustomId, out var parsed));
            Assert.True(parsed.IsRoleMenu);
        }

        [Fact]
        public void PickerPrompt_SaysWhenTheListIsCutShort()
        {
            Assert.Equal("Who in Raid 2 should Dps1 swap with?", builder.BuildPickerPrompt(WowAdminComponentID.ACTION_SWAP_WITH, 2, "Dps1", 3));
            Assert.Contains("Showing the first 25 of 30", builder.BuildPickerPrompt(WowAdminComponentID.ACTION_MOVE_HERE, 1, null, 30));
        }

        [Theory]
        [InlineData(WowAdminComponentID.ACTION_SET_BUDDIES)]
        [InlineData(WowAdminComponentID.ACTION_REMOVE_BUDDIES)]
        [InlineData(WowAdminComponentID.ACTION_CREATE_PRESPLIT)]
        [InlineData(WowAdminComponentID.ACTION_DELETE_PRESPLIT)]
        [InlineData(WowAdminComponentID.ACTION_ADD_TO_PRESPLIT)]
        [InlineData(WowAdminComponentID.ACTION_REMOVE_FROM_PRESPLIT)]
        public void GroupForms_AreValid(string action)
        {
            Assert.NotNull(builder.BuildGroupForm(action));
        }

        [Fact]
        public void EventForms_AreValid()
        {
            builder.BuildCreateEventForm();
            builder.BuildRaidSettingsForm(raidEvent);
            builder.BuildItemNeedForm(raidEvent, false);
            builder.BuildItemNeedForm(raidEvent, true);
            builder.BuildConfirmButton(WowAdminComponentID.ACTION_CONFIRM_CANCEL, raidEvent, "Yes, cancel it").Build();
            builder.BuildBuddiesButtons().Build();
            builder.BuildPreSplitButtons().Build();
        }

        private void preview()
        {
            raidEvent.WowPreviewDT = DateTime.Now;
            raidEvent.WowRaids = new List<WowRaidAssignment>()
            {
                new WowRaidAssignment() { RaidNumber = 1, UserIDs = new List<ulong>() { 1, 2, 3 } },
                new WowRaidAssignment() { RaidNumber = 2, UserIDs = new List<ulong>() { 4, 5, 6 } },
            };
            raidEvent.WowBench = new List<ulong>() { 7 };
        }

        private void addSignup(ulong userID, string name, RaidRoles role)
        {
            raidEvent.WowSignups[userID] = new WowSignup()
            {
                UserID = userID,
                CharacterName = name,
                ClassName = "Warrior",
                Spec = "Arms",
                Role = role,
                SignupDT = new DateTime(2026, 12, 1, 18, 0, 0).AddMinutes(userID),
            };
        }

        private static Dictionary<string, ButtonComponent> buttonsOf(ComponentBuilder components)
        {
            return components.Build().Components.OfType<ActionRowComponent>()
                .SelectMany(x => x.Components).Cast<ButtonComponent>()
                .ToDictionary(x => x.Label, x => x);
        }

        private static SelectMenuComponent menuOf(ComponentBuilder components)
        {
            return (SelectMenuComponent)components.Build().Components.OfType<ActionRowComponent>().Single().Components.Single();
        }
    }
}
