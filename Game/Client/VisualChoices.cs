using WormholeDrive.Game.Effects;
using WormholeDrive.Rules;

namespace WormholeDrive.Game.Client;

/// <summary>
/// What the drive panel's Visuals show and change: how this player sees the tunnel's web, their own effects.json, on this PC only.
/// As it comes it is as the server sets it; moving either of the player's own switches makes it theirs. Where no player's game
/// runs (a dedicated server) there is nothing to show and nothing changes.
/// </summary>
internal static class VisualChoices
{
    /// <summary>This game's effects.json, while a world is open in it.</summary>
    public static EffectsFile? File { get; set; }

    /// <summary>The web as the server sets it.</summary>
    public static bool FromServer
    {
        get => File?.Current.WebFromServer ?? true;
        set => File?.Change(s => s.WebFromServer = value);
    }

    /// <summary>Whether there is a web in this player's tunnel; changing it makes the web theirs.</summary>
    public static bool WebOn
    {
        get => File is { } file && FieldMaterial.WebNow(file.Current) > 0;
        set => File?.Change(s =>
        {
            s.WebFromServer = false;
            s.TunnelBranches = value;
            if (value && !(s.TunnelWeb > 0))
                s.TunnelWeb = 1; // (on, it shows: one switched on with nothing to see would look broken)
        });
    }

    /// <summary>The tunnel's style as the panel names it: as the server sets it, Classic or Citizen.</summary>
    public const string AsServerShown = "As the server sets it";

    /// <summary>The style this player chose, as the panel shows it.</summary>
    public static string Style
    {
        get => File?.Current.TunnelStyle is { } style && style != TunnelRoute.AsServer ? style : AsServerShown;
        set => File?.Change(s => s.TunnelStyle = value == AsServerShown ? TunnelRoute.AsServer : TunnelRoute.Style(value));
    }

    /// <summary>How finely the Citizen tunnel is drawn: Auto, High or Low.</summary>
    public static string Detail
    {
        get => File?.Current.TunnelDetail ?? TunnelDetail.Auto;
        set => File?.Change(s => s.TunnelDetail = TunnelDetail.Named(value));
    }

    /// <summary>How much of it there is, 0 to 5; changing it makes the web theirs (0 is none).</summary>
    public static float Density
    {
        get => File is { } file ? (FieldMaterial.WebNow(file.Current) is var now and > 0 ? now : file.Current.TunnelWeb) : 1f;
        set => File?.Change(s =>
        {
            s.WebFromServer = false;
            s.TunnelWeb = float.IsFinite(value) ? Math.Clamp(value, 0f, TunnelRoute.MostWeb) : 1f;
            s.TunnelBranches = s.TunnelWeb > 0;
        });
    }
}
