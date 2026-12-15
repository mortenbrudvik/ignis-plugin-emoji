using Shouldly;

namespace Ignis.Plugin.Emoji.Tests;

public class EmojiDataTests
{
    [Fact]
    public void A_line_is_emoji_name_group_and_keywords()
    {
        var list = EmojiData.Parse("🔥\tfire\tTravel & Places\taf|burn|flame\n👍\tthumbs up\tPeople & Body\t+1|hand\n");

        list.Count.ShouldBe(2);
        list[0].Emoji.ShouldBe("🔥");
        list[0].Name.ShouldBe("fire");
        list[0].Group.ShouldBe("Travel & Places");
        list[0].Keywords.ShouldBe(["af", "burn", "flame"]);
    }

    [Fact]
    public void A_line_without_keywords_and_blank_lines_are_handled()
    {
        var list = EmojiData.Parse("\n🔥\tfire\tTravel & Places\t\r\n\n");

        var e = list.ShouldHaveSingleItem();
        e.Keywords.ShouldBeEmpty();
    }

    [Fact]
    public void The_embedded_data_has_a_sane_count_and_no_duplicates()
    {
        var list = EmojiData.LoadEmbedded();

        list.Count.ShouldBeInRange(1800, 2000);
        list.Select(e => e.Emoji).Distinct().Count().ShouldBe(list.Count);
    }

    [Fact]
    public void Every_embedded_emoji_has_a_name_and_a_group()
    {
        foreach (var e in EmojiData.LoadEmbedded())
        {
            e.Emoji.ShouldNotBeNullOrWhiteSpace();
            e.Name.ShouldNotBeNullOrWhiteSpace(e.Emoji);
            e.Group.ShouldNotBeNullOrWhiteSpace(e.Emoji);
        }
    }

    [Fact]
    public void The_embedded_data_has_no_skin_tone_or_hair_variants()
    {
        foreach (var e in EmojiData.LoadEmbedded())
            foreach (var rune in e.Emoji.EnumerateRunes())
            {
                rune.Value.ShouldNotBeInRange(0x1F3FB, 0x1F3FF, e.Name);
                rune.Value.ShouldNotBeInRange(0x1F9B0, 0x1F9B3, e.Name);
            }
    }

    [Fact]
    public void Sequences_keep_their_variation_selectors_and_joiners()
    {
        var list = EmojiData.LoadEmbedded();

        list.ShouldContain(e => e.Emoji == "👩\u200D💻");
        list.ShouldContain(e => e.Emoji == "❤\uFE0F");
    }

    [Fact]
    public void The_unicode_notice_is_inside_the_exe()
    {
        using var stream = typeof(EmojiData).Assembly.GetManifestResourceStream("THIRD-PARTY-NOTICES.md");

        stream.ShouldNotBeNull();
        var text = new StreamReader(stream).ReadToEnd();
        text.ShouldContain("UNICODE LICENSE V3");
        text.ShouldContain("Unicode, Inc.");
    }
}