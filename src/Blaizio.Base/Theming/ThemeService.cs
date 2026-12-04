using Microsoft.JSInterop;

namespace Blaizio;

/// <inheritdoc cref="IThemeService"/>
public sealed class ThemeService(IJSRuntime js) : IThemeService, IAsyncDisposable, IDisposable
{
    private const string ModulePath = "./_content/blaizio.base/dist/theme.js";
    // The readings alone: importing it does not start following the OS preference.
    private const string StateModulePath = "./_content/blaizio.base/dist/themeState.js";

    private Task<IJSObjectReference>? _moduleTask;
    private DotNetObjectReference<ThemeService>? _selfRef;
    private int _watchId;
    private Task? _primeTask;

    /// <inheritdoc/>
    public event Action<ThemeChangedEventArgs>? ThemeChanged;

    /// <inheritdoc/>
    public string? LastKnownTheme { get; private set; }

    /// <inheritdoc/>
    public string? LastKnownResolvedTheme { get; private set; }

    /// <inheritdoc/>
    public async ValueTask<string> GetThemeAsync() =>
        LastKnownTheme = await (await Module()).InvokeAsync<string>("getTheme");

    /// <inheritdoc/>
    public async ValueTask<string> GetResolvedThemeAsync() =>
        LastKnownResolvedTheme = await (await Module()).InvokeAsync<string>("getResolvedTheme");

    /// <summary>
    /// <see cref="PrimeAsync()"/> on the theme service of <paramref name="services"/>, when it is
    /// this one. For the hosts an app places once at its root (the toast and dialog providers).
    /// </summary>
    internal static Task PrimeAsync(IServiceProvider services) =>
        services.GetService(typeof(IThemeService)) is ThemeService themes ? themes.PrimeAsync() : Task.CompletedTask;

    /// <summary>
    /// Reads the theme once, so <see cref="LastKnownTheme"/> and
    /// <see cref="LastKnownResolvedTheme"/> are there before the first theme control appears: a
    /// theme menu inside a dropdown is created when the dropdown opens, and with nothing
    /// remembered its first opening has to wait for the browser. One call for every caller;
    /// never throws, since it only saves a later read.
    /// </summary>
    /// <remarks>
    /// A reading only, through <c>themeState.js</c>: no watcher, and the page does not start
    /// following the OS preference. An app that has a Blaizio provider but manages its own
    /// <c>dark</c> class is left alone.
    /// </remarks>
    internal Task PrimeAsync() => _primeTask ??= PrimeCoreAsync();

    private async Task PrimeCoreAsync()
    {
        if (LastKnownTheme is not null && LastKnownResolvedTheme is not null) return;

        try
        {
            var module = await JsModules.ImportAsync(js, StateModulePath);
            if (await module.InvokeAsync<string[]?>("getThemeState") is not [{ } theme, { } resolved]) return;

            // A read or a change that came in while this was on its way is newer: it stays.
            LastKnownTheme ??= theme;
            LastKnownResolvedTheme ??= resolved;
        }
        catch (Exception)
        {
            // Not there yet, or gone, or a host with no script: the first control reads for itself.
        }
    }

    /// <inheritdoc/>
    public async ValueTask SetThemeAsync(string theme) =>
        await (await Module()).InvokeVoidAsync("setTheme", theme);

    /// <inheritdoc/>
    public async ValueTask<string> GetStyleAsync() =>
        await (await Module()).InvokeAsync<string>("getStyle");

    /// <inheritdoc/>
    public async ValueTask SetStyleAsync(string style)
    {
        ArgumentException.ThrowIfNullOrEmpty(style);
        await (await Module()).InvokeVoidAsync("setStyle", style);
    }

    /// <inheritdoc/>
    public async ValueTask<string> GetPresetAsync() =>
        await (await Module()).InvokeAsync<string>("getPreset");

    /// <inheritdoc/>
    public async ValueTask SetPresetAsync(string preset)
    {
        ArgumentException.ThrowIfNullOrEmpty(preset);
        await (await Module()).InvokeVoidAsync("setPreset", preset);
    }

    /// <inheritdoc/>
    public async ValueTask<Direction> GetDirectionAsync() =>
        await (await Module()).InvokeAsync<string>("getDir") == "rtl" ? Direction.Rtl : Direction.Ltr;

    /// <inheritdoc/>
    public async ValueTask SetDirectionAsync(Direction direction) =>
        await (await Module()).InvokeVoidAsync("setDir", direction.ToAttribute());

    /// <inheritdoc/>
    public async ValueTask<string> GetChartAsync() =>
        await (await Module()).InvokeAsync<string>("getChart");

    /// <inheritdoc/>
    public async ValueTask SetChartAsync(string chart)
    {
        ArgumentException.ThrowIfNullOrEmpty(chart);
        await (await Module()).InvokeVoidAsync("setChart", chart);
    }

    /// <inheritdoc/>
    public async ValueTask<string> GetRadiusAsync() =>
        await (await Module()).InvokeAsync<string>("getRadius");

    /// <inheritdoc/>
    public async ValueTask SetRadiusAsync(string radius)
    {
        ArgumentException.ThrowIfNullOrEmpty(radius);
        await (await Module()).InvokeVoidAsync("setRadius", radius);
    }

    /// <inheritdoc/>
    public async ValueTask<string> GetFontAsync() =>
        await (await Module()).InvokeAsync<string>("getFont");

    /// <inheritdoc/>
    public async ValueTask SetFontAsync(string font)
    {
        ArgumentException.ThrowIfNullOrEmpty(font);
        await (await Module()).InvokeVoidAsync("setFont", font);
    }

    /// <inheritdoc/>
    public async ValueTask<string> GetHeadingAsync() =>
        await (await Module()).InvokeAsync<string>("getHeading");

    /// <inheritdoc/>
    public async ValueTask SetHeadingAsync(string heading)
    {
        ArgumentException.ThrowIfNullOrEmpty(heading);
        await (await Module()).InvokeVoidAsync("setHeading", heading);
    }

    /// <summary>Invoked from JS on every theme change (this service's, a switcher's, or an OS flip).</summary>
    [JSInvokable]
    public Task OnThemeChangedAsync(string theme, string resolved)
    {
        // Remembered before anyone is told: a control created by a handler starts from the new one.
        LastKnownTheme = theme;
        LastKnownResolvedTheme = resolved;
        ThemeChanged?.Invoke(new ThemeChangedEventArgs(theme, resolved));
        return Task.CompletedTask;
    }

    // One import per scope, shared by every caller; the watcher is wired alongside so ThemeChanged
    // fires from the first use on. The task is cached (not the reference) so concurrent first calls
    // await the same import instead of racing a second one.
    // A failed attempt is not cached: the next call imports again instead of rethrowing it.
    private Task<IJSObjectReference> Module()
    {
        if (_moduleTask is { IsFaulted: true } or { IsCanceled: true })
        {
            _selfRef?.Dispose();
            _selfRef = null;
            _moduleTask = null;
        }

        return _moduleTask ??= ImportAndWatch();
    }

    private async Task<IJSObjectReference> ImportAndWatch()
    {
        var module = await js.InvokeAsync<IJSObjectReference>("import", ModulePath);
        _selfRef = DotNetObjectReference.Create(this);
        _watchId = await module.InvokeAsync<int>("watchTheme", _selfRef);
        return module;
    }

    /// <summary>
    /// For a container that is disposed synchronously (a test host): lets go of the reference
    /// the script calls back through. The watcher and the module are the page's, and a page
    /// whose container goes this way is going with it. A real host disposes asynchronously and
    /// takes <see cref="DisposeAsync"/>.
    /// </summary>
    /// <remarks>
    /// The service used to be created only when something asked for the theme. The root hosts
    /// now ask at startup, so every container that renders one holds a theme service, and one
    /// that only disposes asynchronously would make a synchronous dispose of that container throw.
    /// </remarks>
    public void Dispose() => _selfRef?.Dispose();

    public async ValueTask DisposeAsync()
    {
        try
        {
            if (_moduleTask is { IsCompletedSuccessfully: true })
            {
                var module = _moduleTask.Result;
                if (_watchId != 0) await module.InvokeVoidAsync("unwatchTheme", _watchId);
                await module.DisposeAsync();
            }
        }
        catch (JSDisconnectedException)
        {
            // Circuit already gone - nothing to clean up.
        }
        finally
        {
            _selfRef?.Dispose();
        }
    }
}
