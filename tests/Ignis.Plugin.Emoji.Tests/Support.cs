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

internal sealed class FakeLogger : IPluginLogger
{
    public List<string> Warnings { get; } = [];

    public void Debug(string message) { }

    public void Info(string message) { }

    public void Warn(string message, Exception? exception = null) => Warnings.Add(message);

    public void Error(string message, Exception? exception = null) { }
}

/// <summary>The SDK makes a <see cref="PluginContext"/> itself and keeps its constructor internal; a test makes one the same way.</summary>
internal static class PluginContexts
{
    public static PluginContext Make(IPluginLogger logger)
    {
        var type = typeof(PluginContext);
        var ctor = type.GetConstructors(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).Single();
        var args = ctor.GetParameters().Select(p =>
            p.ParameterType == typeof(IPluginLogger) ? logger :
            p.ParameterType == typeof(string) ? "" :
            p.ParameterType.IsValueType ? Activator.CreateInstance(p.ParameterType) : null).ToArray();
        return (PluginContext)ctor.Invoke(args);
    }
}
