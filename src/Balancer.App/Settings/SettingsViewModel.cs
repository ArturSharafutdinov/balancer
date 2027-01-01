using System.Reflection;
using Balancer.App.Localization;

namespace Balancer.App.Settings;

public sealed class SettingsViewModel(string preferencesPath)
{
    public static IReadOnlyList<Language> Languages => Language.All;

    public static string Version { get; } = typeof(SettingsViewModel).Assembly.GetCustomAttribute<AssemblyFileVersionAttribute>() is { } file
        ? System.Version.Parse(file.Version).ToString(2)
        : "";

    /// <summary>The language of the interface. A change is visible and saved at once.</summary>
    public Language SelectedLanguage
    {
        get => Localizer.Current.Language;
        set
        {
            if (value is null || value == Localizer.Current.Language)
            {
                return;
            }

            Localizer.Current.Language = value;
            (Preferences.Load(preferencesPath) with { Language = value.Code }).Save(preferencesPath);
        }
    }
}
