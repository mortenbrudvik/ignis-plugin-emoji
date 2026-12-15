using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;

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
        var words = Fold(query).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0)
            return [];

        var whole = string.Join(' ', words);
        var folded = FoldedCache.GetValue(all, BuildFolded);
        var scored = new List<(EmojiEntry Entry, int Score, int Index)>();
        for (var i = 0; i < all.Count; i++)
        {
            var entry = all[i];
            var (name, keywords) = folded[i];
            var common = Common.Contains(entry.Emoji);
            var total = 0;
            var weakest = int.MaxValue;
            foreach (var word in words)
            {
                var s = ScoreWord(entry, name, keywords, word, common);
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
                if (name.Equals(whole, StringComparison.Ordinal))
                    total += WholeExact;
                else if (name.StartsWith(whole, StringComparison.Ordinal))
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

    // The names and keywords as <see cref="Fold"/> makes them, made once per emoji list and not on every query.
    private static readonly ConditionalWeakTable<IReadOnlyList<EmojiEntry>, (string Name, string[] Keywords)[]> FoldedCache = new();

    private static (string Name, string[] Keywords)[] BuildFolded(IReadOnlyList<EmojiEntry> all)
    {
        var result = new (string, string[])[all.Count];
        for (var i = 0; i < result.Length; i++)
            result[i] = (Fold(all[i].Name), all[i].Keywords.Select(Fold).ToArray());
        return result;
    }

    /// <summary>A short list of common smileys and hands, for the keyword alone.</summary>
    public static IReadOnlyList<EmojiEntry> Popular(IReadOnlyList<EmojiEntry> all) =>
        PopularCache.GetValue(all, BuildPopular);

    // The list is made once per emoji list (the plugin has one), not on every empty query.
    private static readonly ConditionalWeakTable<IReadOnlyList<EmojiEntry>, IReadOnlyList<EmojiEntry>> PopularCache = new();

    private static IReadOnlyList<EmojiEntry> BuildPopular(IReadOnlyList<EmojiEntry> all)
    {
        var byEmoji = new Dictionary<string, EmojiEntry>(all.Count);
        foreach (var e in all)
            byEmoji.TryAdd(e.Emoji, e);
        return PopularEmoji.Where(byEmoji.ContainsKey).Select(e => byEmoji[e]).ToList();
    }

    /// <summary>
    /// What both the query and the names are compared as: lower case, without accents ("café" is "cafe") and with one
    /// apostrophe ("let’s" is "let's").
    /// </summary>
    internal static string Fold(string text)
    {
        var plain = true;
        foreach (var c in text)
            if (c >= 128 || char.IsUpper(c))
            {
                plain = false;
                break;
            }

        if (plain)
            return text;

        var sb = new StringBuilder(text.Length);
        foreach (var c in text.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark)
                continue;
            sb.Append(c is '\u2019' or '\u2018' or '\u02BC' or '\u2032' ? '\'' : char.ToLowerInvariant(c));
        }

        return sb.ToString();
    }

    private static int ScoreWord(EmojiEntry e, string name, string[] keywords, string word, bool common)
    {
        if (name.Equals(word, StringComparison.Ordinal))
            return NameExact;
        if (name.StartsWith(word, StringComparison.Ordinal))
            return NameStarts;

        var at = name.IndexOf(word, StringComparison.Ordinal);
        var best = 0;
        while (at > 0)
        {
            if (!char.IsLetterOrDigit(name[at - 1]))
            {
                best = NameWordStarts;
                break;
            }

            at = name.IndexOf(word, at + 1, StringComparison.Ordinal);
        }

        if (best == 0 && word.Length >= MinContainsLength && name.Contains(word, StringComparison.Ordinal))
            best = NameContains;
        if (best > 0)
            return best;

        foreach (var k in keywords)
        {
            // For a common emoji its keyword is how people search ("lol", "pray"): it ranks like a name that starts with the word.
            if (k.Equals(word, StringComparison.Ordinal))
                return common ? CommonKeyword : KeywordExact;
            if (k.StartsWith(word, StringComparison.Ordinal))
                best = Math.Max(best, KeywordStarts);
            else if (best == 0 && word.Length >= MinContainsLength && k.Contains(word, StringComparison.Ordinal))
                best = KeywordContains;
        }

        return best;
    }
}
