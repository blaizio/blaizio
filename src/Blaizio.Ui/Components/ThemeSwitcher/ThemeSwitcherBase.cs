using Blaizio;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace Blaizio.Ui;

/// <summary>
/// Shared plumbing for the theme switcher components (<c>BzThemeSwitcher</c>, <c>BzThemeMenu</c>,
/// <c>BzThemeToggle</c>): binds the scoped <see cref="IThemeService"/> (localStorage persistence;
/// the pre-paint counterpart is Blaizio.Base's <c>dist/boot.js</c>) behind two rendered states.
/// Every switcher on the page subscribes to the service's change notifications, so a theme set
/// anywhere - another switcher, <see cref="IThemeService.SetThemeAsync"/> from app code, or the OS
/// flipping while in system mode - re-renders them all in step.
/// <para>
/// A switcher starts from what the service last saw (<see cref="IThemeService.LastKnownTheme"/>),
/// so one that is created late - a theme menu inside a dropdown, built each time the dropdown
/// opens - shows the right choice in its first frame. Until anything is known
/// (<see cref="IsKnown"/> is false: the first control of the session, a prerendered page) no
/// choice is marked, instead of marking "system" and moving the mark a moment later.
/// </para>
/// </summary>
public abstract class ThemeSwitcherBase : ComponentBase, IDisposable
{
    [Inject] protected IThemeService ThemeService { get; set; } = default!;

    /// <summary>The persisted preference: <c>"light"</c>, <c>"dark"</c> or <c>"system"</c>. Read it with <see cref="IsKnown"/>: before that it is a placeholder.</summary>
    protected string Theme { get; private set; } = "system";

    /// <summary>What is on screen right now: <c>"light"</c> or <c>"dark"</c> (system resolved against the OS). Read it with <see cref="IsKnown"/>: before that it is a placeholder.</summary>
    protected string Resolved { get; private set; } = "light";

    /// <summary>
    /// Whether <see cref="Theme"/> and <see cref="Resolved"/> hold what the browser has: taken
    /// from the service's memory when the control is created, else true once the browser has
    /// answered. While false a control marks no choice.
    /// </summary>
    protected bool IsKnown { get; private set; }

    /// <summary>Whether <paramref name="theme"/> is the known preference. False for every choice until <see cref="IsKnown"/>.</summary>
    protected bool IsActive(string theme) => IsKnown && Theme == theme;

    // Counts the changes reported by the service, to tell a read that a change has overtaken.
    private int _changes;

    protected override void OnInitialized()
    {
        // From the start, not after the first render: a change reported in between is not lost.
        ThemeService.ThemeChanged += OnThemeChanged;

        if (ThemeService.LastKnownTheme is { } theme && ThemeService.LastKnownResolvedTheme is { } resolved)
        {
            Theme = theme;
            Resolved = resolved;
            IsKnown = true;
        }
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (!firstRender) return;
        try
        {
            // Asked also when the service remembered a theme: a change it was not told about
            // (another tab, a script writing the stored value) is caught here.
            var changes = _changes;
            var theme = await ThemeService.GetThemeAsync();
            var resolved = await ThemeService.GetResolvedThemeAsync();

            // A change reported while the browser was answering is newer than the answer.
            if (changes != _changes) return;
            if (IsKnown && theme == Theme && resolved == Resolved) return;

            Theme = theme;
            Resolved = resolved;
            IsKnown = true;
            StateHasChanged();
        }
        catch (JSDisconnectedException)
        {
            // Circuit gone before the service was wired.
        }
    }

    /// <summary>Applies and persists a preference. State updates arrive back through the change event.</summary>
    protected async Task SetThemeAsync(string theme)
    {
        try
        {
            await ThemeService.SetThemeAsync(theme);
        }
        catch (JSDisconnectedException)
        {
            // Circuit gone - nothing to apply to.
        }
    }

    // Invoked by IThemeService on every theme change (this switcher's or anyone else's).
    private void OnThemeChanged(ThemeChangedEventArgs args)
    {
        _changes++;
        Theme = args.Theme;
        Resolved = args.Resolved;
        IsKnown = true;
        _ = InvokeAsync(StateHasChanged);
    }

    public void Dispose() => ThemeService.ThemeChanged -= OnThemeChanged;
}
