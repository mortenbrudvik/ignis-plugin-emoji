using Ignis.Plugins.Protocol;
using Ignis.Plugins.Sdk;
using Shouldly;

namespace Ignis.Plugin.Emoji.Tests;

public class EmojiPluginTests
{
    private readonly FakeHost _host = new();
    private readonly FakeLogger _log = new();

    private EmojiPlugin Plugin() => new(EmojiData.LoadEmbedded, _host, _log);

    private static async Task<List<PluginResult>> Query(EmojiPlugin plugin, string text)
    {
        var rows = new List<PluginResult>();
        await foreach (var row in plugin.QueryAsync(new PluginQuery(text, "emoji", "typing"), CancellationToken.None))
            rows.Add(row);
        return rows;
    }

    [Fact]
    public async Task A_result_shows_the_emoji_and_name_with_the_group_and_keywords()
    {
        var rows = await Query(Plugin(), "fire");

        rows[0].Title.ShouldBe("🔥  fire");
        var subtitle = rows[0].Subtitle.ShouldNotBeNull();
        subtitle.ShouldStartWith("Travel & Places");
        subtitle.ShouldContain("flame");
    }

    [Fact]
    public async Task The_subtitle_shows_only_a_few_keywords()
    {
        var rows = await Query(Plugin(), "grinning face");

        rows[0].Subtitle!.Split(',').Length.ShouldBeLessThanOrEqualTo(5);
    }

    [Fact]
    public async Task An_empty_query_lists_the_popular_emoji()
    {
        var rows = await Query(Plugin(), "");

        rows.Count.ShouldBe(20);
        rows.ShouldContain(r => r.Title.StartsWith("😀"));
    }

    [Fact]
    public async Task No_match_shows_one_row_without_actions()
    {
        var row = (await Query(Plugin(), "zzzqqqxxx")).ShouldHaveSingleItem();

        row.Title.ShouldBe("No emoji found");
        row.Actions.ShouldBeEmpty();
    }

    [Fact]
    public async Task Enter_copies_the_exact_emoji_and_alt_v_pastes()
    {
        var rows = await Query(Plugin(), "woman technologist");

        var row = rows[0];
        row.Actions.Count.ShouldBe(2);
        // None is marked, so Enter runs the first (the copy); Alt+V must not take Enter over.
        row.Actions.ShouldAllBe(a => !a.IsDefault);
        ActionInfo.Kind(row.Actions[0]).ShouldBe("copy");
        ActionInfo.Text(row.Actions[0]).ShouldBe("👩\u200D💻");
        row.Actions[1].Shortcut.ShouldBe("Alt+V");
        row.Actions[1].HideAtOnce.ShouldBeTrue();
        ActionInfo.Kind(row.Actions[1]).ShouldBeNull();
    }

    [Fact]
    public async Task The_variation_selector_is_kept_in_the_copy()
    {
        var rows = await Query(Plugin(), "red heart");

        ActionInfo.Text(rows[0].Actions[0]).ShouldBe("❤\uFE0F");
    }

    [Fact]
    public async Task Paste_sends_the_emoji_to_the_host_and_hides()
    {
        var plugin = Plugin();
        var row = (await Query(plugin, "woman technologist"))[0];

        var outcome = await plugin.InvokeAsync(new PluginActionRequest(row.Id, "paste"), CancellationToken.None);

        _host.Pasted.ShouldBe(["👩\u200D💻"]);
        outcome.ShouldBe(ActionOutcome.Hide);
    }

    [Fact]
    public async Task Paste_of_an_unknown_result_does_nothing()
    {
        var outcome = await Plugin().InvokeAsync(new PluginActionRequest("not an emoji", "paste"), CancellationToken.None);

        _host.Pasted.ShouldBeEmpty();
        outcome.ShouldBe(ActionOutcome.Hide);
    }

    [Fact]
    public async Task A_refused_paste_fails_the_action_and_is_logged()
    {
        _host.PasteFails = new InvalidOperationException("refused");
        var plugin = Plugin();
        var row = (await Query(plugin, "fire"))[0];

        // The action fails, so Ignis shows its own "could not be done" notice.
        await Should.ThrowAsync<InvalidOperationException>(
            () => plugin.InvokeAsync(new PluginActionRequest(row.Id, "paste"), CancellationToken.None));

        _log.Warnings.ShouldHaveSingleItem().ShouldBe("The emoji could not be pasted: InvalidOperationException");
    }

    [Fact]
    public async Task A_cancelled_paste_is_not_logged_as_a_failure()
    {
        _host.PasteFails = new OperationCanceledException();
        var plugin = Plugin();
        var row = (await Query(plugin, "fire"))[0];

        await Should.ThrowAsync<OperationCanceledException>(
            () => plugin.InvokeAsync(new PluginActionRequest(row.Id, "paste"), CancellationToken.None));

        _log.Warnings.ShouldBeEmpty();
    }

    [Fact]
    public async Task Starting_the_plugin_loads_the_list_and_the_first_query_finds_an_emoji()
    {
        var loads = 0;
        var plugin = new EmojiPlugin(() =>
        {
            Interlocked.Increment(ref loads);
            return EmojiData.Parse("🔥\tfire\tTravel & Places\tflame\n");
        }, null);

        await plugin.StartAsync(PluginContexts.Make(_log), CancellationToken.None);

        // The load is begun by the start itself, before any query asks for it.
        SpinWait.SpinUntil(() => Volatile.Read(ref loads) == 1, TimeSpan.FromSeconds(5)).ShouldBeTrue();
        (await Query(plugin, "fire")).ShouldHaveSingleItem().Title.ShouldBe("🔥  fire");
        loads.ShouldBe(1);
    }

    [Fact]
    public async Task The_data_is_loaded_once_even_when_queries_arrive_while_it_loads()
    {
        var loads = 0;
        var gate = new ManualResetEventSlim();
        var plugin = new EmojiPlugin(() =>
        {
            Interlocked.Increment(ref loads);
            gate.Wait();
            return EmojiData.Parse("🔥\tfire\tTravel & Places\tflame\n");
        }, _host);
        _ = plugin.BeginLoad();

        var first = Query(plugin, "fire");
        var second = Query(plugin, "flame");
        first.IsCompleted.ShouldBeFalse();
        gate.Set();

        (await first).Count.ShouldBe(1);
        (await second).Count.ShouldBe(1);
        loads.ShouldBe(1);
    }

    [Fact]
    public async Task A_result_stays_small()
    {
        var rows = await Query(Plugin(), "face");

        rows.Count.ShouldBe(50);
        // Every non-ASCII character goes out as a 6-byte escape.
        var size = rows.Sum(r => EncodedSize(r.Title) + EncodedSize(r.Subtitle) + EncodedSize(r.Id) + 600);
        size.ShouldBeLessThan(40_000); // about 35,000 today; the host allows 4 MB a message
    }

    [Fact]
    public async Task A_failed_load_is_tried_again_by_the_next_query()
    {
        var loads = 0;
        var plugin = new EmojiPlugin(() =>
        {
            if (Interlocked.Increment(ref loads) == 1)
                throw new InvalidOperationException("the list is missing");
            return EmojiData.Parse("🔥\tfire\tTravel & Places\tflame\n");
        }, _host);

        await Should.ThrowAsync<InvalidOperationException>(() => Query(plugin, "fire"));

        (await Query(plugin, "fire")).ShouldHaveSingleItem().Title.ShouldBe("🔥  fire");
        loads.ShouldBe(2);
    }
    private static int EncodedSize(string? s) => s is null ? 0 : s.Sum(c => c < 128 ? 1 : 6);
}
