using System.Text.Json;
using Shouldly;

namespace Ignis.Plugin.Emoji.Tests;

public class ManifestTests
{
    [Fact]
    public void The_plugin_json_describes_the_emoji_plugin()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(FindPluginJson()));
        var root = doc.RootElement;

        root.GetProperty("id").GetString().ShouldBe("ignis.emoji");
        root.GetProperty("name").GetString().ShouldBe("Emoji");
        root.GetProperty("keyword").GetString().ShouldBe("emoji");
        root.GetProperty("version").GetString().ShouldBe("1.0.0");
        root.GetProperty("protocolVersion").GetInt32().ShouldBe(1);
        root.GetProperty("startup").GetString().ShouldBe("eager");
        root.GetProperty("author").GetString().ShouldBe("Morten Brudvik");
        root.GetProperty("permissions").EnumerateArray().Select(p => p.GetString()).ShouldBe(["clipboard", "paste"]);
    }

    private static string FindPluginJson()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, "plugin.json");
            if (File.Exists(candidate))
                return candidate;
        }

        throw new FileNotFoundException("plugin.json");
    }
}
