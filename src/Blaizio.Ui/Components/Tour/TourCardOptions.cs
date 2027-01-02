namespace Blaizio.Ui;

/// <summary>What a <see cref="BzTour"/> tells its card.</summary>
internal sealed record TourCardOptions(
    bool ShowDots,
    bool ShowCount,
    bool ShowSkip,
    string Next,
    string Back,
    string Done,
    string Skip,
    Func<int, int, string> Count);
