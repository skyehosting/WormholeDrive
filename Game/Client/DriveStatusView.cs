using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Data.Converters;
using Avalonia.Media;
using WormholeDrive.Game.Drive;
using WormholeDrive.Rules;

namespace WormholeDrive.Game.Client;

/// <summary>
/// The details beside a drive's panel: what its wormhole needs and what there is, in orange where that is only just enough and in red
/// where it isn't, and what its antenna hears. Only to be read: whatever can be set stands in the middle of the panel (<see cref="PlacesRow"/>).
/// Filled from the panel's own fields, which the server keeps up to date while anyone looks.
/// (Put together from the game's own controls, and no control itself: a dedicated server may not have what those are made of, and
/// looks at every type there is in here as it starts.)
/// </summary>
internal static class DriveStatusView
{
    private static readonly IBrush Orange = new SolidColorBrush(Color.FromRgb(255, 165, 50)), Red = new SolidColorBrush(Color.FromRgb(255, 80, 70));
    private static readonly FuncValueConverter<int, object> Colour = new(level => (NeedLevel)level switch
    {
        NeedLevel.Short => Red,
        NeedLevel.Tight => Orange,
        _ => AvaloniaProperty.UnsetValue, // as everything else there is written
    });

    /// <param name="about">The drive's panel, as this player's game has it.</param>
    public static object Create(object about) => new StackPanel
    {
        Margin = new Thickness(0, 0, 10, 0), // (the page's scroll bar lies over what is in it: the game leaves as much free beside its own list)
        Spacing = 16, DataContext = about, Children = { Needs(), Antenna() },
    };

    /// <summary>What the drive's antenna is good for. It comes with the list of known signatures.</summary>
    private static TextBlock Antenna()
    {
        TextBlock line = Line(null, null);
        void Say() => (line.Text, line.IsVisible) = (PlacesKnown.List.Head.Antenna, !string.IsNullOrEmpty(PlacesKnown.List.Head.Antenna));
        line.AttachedToVisualTree += (_, _) => { PlacesKnown.Changed += Say; Say(); };
        line.DetachedFromVisualTree += (_, _) => PlacesKnown.Changed -= Say;
        return line;
    }

    /// <summary>The height the game writes its panels in.</summary>
    internal static double TextSize() => Application.Current is { } game && game.TryGetResource("Text-Size-Medium", null, out object? size) && size is double height ? height : 24;

    private static StackPanel Needs() => new()
    {
        Spacing = 8,
        Children =
        {
            Line(nameof(WormholeDriveDetailModel.DetailTitle), null, FontWeight.Bold),
            Line(nameof(WormholeDriveDetailModel.Detail1), nameof(WormholeDriveDetailModel.Level1)),
            Line(nameof(WormholeDriveDetailModel.Detail2), nameof(WormholeDriveDetailModel.Level2)),
            Line(nameof(WormholeDriveDetailModel.Detail3), nameof(WormholeDriveDetailModel.Level3)),
            Line(nameof(WormholeDriveDetailModel.Detail4), nameof(WormholeDriveDetailModel.Level4)),
        },
    };

    private static TextBlock Line(string? text, string? level, FontWeight weight = FontWeight.Normal)
    {
        var line = new TextBlock { TextWrapping = TextWrapping.Wrap, FontWeight = weight };
        line.Bind(TextBlock.FontSizeProperty, line.GetResourceObservable("Text-Size-Medium"));
        if (text != null)
        {
            line.Bind(TextBlock.TextProperty, new Binding(text));
            line.Bind(Visual.IsVisibleProperty, new Binding(text) { Converter = StringConverters.IsNotNullOrEmpty });
        }
        if (level != null)
            line.Bind(TextBlock.ForegroundProperty, new Binding(level) { Converter = Colour });
        return line;
    }
}
