using Discord;

namespace RaidRobot.Tests.WoW
{
    /// <summary>
    /// Flattens an embed's title, description and fields into one string so tests can look for text anywhere in it.
    /// </summary>
    public static class EmbedText
    {
        public static string Of(Embed embed)
        {
            var fields = embed.Fields.Select(x => $"{x.Name}\n{x.Value}");
            return string.Join("\n", new[] { embed.Title, embed.Description }.Where(x => x != null).Concat(fields));
        }
    }
}
