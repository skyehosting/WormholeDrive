using System.Collections.ObjectModel;
using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Keen.Game2.Client.UI.TerminalScreen.ControlPanel;
using Keen.VRage.UI.Shared.Controls.BeveledBorder;
using SE2Core;
using WormholeDrive.Rules;

namespace WormholeDrive.Game.Client;

/// <summary>
/// The known signatures in a drive's panel: a field that says where the drive goes, under it the list to pick from, which folds open with a
/// click on the field and shut again once something is picked, and what can be done with each. The server words every line;
/// here they are put in order and drawn. (Put together from the game's own controls and no control itself, as <see cref="DriveStatusView"/>.)
/// </summary>
internal sealed class PlacesView
{
    private const double LeastList = 12, ShareOfPanel = 0.4, LineHeight = 1.362; // in heights of the text: seven rows; and of what the game shows of the page at once
    private const double Asks = 4, Waits = 0.5; // seconds: how often it says that somebody still looks; how often it looks whether it is its turn
    private static PlacesView? _holder; // the panel that has the list: two drives shown together would take it from each other

    private readonly Action<Request> _ask;
    private readonly double _text;
    private readonly ObservableCollection<PlaceItem> _items = [];
    private readonly Dictionary<string, PlaceItem> _byId = new();
    private readonly PlaceButtons _buttons;
    private readonly GateChoiceView _choice;
    private readonly ListBox _list;
    private readonly PlaceField _field;
    private readonly BeveledBorder _box;
    private readonly StackPanel _picking;
    private readonly TextBlock _only, _about, _empty, _more;
    private readonly StackPanel _view;
    private ControlPanelViewModel? _page; // the game's, with what is selected in it
    private ScrollViewer? _panel; // what the game scrolls the whole page in
    private readonly DispatcherTimer _timer;
    private string? _marked;
    private bool _gps; // the player's GPS entries are in the list too
    private bool _open; // the list is folded out under the field
    private PlaceItem? _pointed;
    private bool _filling, _broken;
    private double _waited;

    public Control View => _view;

    /// <param name="ask">Asks the server something about this panel's drive.</param>
    /// <param name="text">The height the game writes its panels in.</param>
    /// <param name="title">Written above the field, where it doesn't stand under a heading of its own. Null: nothing.</param>
    public PlacesView(Action<Request> ask, double text, string? title = null)
    {
        (_ask, _text) = (ask, text);
        _buttons = new PlaceButtons(ask, text);
        _buttons.Unfold += Unfold;
        _choice = new GateChoiceView(ask, text);
        (_only, _about, _empty, _more) = (Words(), Words(PanelLook.Small), Words(), Words(PanelLook.Small));
        _field = new PlaceField(text);
        _field.Pressed += keys => Fold(!_open, keys);
        _list = MakeList();
        _box = new BeveledBorder { BorderThickness = new Thickness(1), Child = _list };
        PanelLook.Paint(_box, BeveledBorder.BackgroundProperty, PanelLook.ListGround, Color.FromRgb(0, 59, 71));
        PanelLook.Paint(_box, BeveledBorder.BorderBrushProperty, PanelLook.ListEdge, Color.FromRgb(148, 175, 182));
        _picking = new StackPanel { Children = { _field.View, _box } };
        _view = new StackPanel { Spacing = PanelLook.Gap, Margin = PanelLook.Edges + new Thickness(0, PanelLook.RowGap) };
        _view.Children.Add(_choice.View);
        if (title != null)
            _view.Children.Add(new TextBlock { Text = title, FontSize = text });
        _view.Children.AddRange([_picking, _about, _only, _empty, _more, _buttons.View]);
        _timer = new DispatcherTimer(TimeSpan.FromSeconds(Waits), DispatcherPriority.Background, (_, _) => Watch());
        _timer.Stop();
        _view.AttachedToVisualTree += (_, _) => Begin();
        _view.DetachedFromVisualTree += (_, _) => End();
    }

    private ListBox MakeList()
    {
        ListBox list = PlaceListBox.Make(_items, _text, Pick);
        list.MaxHeight = _text * LeastList;
        list.ContainerPrepared += (_, e) =>
        {
            bool row1 = e.Index >= 0 && e.Index < _items.Count && _items[e.Index].IsRow;
            (e.Container.IsHitTestVisible, e.Container.Focusable) = (row1, row1); // (headings are passed over, by the mouse and by the arrows)
        };
        list.SelectionChanged += (_, _) =>
        {
            if (_filling)
                return;
            _marked = (list.SelectedItem as PlaceItem)?.Row?.Id;
            About();
            Tell();
        };
        list.PointerMoved += (_, e) => Point((e.Source as Visual)?.FindAncestorOfType<ListBoxItem>(includeSelf: true)?.DataContext as PlaceItem);
        list.PointerExited += (_, _) =>
        {
            _pointed = null;
            Fill(keep: false);
        };
        list.AddHandler(InputElement.KeyDownEvent, (_, e) =>
        {
            if (e.Key != Key.Escape)
                return;
            e.Handled = true;
            Fold(false, keys: true);
        }, RoutingStrategies.Tunnel);
        return list;
    }

    /// <summary>
    /// A place is picked with one click, and the list has done its work. One that can't be is only marked, and the list stays, with why not under it.
    /// Where nothing is picked at all, a click says which one the buttons are for.
    /// </summary>
    private void Pick(PlaceItem? item)
    {
        if (item?.Row is not { } row)
            return;
        bool picks = PlacesKnown.List.Head.Only == null;
        if (picks && !item.CanPick)
            return;
        if (picks && !item.Chosen)
            _ask(new Request("goal") { Id = row.Id });
        Fold(false, keys: false);
    }

    /// <summary>Folds the list open or shut.</summary>
    /// <param name="keys">By the keyboard, which then goes on in the list, or back to the field.</param>
    private void Fold(bool open, bool keys)
    {
        (_open, _pointed) = (open, null);
        Fill(keep: false);
        if (open)
            Dispatcher.UIThread.Post(() => // (once the lines have their places)
            {
                _picking.BringIntoView();
                if (_list.SelectedItem is not { } marked)
                    return;
                _list.ScrollIntoView(marked);
                if (keys)
                    _list.ContainerFromItem(marked)?.Focus(NavigationMethod.Directional);
            }, DispatcherPriority.Background);
        else if (keys)
            _field.View.Focus(NavigationMethod.Directional);
    }

    private void Point(PlaceItem? item)
    {
        if (item == _pointed)
            return;
        _pointed = item;
        About();
    }

    /// <summary>What is to be known of the place that is pointed at, or else marked. With the list open it keeps its two lines, so that nothing under it moves.</summary>
    private void About()
    {
        string about = (_open && _pointed is { IsRow: true } ? _pointed : Marked)?.Sub ?? "";
        (_about.Text, _about.IsVisible) = (PlaceTexts.Capital(about), _picking.IsVisible && (_open || about.Length > 0));
        _about.MinHeight = _open ? 2 * PanelLook.Small * _text * LineHeight : 0;
    }

    private PlaceItem? Marked => _items.FirstOrDefault(i => i.Row != null && i.Row.Id == _marked);

    private void Begin()
    {
        PlacesKnown.Changed += Refresh;
        _panel = _view.FindAncestorOfType<ScrollViewer>();
        if (_panel != null)
            _panel.SizeChanged += Resized;
        _page = _view.GetVisualAncestors().OfType<Control>().Select(c => c.DataContext).OfType<ControlPanelViewModel>().FirstOrDefault();
        if (_page != null)
            _page.PropertyChanged += Selected;
        Refit();
        Take();
    }

    /// <summary>One drive is shown, or several at once: the list steers one, so with several it only says so.</summary>
    private void Selected(object? sender, PropertyChangedEventArgs change)
    {
        if (change.PropertyName == nameof(ControlPanelViewModel.HasMultipleBlocksSelected))
            Refresh();
    }

    private void End()
    {
        PlacesKnown.Changed -= Refresh;
        if (_panel != null)
            _panel.SizeChanged -= Resized;
        _timer.Stop();
        _timer.Interval = TimeSpan.FromSeconds(Waits);
        if (_page != null)
            _page.PropertyChanged -= Selected;
        _page = null;
        if (_holder == this)
            _holder = null;
    }

    /// <summary>No panel has the list, or one that is no longer on the screen.</summary>
    private static bool Free => _holder is not { InSight: true };

    /// <summary>It is on the screen: a ship's panel has the one for ships in it, a station's the one for gates, and the other isn't shown.</summary>
    private bool InSight => _view.GetVisualRoot() != null && (_view.GetVisualParent() as Visual)?.IsEffectivelyVisible != false;

    /// <summary>What it stands in is shown now, or not any more.</summary>
    public void Look()
    {
        if (_view.GetVisualRoot() != null)
            Take();
    }

    /// <summary>The list is this panel's from now on, if no other one has it.</summary>
    private void Take()
    {
        if (Free && InSight)
        {
            _holder = this;
            _waited = 0;
            _timer.Interval = TimeSpan.FromSeconds(Asks);
            PlacesKnown.Begin();
            Watch();
        }
        else if (_holder != this)
            _timer.Interval = TimeSpan.FromSeconds(Waits); // (the other one may be gone in a moment: a ship that became a station, or back)
        _timer.Start();
        Refresh();
    }

    private void Watch()
    {
        if (Free)
        {
            if (InSight)
                Take();
            return;
        }
        if (_holder != this || !ServerRules.Knows.Contains(ServerWords.Places))
            return;
        PlaceList list = PlacesKnown.List;
        _ask(new Request("watch") { Id = list.Round > 0 ? list.Round.ToString() : null });
        if (list.Round == 0 && (_waited += Asks) > 1.5 * Asks)
            Refresh();
    }

    /// <summary>After the game is done putting everything in its place: what is changed in the middle of that would be missed.</summary>
    private void Refit() => Dispatcher.UIThread.Post(Fit, DispatcherPriority.Background);
    private void Resized(object? sender, SizeChangedEventArgs e) => Refit();

    private void Refresh() => Fill(keep: _list.IsPointerOver);

    /// <summary>Puts in what there is now. A mistake in here takes the list away, and not the player's game with it.</summary>
    /// <param name="keep">Somebody points at the list: nothing in it moves, only what it says changes.</param>
    private void Fill(bool keep)
    {
        if (_broken)
            return;
        try
        {
            Put(keep);
        }
        catch (Exception ex)
        {
            _broken = true;
            _view.IsVisible = false;
            _timer.Stop();
            Log.Write($"The list of places can't be shown: {ex}");
        }
    }

    private void Put(bool keep)
    {
        bool mine = _holder == this, known = ServerRules.Knows.Contains(ServerWords.Places);
        PlaceList list = PlacesKnown.List;
        bool several = _page is { HasMultipleBlocksSelected: true };
        bool there = mine && known && !several && list.Round > 0;
        PlacesHead head = there ? list.Head : new PlacesHead((string?)null);
        _view.IsVisible = mine;
        bool asked = mine && known && !several && list.Round == 0 && _waited <= 1.5 * Asks; // (the server hasn't answered yet: the field stands there already)
        _picking.IsVisible = asked || there && (head.Only == null || list.Rows.Count > 0);
        _box.IsVisible = _open &= there && _picking.IsVisible;
        _choice.Show(head.Finds);
        _buttons.View.IsVisible = !several;
        Say(_only, several ? PlaceTexts.OneDrive : !known ? PlaceTexts.OlderServer : there ? head.Only : _waited > 1.5 * Asks ? PlaceTexts.NoAnswer : null);
        Say(_empty, there ? head.Empty : null);
        Say(_more, there && head.More > 0 ? $"And {PlaceTexts.Count(head.More, "place")} more." : null);

        List<PlaceLine> before = _items.Select(i => i.Line).ToList();
        List<PlaceLine> lines = !there ? [] : keep && before.Count > 0 ? PlaceOrder.Held(before, list.Rows) : PlaceOrder.Lines(PlaceOrder.Folded(list.Rows, _gps, head.Goal), head.Only == null, head.NoWormholes, head.NoGps);
        _buttons.Gps(there ? list.Rows.Count(r => r.Gps == true) : 0, _gps);
        bool first = _items.Count == 0 && lines.Count > 0;
        _filling = true;
        InPlace.Make(_items, lines.Select(l => Item(l, head)).ToList());
        if (first)
            _marked = head.Goal ?? (head.Only == null ? PlaceOrder.Ahead.Id : null);
        if (!_open && head.Only == null) // (shut, all there is to see is where it goes, and that is what the buttons are for)
            _marked = head.Goal ?? PlaceOrder.Ahead.Id;
        PlaceItem? marked = Marked;
        if (_list.SelectedItem != marked)
            _list.SelectedItem = marked;
        _filling = false;
        if (first && marked != null)
            Dispatcher.UIThread.Post(() => _list.ScrollIntoView(marked), DispatcherPriority.Background); // (once the lines have their places)
        Name(there, head, list.Rows.Count);
        About();
        Tell();
    }

    /// <summary>What the field says: where the drive goes; for a station, which place is marked.</summary>
    private void Name(bool there, PlacesHead head, int many)
    {
        if (!there)
            _field.Say("...", ready: false);
        else if ((head.Only == null ? _items.FirstOrDefault(i => i.Chosen) : Marked) is { } item)
            _field.Say(item, ready: true);
        else
            _field.Say(head.Only == null ? PlaceTexts.NotListed : PlaceTexts.Count(many, "known signature"), ready: true);
    }

    /// <summary>Puts all of the player's GPS entries into the list, or leaves only the first few in it.</summary>
    private void Unfold()
    {
        _gps = !_gps;
        _open |= _gps; // (they are seen in the list only)
        Fill(keep: false);
        if (_gps && _items.FirstOrDefault(i => i.Row is { Gps: true }) is { } first) // (they stand far down: out of sight in a long list)
            Dispatcher.UIThread.Post(() => _list.ScrollIntoView(first), DispatcherPriority.Background);
    }

    private PlaceItem Item(PlaceLine line, PlacesHead head)
    {
        string id = line.Row?.Id ?? $"#{line.Heading}{line.Note}";
        if (!_byId.TryGetValue(id, out PlaceItem? item))
            _byId[id] = item = new PlaceItem();
        item.Say(line, picks: head.Only == null, chosen: line.Row != null && head.Only == null && line.Row.Id == (head.Goal ?? PlaceOrder.Ahead.Id));
        return item;
    }

    private void Tell() => _buttons.For(Marked?.Row, _holder == this && PlacesKnown.List.Head.Marks, _holder == this ? PlacesKnown.List.Head.Help : HelpState.None);

    /// <summary>The list takes its share of a high panel.</summary>
    private void Fit() => _list.MaxHeight = Math.Max(_text * LeastList, ShareOfPanel * (_panel?.Bounds.Height ?? 0));

    private static void Say(TextBlock line, string? text) => (line.Text, line.IsVisible) = (text, !string.IsNullOrEmpty(text));

    /// <param name="size">As a share of the panel's text.</param>
    private TextBlock Words(double size = 1) => new() { FontSize = _text * size, TextWrapping = TextWrapping.Wrap };
}
