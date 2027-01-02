using System.Text;

namespace Balancer.Core.Statistics;

/// <summary>Writes a table as CSV.</summary>
public static class CsvTable
{
    /// <param name="rows">The rows with the same number of cells. The first one is usually the header.</param>
    /// <param name="separator">What stands between the cells. Spreadsheets expect the one from the regional settings of Windows.</param>
    public static string Format(IEnumerable<IReadOnlyList<string>> rows, string separator)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentException.ThrowIfNullOrEmpty(separator);
        StringBuilder text = new();
        foreach (IReadOnlyList<string> row in rows)
        {
            text.AppendJoin(separator, row.Select(cell => Escape(cell, separator))).Append("\r\n");
        }

        return text.ToString();
    }

    private static string Escape(string cell, string separator) =>
        cell.Contains(separator, StringComparison.Ordinal) || cell.AsSpan().ContainsAny('"', '\r', '\n')
            ? $"\"{cell.Replace("\"", "\"\"", StringComparison.Ordinal)}\""
            : cell;
}
