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
* **Game setting.** `"Game": "WowForever"` in the Settings section switches the bot to WoW, and a new `WowForever` section holds the WoW classes, their specs and the role each spec plays, class emojis and the default minimum tanks and healers.
* **Sign up by spec.** Players pick the spec they'll play each time they sign up, and the spec sets their role, so the same person can tank one night as Protection and DPS the next as Fury.
* **Specs.** Each class lists its talent specs and the role each one plays. Druids have separate Feral Tank and Feral DPS specs, and Survival Hunters are melee. The splitter spreads matching specs, such as two Fury Warriors, across raids.
* **Buttons instead of emoji reactions.** The signup message has Sign up, Add character and Withdraw buttons. First-time players get a short form for their character name and class, players with several characters pick one from a dropdown, and then everyone picks a spec.
* **One character per person per event.** Players can register alts and choose which character to bring each night, but there's no boxing. Changing character or spec keeps their original place in line.
* **No roster import.** Players register their own characters when they sign up.
* **Fixed-size raids with role minimums.** Each event has a raid size, set when it's created, and a minimum number of tanks and healers per raid, which admins can change per event.
* **A new splitter.** It builds as many full raids as the signups can fill and seats people by signup order. The earliest tanks and healers are held for the minimums, and everyone who doesn't fit a full raid goes into a partial raid, so you can see what it needs to PUG. If there aren't enough for one full raid, Raid 1 is a partial raid. Inside the raids it spreads tanks, healers, melee and ranged as evenly as possible.
* **Buddies, item needs and pre-splits carry over.** Pre-splits seat an admin's base group in a raid, buddies stay together when there's room, and people who need the same item are put in different raids. Leaders, looters and inviters aren't used for WoW.
* **Admin buttons.** A pinned Raid Manager post in the admin channel creates events and manages buddies and pre-splits. Each event gets a control panel that says what to do next, and each raid and the bench get an admin post with Move, Swap and Send to bench buttons.
* **Slash commands.** Every WoW admin button also has a slash command, with autocomplete for event, character, item and pre-split names, for admins who'd rather type. The `!rr` commands stay EverQuest only, and `!rr CreateEvent` on a WoW server points you to the Raid Manager post or `/createevent`.
* **One message per raid.** Previews post a copy of each raid and the bench in the admin channel only. Finalizing posts them for everyone in the split channel. They update in place after every move, swap, signup or withdrawal. Raids that are short, overfull or under their minimums are flagged with a warning.
* **Changes after finalizing.** Finalizing locks signups, but admins can still move, swap and bench people, so a bench player can be swapped in mid-raid.
* **Spec and role icons.** The bot comes with its own icon set: a badge in the class color for every spec, plus shield, green plus, crossed swords and bow for the roles. On startup it uploads them as its own emojis, so every server sees them next to names, on role headings and in the spec picker. If an icon is missing, classes fall back to hearts in each class's color and roles to 🛡️ 🩹 ⚔️ 🏹.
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
Set `"Game": "WowForever"` in appsettings.json. Players use buttons in the registration channel. Admins use buttons in the admin channel, or the slash commands if they'd rather type. Every admin button and command needs the Manage Server permission, and the bot's replies are only visible to the admin who used them.

When the bot starts, it posts a **Raid Manager** post in the admin channel and pins it (pinning needs the Manage Messages permission). That post is where everything starts.

1. Create Your Event
   - Press **Create event** on the Raid Manager post and fill in the name, the raid size (1 to 40) and the date and time, for example `12/5/26 8:00 PM`. Or type **/createevent**.
   - The bot posts the signup message and an attendee list in the registration channel, and a **control panel** for the event in the admin channel. The control panel shows how many people have signed up and which step the event is on, and tells you what to press next.
   - Each raid needs at least the default tanks and healers from appsettings.json. Press **Raid settings** on the control panel, or use **/setraidsettings**, to change the raid size or the minimums for this event, for example to turn a 20-person raid into two 10s. The bot replies with what a split of the current signups would give, and warns when pre-splits won't all be used. Raids already previewed need a **Re-split** to use the new settings, and a finalized event must be reopened first.
2. Wait for People to Sign up
   - Players click **Sign up** and pick their spec from a dropdown that shows each spec's role. The first time, the bot asks for their character name and class. If they have more than one character, it asks which one first.
   - **Add character** registers an alt, and **Withdraw** backs out of the event.
   - Each person signs up once per event. Signing up again with a different character or spec updates their signup and keeps their place in line.
   - The attendee list and the control panel update with counts per role as people sign up.
3. Preview your Raids
   - Press **Preview raids** on the control panel, or use **/previewevent**. The bot builds as many full raids as the signups can fill and posts one message per raid, plus a bench message, with buttons, in the admin channel. Players don't see anything until you finalize.
   - Seats go in signup order. The earliest tanks and healers are held for each raid's minimums, then the rest of the seats go to whoever signed up next, whatever their role. Everyone left over goes into a partial raid the same way, so nobody starts on the bench.
   - When placing people in raids, the bot follows this priority, strongest first: raid size and minimums, pre-splits, buddies, item needs, an even spread of tanks, healers, melee and ranged, then spreading out matching specs so two Fury Warriors or two Holy Priests land in different raids when they can.
   - A partial raid holds every tank and healer it can, and the bot says what it's missing so you know what to PUG, for example "Raid 3 is short 6 more people, 1 more healer(s)." If there aren't enough for one full raid, Raid 1 is the partial raid. Its post shows the usual warning, so you can also fill the gap by moving people or lowering the minimums. Leftovers beyond one raid's worth make more partial raids.
   - After a preview, the button becomes **Re-split**. It asks you to confirm, because it rebuilds the raids from scratch and replaces any moves or swaps.
4. Adjust the Raids
   - Use the buttons on the admin raid posts:
     - **Move someone here** picks someone from another raid or the bench and moves them into this raid. On the bench post it's **Move someone to the bench**.
     - **Swap** picks someone in this raid, then which raid (or the bench) their partner is in, then the partner. The raid question is skipped when there's only one place to swap with.
     - **Send to bench** picks someone in this raid and moves them to the bench.
   - Discord dropdowns hold at most 25 people, so on a bigger list the bot asks for a role first.
   - **/move** and **/swap** do the same things by name. Use raid 0 for the bench.
   - The bot warns when a raid is short, overfull or below its minimum tanks or healers, and shows the same warnings on the raid's messages.
   - People who sign up after the preview go to the end of the bench. People who withdraw are taken out of their raid.
5. Finalize the Event
   - Press **Finalize**, or use **/finalizeevent**. Signups lock, the admin copies are marked FINAL, and the raids and bench are posted for everyone in the split channel.
   - **Reopen**, or **/openevent**, opens signups again and takes the public raid posts down, so a re-split can't leave stale raids up. Finalizing again reposts them.
   - Moves, swaps and benching still work after finalizing, for when someone drops mid-raid. **Re-split** is locked so the final raids can't be thrown away by accident.
   - **Reopen**, or **/openevent**, opens signups again.
   - **Cancel event**, or **/cancelevent**, asks you to confirm, then removes the event and deletes all of its posts.

### Additional Features (WoW Forever)
- Buddies
  - Press **Buddies** on the Raid Manager post to see the groups, then **Set buddies** or **Remove buddies** and list the character names. Or use **/buddies set**, **/buddies remove** and **/buddies view**.
  - Buddies are placed in the same raid when there's room, but they don't change who gets a seat.
- Item Needs
  - Press **Add item need** on the control panel, or use **/needsitem**, with an item and character names to record characters who want the same item. The bot puts them in different raids when it can.
  - **Remove item need**, or **/removeitemneed**, removes those characters' need for the item, or removes the item for everyone if you leave the characters out.
- PreSplits
  - Press **Pre-splits** on the Raid Manager post to see them, then **Create**, **Add characters**, **Remove characters** or **Delete**. Or use **/presplit create**, **add**, **remove**, **delete** and **view**.
  - A pre-split is a base group of characters for a raid. Pre-splits fill raids in name order, so the first one alphabetically is raid 1. Characters who didn't sign up are skipped, and a pre-split can't take the seats a raid needs for its minimum tanks and healers.
- Testing splits
  - **/simulatesignups** signs up 1 to 200 made-up people with random names, classes and specs, so you can try previews, moves and swaps without real players. Run it again to add more.
  - Every raid-size group of signups, in signup order, gets at least the event's minimum tanks and healers, counting real signups, so a multiple of the raid size fills that many raids.
  - They're added to the event only, not anyone's character list, and never get messages. Cancel the event to get rid of them.
- Class and Role Emojis
  - Each WoW class has an `EmojiCode` in appsettings.json, shown next to character names. The defaults are hearts in the class colors: 🧡 Druid, 💚 Hunter, 🩵 Mage, 🩷 Paladin, 🤍 Priest, 💛 Rogue, 💙 Shaman, 💜 Warlock, 🤎 Warrior.
  - Spec, class and role icons come from the PNGs in the `Images` folder next to the bot (see `RaidSplit/RaidRobot/Images/README.md` for the file names). On startup the bot uploads any it doesn't have yet as application emojis, which work in every server, so there's nothing to set up in the Developer Portal. A spec icon replaces the class emoji next to that character.
  - The included icons were drawn for this project and are free to share with the bot. To use your own, replace a PNG with one of the same name, or point `WowForever:ImagesFolder` at a folder of your own. The SVG sources are in `Images/Source`.
  - You can still put a custom emoji code in `EmojiCode`, like `<:warrior:123456789012345678>`. Without an emoji or image, the class name is shown instead.


## Setup
Register your instance of the bot with discord and an authentication token should be provided the app settings below. (Some Day I will move this to a bit more secure location in the app).  Here is a good [guide](https://discordpy.readthedocs.io/en/stable/discord.html) on setting up your bot.

Make sure Message Content is selected or the bot can't read any messages. I was having problems with discord.Net and the message's content being blank so I turned on all contents as I didn't want to mess w/ it.
![image](https://user-images.githubusercontent.com/118477422/202597644-ab31d5b5-81b7-4ebe-987e-74a6ab76526e.png)

When creating an invite link make sure the following permissions are checked.
![image](https://user-images.githubusercontent.com/118477422/202589449-483464fe-8c3a-455d-b6a8-9885078a61ec.png)

For WoW Forever, the bot registers its slash commands on each server when it connects, so they show up a few seconds after it starts. If they never appear, invite the bot again with the `applications.commands` scope checked along with `bot`.

### Downloading a Windows build
Each [GitHub release](https://github.com/smithdev7574/RaidSplitDiscordBot/releases) has a `RaidRobot-<version>-win-x64.zip`. It includes .NET, so nothing else needs installing. Unzip it, fill in `appsettings.json` (see below), and run `RaidRobot.exe`.

When updating an existing bot, copy the new files over the old ones but keep your own `appsettings.json` and data folder. If the release notes mention new settings, add them to your `appsettings.json` by hand.

The zip includes the spec and role icons. See `Images/README.md` in the zip to swap in your own.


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
    * ImagesFolder - Optional. The folder of PNG icons the bot uploads as its emojis. Leave it out to use the `Images` folder next to the bot.
    * Classes - Each WoW class and its specs. EmojiCode is optional; without one the class name is shown instead.
    * Specs - Each class's talent specs and the role (`Tank`, `Healer`, `MeleeDps` or `RangedDps`) each one plays. Players sign up by picking a spec, and a class with no specs can't sign up.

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

Here is the start of the WowForever section. The appsettings.json that ships with the bot has all nine classes and their specs:
```
"WowForever": {
  "DefaultMinTanks": 2,
  "DefaultMinHealers": 2,
  "Classes": [
    {
      "Name": "Druid", "EmojiCode": "🧡",
      "Specs": [
        { "Name": "Balance", "Role": "RangedDps" },
        { "Name": "Feral Tank", "Role": "Tank" },
        { "Name": "Feral DPS", "Role": "MeleeDps" },
        { "Name": "Restoration", "Role": "Healer" }
      ]
    },
    {
      "Name": "Warrior", "EmojiCode": "🤎",
      "Specs": [
        { "Name": "Arms", "Role": "MeleeDps" },
        { "Name": "Fury", "Role": "MeleeDps" },
        { "Name": "Protection", "Role": "Tank" }
      ]
    }
  ]
}
```

## Running the Tests
The tests are in `RaidSplit/RaidRobot.Tests` and use xUnit v3. Run them from Visual Studio's Test Explorer, or from the repository folder with:
```
dotnet test --solution RaidSplit/RaidSplit.sln
```
The `global.json` in the repository folder tells the .NET 10 SDK to run them with Microsoft.Testing.Platform, which xUnit v3 needs.

## Making a Release
Publish a release on GitHub (Releases, Draft a new release, pick or create a tag such as `v2.0.0`, then Publish release). The Release workflow runs the tests, builds the self-contained Windows bot and attaches the zip to the release a few minutes later. If the tests fail, no zip is attached; fix the problem and re-run the workflow from the Actions tab.
