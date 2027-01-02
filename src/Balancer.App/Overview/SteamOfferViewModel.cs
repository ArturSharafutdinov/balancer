using System.ComponentModel;
using System.Windows.Input;
using Balancer.App.Localization;
using Balancer.App.Settings;

namespace Balancer.App.Overview;

/// <summary>
/// Offers to turn off the autostart of Steam, which Balancer would otherwise close after every sign-in during blocked time.
/// The offer stays until the user answers it, and does not come back.
/// </summary>
public sealed class SteamOfferViewModel : INotifyPropertyChanged
{
    private readonly string _preferencesPath;
    private State _state;

    /// <param name="preferencesPath">The file that remembers the answer.</param>
    /// <param name="steam">The autostart of Steam, or null to offer nothing.</param>
    public SteamOfferViewModel(string preferencesPath, SteamAutostart? steam)
    {
        _preferencesPath = preferencesPath;
        _state = steam is { IsOn: true } && !Preferences.Load(preferencesPath).IsSteamOfferAnswered ? State.Offered : State.Hidden;
        TurnOff = new ActionCommand(() => Answer(steam!.TurnOff(DateTimeOffset.Now) ? State.TurnedOff : State.Failed));
        Keep = new ActionCommand(() => Answer(State.Hidden));
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private enum State
    {
        Hidden,
        Offered,
        TurnedOff,
        Failed,
    }

    public bool IsVisible => _state is not State.Hidden;

    /// <summary>Whether there is still something to answer.</summary>
    public bool IsOffered => _state is State.Offered;

    public string Title => Texts[_state switch { State.TurnedOff => "Steam_Off", State.Failed => "Steam_Failed", _ => "Steam_On" }];

    public string Note => Texts[_state switch { State.TurnedOff => "Steam_OffNote", State.Failed => "Steam_FailedNote", _ => "Steam_OnNote" }];

    public ICommand TurnOff { get; }

    public ICommand Keep { get; }

    private static Localizer Texts => Localizer.Current;

    /// <summary>Updates the texts after the language has changed.</summary>
    public void Refresh() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(null));

    private void Answer(State state)
    {
        _state = state;
        (Preferences.Load(_preferencesPath) with { IsSteamOfferAnswered = true }).Save(_preferencesPath);
        Refresh();
    }
}
