namespace WormholeDrive.Rules;

/// <summary>
/// What a player's game has of a list, on the server's side: works out what it has to be told next. The whole list goes once; after
/// that only rows that read otherwise, and distances as pairs of numbers, so that a ship on its way costs next to nothing.
/// </summary>
public sealed class RowChanges(int round, string drive)
{
    private readonly Dictionary<string, (int Number, PlaceRow Row)> _sent = new();
    private PlacesHead? _head;
    private int _next;

    public int Round => round;
    public string Drive => drive;

    public PlacesNews Whole(PlacesHead head, IReadOnlyList<PlaceRow> rows)
    {
        _head = head;
        _sent.Clear();
        _next = 0;
        foreach (PlaceRow row in rows)
            _sent[row.Id] = (_next++, row);
        return new PlacesNews(round, drive, head, rows);
    }

    /// <summary>Null: nothing has changed.</summary>
    public PlaceChanges? Next(PlacesHead head, IReadOnlyList<PlaceRow> rows)
    {
        List<PlaceRow> other = [];
        List<double[]> km = [];
        HashSet<string> there = new();
        foreach (PlaceRow row in rows)
        {
            there.Add(row.Id);
            bool known = _sent.TryGetValue(row.Id, out var before);
            if (known && before.Row == row)
                continue;
            if (known && row.Km is { } far && before.Row with { Km = far } == row)
                km.Add([before.Number, far]);
            else
                other.Add(row);
            _sent[row.Id] = (known ? before.Number : _next++, row);
        }
        List<string> gone = _sent.Keys.Where(id => !there.Contains(id)).ToList();
        foreach (string id in gone)
            _sent.Remove(id);
        if (other.Count + km.Count + gone.Count == 0 && head == _head)
            return null;
        PlacesHead? changed = head == _head ? null : head;
        _head = head;
        return new PlaceChanges(round) { Head = changed, Rows = Some(other), Gone = Some(gone), Km = Some(km) };
    }

    private static List<T>? Some<T>(List<T> all) => all.Count > 0 ? all : null;
}

/// <summary>The other end of <see cref="RowChanges"/>: the list as this player's game has it.</summary>
public sealed class PlaceList
{
    private readonly List<string> _numbers = []; // the rows' ids, in the order they came
    private readonly Dictionary<string, PlaceRow> _rows = new();

    /// <summary>Which list this is; 0: none has come yet.</summary>
    public int Round { get; private set; }
    public string Drive { get; private set; } = "";
    public PlacesHead Head { get; private set; } = new((string?)null);
    public IReadOnlyCollection<PlaceRow> Rows => _rows.Values;

    public void Take(PlacesNews news)
    {
        (Round, Drive, Head) = (news.Round, news.Drive, news.Head);
        _numbers.Clear();
        _rows.Clear();
        foreach (PlaceRow row in news.Rows)
            Put(row);
    }

    /// <summary>False: it is about another list than this one.</summary>
    public bool Take(PlaceChanges changes)
    {
        if (changes.Round != Round || Round == 0)
            return false;
        Head = changes.Head ?? Head;
        foreach (string id in changes.Gone ?? [])
            _rows.Remove(id);
        foreach (PlaceRow row in changes.Rows ?? [])
            Put(row);
        foreach (double[] pair in changes.Km ?? [])
            if (pair is [>= 0 and var number, var km] && number < _numbers.Count && _rows.TryGetValue(_numbers[(int)number], out PlaceRow? row))
                _rows[row.Id] = row with { Km = km };
        return true;
    }

    private void Put(PlaceRow row)
    {
        // (One that had gone and comes back gets a new number, as it does on the server.)
        if (!_rows.ContainsKey(row.Id))
            _numbers.Add(row.Id);
        _rows[row.Id] = row;
    }
}
