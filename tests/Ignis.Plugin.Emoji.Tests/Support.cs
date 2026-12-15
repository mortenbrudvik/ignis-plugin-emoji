using System.Reflection;
using Ignis.Plugins.Sdk;

namespace Ignis.Plugin.Emoji.Tests;

/// <summary>The SDK keeps a built-in action's kind and text internal; the tests read them to check what Ignis would do.</summary>
internal static class ActionInfo
{
    public static string? Kind(PluginAction a) => Read(a, "Kind");

    public static string? Text(PluginAction a) => Read(a, "Text");

    private static string? Read(PluginAction a, string name) =>
        (string?)typeof(PluginAction).GetProperty(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(a);
}

internal sealed class FakeHost : IHostCalls
{
    public List<string> Pasted { get; } = [];

    public Exception? PasteFails { get; set; }

    public Task PasteAsync(string text, CancellationToken ct)
    {
        if (PasteFails is { } e)
            throw e;
        Pasted.Add(text);
        return Task.CompletedTask;
    }
}
