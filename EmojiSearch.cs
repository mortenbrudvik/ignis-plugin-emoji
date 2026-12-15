namespace Ignis.Plugin.Emoji;

/// <summary>Finds emoji by name and keyword, best first.</summary>
public static class EmojiSearch
{
    // What one word of the query scores against one emoji; a name match always beats a keyword match.
    private const int NameExact = 1000;
    private const int NameStarts = 800;
    private const int NameWordStarts = 600;
    private const int NameContains = 400;
    private const int KeywordExact = 300;
    private const int KeywordStarts = 200;
    private const int KeywordContains = 100;

    private static readonly string[] PopularEmoji =
    [
        "😀", "😂", "🤣", "😊", "😍", "😘", "😎", "🤔", "😢", "😭",
        "😡", "🙄", "👍", "👎", "👏", "🙏", "👋", "🤝", "💪", "✌\uFE0F",
    ];

    // Commonly used emoji get a lift, so that "heart" lists the red heart before the rarer hearts. It is less than the
    // gap to an exact name, so an exact name still comes first.
    private const int CommonBonus = 250;

    private static readonly HashSet<string> Common = new(PopularEmoji)
    {
        "❤\uFE0F", "🔥", "💔", "✨", "🎉", "✅", "❌", "⭐", "💯", "😅", "🥳", "🚀",
    };

    /// <summary>Up to <paramref name="max"/> emoji matching every word of <paramref name="query"/>, best first.</summary>
    public static IReadOnlyList<EmojiEntry> Search(IReadOnlyList<EmojiEntry> all, string query, int max)
    {
        var words = query.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0)
            return [];

        var scored = new List<(EmojiEntry Entry, int Score, int Index)>();
        for (var i = 0; i < all.Count; i++)
        {
            var entry = all[i];
            var total = 0;
            foreach (var word in words)
            {
                var s = ScoreWord(entry, word);
                if (s == 0)
                {
                    total = 0;
                    break;
                }

                total += s;
            }

            if (total > 0)
                scored.Add((entry, Common.Contains(entry.Emoji) ? total + CommonBonus : total, i));
        }

        return scored
            .OrderByDescending(x => x.Score)
            .ThenBy(x => x.Entry.Name.Length)
            .ThenBy(x => x.Index)
            .Take(max)
            .Select(x => x.Entry)
            .ToList();
    }

    /// <summary>A short list of common smileys and hands, for the keyword alone.</summary>
    public static IReadOnlyList<EmojiEntry> Popular(IReadOnlyList<EmojiEntry> all)
    {
        var byEmoji = new Dictionary<string, EmojiEntry>(all.Count);
        foreach (var e in all)
            byEmoji.TryAdd(e.Emoji, e);
        return PopularEmoji.Where(byEmoji.ContainsKey).Select(e => byEmoji[e]).ToList();
    }

    private static int ScoreWord(EmojiEntry e, string word)
    {
        var name = e.Name;
        if (name.Equals(word, StringComparison.OrdinalIgnoreCase))
            return NameExact;
        if (name.StartsWith(word, StringComparison.OrdinalIgnoreCase))
            return NameStarts;

        var at = name.IndexOf(word, StringComparison.OrdinalIgnoreCase);
        var best = 0;
        while (at > 0)
        {
            if (!char.IsLetterOrDigit(name[at - 1]))
            {
                best = NameWordStarts;
                break;
            }

            at = name.IndexOf(word, at + 1, StringComparison.OrdinalIgnoreCase);
        }

        if (best == 0 && name.Contains(word, StringComparison.OrdinalIgnoreCase))
            best = NameContains;
        if (best > 0)
            return best;

        foreach (var k in e.Keywords)
        {
            if (k.Equals(word, StringComparison.OrdinalIgnoreCase))
                return KeywordExact;
            if (k.StartsWith(word, StringComparison.OrdinalIgnoreCase))
                best = Math.Max(best, KeywordStarts);
            else if (best == 0 && k.Contains(word, StringComparison.OrdinalIgnoreCase))
                best = KeywordContains;
        }

        return best;
    }
}
