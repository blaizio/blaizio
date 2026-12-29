using Spectre.Console.Cli.Testing;
using Xunit;

namespace Blaizio.Cli.Tests;

/// <summary>The <c>contrast</c> command against tokens files the way people write them.</summary>
[Collection("console")]
public class ContrastCommandTests
{
    private const string Dark = ".dark {\n  --background: #000;\n  --foreground: #fff;\n}\n";

    [Fact]
    public async Task A_pale_color_under_a_comment_fails()
    {
        var (exit, modes) = await RunAsync("/* Brand colors */\n:root {\n  --background: #fff;\n  --foreground: #ddd;\n}\n" + Dark);

        Assert.Equal(1, exit);
        Assert.Equal(["light", "dark"], modes);
    }

    [Fact]
    public async Task A_file_with_readable_colors_passes()
    {
        var (exit, modes) = await RunAsync("/* Brand colors */\n:root {\n  --background: #fff;\n  --foreground: #111;\n}\n" + Dark);

        Assert.Equal(0, exit);
        Assert.Equal(["light", "dark"], modes);
    }

    private static async Task<(int ExitCode, string[] Modes)> RunAsync(string css)
    {
        using var dir = new TempDir();
        await File.WriteAllTextAsync(Path.Combine(dir.Path, "app.css"), css);
        var tester = new CommandAppTester();
        tester.Configure(CliApp.Configure);
        using var stdout = new StdoutCapture();

        var result = await tester.RunAsync(["contrast", "--css", "app.css", "--json", "-c", dir.Path]);

        using var doc = System.Text.Json.JsonDocument.Parse(stdout.Text);
        return (result.ExitCode, [.. doc.RootElement.GetProperty("findings").EnumerateArray()
            .Select(f => f.GetProperty("mode").GetString()!).Distinct()]);
    }
}
