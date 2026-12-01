using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using Xunit;

namespace Blaizio.Base.Tests;

/// <summary>
/// The focus scope's script calls back into .NET twice: its constructor asks HandleOpenAutoFocus,
/// and its dispose() asks HandleCloseAutoFocus and waits for the answer. A scope removed while its
/// script instance is still on the way (a submenu the pointer crossed) gets that instance late and
/// releases it, so both calls arrive after DisposeAsync. They must find the reference alive: a
/// server circuit without DetailedErrors hides the disposed-reference failure from the script's
/// guard, the failure came back through the release, and the circuit ended.
/// </summary>
public class FocusScopeDisposeTests : BunitContext
{
    private const string Factory = "createFocusScope";

    private void UseRuntime(Func<string, object?[], Task<object?>?> handler) =>
        Services.AddSingleton<IJSRuntime>(new FakeJsObject { Handler = handler });

    private static Func<string, object?[], Task<object?>?> Imports(Task<object?> module) =>
        (id, _) => id == "import" ? module : null;

    private IRenderedComponent<BaseFocusScope> RenderScope(Action onOpen, Action onClose) =>
        Render<BaseFocusScope>(p => p
            .Add(x => x.OnOpenAutoFocus, EventCallback.Factory.Create<FocusScopeEvent>(this, _ => onOpen()))
            .Add(x => x.OnCloseAutoFocus, EventCallback.Factory.Create<FocusScopeEvent>(this, _ => onClose())));

    [Fact]
    public async Task A_scope_removed_before_its_script_arrives_answers_the_late_instance_without_asking_the_app()
    {
        var asked = 0;
        var create = new TaskCompletionSource<object?>();
        DotNetObjectReference<BaseFocusScope>? selfRef = null;
        var module = new FakeJsObject
        {
            Handler = (id, args) =>
            {
                if (id != Factory) return null;
                selfRef = (DotNetObjectReference<BaseFocusScope>)args[1]!;
                return create.Task;
            },
        };
        UseRuntime(Imports(Task.FromResult<object?>(module)));

        RenderScope(() => asked++, () => asked++);
        await WaitUntil(() => selfRef is not null);
        await DisposeComponentsAsync();

        // The instance lands late. As the script does: the constructor asked the opening question
        // on its way here, and dispose() asks the closing one before it answers.
        var answers = new List<bool>();
        var instance = new FakeJsObject
        {
            Handler = (id, _) => id == "dispose" ? AskBoth(selfRef!, answers) : null,
        };
        create.SetResult(instance);

        await WaitUntil(() => instance.Calls.Contains("DisposeAsync"));
        Assert.Equal(["dispose", "DisposeAsync"], instance.Calls);
        Assert.Equal([false, false], answers); // both calls found the reference alive
        Assert.Equal(0, asked);                // and neither reached the app
        await WaitUntil(() => IsDisposed(selfRef!));
    }

    [Fact]
    public async Task A_scope_removed_during_the_import_creates_nothing()
    {
        var import = new TaskCompletionSource<object?>();
        var module = new FakeJsObject();
        UseRuntime(Imports(import.Task));

        RenderScope(() => { }, () => { });
        await DisposeComponentsAsync();
        import.SetResult(module);

        await Settle();
        Assert.Empty(module.Calls);
    }

    [Fact]
    public async Task A_scope_removed_after_it_opened_asks_the_app_before_it_gives_focus_back()
    {
        var closed = 0;
        DotNetObjectReference<BaseFocusScope>? selfRef = null;
        var answers = new List<bool>();
        var instance = new FakeJsObject();
        instance.Handler = (id, _) => id == "dispose" ? AskClose(selfRef!, answers) : null;
        var module = new FakeJsObject
        {
            Handler = (id, args) =>
            {
                if (id != Factory) return null;
                selfRef = (DotNetObjectReference<BaseFocusScope>)args[1]!;
                return Task.FromResult<object?>(instance);
            },
        };
        UseRuntime(Imports(Task.FromResult<object?>(module)));

        RenderScope(() => { }, () => closed++);
        await WaitUntil(() => selfRef is not null);
        await Settle(); // the instance is attached
        await DisposeComponentsAsync();

        await WaitUntil(() => instance.Calls.Contains("DisposeAsync"));
        Assert.Equal([false], answers);
        Assert.Equal(1, closed);
        await WaitUntil(() => IsDisposed(selfRef!));
    }

    private static async Task<object?> AskBoth(DotNetObjectReference<BaseFocusScope> selfRef, List<bool> answers)
    {
        answers.Add(await selfRef.Value.HandleOpenAutoFocus());
        answers.Add(await selfRef.Value.HandleCloseAutoFocus());
        return null;
    }

    private static async Task<object?> AskClose(DotNetObjectReference<BaseFocusScope> selfRef, List<bool> answers)
    {
        answers.Add(await selfRef.Value.HandleCloseAutoFocus());
        return null;
    }

    // Value throws once the reference is disposed, which is what the dispatcher's lookup does too.
    private static bool IsDisposed(DotNetObjectReference<BaseFocusScope> selfRef)
    {
        try
        {
            _ = selfRef.Value;
            return false;
        }
        catch (ObjectDisposedException)
        {
            return true;
        }
    }

    // Continuations hop through the renderer's dispatcher; give them a few turns to run.
    private static async Task Settle()
    {
        for (var i = 0; i < 20; i++) await Task.Delay(5);
    }

    private static async Task WaitUntil(Func<bool> condition)
    {
        for (var i = 0; i < 400 && !condition(); i++) await Task.Delay(5);
        Assert.True(condition(), "Timed out waiting for the script call.");
    }

    /// <summary>Stands in for the runtime and the script objects it returns, and records the calls.</summary>
    private sealed class FakeJsObject : IJSObjectReference, IJSRuntime
    {
        public List<string> Calls { get; } = [];
        public Func<string, object?[], Task<object?>?>? Handler { get; set; }

        public async ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args)
        {
            Calls.Add(identifier);
            var task = Handler?.Invoke(identifier, args ?? []);
            return task is null ? default! : (TValue)(await task)!;
        }

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args) =>
            InvokeAsync<TValue>(identifier, args);

        public ValueTask DisposeAsync()
        {
            Calls.Add("DisposeAsync");
            return ValueTask.CompletedTask;
        }
    }
}
