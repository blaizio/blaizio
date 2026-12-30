using Microsoft.Playwright;
using Xunit;

namespace Blaizio.Docs.E2E;

/// <summary>
/// The marquee as someone sees it: the pictures the browser paints, not the values the script sets.
/// The two were not the same: the position advanced while the text on screen stood still.
/// </summary>
[Collection("docs-e2e")]
public sealed class MarqueeTests(DocsServerFixture fx)
{
    [E2ETheory]
    [InlineData("ltr")]
    [InlineData("rtl")]
    public async Task Every_step_of_a_slide_is_painted(string direction)
    {
        await using var context = await fx.NewContextAsync(new BrowserNewContextOptions
        {
            ViewportSize = new ViewportSize { Width = 1280, Height = 800 },
            ReducedMotion = ReducedMotion.NoPreference,
        });
        var page = await context.NewPageAsync();
        // One label alone, on a page without the docs app: whatever changes in a picture is the slide.
        await page.GotoAsync($"{DocsServerFixture.BaseUrl}/_content/blaizio.base/dist/marquee.js");
        await page.EvaluateAsync(
            """
            async direction => {
                const { createMarquee } = await import(location.href);
                document.body.innerHTML = '<style>#mq { position: fixed; left: 40px; top: 120px; width: 140px }'
                    + '#mq div { font: 14px/20px sans-serif; white-space: nowrap; overflow: hidden; text-overflow: ellipsis }</style>'
                    + '<div id="mq" dir="' + direction + '"><div data-bz-marquee>a label that is much, much longer than the box around it</div></div>';
                createMarquee(document.getElementById('mq'), 200);
            }
            """, direction);
        await page.WaitForFunctionAsync("() => document.querySelector('#mq [data-truncated]')");
        var label = page.Locator("#mq [data-bz-marquee]");

        var session = await context.NewCDPSessionAsync(page);
        var pictures = new List<string>();
        session.Event("Page.screencastFrame").OnEvent += (_, frame) =>
        {
            lock (pictures) pictures.Add(frame!.Value.GetProperty("data").GetString()!);
            _ = session.SendAsync("Page.screencastFrameAck", new() { ["sessionId"] = frame.Value.GetProperty("sessionId").GetInt32() });
        };
        var atRest = (await RecordAsync(() => Task.CompletedTask))[0];

        var slide = await RecordAsync(async () =>
        {
            await page.Mouse.MoveAsync(90, 130);
            await page.WaitForFunctionAsync(
                "() => { const el = document.querySelector('#mq [data-bz-marquee]'); return Math.abs(Math.abs(el.scrollLeft) - (el.scrollWidth - el.clientWidth)) <= 1; }");
            Assert.Equal(direction == "rtl", await label.EvaluateAsync<bool>("el => el.scrollLeft < 0"));
            await page.Mouse.MoveAsync(600, 600);
            await page.WaitForFunctionAsync("() => !document.querySelector('#mq [data-bz-marquee]').style.textOverflow");
        });
        var different = slide.Distinct().Count();
        Assert.True(different > 5 && different * 2 > slide.Length, $"{different} different pictures in {slide.Length} frames");

        // Back at rest, with nothing missing. A new recording: on a busy machine the last frames of
        // the slide can be dropped.
        Assert.Equal(atRest, (await RecordAsync(() => Task.CompletedTask))[0]);

        async Task<string[]> RecordAsync(Func<Task> action)
        {
            lock (pictures) pictures.Clear();
            await session.SendAsync("Page.startScreencast", new() { ["format"] = "png" });
            await page.WaitForTimeoutAsync(300);
            await action();
            await page.WaitForTimeoutAsync(300);
            await session.SendAsync("Page.stopScreencast");
            lock (pictures) return [.. pictures];
        }
    }

    [E2EFact]
    public async Task Anywhere_on_a_tree_row_reveals_its_label()
    {
        await using var context = await fx.NewContextAsync();
        var page = await DocsServerFixture.OpenAsync(context, "docs/components/tree");
        var row = page.Locator("main [data-tree-row]:has([data-truncated])").First;
        await row.ScrollIntoViewIfNeededAsync();
        var label = row.Locator("[data-bz-marquee]");
        Assert.Equal(0, await label.EvaluateAsync<double>("el => el.scrollLeft"));

        // On the arrow in front of the text, not on the text itself.
        var box = (await row.BoundingBoxAsync())!;
        await page.Mouse.MoveAsync(box.X + 8, box.Y + box.Height / 2);
        await page.WaitForFunctionAsync("el => el.scrollLeft > 0", await label.ElementHandleAsync());
        Assert.Equal("clip", await label.EvaluateAsync<string>("el => getComputedStyle(el).textOverflow"));

        // Off the row it is back to normal at once, in the middle of a slide too.
        await page.Mouse.MoveAsync(5, 5);
        Assert.Equal(0, await label.EvaluateAsync<double>("el => el.scrollLeft"));
        Assert.Equal("ellipsis", await label.EvaluateAsync<string>("el => getComputedStyle(el).textOverflow"));
    }
}
