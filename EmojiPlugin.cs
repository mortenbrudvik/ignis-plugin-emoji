using System.Runtime.CompilerServices;
using Ignis.Plugins.Protocol;
using Ignis.Plugins.Sdk;

namespace Ignis.Plugin.Emoji;

/// <summary>
/// <c>emoji fire</c> lists the emoji that match, <c>emoji</c> alone a few common ones. Enter copies the emoji (a
/// built-in action, done by Ignis); Alt+V pastes it into the window that was in front. The list is loaded when the
/// plugin starts, in the background, and a query that comes earlier waits for that same load.
/// </summary>
public sealed class EmojiPlugin : IQueryHandler, IActionHandler, IPluginStartup
{
    internal const int MaxRows = 50;
    private const int MaxKeywordsShown = 4;

    private readonly Func<IReadOnlyList<EmojiEntry>> _load;
    private readonly object _gate = new();
    private IHostCalls? _host;
    private IPluginLogger? _logger;
    private Task<IReadOnlyList<EmojiEntry>>? _loading;
    private Dictionary<string, EmojiEntry>? _byEmoji;

    /// <summary>For the program: the host calls come with the context in <see cref="StartAsync"/>.</summary>
    public EmojiPlugin() : this(EmojiData.LoadEmbedded, null)
    {
    }

    internal EmojiPlugin(Func<IReadOnlyList<EmojiEntry>> load, IHostCalls? host, IPluginLogger? logger = null)
    {
        _load = load;
        _host = host;
        _logger = logger;
    }

    public Task StartAsync(PluginContext context, CancellationToken ct)
    {
        _logger = context.Logger;
        _host = new SdkHostCalls(context.Host);
        BeginLoad();
        return Task.CompletedTask;
    }

    /// <summary>Starts loading the list on a thread of the pool, once; later calls give the same load.</summary>
    internal Task<IReadOnlyList<EmojiEntry>> BeginLoad()
    {
        lock (_gate)
            return _loading ??= Task.Run(() =>
            {
                try
                {
                    var list = _load();
                    _byEmoji = ToLookup(list);
                    return list;
                }
                catch (Exception e)
                {
                    // Not kept: the next query or action loads again, instead of every one failing the same way.
                    _logger?.Warn("The emoji list could not be loaded: " + e.GetType().Name);
                    lock (_gate)
                        _loading = null;
                    throw;
                }
            });
    }

    private static Dictionary<string, EmojiEntry> ToLookup(IReadOnlyList<EmojiEntry> list)
    {
        var d = new Dictionary<string, EmojiEntry>(list.Count);
        foreach (var e in list)
            d.TryAdd(e.Emoji, e);
        return d;
    }

    public async IAsyncEnumerable<PluginResult> QueryAsync(
        PluginQuery query, [EnumeratorCancellation] CancellationToken ct)
    {
        var all = await BeginLoad().WaitAsync(ct).ConfigureAwait(false);
        var found = string.IsNullOrWhiteSpace(query.Text)
            ? EmojiSearch.Popular(all)
            : EmojiSearch.Search(all, query.Text, MaxRows);

        if (found.Count == 0)
        {
            yield return new PluginResult("none", "No emoji found") { Subtitle = "Try another word, such as 'fire' or 'heart'" };
            yield break;
        }

        foreach (var e in found)
        {
            yield return new PluginResult(e.Emoji, e.Emoji + "  " + e.Name)
            {
                Subtitle = Subtitle(e),
                Actions =
                [
                    PluginAction.Copy(e.Emoji),
                    // Ignis hides first: the paste goes to the window that was in front.
                    PluginAction.Custom("paste", "Paste") with { Shortcut = "Alt+V", HideAtOnce = true },
                ],
            };
        }
    }

    private static string Subtitle(EmojiEntry e) =>
        e.Keywords.Length == 0 ? e.Group : e.Group + " · " + string.Join(", ", e.Keywords.Take(MaxKeywordsShown));

    public async Task<ActionOutcome> InvokeAsync(PluginActionRequest request, CancellationToken ct)
    {
        if (request.ActionId != "paste" || request.ResultId is not { } id)
            return ActionOutcome.Hide;

        await BeginLoad().WaitAsync(ct).ConfigureAwait(false);
        if (_byEmoji is null || !_byEmoji.ContainsKey(id))
            return ActionOutcome.Hide;

        try
        {
            await _host!.PasteAsync(id, ct).ConfigureAwait(false);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            // Nothing to paste into, or Ignis refused. The action fails, so Ignis shows its own "could not be done"
            // notice (as it does for a copy it cannot do); the details are in the log. Nothing here shows text of its own.
            _logger?.Warn("The emoji could not be pasted: " + e.GetType().Name + (e is PluginHostException h ? " (code " + h.Code + ")" : ""));
            throw;
        }

        return ActionOutcome.Hide;
    }
}
