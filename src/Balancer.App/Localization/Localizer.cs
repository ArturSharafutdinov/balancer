using System.ComponentModel;
using System.Globalization;
using System.Resources;
using System.Windows.Data;
using System.Windows.Markup;

namespace Balancer.App.Localization;

/// <summary>A number of a duration with its unit, for texts where the number is larger: "40" and "min".</summary>
public sealed record DurationPart(string Number, string Unit);

/// <summary>Gives texts in the chosen language. Bindings made by <see cref="TextExtension"/> update when it changes.</summary>
public sealed class Localizer : INotifyPropertyChanged
{
    public static ResourceManager Strings { get; } = new("Balancer.App.Localization.Strings", typeof(Localizer).Assembly);

    public static Localizer Current { get; } = new();

    private Language _language = Language.English;

    public event PropertyChangedEventHandler? PropertyChanged;

    public Language Language
    {
        get => _language;
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            _language = value;
            Culture = CultureInfo.GetCultureInfo(value.Code);
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Language)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(Binding.IndexerName));
        }
    }

    public CultureInfo Culture { get; private set; } = CultureInfo.GetCultureInfo(Language.English.Code);

    public string this[string key] => Strings.GetString(key, Culture) ?? throw new ArgumentException($"There is no text '{key}'.", nameof(key));

    public string Format(string key, params object[] values) => string.Format(Culture, this[key], values);

    /// <summary>Formats a duration as "2 h 40 min". Seconds are dropped.</summary>
    public string Duration(TimeSpan duration)
    {
        int hours = (int)duration.TotalHours, minutes = duration.Minutes;
        string minutesText = Format("Duration_Minutes", minutes);
        return hours == 0 ? minutesText : Format("Duration_Hours", hours) + (minutes == 0 ? "" : " " + minutesText);
    }

    /// <summary>Divides a duration into numbers and units. Seconds are dropped.</summary>
    /// <param name="duration">The duration.</param>
    /// <param name="withDays">Whether to show 52 hours as two days and four hours.</param>
    public IReadOnlyList<DurationPart> DurationParts(TimeSpan duration, bool withDays = false)
    {
        int days = withDays ? duration.Days : 0, hours = (int)duration.TotalHours - (days * 24);
        (string Key, int Number)[] parts = [("Duration_Days", days), ("Duration_Hours", hours), ("Duration_Minutes", days > 0 ? 0 : duration.Minutes)];
        // Zero is shown only if there is nothing else.
        IEnumerable<(string Key, int Number)> shown = parts.Where(part => part.Number > 0).DefaultIfEmpty(parts[^1]);
        return [.. shown.Select(part => Format(part.Key, part.Number).Split(' ', 2)).Select(text => new DurationPart(text[0], text[1]))];
    }

    /// <summary>Formats the time of day of a moment: "09:05", "18:30".</summary>
    public static string Time(DateTime time) => Clock(time.TimeOfDay);

    /// <summary>Formats a time of day. All times have the same width: "06:00", "18:30".</summary>
    public static string Clock(TimeSpan time) => DateTime.MinValue.Add(time).ToString("HH:mm", CultureInfo.InvariantCulture);

    /// <summary>Starts a text with a capital letter. In Russian the names of days are written in lower case.</summary>
    public string Capitalize(string text) => text.Length == 0 ? text : char.ToUpper(text[0], Culture) + text[1..];
}

/// <summary>Binds a property to a text: <c>Text="{l:Text Warning_Hide}"</c>.</summary>
[MarkupExtensionReturnType(typeof(object))]
public sealed class TextExtension(string key) : MarkupExtension
{
    [ConstructorArgument("key")]
    public string Key { get; } = key;

    public override object ProvideValue(IServiceProvider serviceProvider) =>
        new Binding($"[{Key}]") { Source = Localizer.Current, Mode = BindingMode.OneWay }.ProvideValue(serviceProvider);
}
