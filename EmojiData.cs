using System.Reflection;

namespace Ignis.Plugin.Emoji;

/// <summary>One emoji as the list has it: the exact string to copy (variation selectors and joiners kept), its CLDR short name, group and keywords.</summary>
public sealed record EmojiEntry(string Emoji, string Name, string Group, string[] Keywords);

/// <summary>Reads the emoji list: <c>emoji TAB name TAB group TAB keywords joined by |</c>, one emoji per line.</summary>
public static class EmojiData
{
    public static IReadOnlyList<EmojiEntry> Parse(string text)
    {
        var list = new List<EmojiEntry>(2000);
        foreach (var raw in text.Split('\n'))
        {
            var line = raw.TrimEnd('\r');
            if (line.Length == 0)
                continue;

            var parts = line.Split('\t');
            if (parts.Length < 3)
                continue;

            var keywords = parts.Length > 3 && parts[3].Length > 0
                ? parts[3].Split('|', StringSplitOptions.RemoveEmptyEntries)
                : [];
            list.Add(new EmojiEntry(parts[0], parts[1], parts[2], keywords));
        }

        return list;
    }

    /// <summary>The list that is part of the exe (made by tools\generate-data.ps1).</summary>
    public static IReadOnlyList<EmojiEntry> LoadEmbedded()
    {
        using var stream = typeof(EmojiData).Assembly.GetManifestResourceStream("emoji.tsv")
            ?? throw new InvalidOperationException("The emoji list is missing from the plugin.");
        using var reader = new StreamReader(stream, System.Text.Encoding.UTF8);
        return Parse(reader.ReadToEnd());
    }
}
