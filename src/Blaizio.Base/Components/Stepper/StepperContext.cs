namespace Blaizio;

/// <summary>State a <see cref="BaseStepper"/> cascades to its parts. A new one is made on every render.</summary>
public sealed class StepperContext
{
    private readonly BaseStepper _root;

    internal StepperContext(BaseStepper root, int value, int count, Orientation orientation, bool linear, bool disabled, bool busy)
    {
        _root = root;
        Value = value;
        Count = count;
        Orientation = orientation;
        Linear = linear;
        Disabled = disabled;
        Busy = busy;
    }

    /// <summary>The current step, counted from 1; one past <see cref="Count"/> once finished.</summary>
    public int Value { get; }

    /// <summary>How many steps there are.</summary>
    public int Count { get; }

    /// <summary>The axis the steps are laid out along.</summary>
    public Orientation Orientation { get; }

    /// <summary>Whether a step opens only after the ones before it.</summary>
    public bool Linear { get; }

    /// <summary>Whether the whole stepper is disabled.</summary>
    public bool Disabled { get; }

    /// <summary>Whether a move is waiting for its <see cref="BaseStepper.OnValueChanging"/> handler.</summary>
    public bool Busy { get; }

    /// <summary>Whether every step is done.</summary>
    public bool Finished => Count > 0 && Value > Count;

    /// <summary>Whether the current step is the last one.</summary>
    public bool IsLast => Count > 0 && Value == Count;

    /// <summary>Whether <see cref="PreviousAsync"/> would do anything.</summary>
    public bool CanGoBack => !Disabled && !Busy && !Finished && Value > 1;

    /// <summary>Whether <see cref="NextAsync"/> would do anything.</summary>
    public bool CanGoForward => !Disabled && !Busy && Count > 0 && !Finished;

    /// <summary>Whether pressing <paramref name="step"/> in the list may open it.</summary>
    public bool CanOpen(int step) => !Disabled && !Finished && (!Linear || step <= Value);

    /// <summary>Where <paramref name="step"/> stands, going by the position alone.</summary>
    public StepperState StateOf(int step) =>
        step < Value ? StepperState.Completed : step == Value ? StepperState.Current : StepperState.Upcoming;

    /// <summary>Go to a step.</summary>
    public Task GoToAsync(int step) => _root.GoToAsync(step);

    /// <summary>Go to the next step, or finish from the last one.</summary>
    public Task NextAsync() => _root.NextAsync();

    /// <summary>Go back one step.</summary>
    public Task PreviousAsync() => _root.PreviousAsync();

    internal string TriggerId(int step) => $"{_root.BaseId}-trigger-{step}";

    internal string ContentId(int step) => $"{_root.BaseId}-content-{step}";

    internal bool HasTrigger(int step) => _root.HasTrigger(step);

    internal bool HasContent(int step) => _root.HasContent(step);

    internal BaseStepper Root => _root;
}
