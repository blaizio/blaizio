namespace Blaizio;

/// <summary>Why a <see cref="BaseTour"/> closed.</summary>
public enum TourCloseReason
{
    /// <summary>The visitor went past the last step.</summary>
    Finished,

    /// <summary>The visitor left early: the skip button, Escape, or a press outside where that closes.</summary>
    Skipped,
}
