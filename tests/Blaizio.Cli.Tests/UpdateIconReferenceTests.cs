using System.Diagnostics;
using Blaizio.Cli.Commands;
using Blaizio.Cli.Infrastructure;
using Spectre.Console;
using Xunit;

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

    [Theory]
    [InlineData("node_modules")]
    [InlineData("Client/Node_Modules")]
    [InlineData("Client/artifacts")]
    [InlineData(".cache")]
    public void Skips_directories_pruned_by_project_discovery(string folder)
    {
        using var dir = new TempDir();
        dir.Write("Pages/Home.razor", "var icon = Icons.Outline.Home;\n");
        dir.Write($"{folder}/package/Generated.razor", "var icon = Icons.Outline.Generated;\n");

        Assert.Equal(1, UpdateCommand.CountOutdatedIconReferenceFiles(dir.Path, "Components/Ui"));
    }

    [Fact]
    public void Skips_directory_links_that_loop_back_to_the_project()
    {
        using var dir = new TempDir();
        dir.Write("Pages/Home.razor", "var icon = Icons.Outline.Home;\n");
        if (OperatingSystem.IsWindows())
        {
            // Junctions exercise the same reparse-point filter without requiring symlink privileges.
            using var junction = Process.Start(new ProcessStartInfo("cmd.exe", "/d /c mklink /J loop . >nul")
            {
                CreateNoWindow = true,
                WorkingDirectory = dir.Path,
            })!;
            junction.WaitForExit();
            Assert.Equal(0, junction.ExitCode);
        }
        else
        {
            Directory.CreateSymbolicLink(dir.Combine("loop"), dir.Path);
        }

        Assert.Equal(1, UpdateCommand.CountOutdatedIconReferenceFiles(dir.Path, "Components/Ui"));
    }

    [Fact]
    public void A_directory_that_disappeared_does_not_fail_the_scan()
    {
        using var dir = new TempDir();

        Assert.Equal(0, UpdateCommand.CountOutdatedIconReferenceFiles(dir.Combine("gone"), "Components/Ui"));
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
