using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;

namespace WormholeDrive.Game.Client;

/// <summary>
/// The field that says which place is picked, and folds the list under it open and shut. It is one of the game's own dropdowns, so that it
/// looks and lights up as they do. Only its own list never opens: ours stays in the page, where there is room for what can be done with a place.
/// </summary>
internal sealed class PlaceField
{
    private readonly PlaceItem _shown = new();
    private readonly ComboBox _field;

    public Control View => _field;

    /// <summary>It was clicked, or Enter pressed on it. True: with the keyboard.</summary>
    public event Action<bool>? Pressed;

    /// <param name="text">The height of the text.</param>
    public PlaceField(double text)
    {
        _field = new ComboBox
        {
            Classes = { "Bevelled" }, Height = PanelLook.FieldHeight, Padding = new Thickness(0),
            HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Center,
            ItemsSource = new[] { _shown }, SelectedIndex = 0, ItemTemplate = new FuncDataTemplate<PlaceItem>((_, _) => Words(text)),
        };
        // (Before the dropdown itself gets to know of them.)
        _field.AddHandler(InputElement.PointerPressedEvent, (_, e) => { e.Handled = true; _field.Focus(NavigationMethod.Pointer); }, RoutingStrategies.Tunnel);
        _field.AddHandler(InputElement.PointerReleasedEvent, (_, e) =>
        {
            e.Handled = true;
            if (e.InitialPressMouseButton == MouseButton.Left && new Rect(_field.Bounds.Size).Contains(e.GetPosition(_field)))
                Pressed?.Invoke(false);
        }, RoutingStrategies.Tunnel);
        _field.AddHandler(InputElement.KeyDownEvent, (_, e) =>
        {
            if (e.Key is not (Key.Enter or Key.Space or Key.F4) && !(e.Key is Key.Down or Key.Up && e.KeyModifiers.HasFlag(KeyModifiers.Alt)))
                return;
            e.Handled = true;
            Pressed?.Invoke(true);
        }, RoutingStrategies.Tunnel);
        _field.PropertyChanged += (_, change) =>
        {
            if (change.Property == ComboBox.IsDropDownOpenProperty && _field.IsDropDownOpen) // (whatever else might open it)
                _field.IsDropDownOpen = false;
        };
    }

    /// <param name="ready">Whether there is a list to open.</param>
    public void Say(PlaceItem item, bool ready) => Say(item.Line, ready);

    /// <param name="says">Words, where no place is to be named.</param>
    public void Say(string says, bool ready) => Say(new Rules.PlaceLine("", new Rules.PlaceRow("", says, "")), ready);

    private void Say(Rules.PlaceLine line, bool ready)
    {
        _shown.Say(line, picks: false, chosen: false);
        _field.IsEnabled = ready;
    }

    private static Control Words(double text)
    {
        TextBlock name = PanelLook.Line(text), far = PanelLook.Line(text);
        name.Bind(TextBlock.TextProperty, new Binding(nameof(PlaceItem.Name)));
        far.Bind(TextBlock.TextProperty, new Binding(nameof(PlaceItem.Far)));
        far.Margin = new Thickness(PanelLook.Gap * 2, 0, 0, 0);
        Grid.SetColumn(far, 1);
        return new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Margin = new Thickness(PlaceRowView.Indent, 0, PanelLook.Gap, 0), Children = { name, far } };
    }
}
