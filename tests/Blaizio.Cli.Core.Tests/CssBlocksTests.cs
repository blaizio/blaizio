using Xunit;
using Blaizio.Cli.Core.Registry;
using Blaizio.Cli.Core.Styling;
using Blaizio.Cli.Core.Styling.Accessibility;

namespace Blaizio.Cli.Core.Tests;

/// <summary>
/// The tokens file belongs to the user, comments included: a comment next to, around or inside a
/// block must not hide the block or be edited in its place.
/// </summary>
public class CssBlocksTests
{
    [Theory]
    [InlineData("/* Brand colors */\n:root {\n  --primary: red;\n}\n")]
    [InlineData("@import \"tailwindcss\";\n\n/* Brand; colors { */\n:root {\n  --primary: red;\n}\n")]
    [InlineData(".a { color: blue; }\n/* old: } */\n/* new */\n:root /* light */ {\n  --primary: red;\n}\n")]
    public void A_comment_does_not_hide_the_block(string css)
    {
        Assert.Equal([("--primary", "red")], CssBlocks.Declarations(css, ":root"));
        Assert.Equal(css.Replace("red", "green"), CssBlocks.SetDeclaration(css, ":root", "--primary", "green"));
    }

    [Fact]
    public void A_brace_in_a_comment_does_not_end_the_block()
    {
        const string css = ":root {\n  /* } */\n  --primary: red;\n}\n";

        Assert.Equal(css.Replace("red", "green"), CssBlocks.SetDeclaration(css, ":root", "--primary", "green"));
    }

    [Fact]
    public void A_block_inside_a_comment_is_not_a_block()
    {
        const string css = "/*\n:root {\n  --primary: red;\n}\n*/\n:root {\n  --primary: blue;\n}\n";

        Assert.Equal([("--primary", "blue")], CssBlocks.Declarations(css, ":root"));
        Assert.Equal(css.Replace("blue", "green"), CssBlocks.SetDeclaration(css, ":root", "--primary", "green"));
    }

    [Fact]
    public void A_commented_out_declaration_is_left_alone()
    {
        const string css = ":root {\n  /*\n  --primary: red;\n  */\n  --primary: blue;\n}\n";

        Assert.Equal(css.Replace("blue", "green"), CssBlocks.SetDeclaration(css, ":root", "--primary", "green"));
    }

    [Fact]
    public void A_comment_around_the_declaration_stays()
    {
        const string css = ":root {\n  /* a */ --primary: blue; /* b,\n  and more */\n  --ring: gray;\n}\n";

        Assert.Equal(css.Replace("blue", "green"), CssBlocks.SetDeclaration(css, ":root", "--primary", "green"));
    }

    [Fact]
    public void The_last_of_two_blocks_wins_like_in_the_browser()
    {
        const string css = "/* mine */\n:root {\n  --primary: red;\n  --ring: gray;\n}\n\n:root {\n  --primary: blue;\n}\n";

        Assert.Equal("blue", CssBlocks.Declarations(css, ":root").Last(d => d.Name == "--primary").Value);
        Assert.Equal(css.Replace("blue", "green"), CssBlocks.SetDeclaration(css, ":root", "--primary", "green"));
        Assert.Equal(css.Replace("gray", "green"), CssBlocks.SetDeclaration(css, ":root", "--ring", "green"));
    }

    [Fact]
    public void A_nested_rule_is_replaced_in_the_block_that_has_it()
    {
        const string css = "/* mine */\n@layer base {\n  a { color: red; }\n}\n\n@layer base {\n  html { font-family: A; }\n}\n";

        Assert.Equal(css.Replace("font-family: A", "font-family: B"),
            CssBlocks.SetNestedRule(css, "@layer base", "html", "html { font-family: B; }"));
        Assert.DoesNotContain("html", CssBlocks.RemoveNestedRule(css, "@layer base", "html"));
    }

    [Fact]
    public void The_audit_measures_light_colors_under_a_comment()
    {
        const string css = """
            /* Brand colors */
            :root {
              --background: #ffffff;
              --foreground: #dddddd;
            }

            .dark {
              --background: #000000;
              --foreground: #ffffff;
            }
            """;

        var report = ContrastAudit.Run(css);

        Assert.Contains(report.Findings, f => f is { Mode: "light", Foreground: "foreground", Pass: false });
        Assert.False(report.AllPass);
    }

    [Theory]
    [InlineData(":root", true)]
    [InlineData(":root, :host", false)]
    public void The_audit_tells_unchecked_light_colors_from_passing_ones(string selector, bool measured)
    {
        var report = ContrastAudit.Run(
            $"{selector} {{ --background: #fff; --foreground: #111; }}\n.dark {{ --background: #000; --foreground: #fff; }}");

        Assert.Equal(measured, report.LightMeasured);
    }

    [Fact]
    public void A_registry_theme_lands_in_the_commented_block()
    {
        const string css = "/* Brand colors */\n:root {\n  --primary: red;\n}\n\n/* Night */\n.dark {\n  --primary: blue;\n}\n";
        var vars = new CssVarsSpec
        {
            Light = new Dictionary<string, string> { ["primary"] = "green" },
            Dark = new Dictionary<string, string> { ["primary"] = "teal" },
        };

        Assert.Equal(css.Replace("red", "green").Replace("blue", "teal"), TailwindSetup.ApplyCssVars(css, vars));
    }
}
