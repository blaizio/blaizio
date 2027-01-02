namespace Blaizio;

/// <summary>
/// Raised by a <see cref="BaseStepper"/> before it leaves a step. Call <see cref="PreventDefault"/>
/// to stay, for example when the step's form is not valid. The handler may be asynchronous: the
/// stepper waits for it.
/// </summary>
/// <param name="from">The step being left.</param>
/// <param name="to">The step being entered; one past the last step when the stepper finishes.</param>
/// <param name="finishing">Whether the last step is being completed.</param>
public sealed class StepperChangingEvent(int from, int to, bool finishing)
{
    /// <summary>The step being left.</summary>
    public int From { get; } = from;

    /// <summary>The step being entered; one past the last step when <see cref="Finishing"/>.</summary>
    public int To { get; } = to;

    /// <summary>Whether the last step is being completed.</summary>
    public bool Finishing { get; } = finishing;

    /// <summary>Whether the move goes toward the end. Going back rarely needs a check.</summary>
    public bool Forward => To > From;

    /// <summary>True once <see cref="PreventDefault"/> was called.</summary>
    public bool DefaultPrevented { get; private set; }

    /// <summary>Stay on the current step.</summary>
    public void PreventDefault() => DefaultPrevented = true;
}
