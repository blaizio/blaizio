using Microsoft.Playwright;
using Xunit;

namespace Blaizio.Docs.E2E;

/// <summary>Tooltips that are there only for text cut off by an ellipsis: on one trigger, and on the labels of a tree.</summary>
[Collection("docs-e2e")]
public sealed class TruncatedTooltipTests(DocsServerFixture fx)
{
    private const string Tip = "[role=tooltip][data-state=open]";

    // The demo cards that show one of these tooltips, by a name only they contain.
    private static ILocator Name(IPage page, string name) =>
        page.Locator("main span.truncate", new() { HasTextString = name }).Last;

    private static async Task HoverAsync(IPage page, ILocator element)
    {
        await element.ScrollIntoViewIfNeededAsync();
        var box = (await element.BoundingBoxAsync())!;
        await page.Mouse.MoveAsync(box.X + 10, box.Y + box.Height / 2);
    }

    [E2EFact]
    public async Task Only_text_that_ends_in_an_ellipsis_counts_as_cut_off()
    {
        await using var context = await fx.NewContextAsync();
        var page = await context.NewPageAsync();
        await page.GotoAsync($"{DocsServerFixture.BaseUrl}/_content/blaizio.base/dist/tooltip.js");
        var answers = await page.EvaluateAsync<string>(
            """
            async () => {
                const { isTruncated } = await import(location.href);
                const long = 'text that is a good deal longer than the box it is in';
                const line = 'white-space:nowrap;overflow:hidden;text-overflow:ellipsis;';
                const clamp = 'display:-webkit-box;-webkit-box-orient:vertical;overflow:hidden;-webkit-line-clamp:';
                const hidden = '<span style="position:absolute;width:1px;height:1px;overflow:hidden;white-space:nowrap">for screen readers</span>';
                const cases = {
                    long: `<p style="${line}">${long}</p>`,
                    fits: `<p style="${line}">short</p>`,
                    inside: `<button style="width:100px;display:flex"><i>x</i><span style="${line}">${long}</span></button>`,
                    rtl: `<p dir="rtl" style="${line}">${long}</p>`,
                    lines: `<p style="${clamp}2">${long}</p>`,
                    linesFit: `<p style="${clamp}9">${long}</p>`,
                    linesTight: `<p style="${clamp}2;line-height:.8">short gjpq</p>`,
                    wraps: `<p>${long}</p>`,
                    clipped: `<p style="white-space:nowrap;overflow:hidden">${long}</p>`,
                    scrolls: `<p style="white-space:nowrap;overflow:auto">${long}</p>`,
                    hiddenText: `<p style="position:relative">ok ${hidden}</p>`,
                };
                document.body.innerHTML = Object.entries(cases)
                    .map(([id, html]) => `<div data-bz-tooltip-anchor="${id}" style="width:100px;font:14px/20px sans-serif">${html}</div>`).join('');
                return [...Object.keys(cases), 'missing'].filter(isTruncated).join(' ');
            }
            """);
        Assert.Equal("long inside rtl lines", answers);
    }

    [E2EFact]
    public async Task A_tooltip_only_for_cut_off_text_stays_closed_on_text_that_fits()
    {
        await using var context = await fx.NewContextAsync();
        var page = await DocsServerFixture.OpenAsync(context, "docs/components/tooltip");

        await HoverAsync(page, Name(page, "notes.txt"));
        await page.WaitForTimeoutAsync(900);
        Assert.Equal(0, await page.Locator("[role=tooltip]").CountAsync());

        await HoverAsync(page, Name(page, "quarterly-revenue"));
        await Assertions.Expect(page.Locator(Tip)).ToContainTextAsync("quarterly-revenue-by-region-and-channel.xlsx");

        // By keyboard: at once on the cut-off name, not at all on the one that fits.
        await page.Mouse.MoveAsync(5, 5);
        await Assertions.Expect(page.Locator("[role=tooltip]")).ToHaveCountAsync(0);
        await page.EvaluateAsync("() => [...document.querySelectorAll('main button')].find(b => b.textContent.trim() === 'notes.txt').focus()");
        await page.Keyboard.PressAsync("Tab");
        await Assertions.Expect(page.Locator(Tip)).ToContainTextAsync("quarterly-revenue");
        await page.Keyboard.PressAsync("Tab");
        await Assertions.Expect(page.Locator("[role=tooltip]")).ToHaveCountAsync(0);
    }

    [E2EFact]
    public async Task A_tree_shows_the_cut_off_label_under_the_pointer_or_the_focus_in_full()
    {
        await using var context = await fx.NewContextAsync();
        var page = await DocsServerFixture.OpenAsync(context, "docs/components/tree");
        var tree = page.Locator("main [role=tree]:has([data-value=q3-a-1]):not(:has([data-bz-marquee]))");
        ILocator Row(string value) => tree.Locator($"[data-tree-row][data-value={value}]");
        var tip = page.Locator(Tip);
        var any = page.Locator("[role=tooltip]");

        // A label that fits: nothing.
        await HoverAsync(page, Row("q3-a-3"));
        await page.WaitForTimeoutAsync(900);
        Assert.Equal(0, await any.CountAsync());

        // One that does not, from anywhere on its row. The tooltip sits on the label.
        await HoverAsync(page, Row("q3-a-1"));
        await Assertions.Expect(tip).ToHaveTextAsync("weekly-active-users-cohort-retention-breakdown.xlsx");
        await ExpectAtAsync(Row("q3-a-1"));

        // The next row takes over, at its own place.
        await HoverAsync(page, Row("q3-a-2"));
        await Assertions.Expect(tip).ToHaveTextAsync("acquisition-channel-attribution-final-revision-3.pdf");
        await ExpectAtAsync(Row("q3-a-2"));
        Assert.Equal(1, await page.Locator("[data-bz-tooltip-anchor]:is([data-part=text])").CountAsync());

        // A press closes it, and it stays closed while the pointer is on that row.
        await page.Mouse.DownAsync();
        await page.Mouse.UpAsync();
        await Assertions.Expect(any).ToHaveCountAsync(0);
        await page.WaitForTimeoutAsync(700);
        Assert.Equal(0, await any.CountAsync());

        // By keyboard: at once, from row to row. A branch answers with its own label.
        await page.Mouse.MoveAsync(5, 5);
        await page.Keyboard.PressAsync("ArrowUp");
        await Assertions.Expect(tip).ToHaveTextAsync("weekly-active-users-cohort-retention-breakdown.xlsx");
        await page.Keyboard.PressAsync("ArrowUp");
        await Assertions.Expect(tip).ToHaveTextAsync("Analytics and growth deep dives");
        await ExpectAtAsync(Row("q3-analytics"));
        await page.Keyboard.PressAsync("ArrowUp");
        await Assertions.Expect(any).ToHaveCountAsync(0);

        // Its row goes away under the resting pointer.
        await HoverAsync(page, Row("q3-a-1"));
        await Assertions.Expect(tip).ToHaveCountAsync(1);
        await page.Keyboard.PressAsync("ArrowLeft");
        await Assertions.Expect(any).ToHaveCountAsync(0);

        async Task ExpectAtAsync(ILocator row)
        {
            // Placed and faded in: the entry animation moves it by a few pixels.
            await page.WaitForFunctionAsync(
                "() => { const el = document.querySelector('[role=tooltip][data-state=open]'); return el && el.style.visibility !== 'hidden' && el.getAnimations().every(a => a.playState !== 'running'); }");
            var label = (await row.Locator("[data-part=text]").BoundingBoxAsync())!;
            var box = (await tip.BoundingBoxAsync())!;
            Assert.InRange(box.X, label.X - 2, label.X + 2);
            Assert.InRange(label.Y - (box.Y + box.Height), 0, 10);
        }
    }

    [E2EFact]
    public async Task A_marquee_label_gets_its_tooltip_from_the_keyboard_only()
    {
        await using var context = await fx.NewContextAsync();
        var page = await context.NewPageAsync();
        await page.GotoAsync($"{DocsServerFixture.BaseUrl}/_content/blaizio.base/dist/tooltip.js");
        await page.EvaluateAsync(
            """
            async () => {
                const { createLabelTooltip } = await import(location.href);
                const text = 'white-space:nowrap;overflow:hidden;text-overflow:ellipsis';
                document.body.innerHTML = `<button>before</button><div id="tree" style="width:100px;font:14px/20px sans-serif">
                    <div role="treeitem" tabindex="0" data-row data-value="slides"><div data-bz-marquee style="${text}">a label that slides under the pointer</div></div>
                    <div data-row data-value="plain"><div style="${text}">a label that does not do that at all</div></div></div>`;
                window.calls = [];
                const ref = { invokeMethodAsync: (_, value, focused) => { window.calls.push(`${value}:${focused}`); return Promise.resolve(); } };
                window.tip = createLabelTooltip(document.getElementById('tree'), ref, 'tip', '[data-row]');
            }
            """);
        Task<string> Calls() => page.EvaluateAsync<string>("() => window.calls.splice(0).join(' ')");

        await page.HoverAsync("[data-value=slides]");
        Assert.Equal("", await Calls());
        await page.HoverAsync("[data-value=plain]");
        Assert.Equal("plain:false", await Calls());
        await page.Mouse.MoveAsync(600, 500);
        Assert.Equal("null:false", await Calls());

        await page.FocusAsync("button");
        await page.Keyboard.PressAsync("Tab");
        Assert.Equal("slides:true", await Calls());
        Assert.Equal("slides", await page.EvaluateAsync<string>("() => document.querySelector('[data-bz-tooltip-anchor=tip]').closest('[data-row]').dataset.value"));

        // Disposed: the hook is off the label, and nothing answers any more.
        await page.EvaluateAsync("() => window.tip.dispose()");
        await page.HoverAsync("[data-value=plain]");
        Assert.Equal("", await Calls());
        Assert.Equal(0, await page.Locator("[data-bz-tooltip-anchor]").CountAsync());
    }
}
