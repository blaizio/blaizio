namespace Blaizio;

/// <summary>Where one step of a <see cref="BaseStepper"/> stands.</summary>
public enum StepperState
{
    /// <summary>Not reached yet.</summary>
    Upcoming,

    /// <summary>The step the user is on.</summary>
    Current,

    /// <summary>Done.</summary>
    Completed,

    /// <summary>Needs attention: something in it is missing or wrong.</summary>
    Error,

    /// <summary>Work is going on in it, such as a check on the server.</summary>
    Loading,
}

/// <summary>The <c>data-state</c> values of a step.</summary>
public static class StepperStateExtensions
{
    /// <summary>The value the parts of a step carry in <c>data-state</c>.</summary>
    public static string ToAttribute(this StepperState state) => state switch
    {
        StepperState.Current => "current",
        StepperState.Completed => "completed",
        StepperState.Error => "error",
        StepperState.Loading => "loading",
        _ => "upcoming",
    };
}
