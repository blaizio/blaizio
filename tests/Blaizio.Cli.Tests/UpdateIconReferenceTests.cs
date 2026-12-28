using Blaizio.Cli.Commands;
using Blaizio.Cli.Infrastructure;
using Spectre.Console;
using Xunit;
using Xunit.Sdk;

namespace Blaizio.Cli.Tests;

public sealed class UpdateIconReferenceTests
{
    [Fact]
    public void Counts_each_file_with_legacy_icons_once_and_skips_component_output()
    {
        using var dir = new TempDir();
        dir.Write("Pages/Home.razor", "<BzIcon Icon=\"@Icons.Outline.Home\" />\n<BzIcon Icon=\"@Icons.Filled.Home\" />\n");
        dir.Write("Pages/Other.cs", "var icon = Icons.Filled.Search;\n");
        dir.Write("Components/Ui/Generated.razor", "<BzIcon Icon=\"@Icons.Outline.Generated\" />\n");
        dir.Write("bin/Debug/net10.0/Generated.cs", "var icon = Icons.Outline.Generated;\n");
        dir.Write("obj/Debug/net10.0/Generated.cs", "var icon = Icons.Filled.Generated;\n");

        Assert.Equal(2, UpdateCommand.CountOutdatedIconReferenceFiles(dir.Path, "Components/Ui"));
    }

    [Fact]
    public void Current_tabler_names_are_not_reported()
    {
        using var dir = new TempDir();
        dir.Write("Pages/Home.razor", "<BzIcon Icon=\"@Tabler.Outline.Home\" />\n");
        dir.Write("Pages/Other.cs", "var icon = Tabler.Filled.Search;\n");

        Assert.Equal(0, UpdateCommand.CountOutdatedIconReferenceFiles(dir.Path, "Components/Ui"));
    }

    [Fact]
    public void Skips_node_modules_when_scanning_for_legacy_icons()
    {
        using var dir = new TempDir();
        dir.Write("Pages/Home.razor", "var icon = Icons.Outline.Home;\n");
        dir.Write("node_modules/package/Generated.razor", "var icon = Icons.Outline.Generated;\n");

        Assert.Equal(1, UpdateCommand.CountOutdatedIconReferenceFiles(dir.Path, "Components/Ui"));
    }

    [Fact]
    public void Skips_directory_links_that_loop_back_to_the_project()
    {
        using var dir = new TempDir();
        dir.Write("Pages/Home.razor", "var icon = Icons.Outline.Home;\n");
        var loopFolder = dir.Combine("loop");
        Directory.CreateDirectory(loopFolder);
        var link = Path.Combine(loopFolder, "back");

        try
        {
            Directory.CreateSymbolicLink(link, dir.Path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or PlatformNotSupportedException)
        {
            SkipException.ForSkip($"Directory links are unavailable in this test environment: {ex.Message}");
        }

        Assert.Equal(1, UpdateCommand.CountOutdatedIconReferenceFiles(dir.Path, "Components/Ui"));
    }

    [Fact]
    public void Warning_names_the_count_migration_and_current_package_version()
    {
        var text = Markup.Remove(UpdateCommand.OutdatedIconReferenceWarning(12)!);

        Assert.Equal(
            $"Icons: 12 file(s) still use Icons.Outline.* / Icons.Filled.*, which moved to "
            + $"Tabler.Outline.* / Tabler.Filled.* in Blaizio.Icons.Tabler {PackageVersions.Blaizio}. "
            + "Rename those references, then build.",
            text);
    }

    [Fact]
    public void No_matching_files_produce_no_warning()
    {
        Assert.Null(UpdateCommand.OutdatedIconReferenceWarning(0));
    }
}
