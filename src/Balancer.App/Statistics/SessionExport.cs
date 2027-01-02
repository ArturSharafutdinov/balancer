using System.Globalization;
using System.Text;
using Balancer.App.Localization;
using Balancer.App.Overview;
using Balancer.Core.Sessions;
using Balancer.Core.Statistics;

namespace Balancer.App.Statistics;

/// <summary>Turns sessions into a table for a spreadsheet.</summary>
public static class SessionExport
{
    /// <summary>A spreadsheet needs the mark at the beginning to read names of games in any language.</summary>
    public static Encoding Encoding { get; } = new UTF8Encoding(encoderShouldEmitUTF8Identifier: true);

    /// <param name="sessions">All sessions, the oldest first. Launches shorter than a minute are left out, as everywhere.</param>
    /// <param name="now">The current time.</param>
    /// <param name="zone">The time zone of the user.</param>
    /// <param name="format">The regional settings of Windows, which spreadsheets use to read the file.</param>
    public static string Create(IEnumerable<Session> sessions, DateTimeOffset now, TimeZoneInfo zone, CultureInfo format)
    {
        ArgumentNullException.ThrowIfNull(format);
        Localizer texts = Localizer.Current;
        IEnumerable<string[]> rows = sessions.Select(session => session.ContinueUntil(now)).Where(session => !session.IsTooShort).Select(session => new[]
        {
            session.Game.DisplayName,
            Time(session.Start),
            session.IsRunning(now) ? "" : Time(session.LastSeen.Wall),
            session.Duration.TotalMinutes.ToString("0.#", format),
            OverviewViewModel.EndedBy(session, now),
        });
        string[] header = [texts["Session_Game"], texts["Session_Started"], texts["Export_Ended"], texts["Export_Minutes"], texts["Session_EndedBy"]];
        return CsvTable.Format([header, .. rows], format.TextInfo.ListSeparator);

        // Spreadsheets understand this format with any regional settings.
        string Time(DateTimeOffset moment) => TimeZoneInfo.ConvertTime(moment, zone).ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
    }
}
