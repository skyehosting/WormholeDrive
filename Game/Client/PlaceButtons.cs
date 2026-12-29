using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using WormholeDrive.Rules;

namespace WormholeDrive.Game.Client;

/// <summary>
/// What can be done with the place that is marked, under the list, and below that what has to do with none. A button that would do
/// nothing isn't there, and those that are stand three in a row, all of one size. For a name the buttons make room for a field: Enter keeps it, Escape doesn't.
/// </summary>
internal sealed class PlaceButtons
{
    private readonly Action<Request> _ask;
    private readonly double _text;
    private const int InRow = 3;
    private readonly UniformGrid _ofMarked = Rows(InRow), _always = Rows(InRow);
    private readonly StackPanel _buttons;
    private readonly StackPanel _naming;
    private readonly TextBlock _asks;
    private readonly TextBox _name;
    private readonly Button _gps, _point, _star, _rename, _forget, _towards, _way, _help, _share, _tell, _give, _take, _refuse, _keep;
    private PlaceRow? _row;
    private bool _marks;
    private HelpState _helps;
    private string? _sure, _names; // the point that is deleted at the next press; what the name in the field is for ("": a new point)
    private string _does = ""; // what the server is asked with that name

    public Control View { get; }

    /// <summary>The player's GPS entries are to be shown in the list, or not any more.</summary>
    public event Action? Unfold;

    /// <param name="ask">Asks the server.</param>
    /// <param name="text">The height of the text.</param>
    public PlaceButtons(Action<Request> ask, double text)
    {
        (_ask, _text) = (ask, text);
        // (Flying comes first, and what takes the place away last.)
        _take = Add(_ofMarked, "Take it", () => Ask("take"));
        _refuse = Add(_ofMarked, "No, thanks", () => Ask("refuse"));
        _towards = Add(_ofMarked, "One jump towards it", () => Ask("towards"));
        _way = Add(_ofMarked, "Show the way", Way);
        _star = Add(_ofMarked, "Star", () => Ask("star"));
        _rename = Add(_ofMarked, "Rename", () => Name("name", _row!.Id, $"What you want to call {_row.Name}:", _row.Name, "Its own name again"));
        _share = Add(_ofMarked, "Share", () => Ask("share"));
        _tell = Add(_ofMarked, "Tell my faction", () => Ask("tell"));
        _give = Add(_ofMarked, "Give to a player", () => Name("give", _row!.Id, $"Who is to have {_row.Name}?", "", "Player's name"));
        _forget = Add(_ofMarked, "Forget", Forget);
        _point = Add(_always, "Set a point here", () => Name("point", "", "A point where you are now. Its name:", "", "Or leave it empty"));
        _help = Add(_always, "Call for help", () => _ask(new Request(ServerWords.Help) { Id = _helps == HelpState.Calling ? "back" : null }));
        _gps = Add(_always, "", () => Unfold?.Invoke());
        _gps.IsVisible = false;
        UniformGrid pair = Rows(2);
        _keep = Add(pair, "Keep", Keep);
        Add(pair, "Cancel", Done);
        _buttons = new StackPanel { Spacing = 2 * PanelLook.Gap, Children = { _ofMarked, _always } };

        _asks = new TextBlock { FontSize = text, TextWrapping = TextWrapping.Wrap };
        _name = new TextBox { MaxLength = PlaceBook.LongestName, FontSize = text, Height = PanelLook.ButtonHeight, Padding = new Thickness(10, 0), HorizontalAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Center };
        _name.KeyDown += Typed;
        _naming = new StackPanel
        {
            Spacing = PanelLook.Gap, IsVisible = false,
            Children = { _asks, _name, pair },
        };
        View = new Panel { Children = { _buttons, _naming } };
        Show();
    }

    /// <param name="row">The line that is marked; null: none.</param>
    /// <param name="marks">Whether this player may set points.</param>
    /// <param name="help">Whether they may call for help, or do.</param>
    public void For(PlaceRow? row, bool marks, HelpState help)
    {
        if (row?.Id != _row?.Id)
            _sure = null;
        (_row, _marks, _helps) = (row, marks, help);
        if (!string.IsNullOrEmpty(_names) && _names != row?.Id)
            Done(); // (what was being renamed isn't marked any more, or has gone)
        Show();
    }

    /// <param name="many">So many GPS entries there are; 0: no button.</param>
    /// <param name="shown">They are in the list.</param>
    public void Gps(int many, bool shown) => (_gps.IsVisible, _gps.Content) = (many > PlaceOrder.FewGps, shown ? "Fewer GPS entries" : $"All GPS entries ({many:N0})");

    private void Show()
    {
        bool own = _row is { Own: true };
        _point.IsVisible = _marks;
        _help.IsVisible = _helps != HelpState.None;
        _help.Content = _helps == HelpState.Calling ? "Stop calling for help" : "Call for help";
        _star.IsVisible = _rename.IsVisible = own || _row is { Theirs: true };
        _share.IsVisible = _row is { Shared: not null };
        _give.IsVisible = _row is { Gives: true };
        _take.IsVisible = _refuse.IsVisible = _row is { Offer: true };
        _tell.IsVisible = _row is { Tells: true };
        _share.Content = _row is { Shared: true } ? "Stop sharing" : "Share with faction";
        _forget.IsVisible = own || _row is { Heard: not null };
        _star.Content = _row is { Star: true } ? "Unstar" : "Star";
        _forget.Content = _sure != null ? "Sure?" : _row is { Point: true } ? "Delete" : "Forget";
        _towards.IsVisible = _row is { Towards: true };
        _way.IsVisible = _row is { Km: not null } and ({ Own: true } or { Shows: true });
        _way.Content = Shown ? "Hide the way" : "Show the way";
        _ofMarked.IsVisible = _ofMarked.Children.Any(b => b.IsVisible);
    }

    private bool Shown => _row != null && PlacesKnown.Ways.Contains(_row.Id);

    private void Forget()
    {
        if (_row is { Point: true } && _sure != _row.Id)
        {
            _sure = _row.Id;
            Show();
            return;
        }
        _sure = null;
        Ask("forget");
        Show();
    }

    private void Way()
    {
        if (Shown)
            WayMarks.Drop(_row!.Id);
        else
            Ask("way");
    }

    private void Ask(string what)
    {
        if (_row != null)
            _ask(new Request(what) { Id = _row.Id });
    }

    private void Name(string does, string id, string asks, string now, string empty)
    {
        (_does, _names, _asks.Text, _keep.Content) = (does, id, asks, does == "give" ? "Offer it" : "Keep");
        (_name.Text, _name.Watermark) = (now, empty);
        (_buttons.IsVisible, _naming.IsVisible) = (false, true);
        _name.Focus();
        _name.SelectAll();
    }

    private void Typed(object? sender, KeyEventArgs e)
    {
        if (e.Key is not (Key.Enter or Key.Escape))
            return;
        e.Handled = true;
        if (e.Key == Key.Enter)
            Keep();
        else
            Done();
    }

    private void Keep()
    {
        if (_names is { } id)
            _ask(new Request(_does) { Id = id.Length == 0 ? null : id, Name = _name.Text ?? "" });
        Done();
    }

    private void Done()
    {
        _names = null;
        // (While a field has the keyboard the game gets no key at all, and a hidden one keeps it.)
        if (_name.IsFocused)
            TopLevel.GetTopLevel(_name)?.FocusManager?.ClearFocus();
        (_buttons.IsVisible, _naming.IsVisible) = (true, false);
    }

    /// <summary>Rows of buttons that share the width evenly. (The space between them is a margin round each, taken back at the edges.)</summary>
    private static UniformGrid Rows(int columns) => new() { Columns = columns, Margin = new Thickness(-PanelLook.Gap / 2) };

    private Button Add(Panel to, string says, Action does)
    {
        var button = new Button
        {
            Content = says, FontSize = _text, Height = PanelLook.ButtonHeight, Margin = new Thickness(PanelLook.Gap / 2),
            HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Center,
        };
        button.Click += (_, _) => does();
        to.Children.Add(button);
        return button;
    }
}
