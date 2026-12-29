namespace WormholeDrive.Rules;

/// <summary>How many are in a wormhole's tunnel and haven't come out yet: it stays until nobody is. Each is counted by their <see cref="Seat"/>.</summary>
public sealed class Riders
{
    private readonly HashSet<Seat> _seats = new();

    public int Count => _seats.Count;

    internal void Add(Seat seat) => _seats.Add(seat);
    internal void Remove(Seat seat) => _seats.Remove(seat);
}
