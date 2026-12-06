using RaidRobot.Data;
using RaidRobot.Data.Entities;
using RaidRobot.Infrastructure;
using System;
using System.Collections.Generic;
using System.Linq;

namespace RaidRobot.WoW
{
    /// <summary>
    /// The rules for WoW Forever characters and raid signups, kept free of Discord so they can be tested on their own.
    /// </summary>
    public class WowSignupService : IWowSignupService
    {
        private const int MIN_NAME_LENGTH = 2;
        private const int MAX_NAME_LENGTH = 12;

        private readonly IRaidSplitConfiguration config;
        private readonly ISplitDataStore splitDataStore;
        private readonly IWowRaidEditor raidEditor;

        // Button clicks arrive on separate threads; this keeps two clicks from adding the same character at once.
        // Event changes lock the event itself, the same lock the raid editor uses.
        private readonly object rosterLock = new object();

        public WowSignupService(IRaidSplitConfiguration config, ISplitDataStore splitDataStore, IWowRaidEditor raidEditor)
        {
            this.config = config;
            this.splitDataStore = splitDataStore;
            this.raidEditor = raidEditor;
        }

        public WowClass FindClass(string className)
        {
            return config.WowForever.Classes.FirstOrDefault(x => string.Equals(x.Name, className?.Trim(), StringComparison.OrdinalIgnoreCase));
        }

        public List<WowSpec> GetSpecs(string className)
        {
            return FindClass(className)?.Specs ?? new List<WowSpec>();
        }

        public List<GuildMember> GetCharacters(ulong userID)
        {
            return splitDataStore.Roster.Values
                .Where(x => x.UserId == userID)
                .OrderBy(x => x.CharacterName)
                .ToList();
        }

        public (bool WasSuccessful, string Message) AddCharacter(ulong userID, string characterName, string className)
        {
            characterName = characterName?.Trim();
            // Letters only, like in game; it also keeps the name safe inside a component ID.
            if (string.IsNullOrEmpty(characterName) || !characterName.All(char.IsLetter)
                || characterName.Length < MIN_NAME_LENGTH || characterName.Length > MAX_NAME_LENGTH)
                return (false, $"Character names are one word, {MIN_NAME_LENGTH} to {MAX_NAME_LENGTH} letters.");

            var wowClass = FindClass(className);
            if (wowClass == null)
                return (false, $"{className} isn't a class I know. Choose one of: {string.Join(", ", config.WowForever.Classes.Select(x => x.Name))}.");

            lock (rosterLock)
            {
                var existing = findCharacter(characterName);
                if (existing != null && existing.UserId != userID)
                    return (false, $"{existing.CharacterName} already belongs to someone else. Ask an admin if that's wrong.");

                if (existing != null)
                {
                    existing.ClassName = wowClass.Name;
                    splitDataStore.SaveChanges();
                    return (true, $"Updated {existing.CharacterName} to a {wowClass.Name}.");
                }

                splitDataStore.Roster[characterName] = new GuildMember()
                {
                    CharacterName = characterName,
                    ClassName = wowClass.Name,
                    UserId = userID,
                };
                splitDataStore.SaveChanges();
            }

            return (true, $"Added {characterName} the {wowClass.Name}.");
        }

        public (bool WasSuccessful, string Message) SignUp(RaidEvent raidEvent, ulong userID, string characterName, string specName)
        {
            var openCheck = checkEventIsOpen(raidEvent);
            if (!openCheck.WasSuccessful)
                return openCheck;

            var character = findCharacter(characterName);
            if (character == null || character.UserId != userID)
                return (false, $"{characterName} isn't one of your characters.");

            var specs = GetSpecs(character.ClassName);
            var spec = specs.FirstOrDefault(x => string.Equals(x.Name, specName?.Trim(), StringComparison.OrdinalIgnoreCase));
            if (spec == null)
                return (false, $"Pick a spec for {character.CharacterName}: {string.Join(", ", specs.Select(x => x.Name))}.");

            lock (raidEvent)
            {
                // One signup per person: changing character or spec keeps their original place in line.
                var isChange = raidEvent.WowSignups.TryGetValue(userID, out var signup);
                if (!isChange)
                {
                    signup = new WowSignup() { UserID = userID, SignupDT = DateTime.Now };
                    raidEvent.WowSignups[userID] = signup;
                    raidEditor.AddToBench(raidEvent, userID);
                }

                signup.CharacterName = character.CharacterName;
                signup.ClassName = character.ClassName;
                signup.Role = spec.Role;
                signup.Spec = spec.Name;
                splitDataStore.SaveChanges();

                var verb = isChange ? "Changed your signup to" : "Signed up";
                return (true, $"{verb} {character.CharacterName} as {spec.Name} ({spec.Role.ToDisplayName()}) for {raidEvent.EventName}.");
            }
        }

        public (bool WasSuccessful, string Message) Withdraw(RaidEvent raidEvent, ulong userID)
        {
            var openCheck = checkEventIsOpen(raidEvent);
            if (!openCheck.WasSuccessful)
                return openCheck;

            lock (raidEvent)
            {
                if (!raidEvent.WowSignups.Remove(userID, out var signup))
                    return (false, $"You aren't signed up for {raidEvent.EventName}.");

                raidEditor.Remove(raidEvent, userID);
                splitDataStore.SaveChanges();
                return (true, $"Withdrew {signup.CharacterName} from {raidEvent.EventName}.");
            }
        }

        public (bool WasSuccessful, string Message) SetRaidSettings(RaidEvent raidEvent, int raidSize, int minTanks, int minHealers)
        {
            // Finalized raids are posted for everyone, so their size and minimums must match the posts until an admin reopens the event.
            if (raidEvent.FinalizedDT != null)
                return (false, $"{raidEvent.EventName} is finalized. Reopen it before changing its raid settings.");

            if (raidSize < 1 || raidSize > Constants.MAX_RAID_SIZE)
                return (false, $"Raid size must be between 1 and {Constants.MAX_RAID_SIZE}.");

            if (minTanks < 0 || minHealers < 0)
                return (false, "Minimums can't be negative.");

            if (minTanks + minHealers > raidSize)
                return (false, $"{minTanks} tanks and {minHealers} healers won't fit in a raid of {raidSize}.");

            lock (raidEvent)
            {
                raidEvent.RaidSize = raidSize;
                raidEvent.MinTanks = minTanks;
                raidEvent.MinHealers = minHealers;
                splitDataStore.SaveChanges();
            }

            return (true, $"{raidEvent.EventName} now has raids of {raidSize}, with at least {minTanks} tanks and {minHealers} healers each.");
        }

        private (bool WasSuccessful, string Message) checkEventIsOpen(RaidEvent raidEvent)
        {
            if (raidEvent.ExpirationDT < DateTime.Now)
                return (false, $"{raidEvent.EventName} is over.");

            if (raidEvent.FinalizedDT != null)
                return (false, $"{raidEvent.EventName} is finalized. Ask an admin to make changes.");

            return (true, string.Empty);
        }

        private GuildMember findCharacter(string characterName)
        {
            return splitDataStore.Roster.Values.FirstOrDefault(x => string.Equals(x.CharacterName, characterName?.Trim(), StringComparison.OrdinalIgnoreCase));
        }
    }
}
