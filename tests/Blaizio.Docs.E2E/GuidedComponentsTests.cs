using System.Globalization;
using System.Text.Json;
using Microsoft.Playwright;
using Xunit;

namespace Blaizio.Docs.E2E;

/// <summary>Image Compare, Stepper, Signature and Tour on their docs pages: what only a browser can show.</summary>
[Collection("docs-e2e")]
public sealed class GuidedComponentsTests(DocsServerFixture fx)
{
    private async Task<IPage> OpenAsync(IBrowserContext context, string component) =>
        await DocsServerFixture.OpenAsync(context, $"docs/components/{component}");

    private static async Task<ILocator> ShowAsync(ILocator element)
    {
        await element.ScrollIntoViewIfNeededAsync();
        await element.Page.WaitForTimeoutAsync(250);
        return element;
    }

    // --- Image Compare ---

    // How far the knob's middle is from the line, and how many of its four outermost points can be
    // pressed: fewer than four, and something cuts it off.
    private static Task<double[]> KnobAsync(ILocator root) =>
        root.EvaluateAsync<double[]>(
            """
            el => {
                const handle = el.querySelector('[data-slot=image-compare-handle]');
                const f = el.getBoundingClientRect(), knob = el.querySelector('[data-slot=image-compare-knob]'), k = knob.getBoundingClientRect();
                const x = k.left + k.width / 2, y = k.top + k.height / 2;
                const share = parseFloat(getComputedStyle(handle).getPropertyValue('--bz-image-compare-position')) / 100;
                const off = el.dataset.orientation === 'vertical'
                    ? y - (f.top + f.height * share)
                    : getComputedStyle(el).direction === 'rtl' ? x - (f.right - f.width * share) : x - (f.left + f.width * share);
                const points = [[k.left + 2, y], [k.right - 2, y], [x, k.top + 2], [x, k.bottom - 2]];
                return [Math.abs(off), points.filter(([px, py]) => knob.contains(document.elementFromPoint(px, py))).length];
            }
            """);

    [E2EFact]
    public async Task Image_compare_knob_stays_whole_on_the_line_at_both_ends()
    {
        await using var context = await fx.NewContextAsync();
        var page = await OpenAsync(context, "image-compare");
        var roots = page.Locator("[data-slot=image-compare]:has([data-slot=image-compare-knob])");
        await ShowAsync(roots.First);
        var count = await roots.CountAsync();
        Assert.True(count >= 6, $"only {count} examples with a knob");

        for (var i = 0; i < count; i++)
        {
            var root = await ShowAsync(roots.Nth(i));
            var handle = root.GetByRole(AriaRole.Slider);
            await handle.FocusAsync();
            foreach (var (key, value) in new[] { ("End", "100"), ("Home", "0") })
            {
                await page.Keyboard.PressAsync(key);
                await Assertions.Expect(handle).ToHaveAttributeAsync("aria-valuenow", value);
                var knob = await KnobAsync(root);
                Assert.True(knob[0] < 1, $"example {i} at {value}: {knob[0]} px off the line");
                Assert.True(knob[1] == 4, $"example {i} at {value}: {knob[1]} of 4 sides to be seen");
            }
        }
    }

    [E2EFact]
    public async Task Image_compare_covers_the_first_label_with_the_first_image()
    {
        await using var context = await fx.NewContextAsync();
        var page = await OpenAsync(context, "image-compare");
        var root = await ShowAsync(page.Locator("[data-slot=image-compare]").First);
        var handle = root.GetByRole(AriaRole.Slider);

        foreach (var (key, value, shown) in new[] { ("End", "100", true), ("Home", "0", false) })
        {
            await handle.PressAsync(key);
            await Assertions.Expect(handle).ToHaveAttributeAsync("aria-valuenow", value);
            // Waits for it: with reduced motion the library's styles land a frame or so after the position.
            await page.WaitForFunctionAsync(
                """
                ([el, shown]) => {
                    const label = el.querySelector('[data-slot=image-compare-before] [data-slot=image-compare-label]');
                    label.style.pointerEvents = 'auto';
                    const r = label.getBoundingClientRect();
                    return (document.elementFromPoint(r.left + r.width / 2, r.top + r.height / 2) === label) === shown;
                }
                """, new object[] { await root.ElementHandleAsync(), shown }, new() { Timeout = 5_000 });
        }
    }

    [E2EFact]
    public async Task Image_compare_takes_the_keys_after_a_press_and_keeps_its_ring_for_them()
    {
        await using var context = await fx.NewContextAsync();
        var page = await OpenAsync(context, "image-compare");
        var root = await ShowAsync(page.Locator("[data-slot=image-compare]").First);
        var handle = root.GetByRole(AriaRole.Slider);
        var knob = root.Locator("[data-slot=image-compare-knob]");
        var resting = await knob.EvaluateAsync<string>("knob => getComputedStyle(knob).boxShadow");

        var box = (await root.BoundingBoxAsync())!;
        await page.Mouse.ClickAsync(box.X + box.Width * 0.3f, box.Y + box.Height / 2);

        await Assertions.Expect(handle).ToBeFocusedAsync();
        await Assertions.Expect(handle).ToHaveAttributeAsync("aria-valuenow", "30");
        await Assertions.Expect(knob).ToHaveCSSAsync("box-shadow", resting);

        await page.Keyboard.PressAsync("ArrowRight");
        await Assertions.Expect(handle).ToHaveAttributeAsync("aria-valuenow", "31");
        await Assertions.Expect(knob).Not.ToHaveCSSAsync("box-shadow", resting);

        // And for a focus that came by key to begin with.
        await handle.BlurAsync();
        await Assertions.Expect(knob).ToHaveCSSAsync("box-shadow", resting);
        await page.Keyboard.PressAsync("Tab");
        await page.Keyboard.PressAsync("Shift+Tab");
        await Assertions.Expect(handle).ToBeFocusedAsync();
        await Assertions.Expect(knob).Not.ToHaveCSSAsync("box-shadow", resting);
    }

    [E2EFact]
    public async Task Landing_compare_moves_by_its_line_only_and_leaves_the_dashboard_usable()
    {
        await using var context = await fx.NewContextAsync();
        var page = await DocsServerFixture.OpenAsync(context, "");
        var root = await ShowAsync(page.Locator("[data-slot=image-compare]").First);
        var handle = root.GetByRole(AriaRole.Slider);
        var line = root.Locator("[data-slot=image-compare-line]");
        async Task<double> Share()
        {
            var (at, all) = ((await line.BoundingBoxAsync())!, (await root.BoundingBoxAsync())!);
            return (at.X + at.Width / 2 - all.X) / all.Width * 100;
        }

        // The stylesheet places the line; the slider has to say the same place.
        await Assertions.Expect(handle).ToHaveAttributeAsync("aria-valuenow", Math.Round(await Share()).ToString(System.Globalization.CultureInfo.InvariantCulture));
        var start = await Share();

        // A press on the dashboard is the dashboard's.
        var box = (await root.BoundingBoxAsync())!;
        await page.Mouse.ClickAsync(box.X + box.Width * 0.8f, box.Y + box.Height - 60);
        await Assertions.Expect(handle).Not.ToBeFocusedAsync();
        Assert.Equal(start, await Share(), 1);

        // A press near the line is the line's.
        var y = box.Y + box.Height * 0.3f;
        await page.Mouse.MoveAsync(box.X + (float)(box.Width * start / 100) + 12, y);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(box.X + box.Width * 0.6f, y, new() { Steps = 6 });
        await page.Mouse.UpAsync();
        await Assertions.Expect(handle).ToHaveAttributeAsync("aria-valuenow", "60");
        await page.WaitForFunctionAsync("() => { const r = document.querySelector('[data-slot=image-compare]'), l = r.querySelector('[data-slot=image-compare-line]').getBoundingClientRect(), a = r.getBoundingClientRect(); return Math.abs((l.left + l.width / 2 - a.left) / a.width - 0.6) < 0.005; }");

        await page.Keyboard.PressAsync("Home");
        await Assertions.Expect(handle).ToHaveAttributeAsync("aria-valuetext", "0% unstyled");
    }

    [E2EFact]
    public async Task Image_compare_can_be_dragged_back_by_the_half_of_the_knob_outside()
    {
        await using var context = await fx.NewContextAsync();
        var page = await OpenAsync(context, "image-compare");
        var root = await ShowAsync(page.Locator("[data-slot=image-compare]").First);
        var handle = root.GetByRole(AriaRole.Slider);
        await handle.PressAsync("Home");
        await Assertions.Expect(handle).ToHaveAttributeAsync("aria-valuenow", "0");

        var box = (await root.BoundingBoxAsync())!;
        await page.Mouse.MoveAsync(box.X - 12, box.Y + box.Height / 2);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(box.X + box.Width * 0.3f, box.Y + box.Height / 2, new() { Steps = 4 });
        await page.Mouse.UpAsync();

        await Assertions.Expect(handle).ToHaveAttributeAsync("aria-valuenow", "30");
    }

    // Presses at 90% and records, frame by frame, where the line is and how far its end trails.
    private static async Task<double[][]> PressAndWatchAsync(IPage page)
    {
        var root = await ShowAsync(page.Locator("[data-slot=image-compare][data-glide]").First);
        await root.EvaluateAsync(
            """
            el => {
                window.__line = [];
                const handle = el.querySelector('[data-slot=image-compare-handle]'), after = el.querySelector('[data-slot=image-compare-after]');
                el.addEventListener('pointerdown', () => {
                    const end = performance.now() + 1500;
                    const look = () => {
                        const at = parseFloat(getComputedStyle(handle).getPropertyValue('--bz-image-compare-position'));
                        const first = /\+ (-?[\d.]+)px/.exec(after.style.getPropertyValue('--bz-image-compare-clip'));
                        window.__line.push([at, first ? parseFloat(first[1]) : 0]);
                        if (performance.now() < end) requestAnimationFrame(look); else window.__done = true;
                    };
                    look();
                });
            }
            """);
        var box = (await root.BoundingBoxAsync())!;
        await page.Mouse.ClickAsync(box.X + box.Width * 0.9f, box.Y + box.Height * 0.3f);
        // The position is reported at once, wherever the line is.
        await Assertions.Expect(root.GetByRole(AriaRole.Slider)).ToHaveAttributeAsync("aria-valuenow", "90");
        await page.WaitForFunctionAsync("() => window.__done === true");
        return await page.EvaluateAsync<double[][]>("() => window.__line");
    }

    [E2EFact]
    public async Task Image_compare_glides_to_a_press_with_its_line_bent_and_ends_straight()
    {
        await using var context = await fx.NewContextAsync(new BrowserNewContextOptions
        {
            ViewportSize = new ViewportSize { Width = 1280, Height = 800 },
            ReducedMotion = ReducedMotion.NoPreference,
        });
        var page = await OpenAsync(context, "image-compare");

        var line = await PressAndWatchAsync(page);

        Assert.True(line.Count(at => at[0] is > 51 and < 89) >= 3, "the line jumped");
        Assert.True(line.Zip(line.Skip(1)).All(pair => pair.Second[0] >= pair.First[0] - 0.01), "the line went back");
        // On the way to the right the ends trail to the left.
        Assert.True(line.Min(at => at[1]) < -3, $"the line bent by {line.Min(at => at[1])} px");
        Assert.Equal(90, line[^1][0], 0.2);
        Assert.Equal(0, line[^1][1], 0.1);
    }

    [E2EFact]
    public async Task Image_compare_does_not_glide_for_someone_who_asked_for_less_motion()
    {
        await using var context = await fx.NewContextAsync();
        var page = await OpenAsync(context, "image-compare");

        var line = await PressAndWatchAsync(page);

        Assert.DoesNotContain(line, at => at[0] is > 51 and < 89);
        Assert.All(line, at => Assert.Equal(0, at[1]));
    }

    [E2EFact]
    public async Task Image_compare_follows_a_drag_from_anywhere_and_mirrors_in_rtl()
    {
        await using var context = await fx.NewContextAsync();
        var page = await OpenAsync(context, "image-compare");
        var roots = page.Locator("[data-slot=image-compare]");

        foreach (var (root, expected) in new[] { (roots.First, 80), (roots.Last, 20) })
        {
            await ShowAsync(root);
            var box = (await root.BoundingBoxAsync())!;
            await page.Mouse.MoveAsync(box.X + box.Width * 0.4f, box.Y + 40);
            await page.Mouse.DownAsync();
            await page.Mouse.MoveAsync(box.X + box.Width * 0.8f, box.Y + 80, new() { Steps = 4 });
            await page.Mouse.UpAsync();

            var handle = root.GetByRole(AriaRole.Slider);
            await Assertions.Expect(handle).ToHaveAttributeAsync("aria-valuenow", expected.ToString(CultureInfo.InvariantCulture));
        }

        // The arrow points where the line goes: left is forward here.
        var rtl = roots.Last.GetByRole(AriaRole.Slider);
        await rtl.PressAsync("ArrowLeft");
        await Assertions.Expect(rtl).ToHaveAttributeAsync("aria-valuenow", "21");
    }

    // --- Stepper ---

    [E2EFact]
    public async Task Stepper_keeps_the_keyboard_when_the_pressed_button_leaves_with_its_step()
    {
        await using var context = await fx.NewContextAsync();
        var page = await OpenAsync(context, "stepper");
        // The vertical example has its buttons inside each step.
        var stepper = await ShowAsync(page.Locator("[data-slot=stepper]").Nth(1));

        await stepper.Locator("[data-slot=stepper-next]").FocusAsync();
        await page.Keyboard.PressAsync("Enter");

        await page.WaitForFunctionAsync(
            "() => document.activeElement?.dataset.slot === 'stepper-content' && document.activeElement.dataset.state === 'active'");
        Assert.Equal(2, await stepper.Locator("[data-slot=stepper-item]").EvaluateAllAsync<int>(
            "items => items.findIndex(item => item.dataset.state === 'current') + 1"));
    }

    // --- Signature ---

    private static async Task DrawAsync(IPage page, ILocator pad)
    {
        var box = (await pad.BoundingBoxAsync())!;
        await page.Mouse.MoveAsync(box.X + box.Width * 0.2f, box.Y + box.Height * 0.4f);
        await page.Mouse.DownAsync();
        for (var i = 1; i <= 12; i++)
            await page.Mouse.MoveAsync(box.X + box.Width * (0.2f + i * 0.05f), box.Y + box.Height * (i % 2 == 0 ? 0.3f : 0.6f));
        await page.Mouse.UpAsync();
    }

    [E2EFact]
    public async Task Signature_draws_in_the_chosen_ink_undoes_by_key_and_downloads_a_picture()
    {
        await using var context = await fx.NewContextAsync();
        var page = await OpenAsync(context, "signature");
        var signature = await ShowAsync(page.Locator("[data-slot=signature]").First);
        var pad = signature.Locator("[data-slot=signature-pad]");
        var lines = signature.Locator("[data-bz-signature-ink] path");

        await DrawAsync(page, pad);
        await Assertions.Expect(lines).ToHaveCountAsync(1);
        await signature.GetByRole(AriaRole.Button, new() { Name = "Blue" }).ClickAsync();
        await DrawAsync(page, pad);
        await Assertions.Expect(lines).ToHaveCountAsync(2);

        Assert.Equal("rgb(29, 78, 216)", await lines.Last.EvaluateAsync<string>("el => getComputedStyle(el).fill"));
        // The script's own copy goes once the component shows the line.
        await Assertions.Expect(signature.Locator("[data-bz-signature-live] path")).ToHaveCountAsync(0);

        await page.Keyboard.PressAsync("Control+z");
        await Assertions.Expect(lines).ToHaveCountAsync(1);

        var download = await page.RunAndWaitForDownloadAsync(() => signature.GetByRole(AriaRole.Button, new() { Name = "Download" }).ClickAsync());
        Assert.Equal("signature.png", download.SuggestedFilename);
        await using var file = await download.CreateReadStreamAsync();
        var head = new byte[8];
        await file.ReadExactlyAsync(head);
        Assert.Equal([0x89, (byte)'P', (byte)'N', (byte)'G'], head[..4]);
    }

    [E2EFact]
    public async Task Signature_fits_a_long_name_and_takes_a_picture()
    {
        await using var context = await fx.NewContextAsync();
        var page = await OpenAsync(context, "signature");
        var signature = await ShowAsync(page.Locator("[data-slot=signature]").First);

        await signature.GetByRole(AriaRole.Button, new() { Name = "Type", Exact = true }).ClickAsync();
        await signature.Locator("[data-slot=signature-text]").FillAsync("Bartholomew Montgomery-Featherstone");
        // Its first size is a guess; the measured one follows.
        await page.WaitForFunctionAsync(
            """
            () => {
                const svg = document.querySelector('[data-slot=signature] svg[data-bz-signature-pad]'), text = svg.querySelector('text');
                if (!text?.textContent.includes('Featherstone')) return false;
                const pad = svg.getBoundingClientRect(), name = text.getBoundingClientRect();
                return name.width > 0 && name.left >= pad.left && name.right <= pad.right;
            }
            """, null, new() { Timeout = 10_000 });

        await signature.GetByRole(AriaRole.Button, new() { Name = "Upload", Exact = true }).ClickAsync();
        var input = signature.Locator("input[type=file]");
        await input.SetInputFilesAsync(new FilePayload { Name = "a.txt", MimeType = "text/plain", Buffer = [1] });
        await Assertions.Expect(signature.GetByRole(AriaRole.Alert)).ToHaveTextAsync("Choose a PNG, JPEG or WebP picture.");
        var pixel = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==");
        await input.SetInputFilesAsync(new FilePayload { Name = "a.png", MimeType = "image/png", Buffer = pixel });
        await Assertions.Expect(signature.Locator("[data-bz-signature-ink] image")).ToHaveCountAsync(1);
        await Assertions.Expect(signature.GetByRole(AriaRole.Alert)).ToHaveCountAsync(0);
    }

    [E2EFact]
    public async Task Signature_draws_on_in_a_color_from_the_picker()
    {
        await using var context = await fx.NewContextAsync();
        var page = await OpenAsync(context, "signature");
        var signature = await ShowAsync(page.Locator("[data-slot=signature]").First);
        var pad = signature.Locator("[data-slot=signature-pad]");
        await DrawAsync(page, pad);

        var swatch = signature.GetByRole(AriaRole.Button, new() { Name = "Another color" });
        await swatch.ClickAsync();
        var picker = page.Locator("[data-slot=popover-content]:visible");
        var field = picker.GetByRole(AriaRole.Textbox);
        await field.FillAsync("#0f766e");
        await field.BlurAsync();
        await Assertions.Expect(signature.Locator("svg[data-drawable]")).ToHaveAttributeAsync("data-color", "#0f766e");

        await page.Keyboard.PressAsync("Escape");
        await Assertions.Expect(picker).ToHaveCountAsync(0);
        await DrawAsync(page, pad);

        var lines = signature.Locator("[data-bz-signature-ink] path");
        await Assertions.Expect(lines).ToHaveCountAsync(2);
        Assert.Equal(["#18181b", "#0f766e"], await lines.EvaluateAllAsync<string[]>("lines => lines.map(line => line.dataset.color)"));
    }

    [E2EFact]
    public async Task Signature_names_its_buttons_in_a_tooltip_and_keeps_the_pressed_ink()
    {
        await using var context = await fx.NewContextAsync();
        var page = await OpenAsync(context, "signature");
        var signature = await ShowAsync(page.Locator("[data-slot=signature]").First);
        await DrawAsync(page, signature.Locator("[data-slot=signature-pad]"));

        await signature.GetByRole(AriaRole.Button, new() { Name = "Undo" }).HoverAsync();
        await Assertions.Expect(page.Locator("[role=tooltip]:visible")).ToHaveTextAsync("Undo");

        var ink = signature.Locator("[data-slot=toggle-group-item][aria-label=Black]");
        await ink.HoverAsync();
        await Assertions.Expect(page.Locator("[role=tooltip]:visible")).ToHaveTextAsync("Black");
        await Assertions.Expect(ink).ToHaveAttributeAsync("data-state", "on");
    }

    // --- Tour ---

    // Where the light and the card are, against the target.
    private static Task<JsonElement> PlaceAsync(IPage page, string target) =>
        page.EvaluateAsync<JsonElement>(
            """
            selector => {
                const box = el => { const r = el.getBoundingClientRect(); return { l: r.left, t: r.top, r: r.right, b: r.bottom }; };
                const t = box(document.querySelector(selector)), l = box(document.querySelector('[data-bz-tour-light]')), c = box(document.querySelector('[data-slot=tour-card]'));
                return {
                    lit: l.l <= t.l && l.t <= t.t && l.r >= t.r && l.b >= t.b && l.r - l.l < t.r - t.l + 40,
                    onScreen: c.l >= 0 && c.t >= 0 && c.r <= innerWidth && c.b <= innerHeight,
                    apart: c.l >= l.r || c.r <= l.l || c.t >= l.b || c.b <= l.t,
                };
            }
            """, target);

    [E2EFact]
    public async Task Tour_lights_each_target_with_the_card_beside_it_and_gives_the_focus_back()
    {
        await using var context = await fx.NewContextAsync();
        var page = await OpenAsync(context, "tour");
        var start = await ShowAsync(page.GetByRole(AriaRole.Button, new() { Name = "Take the tour" }));
        await start.ClickAsync();
        var card = page.GetByRole(AriaRole.Dialog);

        foreach (var (title, target, key) in new[] { ("Find anything", "#tour-search", "ArrowRight"), ("Your projects", "#tour-list", "ArrowRight"), ("Start here", "#tour-new", "ArrowLeft") })
        {
            await Assertions.Expect(card.GetByRole(AriaRole.Heading)).ToHaveTextAsync(title);
            await page.WaitForTimeoutAsync(450); // the way over to the next target
            var place = await PlaceAsync(page, target);
            Assert.True(place.GetProperty("lit").GetBoolean() && place.GetProperty("onScreen").GetBoolean() && place.GetProperty("apart").GetBoolean(), $"{title}: {place}");
            await page.Keyboard.PressAsync(key);
        }

        // A press on the dark keeps the focus on the card, so the keys go on working.
        await Assertions.Expect(card.GetByRole(AriaRole.Heading)).ToHaveTextAsync("Your projects");
        await page.Mouse.ClickAsync(5, 5);
        Assert.True(await card.EvaluateAsync<bool>("el => el.contains(document.activeElement)"));

        await page.Keyboard.PressAsync("Escape");
        await Assertions.Expect(card).ToHaveCountAsync(0);
        await Assertions.Expect(start).ToBeFocusedAsync();
    }

    [E2EFact]
    public async Task Tour_lets_presses_through_to_an_interactive_target_only()
    {
        await using var context = await fx.NewContextAsync();
        var page = await OpenAsync(context, "tour");
        await (await ShowAsync(page.GetByRole(AriaRole.Button, new() { Name = "Try it yourself" }))).ClickAsync();
        var heading = page.GetByRole(AriaRole.Dialog).GetByRole(AriaRole.Heading);
        await Assertions.Expect(heading).ToHaveTextAsync("Star it");
        await page.WaitForTimeoutAsync(300);

        // What a press at the middle of an element reaches.
        const string reached = "id => { const el = document.getElementById(id), r = el.getBoundingClientRect(); return el.contains(document.elementFromPoint(r.x + r.width / 2, r.y + r.height / 2)); }";
        Assert.True(await page.EvaluateAsync<bool>(reached, "tour-star"));
        await page.Locator("#tour-star").ClickAsync();
        await Assertions.Expect(heading).ToHaveTextAsync("That is all");
        Assert.False(await page.EvaluateAsync<bool>(reached, "tour-star"));
    }

    [E2EFact]
    public async Task Tour_hotspot_hands_the_focus_to_what_it_was_about()
    {
        await using var context = await fx.NewContextAsync();
        var page = await OpenAsync(context, "tour");
        var dot = await ShowAsync(page.Locator("[data-slot=tour-hotspot-dot]").First);
        await dot.ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Got it" }).ClickAsync();

        await Assertions.Expect(dot).ToHaveCountAsync(0);
        await page.WaitForFunctionAsync("() => document.activeElement?.dataset.slot === 'tour-hotspot'", null, new() { Timeout = 5_000 });
    }
}
