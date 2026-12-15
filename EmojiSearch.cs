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
    private const int CommonKeyword = 850;

    private static readonly string[] PopularEmoji =
    [
        "😀", "😂", "🤣", "😊", "😍", "😘", "😎", "🤔", "😢", "😭",
        "😡", "🙄", "👍", "👎", "👏", "🙏", "👋", "🤝", "💪", "✌\uFE0F",
    ];

    // Commonly used emoji get a lift when every word of the query matches a word of the name or a keyword (not just
    // text inside a word), so that "heart" lists the red heart before the rarer hearts.
    private const int CommonBonus = 250;

    // A whole query of several words that is the name, or starts it: "smiling face" puts the emoji of that name first.
    private const int WholeExact = 2000;
    private const int WholeStarts = 300;

    // A word shorter than this must start a word: "ok" does not match inside "broken".
    private const int MinContainsLength = 3;

    private static readonly HashSet<string> Common = new(PopularEmoji)
    {
        "❤\uFE0F", "🔥", "💔", "✨", "🎉", "✅", "❌", "⭐", "💯", "😅", "🥳", "🚀", "😄", "😆",
    };

    /// <summary>Up to <paramref name="max"/> emoji matching every word of <paramref name="query"/>, best first.</summary>
    public static IReadOnlyList<EmojiEntry> Search(IReadOnlyList<EmojiEntry> all, string query, int max)
    {
        var words = query.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0)
            return [];

        var whole = string.Join(' ', words);
        var scored = new List<(EmojiEntry Entry, int Score, int Index)>();
        for (var i = 0; i < all.Count; i++)
        {
            var entry = all[i];
            var common = Common.Contains(entry.Emoji);
            var total = 0;
            var weakest = int.MaxValue;
            foreach (var word in words)
            {
                var s = ScoreWord(entry, word, common);
                if (s == 0)
                {
                    total = 0;
                    break;
                }

                total += s;
                weakest = Math.Min(weakest, s);
            }

            if (total == 0)
                continue;

            if (words.Length > 1)
            {
                if (entry.Name.Equals(whole, StringComparison.OrdinalIgnoreCase))
                    total += WholeExact;
                else if (entry.Name.StartsWith(whole, StringComparison.OrdinalIgnoreCase))
                    total += WholeStarts;
            }

            if (common && weakest >= NameWordStarts)
                total += CommonBonus;
            scored.Add((entry, total, i));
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

    private static int ScoreWord(EmojiEntry e, string word, bool common)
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

        if (best == 0 && word.Length >= MinContainsLength && name.Contains(word, StringComparison.OrdinalIgnoreCase))
            best = NameContains;
        if (best > 0)
            return best;

        foreach (var k in e.Keywords)
        {
            // For a common emoji its keyword is how people search ("lol", "pray"): it ranks like a name that starts with the word.
            if (k.Equals(word, StringComparison.OrdinalIgnoreCase))
                return common ? CommonKeyword : KeywordExact;
            if (k.StartsWith(word, StringComparison.OrdinalIgnoreCase))
                best = Math.Max(best, KeywordStarts);
            else if (best == 0 && word.Length >= MinContainsLength && k.Contains(word, StringComparison.OrdinalIgnoreCase))
                best = KeywordContains;
        }

        return best;
    }
}
