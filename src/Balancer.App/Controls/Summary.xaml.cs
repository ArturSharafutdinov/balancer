using System.Windows.Controls;
using Balancer.App.Localization;

namespace Balancer.App.Controls;

/// <summary>A number at the top right of a page.</summary>
/// <param name="Name">What the number means.</param>
/// <param name="Value">The number.</param>
/// <param name="Note">What to compare it with.</param>
/// <param name="Share">How full the bar under the number is, from 0 to 1, or null without a bar.</param>
public sealed record Figure(string Name, string Value, string Note, double? Share = null);

/// <summary>The top of a page: the most important time and a few numbers.</summary>
/// <param name="Time">The time in large digits. Empty if there is nothing to count.</param>
/// <param name="Caption">What the time means.</param>
/// <param name="Note">An explanation under the caption, or null.</param>
/// <param name="Figures">The numbers.</param>
public sealed record SummaryContent(IReadOnlyList<DurationPart> Time, string Caption, string? Note, IReadOnlyList<Figure> Figures)
{
    /// <summary>The time and the caption together, for screen readers.</summary>
    public string Text => string.Join(" ", [.. Time.Select(part => $"{part.Number} {part.Unit}"), Caption]);

    /// <summary>What a page shows if the database could not be read.</summary>
    public static SummaryContent NotRead => new([], Localizer.Current["History_NotRead"], Localizer.Current["History_NotReadNote"], []);
}

public partial class Summary : UserControl
{
    public Summary() => InitializeComponent();
}
