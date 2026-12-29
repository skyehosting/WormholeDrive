using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using WormholeDrive.Rules;

namespace WormholeDrive.Game.Client;

/// <summary>
/// Who can find the gate of a station's drive: a dropdown with three choices, beside its name as the game's own rows have it, and under it
/// what others see. It is only there for those who have a say in it.
/// </summary>
internal sealed class GateChoiceView
{
    private readonly ComboBox _choices;
    private readonly TextBlock _sees;
    private GateFinds? _has;
    private bool _filling;

    public Control View { get; }

    /// <param name="ask">Asks the server.</param>
    /// <param name="text">The height of the text.</param>
    public GateChoiceView(Action<Request> ask, double text)
    {
        TextBlock name = PanelLook.Line(text);
        name.Text = GateFinds.Title;
        _choices = new ComboBox { Classes = { "Bevelled" }, Height = PanelLook.FieldHeight, Margin = new Thickness(2, 0), HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Center }; // (as wide as the game makes its own)
        _choices.SelectionChanged += (_, _) =>
        {
            if (_filling || _has == null || _choices.SelectedIndex < 0 || _has.Rows()[_choices.SelectedIndex] is not { } row || row.Id == _has.Choice)
                return;
            ask(new Request(ServerWords.Findable) { Id = row.Id });
            Fill(); // (what the server says holds: it answers in a moment, or doesn't allow it)
        };
        _sees = new TextBlock { FontSize = text * PanelLook.Small, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(2, PanelLook.RowGap, 0, 0) };
        Grid.SetColumn(_choices, 1);
        Grid.SetColumn(_sees, 1);
        Grid.SetRow(_sees, 1);
        View = new Grid
        {
            IsVisible = false, Margin = new Thickness(0, 0, 0, PanelLook.Gap),
            ColumnDefinitions = [new ColumnDefinition(1, GridUnitType.Star), new ColumnDefinition(PanelLook.FieldWidth, GridUnitType.Pixel)], RowDefinitions = new RowDefinitions("Auto,Auto"),
            Children = { name, _choices, _sees },
        };
    }

    /// <param name="finds">What holds now; null: there is nothing to choose here.</param>
    public void Show(GateFinds? finds)
    {
        View.IsVisible = finds != null;
        if (finds == null || finds == _has)
            return;
        _has = finds;
        Fill();
    }

    private void Fill()
    {
        IReadOnlyList<PlaceRow> rows = _has!.Rows();
        _filling = true;
        _choices.ItemsSource = rows.Select(r => PlaceTexts.Capital(r.Name)).ToList();
        _choices.SelectedIndex = rows.ToList().FindIndex(r => r.Id == _has.Choice);
        _filling = false;
        _sees.Text = PlaceTexts.Capital(rows.FirstOrDefault(r => r.Id == _has.Choice)?.Sub ?? "");
    }
}
