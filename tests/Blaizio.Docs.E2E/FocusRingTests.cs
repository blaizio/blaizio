using Microsoft.Playwright;
using Xunit;

namespace Blaizio.Docs.E2E;

/// <summary>
/// Keyboard focus on a filled control, in every style, light and dark. The ring shares its hue with the
/// fill, so a line in the label color has to stand between them: 3:1 for the line on the fill and for
/// the ring on the page. The colors of the other themes are covered by the contrast audit's unit tests.
/// </summary>
[Collection("docs-e2e")]
public sealed class FocusRingTests(DocsServerFixture fx)
{
    private static readonly string[] Styles = ["ash", "aura", "ember", "flint", "forge", "glow", "spark", "wisp"];

    [E2ETheory]
    [InlineData("button", "main .bz-button-variant-default")]
    [InlineData("checkbox", "main [role=checkbox][data-state=checked]:not([data-color])")]
    [InlineData("checkbox", "main [role=checkbox][data-state=checked][data-color=success]")]
    [InlineData("switch", "main [role=switch][data-state=checked]:not([data-color])")]
    [InlineData("switch", "main [role=switch][data-state=checked][data-color=success]")]
    [InlineData("calendar", "main [data-slot=calendar-day-button][data-selected-single]")]
    [InlineData("calendar", "main [data-slot=calendar-day-button][data-range-start]")]
    [InlineData("carousel", "main .bz-carousel-dot.bg-primary")]
    public async Task A_filled_control_shows_a_line_and_a_solid_ring(string component, string selector)
    {
        await using var context = await fx.NewContextAsync();
        var page = await DocsServerFixture.OpenAsync(context, $"docs/components/{component}");
        await MeasureAsync(page, page.Locator(selector).First, filled: true);
    }

    [E2ETheory]
    [InlineData("main .bz-button-variant-outline")]
    [InlineData("main .bz-button-variant-destructive")]
    [InlineData("main .bz-button-variant-success")]
    [InlineData("main .bz-button-variant-warning")]
    [InlineData("main .bz-button-variant-info")]
    public async Task An_unfilled_button_shows_a_solid_border(string selector)
    {
        await using var context = await fx.NewContextAsync();
        var page = await DocsServerFixture.OpenAsync(context, "docs/components/button");
        await MeasureAsync(page, page.Locator(selector).First, filled: false);
    }

    private static async Task MeasureAsync(IPage page, ILocator control, bool filled)
    {
        await control.WaitForAsync();
        // The fade from the resting colors would be measured halfway.
        await page.AddStyleTagAsync(new() { Content = "* { transition: none !important; }" });

        var misses = await control.EvaluateAsync<string[]>(
            """
            (el, { styles, filled }) => {
                const canvas = document.createElement('canvas').getContext('2d', { willReadFrequently: true });
                // What the layers add up to on screen, as sRGB.
                const paint = (...layers) => {
                    canvas.clearRect(0, 0, 1, 1);
                    for (const layer of layers) { canvas.fillStyle = layer; canvas.fillRect(0, 0, 1, 1); }
                    return [...canvas.getImageData(0, 0, 1, 1).data].slice(0, 3);
                };
                const luminance = rgb => {
                    const [r, g, b] = rgb.map(v => v / 255).map(v => v <= 0.04045 ? v / 12.92 : ((v + 0.055) / 1.055) ** 2.4);
                    return 0.2126 * r + 0.7152 * g + 0.0722 * b;
                };
                const contrast = (a, b) => {
                    const [low, high] = [luminance(a), luminance(b)].sort((x, y) => x - y);
                    return (high + 0.05) / (low + 0.05);
                };

                // Only the control and what it sits in stay: every style switch restyles the whole page.
                for (let node = el; node !== document.body; node = node.parentElement)
                    for (const sibling of [...node.parentElement.children]) if (sibling !== node) sibling.remove();

                const root = document.documentElement, misses = [];
                for (const style of styles) for (const mode of ['light', 'dark']) {
                    root.className = `style-${style}${mode === 'dark' ? ' dark' : ''}`;
                    el.blur();
                    el.focus({ focusVisible: true });
                    const css = getComputedStyle(el), page = getComputedStyle(root).getPropertyValue('--background');
                    // The ring is the zero-offset, zero-blur shadow that has a width.
                    const ring = [...css.boxShadow.matchAll(/([a-z]+\([^)]*\)) 0px 0px 0px ([\d.]+)px/g)].find(m => m[2] !== '0');
                    const line = paint(page, css.backgroundColor, css.borderTopColor);
                    const measured = {
                        focused: el.matches(':focus-visible') ? 9 : 0,
                        width: parseFloat(css.borderTopWidth) >= 1 ? 9 : 0,
                        line: contrast(line, paint(page, ...(filled ? [css.backgroundColor] : []))),
                        ring: filled ? contrast(paint(page, ring?.[1] ?? 'transparent'), paint(page)) : 9,
                        ringWidth: !filled || parseFloat(ring?.[2] ?? 0) >= 2 ? 9 : 0,
                    };
                    for (const [what, value] of Object.entries(measured))
                        if (value < 3) misses.push(`${style} ${mode}: ${what} ${value.toFixed(2)}`);
                }
                return misses;
            }
            """, new { styles = Styles, filled });

        Assert.True(misses.Length == 0, string.Join('\n', misses));
    }
}
