using System.IO;
using Balancer.App.Localization;
using Balancer.App.Overview;
using Balancer.App.Settings;
using Microsoft.Win32;

namespace Balancer.App.Tests;

/// <summary>A temporary key stands in for the one of Windows, so the autostart of the real Steam stays as it is.</summary>
public sealed class SteamOfferTests : IDisposable
{
    private readonly string _root = $@"Software\Balancer.Tests\{Guid.NewGuid():N}";
    private readonly string _folder = Directory.CreateTempSubdirectory("balancer-tests-").FullName;
    private readonly SteamAutostart _steam;

    public SteamOfferTests()
    {
        _steam = new SteamAutostart(_root);
        using RegistryKey run = Registry.CurrentUser.CreateSubKey($@"{_root}\Run");
        run.SetValue("Steam", "\"C:\\Steam\\steam.exe\" -silent");
    }

    private string FilePath => Path.Combine(_folder, "app.json");

    public void Dispose()
    {
        Localizer.Current.Language = Language.English;
        Registry.CurrentUser.DeleteSubKeyTree(_root, throwOnMissingSubKey: false);
        Directory.Delete(_folder, recursive: true);
    }

    [Theory]
    [InlineData(null, true)]
    [InlineData(new byte[] { 2, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 }, true)]
    [InlineData(new byte[] { 6, 0, 0, 0 }, true)]
    [InlineData(new byte[] { 3, 0, 0, 0, 0x9A, 0x0A, 0x9E, 0x23, 0xE4, 0x93, 0xDD, 1 }, false)]
    [InlineData(new byte[0], true)]
    public void Autostart_FollowsTaskManager(byte[]? state, bool isOn)
    {
        if (state is not null)
        {
            SetApproved(state);
        }

        Assert.Equal(isOn, _steam.IsOn);
    }

    [Fact]
    public void Autostart_IsOffWithoutSteam()
    {
        using (RegistryKey run = Registry.CurrentUser.CreateSubKey($@"{_root}\Run"))
        {
            run.DeleteValue("Steam");
        }

        Assert.False(_steam.IsOn);
        Assert.False(new SteamAutostart(_root + @"\Missing").IsOn);
    }

    [Fact]
    public void TurnOff_KeepsEntryOfSteam()
    {
        DateTimeOffset now = new(2027, 1, 14, 20, 20, 0, TimeSpan.FromHours(3));

        Assert.True(_steam.TurnOff(now));

        Assert.False(_steam.IsOn);
        using RegistryKey approved = Registry.CurrentUser.OpenSubKey($@"{_root}\Explorer\StartupApproved\Run")!;
        byte[] state = (byte[])approved.GetValue("Steam")!;
        Assert.Equal([3, 0, 0, 0], state[..4]);
        Assert.Equal(now, DateTimeOffset.FromFileTime(BitConverter.ToInt64(state, 4)));
        using RegistryKey run = Registry.CurrentUser.OpenSubKey($@"{_root}\Run")!;
        Assert.NotNull(run.GetValue("Steam"));
    }

    [Fact]
    public void Offer_IsAnsweredOnce()
    {
        new Preferences("ru").Save(FilePath);
        SteamOfferViewModel offer = new(FilePath, _steam);
        Assert.True(offer.IsVisible && offer.IsOffered);

        offer.Keep.Execute(null);

        Assert.False(offer.IsVisible);
        Assert.True(_steam.IsOn);
        Assert.Equal(new Preferences("ru", true), Preferences.Load(FilePath));
        Assert.False(new SteamOfferViewModel(FilePath, _steam).IsVisible);
    }

    [Fact]
    public void Offer_IsHiddenWithoutAutostart()
    {
        Assert.False(new SteamOfferViewModel(FilePath, null).IsVisible);
        _steam.TurnOff(DateTimeOffset.Now);
        Assert.False(new SteamOfferViewModel(FilePath, _steam).IsVisible);
        Assert.False(File.Exists(FilePath));
    }

    [Fact]
    public void Offer_TellsIfWindowsRefuses()
    {
        // Windows does not create an ordinary key inside a temporary one.
        string root = $@"{_root}\Volatile";
        using (RegistryKey run = Registry.CurrentUser.CreateSubKey($@"{root}\Run", RegistryKeyPermissionCheck.Default, RegistryOptions.Volatile))
        {
            run.SetValue("Steam", "steam.exe");
        }

        SteamOfferViewModel offer = new(FilePath, new SteamAutostart(root));
        offer.TurnOff.Execute(null);

        Assert.Equal((true, false), (offer.IsVisible, offer.IsOffered));
        Assert.Equal(("Couldn't change Steam autostart", "Turn it off in Windows settings: Apps, Startup"), (offer.Title, offer.Note));
    }

    [Fact]
    public void Window_TurnsOffAndTellsHowToReturn() => Sta.Run(() =>
    {
        using FakeAgent agent = new();
        MainWindow window = new(new MainViewModel(FilePath, agent.Rules, agent.Messages, FakeAgent.NoDialogs, _steam));
        Sta.ShowHidden(window);
        Assert.Contains("Steam starts with Windows", Visuals.Texts(window));

        window.OverviewPage.TurnOffSteamButton.Command.Execute(null);
        Sta.FinishLayout();

        Assert.False(_steam.IsOn);
        Assert.False(window.OverviewPage.TurnOffSteamButton.IsVisible);
        Assert.Contains("You can turn it on again in Windows settings: Apps, Startup", Visuals.Texts(window));
        Localizer.Current.Language = Language.All.Single(language => language.Code == "ru");
        Sta.FinishLayout();
        Assert.Contains("Steam больше не запускается вместе с Windows", Visuals.Texts(window));
        window.Close();
    });

    private void SetApproved(byte[] state)
    {
        using RegistryKey approved = Registry.CurrentUser.CreateSubKey($@"{_root}\Explorer\StartupApproved\Run");
        approved.SetValue("Steam", state);
    }
}
