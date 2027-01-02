namespace Blaizio;

/// <summary>State a <see cref="BaseTour"/> cascades to its parts. A new one is made on every render.</summary>
public sealed class TourContext
{
    private readonly BaseTour _root;

    internal TourContext(BaseTour root, bool open, int step, int count, BaseTourStep? current)
    {
        _root = root;
        Open = open;
        Step = step;
        Count = count;
        Current = current;
    }

    /// <summary>Whether the tour is running.</summary>
    public bool Open { get; }

    /// <summary>The current step, counted from 1.</summary>
    public int Step { get; }

    /// <summary>How many steps there are.</summary>
    public int Count { get; }

    /// <summary>The current step's own parameters.</summary>
    public BaseTourStep? Current { get; }

    /// <summary>Whether it is the first step.</summary>
    public bool IsFirst => Step <= 1;

    /// <summary>Whether it is the last step.</summary>
    public bool IsLast => Step >= Count;

    /// <summary>Go to the next step, or finish from the last one.</summary>
    public Task NextAsync() => _root.NextAsync();

    /// <summary>Go back one step.</summary>
    public Task PreviousAsync() => _root.PreviousAsync();

    /// <summary>Go to a step.</summary>
    public Task GoToAsync(int step) => _root.GoToAsync(step);

    /// <summary>Leave the tour early.</summary>
    public Task SkipAsync() => _root.CloseAsync(TourCloseReason.Skipped);

    /// <summary>The id the element with the step's title has to carry: it names the card.</summary>
    public string TitleId => $"{_root.Id}-title";

    /// <summary>The id the element with the step's text has to carry: it describes the card.</summary>
    public string DescriptionId => $"{_root.Id}-description";

    internal BaseTour Root => _root;
}
