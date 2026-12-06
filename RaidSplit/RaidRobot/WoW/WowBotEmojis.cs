using Discord;
using Discord.WebSocket;
using RaidRobot.Data.Entities;
using RaidRobot.Infrastructure;
using System;
using System.Collections.Concurrent;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace RaidRobot.WoW
{
    /// <summary>
    /// The bot's own emojis, made from the PNGs in the Images folder. They belong to the app, so they work in every server.
    /// On startup any PNG the app doesn't have yet is uploaded. Classes and roles fall back to the
    /// appsettings.json class emoji and the standard role emojis when there's no image for them.
    /// </summary>
    public class WowBotEmojis : IWowBotEmojis
    {
        private const string DEFAULT_IMAGES_FOLDER = "Images";

        // Discord's rule for emoji names.
        private static readonly Regex VALID_NAME = new Regex("^[a-z0-9_]{2,32}$");

        private readonly DiscordSocketClient client;
        private readonly IRaidSplitConfiguration config;
        private readonly ConcurrentDictionary<string, string> codesByName = new ConcurrentDictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        public WowBotEmojis(DiscordSocketClient client, IRaidSplitConfiguration config)
        {
            this.client = client;
            this.config = config;
        }

        public void Initialize()
        {
            // Uploading can wait on Discord's rate limits, so it runs off the gateway's Ready handler.
            client.Ready += () =>
            {
                _ = Task.Run(syncImages);
                return Task.CompletedTask;
            };
        }

        // Only the spec's own image; callers choose whether the class or role emoji stands in for it.
        public string ForSpec(string className, string specName)
        {
            if (string.IsNullOrWhiteSpace(specName))
                return null;

            return find(SpecEmojiName(className, specName));
        }

        public string ForClass(string className)
        {
            return find(ClassEmojiName(className))
                ?? config.WowForever.Classes.FirstOrDefault(x => string.Equals(x.Name, className, StringComparison.OrdinalIgnoreCase))?.EmojiCode;
        }

        public string ForRole(RaidRoles role)
        {
            return find(RoleEmojiName(role)) ?? role.ToEmoji();
        }

        public void Remember(string name, string code)
        {
            codesByName[name] = code;
        }

        // "Druid" + "Feral Tank" => druid_feraltank, matching the file names in Images/README.md.
        public static string SpecEmojiName(string className, string specName) => $"{simplify(className)}_{simplify(specName)}";
        public static string ClassEmojiName(string className) => simplify(className);
        public static string RoleEmojiName(RaidRoles role) => $"role_{simplify(role.ToString())}";

        private string find(string name)
        {
            return codesByName.TryGetValue(name, out var code) ? code : null;
        }

        private async Task syncImages()
        {
            try
            {
                var folder = imagesFolder();
                if (!Directory.Exists(folder))
                {
                    Console.WriteLine($"{DateTime.Now} - No images folder at {folder}, so the bot will use the standard emojis.");
                    return;
                }

                foreach (var emote in await client.GetApplicationEmotesAsync())
                {
                    Remember(emote.Name, emote.ToString());
                }

                foreach (var path in Directory.GetFiles(folder, "*.png"))
                {
                    await uploadIfMissing(path);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"{DateTime.Now} - Couldn't sync the bot's emojis: {ex.Message}");
            }
        }

        private async Task uploadIfMissing(string path)
        {
            var name = Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
            if (codesByName.ContainsKey(name))
                return;

            if (!VALID_NAME.IsMatch(name))
            {
                Console.WriteLine($"{DateTime.Now} - Skipped {Path.GetFileName(path)}: emoji names need 2 to 32 lowercase letters, numbers or underscores.");
                return;
            }

            try
            {
                using var image = new Image(path);
                var emote = await client.CreateApplicationEmoteAsync(name, image);
                Remember(emote.Name, emote.ToString());
                Console.WriteLine($"{DateTime.Now} - Uploaded the {name} emoji.");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"{DateTime.Now} - Couldn't upload {Path.GetFileName(path)}: {ex.Message}");
            }
        }

        private string imagesFolder()
        {
            var configured = config.WowForever.ImagesFolder;
            if (string.IsNullOrWhiteSpace(configured) || configured.StartsWith("Your", StringComparison.OrdinalIgnoreCase))
                return Path.Combine(AppContext.BaseDirectory, DEFAULT_IMAGES_FOLDER);

            return configured;
        }

        private static string simplify(string text)
        {
            return new string((text ?? string.Empty).Where(char.IsLetterOrDigit).ToArray()).ToLowerInvariant();
        }
    }
}
