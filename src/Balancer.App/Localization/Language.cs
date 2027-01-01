using System.Globalization;

namespace Balancer.App.Localization;

/// <summary>A language of the interface. To add one, translate <c>Strings.resx</c> and add a line to <see cref="All"/>.</summary>
/// <param name="Code">The culture code, which is also the suffix of the resource file.</param>
/// <param name="Name">The name in the language itself.</param>
public sealed record Language(string Code, string Name)
{
    public static Language English { get; } = new("en", "English");

    public static IReadOnlyList<Language> All { get; } = [English, new("ru", "Русский")];

    /// <summary>Returns the saved language, then the Windows language, then English.</summary>
    public static Language Choose(string? savedCode, CultureInfo windowsCulture)
    {
        ArgumentNullException.ThrowIfNull(windowsCulture);
        return Find(savedCode) ?? Find(windowsCulture.TwoLetterISOLanguageName) ?? English;
    }

    private static Language? Find(string? code) => All.FirstOrDefault(l => string.Equals(l.Code, code, StringComparison.OrdinalIgnoreCase));
}
