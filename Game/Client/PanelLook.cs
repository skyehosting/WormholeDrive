using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Media;

namespace WormholeDrive.Game.Client;

/// <summary>
/// What our own rows in the middle of a drive's panel take over from the game's: its colours, by the names it gives them, and its grid.
/// The game draws the whole terminal in units of 1920 x 1080 and makes it larger or smaller with the window, so these hold for every one.
/// </summary>
internal static class PanelLook
{
    /// <summary>From the edge of our row to where the game's labels are written, and from the end of its fields to the other edge.</summary>
    public static readonly Thickness Edges = new(4, 0, 3, 0);
    /// <summary>The space round one of the game's rows.</summary>
    public const double RowGap = 5;
    /// <summary>Between things that stand beside or under each other in one row.</summary>
    public const double Gap = 8;
    /// <summary>How high the game's fields and buttons are, and how wide its fields.</summary>
    public const double FieldHeight = 40, ButtonHeight = 46, FieldWidth = 457;

    public const string ListGround = "Popup-Background", ListEdge = "Popup-Border-Brush", ListText = "ListboxItem-Text", Pointed = "White-100", Bar = "HighContrast";

    /// <summary>Text beside a name or under a field, and a heading in a list; as shares of the panel's text (20 and 18 to its 24).</summary>
    public const double Small = 20 / 24.0, Smaller = 18 / 24.0;

    /// <summary>Paints a part of a control in one of the game's colours, and in <paramref name="otherwise"/> where the game has none of that name.</summary>
    public static void Paint(Control control, AvaloniaProperty part, string colour, Color otherwise) =>
        control.Bind(part, Colour(control, colour, otherwise).ToBinding());

    /// <param name="asks">What stands in the panel, and so sees the game's colours.</param>
    public static IObservable<object?> Colour(Control asks, string colour, Color otherwise)
    {
        var spare = new SolidColorBrush(otherwise);
        return asks.GetResourceObservable(colour, found => found switch { IBrush brush => brush, Color plain => new SolidColorBrush(plain), _ => spare });
    }

    /// <summary>A line of words in the panel's text that ends in dots where it doesn't fit.</summary>
    public static TextBlock Line(double size) => new() { FontSize = size, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center };
}
