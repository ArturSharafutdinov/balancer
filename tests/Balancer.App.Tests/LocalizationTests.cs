using System.Collections;
using System.Globalization;
using System.Resources;
using System.Text.RegularExpressions;
using Balancer.App.Localization;

namespace Balancer.App.Tests;

public partial class LocalizationTests
{
    public static TheoryData<string> Translations => [.. Language.All.Where(l => l != Language.English).Select(l => l.Code)];

    [Theory]
    [MemberData(nameof(Translations))]
    public void Translation_HasEveryTextWithSamePlaceholders(string code)
    {
        Dictionary<string, string> english = Read(CultureInfo.InvariantCulture), translation = Read(CultureInfo.GetCultureInfo(code));

        Assert.Equal(english.Keys.Order(), translation.Keys.Order());
        Assert.All(english, text =>
        {
            Assert.False(string.IsNullOrWhiteSpace(translation[text.Key]), text.Key);
            Assert.Equal(Placeholders(text.Value), Placeholders(translation[text.Key]));
        });
    }

    [Theory]
    [InlineData("ru", "en-US", "ru")]
    [InlineData(null, "ru-RU", "ru")]
    [InlineData("xx", "ru-RU", "ru")]
    [InlineData(null, "de-DE", "en")]
    public void Choose_PrefersSavedThenWindowsThenEnglish(string? saved, string windows, string expected)
    {
        Assert.Equal(expected, Language.Choose(saved, CultureInfo.GetCultureInfo(windows)).Code);
    }

    [Theory]
    [InlineData("en", 160, "2 h 40 min")]
    [InlineData("en", 180, "3 h")]
    [InlineData("en", 0, "0 min")]
    [InlineData("ru", 160, "2 ч 40 мин")]
    public void Duration_IsShort(string code, int minutes, string expected)
    {
        Localizer localizer = new() { Language = Language.All.Single(l => l.Code == code) };

        Assert.Equal(expected, localizer.Duration(TimeSpan.FromMinutes(minutes)));
    }

    [Fact]
    public void Language_ChangeUpdatesBoundTexts()
    {
        Localizer localizer = new();
        List<string?> changed = [];
        localizer.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        localizer.Language = Language.All.Single(l => l.Code == "ru");

        Assert.Equal("Скрыть", localizer["Warning_Hide"]);
        Assert.Contains("Item[]", changed);
    }

    private static Dictionary<string, string> Read(CultureInfo culture)
    {
        ResourceSet set = Localizer.Strings.GetResourceSet(culture, createIfNotExists: true, tryParents: false)
            ?? throw new InvalidOperationException($"There is no translation for '{culture.Name}'.");
        return set.Cast<DictionaryEntry>().ToDictionary(e => (string)e.Key, e => (string)e.Value!);
    }

    private static IEnumerable<string> Placeholders(string text) => Placeholder().Matches(text).Select(m => m.Value).Order();

    [GeneratedRegex(@"\{\d\}")]
    private static partial Regex Placeholder();
}
