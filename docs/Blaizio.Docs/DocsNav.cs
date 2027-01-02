namespace Blaizio.Docs;

/// <summary>
/// One documented component: its route slug, sidebar label, a one-line blurb (shown on the
/// prev/next cards), its category (the badge on its doc page and the index filter chips), and the
/// API family rendered on its dedicated API page. A null <see cref="Api"/> means there is no
/// generated API page (e.g. the imperative Toast service documents its own interface inline), so
/// its API link falls back to the doc page. <see cref="Added"/> is the day the page went public
/// (see <see cref="DocsNav.IsNew"/>); leave it out on anything older.
/// </summary>
public sealed record DocEntry(string Slug, string Label, string Blurb, string Category, Type[]? Api, DateOnly? Added = null)
{
    /// <summary>Route to the component's documentation page.</summary>
    public string DocHref => $"docs/components/{Slug}";

    /// <summary>Route to the component's API page when it has one, else its doc page.</summary>
    public string ApiHref => Api is not null ? $"docs/components/{Slug}/api" : DocHref;

    /// <summary>True when this component has a generated API page.</summary>
    public bool HasApiPage => Api is not null;
}

/// <summary>A cross-cutting guide in the "Getting started" group (not a component).</summary>
public sealed record GuideEntry(string Href, string Label, string Match = "Prefix", DateOnly? Added = null);

/// <summary>
/// One documented CSS utility family: classes rather than components, so they live in their own
/// sidebar section and under their own route prefix, and they have no generated API page - each
/// page carries a class reference table instead.
/// </summary>
public sealed record UtilityEntry(string Slug, string Label, string Blurb, DateOnly? Added = null)
{
    /// <summary>Route to the family's documentation page.</summary>
    public string DocHref => $"docs/utilities/{Slug}";
}

/// <summary>
/// One page of the Registry section: distribution rather than components, so it gets its own
/// sidebar section and route prefix. The landing page carries an empty slug and lives at
/// <c>docs/registry</c> itself.
/// </summary>
public sealed record RegistryEntry(string Slug, string Label, string Blurb, DateOnly? Added = null)
{
    /// <summary>Route to the page.</summary>
    public string DocHref => Slug.Length == 0 ? "docs/registry" : $"docs/registry/{Slug}";
}

/// <summary>A top-level site header item (also mirrored into the mobile nav sheet).</summary>
public sealed record SiteNavEntry(string Href, string Label);

/// <summary>One side of a page's previous/next pair (see <see cref="DocsNav.Paging"/>).</summary>
public sealed record PageLink(string Href, string Label, string Blurb);

/// <summary>
/// The docs navigation registry - the single source of truth behind the sidebar (both the
/// Components and API Reference tabs), the per-component API pages, and the prev/next footer.
/// Keep <see cref="Components"/> in display order; add an entry when a new component lands, with
/// its <c>Added</c> date.
/// </summary>
public static class DocsNav
{
    /// <summary>How many days a page counts as new after its <c>Added</c> date.</summary>
    private const int NewForDays = 60;

    /// <summary>
    /// True while a page added on <paramref name="added"/> is still new. This reads the visitor's
    /// clock when it renders, so every mark of a page (the sidebar dot, the card dot, the page header
    /// badge, the "New" chip) goes away together on the day it runs out, with no redeploy and no
    /// cleanup. The date can stay on the entry. Mark what readers can use, not docs housekeeping.
    /// </summary>
    public static bool IsNew(DateOnly? added) =>
        added is { } day && DateOnly.FromDateTime(DateTime.Today) < day.AddDays(NewForDays);

    /// <summary>The site header items (Docs points at the Introduction, the /docs root). "Themes"
    /// is the Themes composer - a regular nav item on desktop and in the mobile menu sheet.</summary>
    public static readonly SiteNavEntry[] SiteNav =
    [
        new("docs", "Docs"),
        new("docs/components", "Components"),
        new("examples", "Examples"),
        new("charts", "Charts"),
        new("themes", "Themes"),
        new("typeset", "Typeset"),
        new("community", "Community"),
    ];

    public static readonly GuideEntry[] Guides =
    [
        new("docs", "Introduction", Match: "All"),
        new("docs/installation", "Installation"),
        new("docs/base", "Blaizio.Base"),
        new("docs/components", "Components"),
        new("docs/cli", "CLI"),
        new("docs/theming", "Theming"),
        new("docs/typeset", "Typeset"),
        new("docs/direction", "Direction (RTL)"),
        new("docs/dialog-service", "Dialog service"),
        // Exact match: as a prefix it would light on every registry sub-page, doubling the
        // highlight the Registry section's own Introduction row already carries.
        new("docs/registry", "Registry", Match: "All"),
        new("docs/changelog", "Changelog"),
    ];

    public static readonly DocEntry[] Components =
    [
        new("accordion", "Accordion", "Vertically stacked, collapsible sections.", "Display", ApiFamilies.Accordion),
        new("alert", "Alert", "A callout for important messages.", "Feedback", ApiFamilies.Alert),
        new("alert-dialog", "Alert Dialog", "A modal that interrupts for a response.", "Overlays", ApiFamilies.AlertDialog),
        new("aspect-ratio", "Aspect Ratio", "Constrain content to a fixed ratio.", "Layout", ApiFamilies.AspectRatio),
        new("attachment", "Attachment", "File cards with a drag-and-drop zone.", "Forms", ApiFamilies.Attachment),
        new("avatar", "Avatar", "An image with a graceful fallback.", "Display", ApiFamilies.Avatar),
        new("badge", "Badge", "A small label for status or counts.", "Display", ApiFamilies.Badge),
        new("breadcrumb", "Breadcrumb", "The path to the current page.", "Navigation", ApiFamilies.Breadcrumb),
        new("bubble", "Bubble", "Framed conversational chat bubbles.", "Display", ApiFamilies.Bubble),
        new("button", "Button", "A clickable action in several variants and sizes.", "Actions", ApiFamilies.Button),
        new("button-group", "Button Group", "Related buttons with merged edges.", "Actions", ApiFamilies.ButtonGroup),
        new("calendar", "Calendar", "A culture-aware date-grid picker.", "Forms", ApiFamilies.Calendar),
        new("card", "Card", "A bordered surface that groups content.", "Display", ApiFamilies.Card),
        new("carousel", "Carousel", "A scroll-snap slideshow of items.", "Display", ApiFamilies.Carousel),
        new("chart", "Chart", "Pure-SVG bar, line, area, scatter, pie, radar, and radial charts.", "Display", ApiFamilies.Chart),
        new("checkbox", "Checkbox", "A toggle for a single option.", "Forms", ApiFamilies.Checkbox),
        new("code-block", "Code Block", "Code, terminal output and diffs, with a copy button.", "Display", ApiFamilies.CodeBlock, Added: new(2026, 10, 30)),
        new("collapsible", "Collapsible", "Show and hide a section of content.", "Display", ApiFamilies.Collapsible),
        new("color-picker", "Color Picker", "Pick a color or a gradient, from sliders, swatches, or an image.", "Forms", ApiFamilies.ColorPicker),
        new("combobox", "Combobox", "An input with an autocomplete list.", "Forms", ApiFamilies.Combobox),
        new("command", "Command", "A command palette for fast actions.", "Actions", ApiFamilies.Command),
        new("context-menu", "Context Menu", "A menu opened on right-click.", "Overlays", ApiFamilies.ContextMenu),
        new("dialog", "Dialog", "A window overlaid on the page.", "Overlays", ApiFamilies.Dialog),
        new("drawer", "Drawer", "A touch-friendly panel you drag to dismiss.", "Overlays", ApiFamilies.Drawer),
        new("dropdown-menu", "Dropdown Menu", "A menu of actions from a trigger.", "Overlays", ApiFamilies.DropdownMenu),
        new("empty", "Empty", "A placeholder for states with nothing to show.", "Feedback", ApiFamilies.Empty),
        new("field", "Field", "Label, control, hint and error together.", "Forms", ApiFamilies.Field),
        new("hover-card", "Hover Card", "Preview content on hover.", "Overlays", ApiFamilies.HoverCard),
        new("icons", "Icons", "Five sets - Tabler, Lucide, Phosphor, Remix, Hugeicons - one component.", "Utilities", ApiFamilies.Icon),
        new("image", "Image", "A content image with load states.", "Display", ApiFamilies.Image),
        new("image-compare", "Image Compare", "A before and after view with a draggable divider.", "Display", ApiFamilies.ImageCompare, Added: new(2026, 12, 31)),
        new("input-color", "Input Color", "An inline color field.", "Forms", ApiFamilies.InputColor),
        new("input-date", "Input Date", "An inline date field.", "Forms", ApiFamilies.InputDate),
        new("input-group", "Input Group", "Group inputs with addons and buttons.", "Forms", ApiFamilies.InputGroup),
        new("input-number", "Input Number", "A numeric input with steppers.", "Forms", ApiFamilies.InputNumber),
        new("input-otp", "Input OTP", "A one-time-passcode entry field.", "Forms", ApiFamilies.InputOtp),
        new("input-tags", "Input Tags", "Free-text tags as removable chips.", "Forms", ApiFamilies.InputTags),
        new("input-text", "Input Text", "A single-line text input.", "Forms", ApiFamilies.InputText),
        new("input-time", "Input Time", "An inline time field.", "Forms", ApiFamilies.InputTime),
        new("item", "Item", "A media, content and actions row.", "Display", ApiFamilies.Item),
        new("kbd", "Kbd", "Renders a keyboard key.", "Utilities", ApiFamilies.Kbd),
        new("label", "Label", "An accessible label for a control.", "Forms", ApiFamilies.Label),
        new("marker", "Marker", "Inline status rows and separators.", "Display", ApiFamilies.Marker),
        new("menubar", "Menubar", "A desktop-style application menu bar.", "Navigation", ApiFamilies.Menubar),
        new("message", "Message", "A conversation turn with avatar and bubbles.", "Display", ApiFamilies.Message),
        new("message-scroller", "Message Scroller", "A chat transcript scroller for streaming.", "Display", ApiFamilies.MessageScroller),
        new("navigation-menu", "Navigation Menu", "A bar with rich dropdown panels.", "Navigation", ApiFamilies.NavigationMenu),
        new("pagination", "Pagination", "Navigate between pages of content.", "Navigation", ApiFamilies.Pagination),
        new("panel", "Panel", "An in-flow side panel that pushes content.", "Layout", ApiFamilies.Panel),
        new("popover", "Popover", "Floating content anchored to a trigger.", "Overlays", ApiFamilies.Popover),
        new("progress", "Progress", "Shows the completion of a task.", "Feedback", ApiFamilies.Progress),
        new("qr-code", "QR Code", "Themeable SVG QR codes with a center logo.", "Display", ApiFamilies.QrCode),
        new("radio-group", "Radio Group", "Pick one option from a set.", "Forms", ApiFamilies.RadioGroup),
        new("resizable", "Resizable", "Drag-to-resize panel groups.", "Layout", ApiFamilies.Resizable),
        new("scroll-area", "Scroll Area", "A styled, cross-browser scroll container.", "Display", ApiFamilies.ScrollArea),
        new("select", "Select", "Choose one value from a dropdown.", "Forms", ApiFamilies.Select),
        new("separator", "Separator", "A visual divider between content.", "Layout", ApiFamilies.Separator),
        new("sheet", "Sheet", "A side panel for forms and secondary content.", "Overlays", ApiFamilies.Sheet),
        new("sidebar", "Sidebar", "A composable application sidebar.", "Navigation", ApiFamilies.Sidebar),
        new("signature", "Signature", "A signature that is drawn, typed or uploaded.", "Forms", ApiFamilies.Signature, Added: new(2026, 12, 31)),
        new("skeleton", "Skeleton", "A placeholder while content loads.", "Feedback", ApiFamilies.Skeleton),
        new("slider", "Slider", "Pick a value from a range.", "Forms", ApiFamilies.Slider),
        new("sortable", "Sortable", "Drag to reorder or swap items.", "Display", ApiFamilies.Sortable),
        new("spinner", "Spinner", "A loading indicator.", "Feedback", ApiFamilies.Spinner),
        new("stepper", "Stepper", "Numbered steps through a longer task.", "Navigation", ApiFamilies.Stepper, Added: new(2026, 12, 31)),
        new("switch", "Switch", "Toggle between on and off.", "Forms", ApiFamilies.Switch),
        new("table", "Table", "A virtualized data table.", "Display", ApiFamilies.Table),
        new("toc", "Table of Contents", "An on-this-page navigation rail.", "Navigation", ApiFamilies.TableOfContents),
        new("tabs", "Tabs", "Layered sections shown one at a time.", "Navigation", ApiFamilies.Tabs),
        new("theme-switcher", "Theme Switcher", "Light, dark, and system mode pickers.", "Utilities", ApiFamilies.ThemeSwitcher),
        new("toast", "Toast", "Imperative notification toasts.", "Feedback", null),
        new("toggle", "Toggle", "A two-state button.", "Forms", ApiFamilies.Toggle),
        new("toggle-group", "Toggle Group", "A set of toggle buttons.", "Forms", ApiFamilies.ToggleGroup),
        new("toolbar", "Toolbar", "Grouped controls in one tab stop.", "Forms", ApiFamilies.Toolbar),
        new("tooltip", "Tooltip", "A popup label on hover or focus.", "Overlays", ApiFamilies.Tooltip),
        new("tour", "Tour", "A guided walk through a page, and hotspots.", "Overlays", ApiFamilies.Tour, Added: new(2026, 12, 31)),
        new("trace", "Trace", "The steps an agent takes, as rows that expand.", "Display", ApiFamilies.Trace, Added: new(2026, 10, 30)),
        new("tree", "Tree", "A hierarchical tree view with drag and drop.", "Display", ApiFamilies.Tree),
        new("virtualizer", "Virtualizer", "Render only the items in view.", "Display", ApiFamilies.Virtualizer),
    ];

    /// <summary>The CSS utility families, in display order - the sidebar's third section.</summary>
    public static readonly UtilityEntry[] Utilities =
    [
        new("scrollbar", "Scrollbar", "Themed, opt-in scrollbars."),
        new("scroll-fade", "Scroll Fade", "Edge fades that follow the scroll."),
        new("shimmer", "Shimmer", "A highlight that sweeps across text."),
    ];

    /// <summary>The Registry section, in reading order - the landing page first.</summary>
    public static readonly RegistryEntry[] Registry =
    [
        new("", "Introduction", "What a registry is and how one is served."),
        new("getting-started", "Getting started", "From a component tree to a hosted registry."),
        new("author-a-component", "Author a component", "The file shape, the conventions, and the install - one worked example."),
        new("registry-json", "registry.json", "The manifest you edit: every field."),
        new("registry-item-json", "Item reference", "Every item type and what it installs."),
        new("examples", "Examples", "One manifest entry per kind of item."),
        new("namespaces", "Namespaces", "Recording a registry and installing from it."),
        new("authentication", "Authentication", "Private registries, tokens and headers."),
        new("repositories", "Repositories", "Installing straight from a public repository."),
        new("search", "Search", "Query, type and paging - server-side when the registry can."),
        new("trust", "Trust", "What installing runs, and the gates around it."),
        new("directory", "Get listed", "Publishing to the community page."),
    ];

    private static readonly Dictionary<string, int> _index =
        Components.Select((c, i) => (c.Slug, i)).ToDictionary(t => t.Slug, t => t.i);

    private static readonly Dictionary<string, int> _utilityIndex =
        Utilities.Select((u, i) => (u.Slug, i)).ToDictionary(t => t.Slug, t => t.i);

    private static readonly Dictionary<string, int> _registryIndex =
        Registry.Select((r, i) => (r.Slug, i)).ToDictionary(t => t.Slug, t => t.i);

    /// <summary>The registry page this slug belongs to (the empty slug is the landing page), or null.</summary>
    public static RegistryEntry? FindRegistry(string? slug) =>
        slug is not null && _registryIndex.TryGetValue(slug, out var i) ? Registry[i] : null;

    /// <summary>The registry page before <paramref name="slug"/>, or null at the start.</summary>
    public static RegistryEntry? PrevRegistry(string slug) =>
        _registryIndex.TryGetValue(slug, out var i) && i > 0 ? Registry[i - 1] : null;

    /// <summary>The registry page after <paramref name="slug"/>, or null at the end.</summary>
    public static RegistryEntry? NextRegistry(string slug) =>
        _registryIndex.TryGetValue(slug, out var i) && i < Registry.Length - 1 ? Registry[i + 1] : null;

    /// <summary>The utility family whose slug this is, or null.</summary>
    public static UtilityEntry? FindUtility(string? slug) =>
        slug is not null && _utilityIndex.TryGetValue(slug, out var i) ? Utilities[i] : null;

    /// <summary>The utility family before <paramref name="slug"/>, or null at the start.</summary>
    public static UtilityEntry? PrevUtility(string slug) =>
        _utilityIndex.TryGetValue(slug, out var i) && i > 0 ? Utilities[i - 1] : null;

    /// <summary>The utility family after <paramref name="slug"/>, or null at the end.</summary>
    public static UtilityEntry? NextUtility(string slug) =>
        _utilityIndex.TryGetValue(slug, out var i) && i < Utilities.Length - 1 ? Utilities[i + 1] : null;

    /// <summary>The component whose slug this is, or null.</summary>
    public static DocEntry? Find(string? slug) =>
        slug is not null && _index.TryGetValue(slug, out var i) ? Components[i] : null;

    /// <summary>The component before <paramref name="slug"/> in display order, or null at the start.</summary>
    public static DocEntry? Prev(string slug) =>
        _index.TryGetValue(slug, out var i) && i > 0 ? Components[i - 1] : null;

    /// <summary>The component after <paramref name="slug"/> in display order, or null at the end.</summary>
    public static DocEntry? Next(string slug) =>
        _index.TryGetValue(slug, out var i) && i < Components.Length - 1 ? Components[i + 1] : null;

    /// <summary>
    /// The pages before and after a base-relative <paramref name="path"/>, or null when the page is
    /// not part of a paged list. Components page through the component list and stay in the current
    /// mode (an API page pages to API pages, falling back to the doc page when a neighbor has none);
    /// the Utilities and Registry sections page through themselves. The footer cards and the arrows
    /// next to the page title both read this, so the two always agree.
    /// </summary>
    public static (PageLink? Prev, PageLink? Next)? Paging(string path)
    {
        // Trim the query AND the fragment - a hard refresh on a TOC-anchored URL
        // (/components/kbd#group) must still resolve the slug.
        var cut = path.IndexOfAny(['?', '#']);
        if (cut >= 0) path = path[..cut];
        var parts = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 2 || parts[0] != "docs") return null;

        if (parts.Length >= 3 && parts[1] == "components" && Find(parts[2]) is { } entry)
        {
            var isApi = parts.Length >= 4 && parts[3] == "api";
            return (Link(Prev(entry.Slug), isApi), Link(Next(entry.Slug), isApi));
        }
        if (parts.Length >= 3 && parts[1] == "utilities" && FindUtility(parts[2]) is { } utility)
            return (Link(PrevUtility(utility.Slug)), Link(NextUtility(utility.Slug)));
        // The Registry landing page is the section's first entry, so /docs/registry with no third
        // segment resolves to the empty slug.
        if (parts[1] == "registry" && FindRegistry(parts.Length >= 3 ? parts[2] : "") is { } registry)
            return (Link(PrevRegistry(registry.Slug)), Link(NextRegistry(registry.Slug)));
        return null;
    }

    private static PageLink? Link(DocEntry? e, bool isApi) =>
        e is null ? null : new(isApi ? e.ApiHref : e.DocHref, e.Label, e.Blurb);

    private static PageLink? Link(UtilityEntry? u) => u is null ? null : new(u.DocHref, u.Label, u.Blurb);

    private static PageLink? Link(RegistryEntry? r) => r is null ? null : new(r.DocHref, r.Label, r.Blurb);

    /// <summary>Only the components that have a dedicated API page (for the API Reference tab).</summary>
    public static IEnumerable<DocEntry> WithApi => Components.Where(c => c.HasApiPage);
}
