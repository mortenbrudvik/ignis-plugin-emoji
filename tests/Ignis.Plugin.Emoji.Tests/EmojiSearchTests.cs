using Shouldly;

namespace Ignis.Plugin.Emoji.Tests;

public class EmojiSearchTests
{
    private static readonly IReadOnlyList<EmojiEntry> All = EmojiData.LoadEmbedded();

    private static List<string> Names(string query) => EmojiSearch.Search(All, query, 50).Select(e => e.Name).ToList();

    [Fact]
    public void Fire_finds_the_fire_emoji_first()
    {
        var found = EmojiSearch.Search(All, "fire", 50);

        found[0].Emoji.ShouldBe("🔥");
    }

    [Fact]
    public void Thumbs_finds_thumbs_up()
    {
        EmojiSearch.Search(All, "thumbs", 50).ShouldContain(e => e.Emoji == "👍");
    }

    [Fact]
    public void Heart_finds_the_red_heart_high()
    {
        var found = EmojiSearch.Search(All, "heart", 50).Select(e => e.Emoji).ToList();

        found.IndexOf("❤\uFE0F").ShouldBeInRange(0, 5);
    }

    [Fact]
    public void A_keyword_only_match_is_found()
    {
        // "lit" is a keyword of the fire emoji, not part of its name.
        var found = EmojiSearch.Search(All, "litaf", 50);

        found.ShouldContain(e => e.Emoji == "🔥");
        found.ShouldAllBe(e => !e.Name.Contains("litaf"));
    }

    [Fact]
    public void The_match_ignores_case_and_surrounding_spaces()
    {
        EmojiSearch.Search(All, "  FiRe ", 50)[0].Emoji.ShouldBe("🔥");
    }

    [Fact]
    public void No_match_gives_no_results()
    {
        EmojiSearch.Search(All, "zzzqqqxxx", 50).ShouldBeEmpty();
    }

    [Fact]
    public void An_exact_name_comes_before_a_word_start_before_a_contains_match()
    {
        var list = EmojiData.Parse(
            "A\tstar struck\tg\t\nB\tstar\tg\t\nC\tfalling star\tg\t\nD\tshooting stars\tg\t\nE\trestart\tg\t\n");

        EmojiSearch.Search(list, "star", 50).Select(e => e.Emoji).ShouldBe(["B", "A", "C", "D", "E"]);
    }

    [Fact]
    public void A_name_match_comes_before_a_keyword_match()
    {
        var list = EmojiData.Parse("A\tsun\tg\tflame\nB\tflame\tg\t\n");

        EmojiSearch.Search(list, "flame", 50).Select(e => e.Emoji).ShouldBe(["B", "A"]);
    }

    [Fact]
    public void Every_word_of_a_query_must_match()
    {
        var found = EmojiSearch.Search(All, "red heart", 50);

        found.ShouldNotBeEmpty();
        found[0].Emoji.ShouldBe("❤\uFE0F");
        found.ShouldAllBe(e => e.Name.Contains("heart") || e.Keywords.Any(k => k.Contains("heart")));
    }

    [Fact]
    public void The_result_is_capped()
    {
        EmojiSearch.Search(All, "face", 50).Count.ShouldBe(50);
        EmojiSearch.Search(All, "face", 10).Count.ShouldBe(10);
    }

    [Fact]
    public void A_plain_word_finds_a_name_with_an_accent()
    {
        // A list whose only mention is the name, as the embedded one also has the plain keyword.
        var list = EmojiData.Parse("🪅\tpiñata\tActivities\t\n🔥\tfire\tTravel & Places\t\n");

        EmojiSearch.Search(list, "pinata", 50).ShouldHaveSingleItem().Emoji.ShouldBe("🪅");
        EmojiSearch.Search(list, "PIÑATA", 50).ShouldHaveSingleItem().Emoji.ShouldBe("🪅");
    }

    [Fact]
    public void A_plain_word_finds_a_keyword_with_an_accent_and_an_accent_finds_a_plain_one()
    {
        var list = EmojiData.Parse("☕\thot beverage\tFood & Drink\tcafé\n🍵\ttea\tFood & Drink\tcafe\n");

        EmojiSearch.Search(list, "cafe", 50).Select(e => e.Emoji).ShouldBe(["🍵", "☕"], ignoreOrder: true);
        EmojiSearch.Search(list, "café", 50).Select(e => e.Emoji).ShouldBe(["🍵", "☕"], ignoreOrder: true);
    }

    [Fact]
    public void A_plain_apostrophe_matches_a_typographic_one_and_the_reverse()
    {
        var list = EmojiData.Parse("💃\twoman dancing\tPeople & Body\tlet’s|salsa\n👒\twoman's hat\tObjects\that\n");

        EmojiSearch.Search(list, "let's", 50).ShouldHaveSingleItem().Emoji.ShouldBe("💃");
        EmojiSearch.Search(list, "let’s", 50).ShouldHaveSingleItem().Emoji.ShouldBe("💃");
        EmojiSearch.Search(list, "woman’s hat", 50)[0].Emoji.ShouldBe("👒");
        EmojiSearch.Search(list, "woman's hat", 50)[0].Emoji.ShouldBe("👒");
    }

    [Fact]
    public void The_embedded_list_finds_ma_am_with_either_apostrophe()
    {
        EmojiSearch.Search(All, "ma'am", 50).ShouldContain(e => e.Emoji == "🫡");
        EmojiSearch.Search(All, "ma’am", 50).ShouldContain(e => e.Emoji == "🫡");
    }

    [Fact]
    public void The_popular_list_is_built_once_per_list()
    {
        EmojiSearch.Popular(All).ShouldBeSameAs(EmojiSearch.Popular(All));
    }

    [Fact]
    public void The_popular_list_is_short_and_made_of_known_emoji()
    {
        var popular = EmojiSearch.Popular(All);

        popular.Count.ShouldBe(20);
        popular.Select(e => e.Emoji).ShouldContain("😀");
        popular.Select(e => e.Emoji).ShouldContain("👍");
        popular.Select(e => e.Emoji).Distinct().Count().ShouldBe(popular.Count);
    }

    [Fact]
    public void The_whole_name_of_a_longer_emoji_comes_first()
    {
        EmojiSearch.Search(All, "smiling face", 50)[0].Emoji.ShouldBe("☺\uFE0F");
    }

    [Fact]
    public void A_short_word_does_not_match_inside_another_word()
    {
        var found = EmojiSearch.Search(All, "ok", 50);

        found.ShouldNotBeEmpty();
        found.ShouldNotContain(e => e.Name == "broken heart");
    }

    [Fact]
    public void Lol_lists_a_laughing_face_before_the_lollipop()
    {
        var found = EmojiSearch.Search(All, "lol", 50);

        found[0].Name.ShouldNotBe("lollipop");
        found[0].Keywords.ShouldContain("lol");
    }

    [Fact]
    public void Pray_lists_the_folded_hands_first()
    {
        EmojiSearch.Search(All, "pray", 50)[0].Emoji.ShouldBe("🙏");
    }
}