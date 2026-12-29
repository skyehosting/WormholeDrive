using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Data.Converters;
using Avalonia.Input;
using Avalonia.Layout;
using Keen.VRage.UI.Shared.ObjectInspector.PropertyElements;
using Keen.VRage.UI.Shared.ObjectInspector.PropertyElements.Interfaces;
using SE2Core;
using WormholeDrive.Game.Drive;

namespace WormholeDrive.Game.Client;

/// <summary>
/// The four buttons that open and close, in the middle of a drive's panel, two to a line and equally wide: "Open wormhole" with "Close
/// wormhole" right under it, and beside them the two that are seldom needed. A station has no "Open backwards": there "Open wormhole" takes
/// the whole line. The game would give each a row of its own with its words written twice. The first of the four gets the row with all of
/// them, the others none. If that can't be, the game's own four rows stand, with the same buttons in them.
/// </summary>
internal static class DriveButtonsRow
{
    /// <summary>In reading order: two to a line.</summary>
    private static readonly string[] Names = [nameof(WormholeDriveDetailModel.Open), nameof(WormholeDriveDetailModel.OpenBackwards), nameof(WormholeDriveDetailModel.Close), nameof(WormholeDriveDetailModel.ShutDownTunnel)];
    private static bool _broken;

    /// <param name="row">What the game is making a row for.</param>
    /// <returns>Null: not one of ours, or the game's own row is to stand.</returns>
    public static object? Create(object? row)
    {
        if (_broken || row is not PropertyElement { Parent: { } page } || NameOf(row) is not { } name)
            return null;
        try
        {
            PropertyElement?[] buttons = [.. Names.Select(n => page.EnumeratePropertyElementsOfType<PropertyElement>().FirstOrDefault(e => NameOf(e) == n))];
            if (buttons.Any(b => b == null))
                return null; // (a game that keeps them elsewhere: each has its own row then)
            return name == Names[0] ? Lines(buttons!) : new Panel { IsVisible = false };
        }
        catch (Exception ex)
        {
            _broken = true;
            Log.Write($"The buttons of a drive's panel stand one under the other: {ex.Message}");
            return null;
        }
    }

    /// <summary>Which of the four it is; null: none.</summary>
    private static string? NameOf(object? row) =>
        row is IMethodPropertyElement { Method: { } method } && typeof(WormholeDriveDetailModel).IsAssignableFrom(method.DeclaringType) && Names.Contains(method.Name) ? method.Name : null;

    private static Grid Lines(PropertyElement[] buttons)
    {
        var lines = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*"), RowDefinitions = new RowDefinitions("Auto,Auto"), Margin = PanelLook.Edges };
        for (int i = 0; i < buttons.Length; i++)
        {
            Button button = Make(buttons[i], left: i % 2 == 0);
            Grid.SetColumn(button, i % 2);
            Grid.SetRow(button, i / 2);
            lines.Children.Add(button);
        }
        AloneWithout(buttons[1], (Button)lines.Children[0]);
        return lines;
    }

    /// <summary>The first button takes the whole line while there is none beside it.</summary>
    private static void AloneWithout(PropertyElement beside, Button first)
    {
        Binding Shown(IValueConverter turns) => new(nameof(PropertyElement.IsVisibleInInspector)) { Source = beside, Converter = turns };
        Thickness half = first.Margin, whole = new(half.Left, half.Top, 0, half.Bottom);
        first.Bind(Grid.ColumnSpanProperty, Shown(new FuncValueConverter<bool, int>(shown => shown ? 1 : 2)));
        first.Bind(Layoutable.MarginProperty, Shown(new FuncValueConverter<bool, Thickness>(shown => shown ? half : whole)));
    }

    /// <summary>One button, which shows, lights up and is pressed as the game's own would.</summary>
    private static Button Make(PropertyElement of, bool left)
    {
        const double half = PanelLook.Gap / 2;
        var button = new Button
        {
            DataContext = of, FontSize = DriveStatusView.TextSize(), Height = PanelLook.ButtonHeight, Margin = new Thickness(left ? 0 : half, PanelLook.RowGap, left ? half : 0, PanelLook.RowGap),
            HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Center,
        };
        button.Bind(ContentControl.ContentProperty, new Binding("Content"));
        button.Bind(Visual.IsVisibleProperty, new Binding(nameof(PropertyElement.IsVisibleInInspector)));
        button.Bind(InputElement.IsEnabledProperty, new Binding(nameof(IValuePropertyElement.IsWritableInInspector)));
        button.Click += (_, _) => ((IMethodPropertyElement)of).InvokeMethod();
        return button;
    }
}
