using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Layout;
using Avalonia.Media;

namespace WormholeDrive.Game.Client;

/// <summary>
/// How one line of the list of places is drawn: its name, how far it is, and a short bar at the left of the one that is picked. What else is
/// to be known of a place stands under the list, for the one that is pointed at or marked.
/// </summary>
/// <param name="text">The height of a name.</param>
internal sealed class PlaceRowView(double text)
{
    /// <summary>From the left edge of the list, and of the field above it, to where names begin.</summary>
    public const double Indent = 16;
    private const double BarWidth = 4, BarLeft = 4, Above = 4, Within = Indent - 1; // (the list has an edge of 1)

    public Control Make()
    {
        TextBlock name = PanelLook.Line(text), far = PanelLook.Line(text);
        name.Bind(TextBlock.TextProperty, new Binding(nameof(PlaceItem.Name)));
        far.Bind(TextBlock.TextProperty, new Binding(nameof(PlaceItem.Far)));
        far.Margin = new Thickness(PanelLook.Gap * 2, 0, 0, 0);
        Grid.SetColumn(far, 1);
        var words = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Margin = new Thickness(Within, Above, Within, Above), Children = { name, far } };
        PanelLook.Paint(name, TextBlock.ForegroundProperty, PanelLook.ListText, Colors.White);
        PanelLook.Paint(far, TextBlock.ForegroundProperty, PanelLook.ListText, Colors.White);
        words.Bind(Visual.OpacityProperty, new Binding(nameof(PlaceItem.Shade)));

        var bar = new Border { Width = BarWidth, Height = text, Margin = new Thickness(BarLeft, 0, 0, 0), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center };
        PanelLook.Paint(bar, Border.BackgroundProperty, PanelLook.Bar, Colors.White);
        Show(bar, nameof(PlaceItem.Chosen));
        var row = new Panel { Background = Brushes.Transparent, Children = { bar, words } };
        Show(row, nameof(PlaceItem.IsRow));

        TextBlock heading = PanelLook.Line(text * PanelLook.Smaller);
        heading.Bind(TextBlock.TextProperty, new Binding(nameof(PlaceItem.Heading)));
        (heading.Opacity, heading.Margin) = (0.75, new Thickness(Within, PanelLook.Gap, Within, 0));
        Show(heading, nameof(PlaceItem.IsHeading));

        TextBlock note = PanelLook.Line(text);
        note.Bind(TextBlock.TextProperty, new Binding(nameof(PlaceItem.Note)));
        (note.Opacity, note.Margin) = (0.55, new Thickness(Within, Above, Within, Above));
        PanelLook.Paint(note, TextBlock.ForegroundProperty, PanelLook.ListText, Colors.White);
        Show(note, nameof(PlaceItem.IsNote));
        return new Panel { Children = { row, heading, note } };
    }

    private static void Show(Control control, string when) => control.Bind(Visual.IsVisibleProperty, new Binding(when));
}
