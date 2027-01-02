namespace Blaizio;

/// <summary>What a <see cref="BaseStepperItem"/> cascades to the parts inside it.</summary>
/// <param name="Step">The step's number, counted from 1.</param>
/// <param name="State">Where the step stands.</param>
/// <param name="Disabled">Whether the step itself is disabled.</param>
/// <param name="IsLast">Whether it is the last step.</param>
/// <param name="Passed">Whether the stepper is past it, whatever <paramref name="State"/> says.</param>
public sealed record StepperItemContext(int Step, StepperState State, bool Disabled, bool IsLast, bool Passed);
