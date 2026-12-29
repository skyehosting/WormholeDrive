using System.ComponentModel;
using WormholeDrive.Rules;

namespace WormholeDrive.Game.Client;

/// <summary>One line of the list on screen. It stays the same object while what it says changes, so that it keeps its place, and whoever has marked it their mark.</summary>
internal sealed class PlaceItem : INotifyPropertyChanged
{
    private static readonly PropertyChangedEventArgs Everything = new("");
    private (PlaceLine Line, bool Picks, bool Chosen) _now;

    public event PropertyChangedEventHandler? PropertyChanged;

    public PlaceLine Line => _now.Line;
    public PlaceRow? Row => _now.Line.Row;

    public bool IsHeading => Row == null && _now.Line.Note == null;
    public bool IsNote => _now.Line.Note != null;
    public bool IsRow => Row != null;
    public string Heading => _now.Line.Heading;
    public string Note => _now.Line.Note ?? "";
    public string Name => Row?.Name ?? "";
    /// <summary>What the drive is set to.</summary>
    public bool Chosen => _now.Chosen;
    public bool CanPick => _now.Picks && Row is { Why: null };
    /// <summary>How far, at the end of the line.</summary>
    public string Far => Row?.Km is { } km ? RoughKm.Text(km) : "";
    /// <summary>What it is, what is to be known before flying there, and why it can't be picked.</summary>
    public string Sub => string.Join(", ", new[] { Row?.Sub ?? "", Row?.Why ?? "" }.Where(t => t.Length > 0));
    public double Shade => Row is { Why: not null } ? 0.55 : 1;

    /// <param name="picks">Whether this list is one to pick from; else it is only read.</param>
    /// <param name="chosen">The drive is set to it.</param>
    public void Say(PlaceLine line, bool picks, bool chosen)
    {
        if (_now == (line, picks, chosen))
            return;
        _now = (line, picks, chosen);
        PropertyChanged?.Invoke(this, Everything);
    }
}
