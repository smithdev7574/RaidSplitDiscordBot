using RaidRobot.Data.Entities;
using RaidRobot.Tests.Fakes;
using RaidRobot.WoW;

namespace RaidRobot.Tests.WoW
{
    public class WowItemNeedsTests
    {
        private readonly FakeSplitDataStore store = new FakeSplitDataStore();
        private readonly WowItemNeeds itemNeeds;
        private readonly RaidEvent raidEvent = new RaidEvent() { EventName = "MC" };

        public WowItemNeedsTests()
        {
            itemNeeds = new WowItemNeeds(store);
            foreach (var name in new[] { "Thunder", "Stormy", "Gale" })
            {
                store.Roster[name] = new GuildMember() { CharacterName = name, ClassName = "Shaman" };
            }
        }

        [Fact]
        public void Add_UsesRosterSpellingAndTheItemsExistingSpelling()
        {
            itemNeeds.Add(raidEvent, "Earthshaker", "thunder");

            itemNeeds.Add(raidEvent, "earthshaker", "STORMY");

            Assert.Equal(new[] { "Thunder", "Stormy" }, raidEvent.ItemNeeds.Select(x => x.CharacterName));
            Assert.All(raidEvent.ItemNeeds, x => Assert.Equal("Earthshaker", x.Item));
        }

        [Fact]
        public void Add_SkipsDuplicatesAndReportsUnknownNames()
        {
            itemNeeds.Add(raidEvent, "Earthshaker", "Thunder");

            var result = itemNeeds.Add(raidEvent, "Earthshaker", "Thunder, Nobody");

            Assert.True(result.WasSuccessful);
            Assert.Single(raidEvent.ItemNeeds);
            Assert.Contains("Skipped, not in the roster: Nobody", result.Message);
        }

        [Fact]
        public void Add_WithOnlyUnknownNames_Fails()
        {
            Assert.False(itemNeeds.Add(raidEvent, "Earthshaker", "Nobody").WasSuccessful);
            Assert.Empty(raidEvent.ItemNeeds);
        }

        [Fact]
        public void Remove_NamedCharacters_LeavesTheRest()
        {
            itemNeeds.Add(raidEvent, "Earthshaker", "Thunder Stormy Gale");

            var result = itemNeeds.Remove(raidEvent, "earthshaker", "stormy");

            Assert.True(result.WasSuccessful);
            Assert.Equal(new[] { "Thunder", "Gale" }, raidEvent.ItemNeeds.Select(x => x.CharacterName));
        }

        [Fact]
        public void Remove_WithNoCharacters_RemovesTheItemForEveryone()
        {
            itemNeeds.Add(raidEvent, "Earthshaker", "Thunder Stormy");
            itemNeeds.Add(raidEvent, "Onslaught Girdle", "Gale");

            var result = itemNeeds.Remove(raidEvent, "Earthshaker", null);

            Assert.True(result.WasSuccessful);
            Assert.Equal("Onslaught Girdle", Assert.Single(raidEvent.ItemNeeds).Item);
        }

        [Fact]
        public void Remove_SomethingNotListed_Fails()
        {
            itemNeeds.Add(raidEvent, "Earthshaker", "Thunder");

            Assert.False(itemNeeds.Remove(raidEvent, "Earthshaker", "Gale").WasSuccessful);
            Assert.False(itemNeeds.Remove(raidEvent, "Sulfuras", null).WasSuccessful);
        }

        [Fact]
        public void Changes_AfterAPreview_RemindToPreviewAgain()
        {
            raidEvent.WowPreviewDT = DateTime.Now;

            var result = itemNeeds.Add(raidEvent, "Earthshaker", "Thunder");

            Assert.Contains("/previewevent again", result.Message);
        }

        [Fact]
        public void ItemsFor_ListsEachItemOnce()
        {
            itemNeeds.Add(raidEvent, "Earthshaker", "Thunder Stormy");
            itemNeeds.Add(raidEvent, "Bonereaver's Edge", "Gale");

            Assert.Equal(new[] { "Bonereaver's Edge", "Earthshaker" }, itemNeeds.ItemsFor(raidEvent));
        }
    }
}
