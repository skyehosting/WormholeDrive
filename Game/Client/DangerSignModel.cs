using Keen.VRage.UI.Screens;

namespace WormholeDrive.Game.Client;

/// <summary>What the warning's screen (<see cref="DangerScreen"/>) shows. It takes no key and no click, and leaves every other screen as it is.</summary>
internal sealed class DangerSignModel : ScreenViewModel
{
    /// <summary>All of it at once: it is told and drawn at different moments.</summary>
    internal sealed record State(bool On, double Urgency, string Line);

    public DangerSignModel()
    {
        NeedsGeneralUIInput = false;
        NeedsBackground = false;
        KeepsOtherScreensVisible = true;
        AllowsInputFromLowerScreens = true;
        AllowsInputBelowUI = true;
        CanHaveFocus = false;
        OnTick += () => Drawn?.Invoke();
    }

    /// <summary>A frame of the screen begins.</summary>
    public event Action? Drawn;

    public State Now { get; private set; } = new(false, 0, "");

    public void Tell(bool on, double urgency, double metres) => Now = new State(on, urgency, Line(metres));

    /// <summary>What it says below the word, for a distance: in steps, so that it can be read while it runs down.</summary>
    public static string Line(double metres) => metres >= 1000
        ? FormattableString.Invariant($"BACK OF A WORMHOLE IN {Math.Round(metres / 100) / 10:0.0} KM")
        : FormattableString.Invariant($"BACK OF A WORMHOLE IN {Math.Round(metres / 10) * 10:0} M");
}
