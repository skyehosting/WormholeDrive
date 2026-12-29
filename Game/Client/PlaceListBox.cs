using System.Collections.ObjectModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;

namespace WormholeDrive.Game.Client;

/// <summary>A list in a drive's panel, one line for each item, to pick from with a click or with Enter.</summary>
internal static class PlaceListBox
{
    /// <param name="text">The height of the text.</param>
    /// <param name="pick">A line has been clicked, or Enter pressed on it; null: beside every line.</param>
    public static ListBox Make(ObservableCollection<PlaceItem> items, double text, Action<PlaceItem?> pick)
    {
        var row = new PlaceRowView(text);
        var list = new ListBox
        {
            ItemsSource = items, SelectionMode = SelectionMode.Single, Background = Brushes.Transparent, Padding = default,
            ItemTemplate = new FuncDataTemplate<PlaceItem>((_, _) => row.Make()),
        };
        ScrollViewer.SetHorizontalScrollBarVisibility(list, ScrollBarVisibility.Disabled); // (long names end in dots, nothing is moved sideways)
        ScrollViewer.SetVerticalScrollBarVisibility(list, ScrollBarVisibility.Auto);
        // The game centres what stands in its lists; here every line goes from edge to edge. One that is marked or pointed at is lit up, and no more:
        // which one is picked is said by its bar.
        list.Styles.Add(new Style(x => x.OfType<ListBoxItem>()) { Setters = { new Setter(ContentControl.HorizontalContentAlignmentProperty, HorizontalAlignment.Stretch), new Setter(TemplatedControl.PaddingProperty, default(Thickness)), new Setter(Layoutable.MarginProperty, default(Thickness)), new Setter(Layoutable.MinHeightProperty, 0.0) } });
        list.Styles.Add(new Style(x => x.OfType<ListBoxItem>().Template().OfType<ContentPresenter>().Name("PART_ContentPresenter")) { Setters = { new Setter(ContentPresenter.HorizontalContentAlignmentProperty, HorizontalAlignment.Stretch), new Setter(ContentPresenter.BackgroundProperty, Brushes.Transparent), new Setter(ContentPresenter.ForegroundProperty, PanelLook.Colour(list, PanelLook.ListText, Colors.White).ToBinding()) } });
        foreach (string state in new[] { ":pointerover", ":selected" })
            list.Styles.Add(new Style(x => x.OfType<ListBoxItem>().Class(state).Template().OfType<ContentPresenter>().Name("PART_ContentPresenter")) { Setters = { new Setter(ContentPresenter.BackgroundProperty, PanelLook.Colour(list, PanelLook.Pointed, Color.FromRgb(61, 86, 95)).ToBinding()) } });
        list.AddHandler(InputElement.TappedEvent, (_, e) => pick((e.Source as Visual)?.FindAncestorOfType<ListBoxItem>(includeSelf: true)?.DataContext as PlaceItem));
        list.AddHandler(InputElement.KeyDownEvent, (_, e) =>
        {
            if (e.Key != Key.Enter)
                return;
            e.Handled = true;
            pick(list.SelectedItem as PlaceItem);
        }, RoutingStrategies.Tunnel);
        return list;
    }
}
