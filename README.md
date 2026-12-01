# Raid Split Discord Bot
This bot was built rather quickly to manage the raid splits for an Everquest guild (Altered Minds) on the Aradune server. I recently refactored some of the code trying to add as many settings as possible and make the code a bit more readable.  This is the version after the first refactor. I could have kept going with the refactor, but it should be good enough to use at this point. You may see some unique behavior based on our Guild's processes, but most should be configurable now.

It was built using .Net 6 in Visual Studio Community 2022. The bot also leverages Discord.Net for all discord interaction. Check out their Repo [Here](https://github.com/discord-net/Discord.Net). 

The bot now supports two games, picked with the `Game` setting in appsettings.json: **EverQuest** (the original, and still the default) and **WoW Forever**. See [Usage (EverQuest)](#usage-everquest) or [Usage (WoW Forever)](#usage-wow-forever).

## May 2024 Update
I took a moment to upgrade the Bot to use DotNet 8 and I also updated to the latest version of Discord.Net (3.15.0). I haven't ran extensive tests with the upgraded frameworks, but there didn't seem to be any deprecated features the bot uses.

## November 2026 Update
Upgraded the Bot to DotNet 10 (LTS), Discord.Net 3.20.2, and the Microsoft.Extensions packages to 10.0.15. Pull requests into main now run a GitHub Actions build and the tests, and the build must pass before merging.

## December 2026 Update: WoW Forever Support
Our guild moved to WoW Forever, so the bot can now split WoW raids as well as EverQuest ones.

**If you run the bot for EverQuest, nothing changes.** `Game` defaults to `EverQuest` when it's missing, so your existing appsettings.json keeps working as is. The `!rr` commands, emoji registration, boxing and class-weight splitting all work the same way.

What's new for WoW Forever:
* **Game setting.** `"Game": "WowForever"` in the Settings section switches the bot to WoW, and a new `WowForever` section holds the WoW classes, the roles each class can play, class emojis and the default minimum tanks and healers.
* **Roles are picked per raid.** A player chooses Tank, Healer, Melee DPS or Ranged DPS each time they sign up, so the same person can tank one night and heal the next. The bot only offers roles their class can play.
* **Buttons instead of emoji reactions.** The signup message has role buttons plus Add character and Withdraw. First-time players get a short form for their character name and class, and players with several characters that can play the chosen role get a dropdown to pick one.
* **One character per person per event.** Players can register alts and choose which character to bring each night, but there's no boxing. Changing role or character keeps their original place in line.
* **No roster import.** Players register their own characters when they sign up.
* **Fixed-size raids with role minimums.** Each event has a raid size, set when it's created, and a minimum number of tanks and healers per raid, which admins can change per event.
* **A new splitter.** It builds as many full raids as the signups can fill and seats people by signup order. The earliest tanks and healers are held for the minimums, and everyone who doesn't fit a full raid goes to a bench to PUG or wait. Inside the raids it spreads tanks, healers, melee and ranged as evenly as possible.
* **Buddies, item needs and pre-splits carry over.** Pre-splits seat an admin's base group in a raid, buddies stay together when there's room, and people who need the same item are put in different raids. Leaders, looters and inviters aren't used for WoW.
* **Slash commands.** Every WoW admin command is a Discord slash command with autocomplete for event, character, item and pre-split names. The `!rr` commands stay EverQuest only, and `!rr CreateEvent` on a WoW server points you to `/createevent`.
* **One message per raid.** Previews post a message for each raid and one for the bench in the split channel, and they update in place after every move, swap, signup or withdrawal. Raids that are short, overfull or under their minimums are flagged with a warning.
* **Class and role emojis.** Class emojis default to hearts in each class's color and can be swapped for custom icons. Roles use 🛡️ Tank, 🩹 Healer, ⚔️ Melee DPS and 🏹 Ranged DPS.
* **Tests.** A new `RaidRobot.Tests` project (xUnit v3) covers the WoW splitter, signups, raid edits, item needs and Discord's message and command limits.

## Usage (EverQuest)
1. Create Your Event
   - Create your event by typing !rr CreateEvent followed by a name, the raid type, and the date and time of the event.
   - The Event Name must be unique compared to the other active events.
   - Events become inactive 6 hours after the Splits are Finalized.
2. Wait for People to Sign up
   - People will use the emoji icons to register and the bot should update the registration message with counts.
   - If the bot seems to be ignoring responses you may need to try and create a new event. The bot writes down the registration message ID for each event and uses that message ID to know which event people are signing up for. If for some reason the message was posted, but the bot couldn't write down the ID it will be unable to recover.
3. Preview your Splits
   - Have the bot create a preview of the splits in the admin channel by typing !rr PreviewEvent followed by the event name and number of splits.
   - This will give you an opportunity to review how the bot split your raid force and let you move people around by replying to messages in the admin channel.
   - If you find yourself moving people around every raid try the Anchor, PreSplit and Buddie setup features.
4. Finalize the Event
   - Once you are happy with your split composition finalize the event by typing !rr FinalizeEvent followed by the event name
   - This will post the split compositions to the raid split channel so your raid force knows which raid to join.

### Additional Features
- Buddies
  - The Buddy feature allows you to group people who like to play together. Think of spouses or RL friends. The bot will do its best to keep Buddies in the same raid.
  - Use the !rr SetBuddies command followed by as many character names as you want to create a group of buddies
  - You can remove Buddies later by using the !rr RemoveBuddies command
- Anchors
  - The Anchors feature allows you to identify your top raid members to avoid them from all being put into the same raid, by setting anchors the bot will attempt to split this group first before adding the rest of your raid force.
  - Use the !rr AddAnchors command followed by as many character names as you want to add players to your group of anchors.
  - You can remove anchors by using the !rr RemoveAnchors command
- PreSplits
   - This is really V2 of the anchor system which gives you the ability to create a static list of splits that always start with the same group of people. Depending on the amount of splits you want the bot will randomly choose that many splits from your list of pre-configured PreSplits, and apply the remaining raid force to each split.
   - Use !rr CreatePreSplit followed by a name, leader, looter and inviter (they can all be the same person if you want)
   - There are lots of other commands around PreSplits use the !rr HelpPreSplitAdmin command for more information

## Usage (WoW Forever)
Set `"Game": "WowForever"` in appsettings.json. Everything is done with buttons and slash commands, and the admin commands need the Manage Server permission. The bot's replies to admin commands are only visible to the admin who ran them.

1. Create Your Event
   - Type **/createevent** with an event name, the raid size (1 to 40) and the date and time, for example `12/5/26 8:00 PM`. The bot posts the signup message and an attendee list in the registration channel.
   - Each raid needs at least the default tanks and healers from appsettings.json. Use **/setroleminimums** to change them for this event.
2. Wait for People to Sign up
   - Players click the role they'll play: 🛡️ Tank, 🩹 Healer, ⚔️ Melee DPS or 🏹 Ranged DPS. The first time, the bot asks for their character name and class. If they have more than one character that can play the role, it asks which one.
   - **Add character** registers an alt, and **Withdraw** backs out of the event.
   - Each person signs up once per event. Clicking a different role or picking a different character updates their signup and keeps their place in line.
   - The attendee list updates with counts per role as people sign up.
3. Preview your Raids
   - Type **/previewevent** with the event name. The bot builds as many full raids as the signups can fill and posts one message per raid, plus a bench message, in the split channel.
   - Seats go in signup order. The earliest tanks and healers are held for each raid's minimums, then the rest of the seats go to whoever signed up next, whatever their role. Everyone else is benched in signup order to PUG or wait for a spot.
   - When placing people in raids, the bot follows this priority, strongest first: raid size and minimums, pre-splits, buddies, item needs, then an even spread of tanks, healers, melee and ranged.
   - If there aren't enough people for one full raid, everyone is benched and the bot says what's missing, for example "Need 1 more tank(s)."
   - Running /previewevent again rebuilds the raids from scratch and replaces any moves or swaps.
4. Adjust the Raids
   - **/move** moves a character to another raid, or to the bench with raid 0.
   - **/swap** swaps two characters between raids, or between a raid and the bench.
   - The bot warns when a raid is short, overfull or below its minimum tanks or healers, and shows the same warnings on the raid's message.
   - People who sign up after the preview go to the end of the bench. People who withdraw are taken out of their raid.
5. Finalize the Event
   - **/finalizeevent** locks signups and changes and marks the raid messages FINAL. **/openevent** unlocks it again.
   - **/cancelevent** removes the event and deletes all of its messages.

### Additional Features (WoW Forever)
- Buddies
  - **/buddies set** with character names makes them buddies, **/buddies remove** takes them out of their group, and **/buddies view** lists the groups. Buddies are placed in the same raid when there's room, but they don't change who gets a seat.
- Item Needs
  - **/needsitem** with an event, an item and character names records characters who want the same item, so the bot puts them in different raids when it can.
  - **/removeitemneed** removes those characters' need for the item, or removes the item for everyone if you leave the characters out.
- PreSplits
  - **/presplit create**, **add**, **remove**, **delete** and **view** manage pre-splits: a base group of characters for a raid. Pre-splits fill raids in name order, so the first one alphabetically is raid 1. Characters who didn't sign up are skipped, and a pre-split can't take the seats a raid needs for its minimum tanks and healers.
- Class and Role Emojis
  - Each WoW class has an `EmojiCode` in appsettings.json, shown next to character names. The defaults are hearts in the class colors: 🧡 Druid, 💚 Hunter, 🩵 Mage, 🩷 Paladin, 🤍 Priest, 💛 Rogue, 💙 Shaman, 💜 Warlock, 🤎 Warrior.
  - To use class icons instead, upload them as emojis for your bot in the [Discord Developer Portal](https://discord.com/developers/applications) (your application's Emojis tab), or to your server, and put their codes in `EmojiCode`, like `<:warrior:123456789012345678>`. Type `\:warrior:` in Discord to see a server emoji's code. Without an emoji, the class name is shown instead.


## Setup
Register your instance of the bot with discord and an authentication token should be provided the app settings below. (Some Day I will move this to a bit more secure location in the app).  Here is a good [guide](https://discordpy.readthedocs.io/en/stable/discord.html) on setting up your bot.

Make sure Message Content is selected or the bot can't read any messages. I was having problems with discord.Net and the message's content being blank so I turned on all contents as I didn't want to mess w/ it.
![image](https://user-images.githubusercontent.com/118477422/202597644-ab31d5b5-81b7-4ebe-987e-74a6ab76526e.png)

When creating an invite link make sure the following permissions are checked.
![image](https://user-images.githubusercontent.com/118477422/202589449-483464fe-8c3a-455d-b6a8-9885078a61ec.png)

For WoW Forever, the bot registers its slash commands on each server when it connects, so they show up a few seconds after it starts. If they never appear, invite the bot again with the `applications.commands` scope checked along with `bot`.


### appsettings.json
The bot uses an appsettings.json file for customizations. Someday I may move these settings to be per discord guild, but for now its a single configuration. 
* Settings - A section for generic variables the app needs to function
    * Game - Which game the bot splits raids for: `EverQuest` (the default if left out) or `WowForever`.
    * The Two Path settings (DataFileDirectoryPath and TempFileDirectoryPath) are settings to tell the bot where to do I/O make sure the bot has access to these directories.
* RaidTypes - Our guild has multiple raids, a main raids and an alt raids. This configuration lets you set the types of raids and character ranks you want to register for each raid event.
* The emoji for a character type drives the reactions users will use to register.
* Character weight helps the split logic when boxes are involved so one box doesn't equal one main
* Classes - standard everquest classes, the bot tries to split classes evenly.
* An emoji code for classes is optional, our server uses custom emohis for EQ classes. 
* WowForever - Only used when Game is `WowForever`; EverQuest guilds can leave it out.
    * DefaultMinTanks / DefaultMinHealers - The minimum tanks and healers each raid needs. Admins can change these per event.
    * Classes - Each WoW class and the roles (`Tank`, `Healer`, `MeleeDps`, `RangedDps`) a character of that class can sign up as. EmojiCode is optional; without one the class name is shown instead.

Here is the EverQuest setup. For WoW Forever, set `"Game": "WowForever"`; the `RaidTypes` and `Classes` sections are then not needed.
```
{
  "Settings":{
    "Game": "EverQuest",
    "Token":__YourTokenHere__,
    "BackupPath":__A Path the Bot can use to backup your data files leave blank if you don't want to backup the data__,
    "MessagePrefix": __The characters to start when sending a message to the bot__",
    "RegistrationChannel": "__Name of the channel peple will use to register__",
    "SpamChannel": "__Name of the channel where all the spam can go___",
    "AdminChannel": "__Name of the channel where you want to perform admin commands__",
    "SplitChannel":  "__Name of the channel where splits are announced__",
    "DataFileDirectoryPath": "__DirectoryTheBotHasAccessToStoreTheDataFile__",
    "TempFileDirectoryPath": "__DirectoryTheBotHasAccessToStoreTheTempFiles__"
  },
  "RaidTypes": [
    {
      "Name": "Main",
      "CharacterTypes": [
        {
          "Name": "Main",
          "EmojiCode": "😺",
          "CharacterWeight": 1.0
        },
        {
          "Name": "PrimaryAlt",
          "EmojiCode": "💩",
          "IsBox": true,
          "CharacterWeight": 0.75
        }
      ]
    },
    {
      "Name": "Alt",
      "CharacterTypes": [
        {
          "Name": "AltMain",
          "EmojiCode": "🦖",
          "CharacterWeight": 1.0
        },
        {
          "Name": "AltPrimary",
          "EmojiCode": "🍄",
          "IsBox": true,
          "CharacterWeight": 0.75
        }
      ]
    },
    {
      "Name": "Free",
      "CharacterTypes": [
        {
          "Name": "Main",
          "EmojiCode": "😺",
          "CharacterWeight": 1.0
        },
        {
          "Name": "PrimaryAlt",
          "EmojiCode": "💩",
          "IsBox": true,
          "CharacterWeight": 0.75
        },
        {
          "Name": "AltMain",
          "EmojiCode": "🦖",
          "CharacterWeight": 1.0
        },
        {
          "Name": "AltPrimary",
          "EmojiCode": "🍄",
          "IsBox": true,
          "CharacterWeight": 0.75
        },
        {
          "Name": "Alt",
          "EmojiCode": "🌪",
          "IsBox": true,
          "CharacterWeight": 0.75
        }
      ]
    }
  ],
  "Classes": [
    {
      "Name": "Bard",
      "EmojiCode": "<:bard:556197385554886677>",
      "ShortName": "BRD",
      "IsMelee": true
    },
    {
      "Name": "Beastlord",
      "EmojiCode": "<:beastlord:556197853337223174>",
      "ShortName": "BST",
      "IsMelee": true
    },
    {
      "Name": "Berserker",
      "EmojiCode": "<:gnome:556200261530550286>",
      "ShortName": "BER",
      "IsMelee": true
    },
    {
      "Name": "Cleric",
      "EmojiCode": "<:cleric:556197385760538634>",
      "ShortName": "CLR"
    },
    {
      "Name": "Druid",
      "EmojiCode": "<:druid:556197853043884042>",
      "ShortName": "DRU"
    },
    {
      "Name": "Enchanter",
      "EmojiCode": "<:enchanter:556197386008133645>",
      "ShortName": "ENC",
      "IsCaster": true
    },
    {
      "Name": "Magician",
      "EmojiCode": "<:magician:556197385819258900>",
      "ShortName": "MAG",
      "IsCaster": true
    },
    {
      "Name": "Monk",
      "EmojiCode": "<:monk:556195589965086753>",
      "ShortName": "MNK",
      "IsMelee": true
    },
    {
      "Name": "Necromancer",
      "EmojiCode": "<:necromancer:556195589961023489>",
      "ShortName": "NEC",
      "IsCaster": true
    },
    {
      "Name": "Paladin",
      "EmojiCode": "<:paladin:556197385991094282>",
      "ShortName": "PAL",
      "IsMelee": true
    },
    {
      "Name": "Ranger",
      "EmojiCode": "<:ranger:556197385798287380>",
      "ShortName": "RNG",
      "IsMelee": true
    },
    {
      "Name": "Rogue",
      "EmojiCode": "<:rogue:556195589554044950>",
      "ShortName": "ROG",
      "IsMelee": true
    },
    {
      "Name": "Shadow Knight",
      "EmojiCode": "<:shadowknight:556197385924116528>",
      "ShortName": "SHD",
      "IsMelee": true
    },
    {
      "Name": "Shaman",
      "EmojiCode": "<:shaman:556195589721948161>",
      "ShortName": "SHM"
    },
    {
      "Name": "Warrior",
      "EmojiCode": "<:warrior:556197385643098118>",
      "ShortName": "WAR",
      "IsMelee": true
    },
    {
      "Name": "Wizard",
      "EmojiCode": "<:wizard:556197385752281093>",
      "ShortName": "WIZ",
      "IsCaster": true
    }
  ]
}
```

Here is the WowForever section, as it ships in appsettings.json:
```
"WowForever": {
  "DefaultMinTanks": 2,
  "DefaultMinHealers": 2,
  "Classes": [
    { "Name": "Druid", "EmojiCode": "🧡", "Roles": [ "Tank", "Healer", "MeleeDps", "RangedDps" ] },
    { "Name": "Hunter", "EmojiCode": "💚", "Roles": [ "MeleeDps", "RangedDps" ] },
    { "Name": "Mage", "EmojiCode": "🩵", "Roles": [ "RangedDps" ] },
    { "Name": "Paladin", "EmojiCode": "🩷", "Roles": [ "Tank", "Healer", "MeleeDps" ] },
    { "Name": "Priest", "EmojiCode": "🤍", "Roles": [ "Healer", "RangedDps" ] },
    { "Name": "Rogue", "EmojiCode": "💛", "Roles": [ "MeleeDps" ] },
    { "Name": "Shaman", "EmojiCode": "💙", "Roles": [ "Healer", "MeleeDps", "RangedDps" ] },
    { "Name": "Warlock", "EmojiCode": "💜", "Roles": [ "RangedDps" ] },
    { "Name": "Warrior", "EmojiCode": "🤎", "Roles": [ "Tank", "MeleeDps" ] }
  ]
}
```

## Running the Tests
The tests are in `RaidSplit/RaidRobot.Tests` and use xUnit v3. Run them from Visual Studio's Test Explorer, or from the repository folder with:
```
dotnet test --solution RaidSplit/RaidSplit.sln
```
The `global.json` in the repository folder tells the .NET 10 SDK to run them with Microsoft.Testing.Platform, which xUnit v3 needs.
