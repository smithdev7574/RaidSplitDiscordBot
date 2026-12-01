using Discord;

namespace RaidRobot.WoW
{
    /// <summary>
    /// Turns an emoji code from appsettings.json into something Discord buttons and menus accept:
    /// a server's custom emoji like &lt;:warrior:123456&gt;, or a standard emoji like 🤎.
    /// </summary>
    public static class WowEmotes
    {
        public static IEmote Parse(string code)
        {
            if (string.IsNullOrWhiteSpace(code))
                return null;

            if (Emote.TryParse(code.Trim(), out var customEmote))
                return customEmote;

            return new Emoji(code.Trim());
        }
    }
}
