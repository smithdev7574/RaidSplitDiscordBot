using RaidRobot.Data;
using RaidRobot.Data.Entities;
using System;
using System.Collections.Generic;
using System.Linq;

namespace RaidRobot.WoW
{
    /// <summary>
    /// Adds and removes an event's item needs: characters who want the same item, so the splitter can put them in different raids.
    /// </summary>
    public class WowItemNeeds : IWowItemNeeds
    {
        private readonly ISplitDataStore splitDataStore;

        public WowItemNeeds(ISplitDataStore splitDataStore)
        {
            this.splitDataStore = splitDataStore;
        }

        public (bool WasSuccessful, string Message) Add(RaidEvent raidEvent, string item, string characterNames)
        {
            item = item?.Trim();
            if (string.IsNullOrEmpty(item))
                return (false, "Tell me which item.");

            var names = splitNames(characterNames);
            var unknown = names.Where(x => !isInRoster(x)).ToList();
            var known = names.Except(unknown).ToList();
            if (!known.Any())
                return (false, $"I don't know any of these characters: {string.Join(", ", names)}.");

            lock (raidEvent)
            {
                foreach (var name in known.Where(name => !raidEvent.ItemNeeds.Any(x => matches(x, item, name))))
                {
                    raidEvent.ItemNeeds.Add(new ItemNeed() { CharacterName = rosterName(name), Item = existingSpelling(raidEvent, item) });
                }
            }
            splitDataStore.SaveChanges();

            var message = summarize(raidEvent);
            if (unknown.Any())
                message += $"{Environment.NewLine}Skipped, not in the roster: {string.Join(", ", unknown)}";

            return (true, withRerunReminder(raidEvent, message));
        }

        public (bool WasSuccessful, string Message) Remove(RaidEvent raidEvent, string item, string characterNames)
        {
            item = item?.Trim();
            var names = splitNames(characterNames);

            int removed;
            lock (raidEvent)
            {
                // With no characters named, the item is removed for everyone.
                removed = raidEvent.ItemNeeds.RemoveAll(x => string.Equals(x.Item, item, StringComparison.OrdinalIgnoreCase)
                    && (!names.Any() || names.Contains(x.CharacterName, StringComparer.OrdinalIgnoreCase)));
            }

            if (removed == 0)
                return (false, names.Any()
                    ? $"None of {string.Join(", ", names)} need {item}."
                    : $"No one needs {item}.");

            splitDataStore.SaveChanges();
            return (true, withRerunReminder(raidEvent, summarize(raidEvent)));
        }

        public List<string> ItemsFor(RaidEvent raidEvent)
        {
            return raidEvent.ItemNeeds.Select(x => x.Item).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x).ToList();
        }

        private string summarize(RaidEvent raidEvent)
        {
            if (!raidEvent.ItemNeeds.Any())
                return $"{raidEvent.EventName} has no item needs.";

            var lines = raidEvent.ItemNeeds
                .GroupBy(x => x.Item, StringComparer.OrdinalIgnoreCase)
                .OrderBy(x => x.Key)
                .Select(x => $"**{x.Key}**: {string.Join(", ", x.Select(y => y.CharacterName).OrderBy(y => y))}");
            return $"Item needs for {raidEvent.EventName}:{Environment.NewLine}{string.Join(Environment.NewLine, lines)}";
        }

        private string withRerunReminder(RaidEvent raidEvent, string message)
        {
            if (raidEvent.WowPreviewDT == null)
                return message;

            return $"{message}{Environment.NewLine}Run /{WowSlashCommandHandler.PREVIEW_EVENT_COMMAND} again to use the change.";
        }

        // Reuse an item's existing spelling so "earthshaker" and "Earthshaker" stay one item.
        private string existingSpelling(RaidEvent raidEvent, string item)
        {
            return raidEvent.ItemNeeds.FirstOrDefault(x => string.Equals(x.Item, item, StringComparison.OrdinalIgnoreCase))?.Item ?? item;
        }

        private bool matches(ItemNeed need, string item, string characterName)
        {
            return string.Equals(need.Item, item, StringComparison.OrdinalIgnoreCase)
                && string.Equals(need.CharacterName, characterName, StringComparison.OrdinalIgnoreCase);
        }

        private bool isInRoster(string characterName)
        {
            return splitDataStore.Roster.Values.Any(x => string.Equals(x.CharacterName, characterName, StringComparison.OrdinalIgnoreCase));
        }

        private string rosterName(string characterName)
        {
            return splitDataStore.Roster.Values.First(x => string.Equals(x.CharacterName, characterName, StringComparison.OrdinalIgnoreCase)).CharacterName;
        }

        private List<string> splitNames(string characterNames)
        {
            return (characterNames ?? string.Empty)
                .Split(new[] { ' ', ',' }, StringSplitOptions.RemoveEmptyEntries)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
        }
    }
}
