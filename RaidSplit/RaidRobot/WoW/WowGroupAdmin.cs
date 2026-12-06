using RaidRobot.Data;
using RaidRobot.Data.Entities;
using RaidRobot.Logic;
using System;
using System.Collections.Generic;
using System.Linq;

namespace RaidRobot.WoW
{
    /// <summary>
    /// Buddy groups and pre-splits for WoW, shared by the slash commands and the Raid Manager post's buttons.
    /// Both apply to every event.
    /// </summary>
    public class WowGroupAdmin : IWowGroupAdmin
    {
        private readonly ISplitDataStore splitDataStore;
        private readonly IRosterOrchestrator rosterOrchestrator;
        private readonly IPreSplitOrchestrator preSplitOrchestrator;

        public WowGroupAdmin(ISplitDataStore splitDataStore, IRosterOrchestrator rosterOrchestrator, IPreSplitOrchestrator preSplitOrchestrator)
        {
            this.splitDataStore = splitDataStore;
            this.rosterOrchestrator = rosterOrchestrator;
            this.preSplitOrchestrator = preSplitOrchestrator;
        }

        public (bool WasSuccessful, string Message) SetBuddies(string characterNames)
        {
            var unknown = unknownCharacters(characterNames);
            if (unknown.Any())
                return (false, $"I don't know these characters: {string.Join(", ", unknown)}.");

            rosterOrchestrator.SetBuddies(normalize(characterNames));
            return ViewBuddies();
        }

        public (bool WasSuccessful, string Message) RemoveBuddies(string characterNames)
        {
            rosterOrchestrator.RemoveBuddies(normalize(characterNames));
            return ViewBuddies();
        }

        public (bool WasSuccessful, string Message) ViewBuddies()
        {
            var groups = rosterOrchestrator.GetBuddies();
            return (true, string.IsNullOrWhiteSpace(groups) ? "There are no buddy groups." : groups);
        }

        public (bool WasSuccessful, string Message) CreatePreSplit(string name)
        {
            name = name?.Trim();
            if (string.IsNullOrEmpty(name))
                return (false, "A pre-split needs a name.");

            var existing = findPreSplit(name);
            if (existing != null)
                return (false, $"There is already a pre-split named {existing.Name}.");

            preSplitOrchestrator.CreatePreSplit(name);
            return (true, $"Created pre-split {name}. Add characters to it next.");
        }

        public (bool WasSuccessful, string Message) DeletePreSplit(string name)
        {
            var existing = findPreSplit(name);
            if (existing == null)
                return (false, $"I can't find a pre-split named {name}.");

            return (true, preSplitOrchestrator.RemovePreSplit(existing.Name));
        }

        public (bool WasSuccessful, string Message) AddToPreSplit(string name, string characterNames)
        {
            var existing = findPreSplit(name);
            if (existing == null)
                return (false, $"I can't find a pre-split named {name}.");

            var unknown = unknownCharacters(characterNames);
            preSplitOrchestrator.AddCharacters(existing.Name, normalize(characterNames));
            var added = describe(existing);
            return (true, unknown.Any() ? $"{added}{Environment.NewLine}Skipped, not in the roster: {string.Join(", ", unknown)}" : added);
        }

        public (bool WasSuccessful, string Message) RemoveFromPreSplit(string name, string characterNames)
        {
            var existing = findPreSplit(name);
            if (existing == null)
                return (false, $"I can't find a pre-split named {name}.");

            preSplitOrchestrator.RemoveCharacters(existing.Name, normalize(characterNames));
            return (true, describe(existing));
        }

        public (bool WasSuccessful, string Message) ViewPreSplits()
        {
            var all = splitDataStore.PreSplits.Values.OrderBy(x => x.Name).Select(describe).ToList();
            return (true, all.Any() ? string.Join(Environment.NewLine, all) : "There are no pre-splits.");
        }

        public List<string> PreSplitNames()
        {
            return splitDataStore.PreSplits.Values.Select(x => x.Name).ToList();
        }

        private PreSplit findPreSplit(string name)
        {
            return splitDataStore.PreSplits.Values.FirstOrDefault(x => string.Equals(x.Name, name?.Trim(), StringComparison.OrdinalIgnoreCase));
        }

        // The roster commands expect names separated by single spaces; forms also allow commas and new lines.
        private string normalize(string characterNames)
        {
            return string.Join(" ", splitNames(characterNames));
        }

        private List<string> unknownCharacters(string characterNames)
        {
            var roster = splitDataStore.Roster.Values;
            return splitNames(characterNames)
                .Where(name => !roster.Any(x => string.Equals(x.CharacterName, name, StringComparison.OrdinalIgnoreCase)))
                .ToList();
        }

        private static string[] splitNames(string characterNames)
        {
            return (characterNames ?? string.Empty).Split(new[] { ' ', ',', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries);
        }

        private string describe(PreSplit preSplit)
        {
            var characters = preSplit.Characters.Any() ? string.Join(", ", preSplit.Characters) : "no characters yet";
            return $"**{preSplit.Name}**: {characters}";
        }
    }
}
