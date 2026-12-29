/// <summary>What a method did in one version next to what it does in another, lined up by what is the same in both.</summary>
internal sealed class SideBySide
{
    private const int Around = 3, Narrowest = 40, Widest = 100; // instructions shown round a change; letters
    private readonly record struct Row(char Mark, string Old, string New, bool Part);
    private readonly IReadOnlyList<Row> _rows;

    private SideBySide(IReadOnlyList<Row> rows) => _rows = rows;

    public static SideBySide Of(Inside old, Inside now)
    {
        List<(int Old, int New, bool Alike)> lines = LineUp([.. old.Steps.Select(s => Numbering.Without(s.Text))], [.. now.Steps.Select(s => Numbering.Without(s.Text))]);
        var pairs = new Pairs();
        // (The places to jump to first: which is which shows by where they are, not by who jumps there.)
        foreach ((int o, int n, _) in lines.Where(l => l.Alike && old.Steps[l.Old].Does.EndsWith(':')))
            pairs.Same(old.Steps[o], now.Steps[n]);
        bool[] same = [.. lines.Select(l => l.Alike && pairs.Same(old.Steps[l.Old], now.Steps[l.New]))];
        var before = new Numbering();
        string[] was = [.. old.Steps.Select(s => s.Reading(before))];
        var after = new Numbering(before, pairs.There);
        string[] @is = [.. now.Steps.Select(s => s.Reading(after))];
        var rows = new List<Row>();
        for (int i = 0; i < same.Length; i++)
        {
            (int o, int n, _) = lines[i];
            if (!same[i] && o >= 0 && n >= 0 && was[o] == @is[n]) // (another one of the same name, from elsewhere)
                (was[o], @is[n]) = (old.Steps[o].Reading(before, true), now.Steps[n].Reading(after, true));
            rows.Add(new Row(same[i] ? ' ' : o < 0 ? '+' : n < 0 ? '-' : '~', o < 0 ? "" : was[o], n < 0 ? "" : @is[n], (n < 0 ? old.Steps[o] : now.Steps[n]).Does == Step.Part));
        }
        return new SideBySide(rows);
    }

    /// <summary>How many instructions are others, gone or new.</summary>
    public int Changes => _rows.Count(r => r.Mark != ' ');

    /// <summary>The changes, each with what is round it.</summary>
    /// <param name="old">What to write above the old, and <paramref name="now"/> above the new.</param>
    public void Print(TextWriter to, string old, string now)
    {
        bool[] shown = [.. _rows.Select((_, i) => _rows.Skip(i - Around).Take(Math.Min(i, Around) + 1 + Around).Any(r => r.Mark != ' '))];
        int width = Math.Clamp(_rows.Where((_, i) => shown[i]).Select(r => r.Old.Length).Append(0).Max(), Narrowest, Widest), next = 0, part = -1;
        void Line(char mark, string left, string right)
        {
            to.WriteLine($"  {mark} {left[..Math.Min(width, left.Length)].PadRight(width)} | {right}".TrimEnd());
            for (int i = width; i < left.Length; i += width - 2)
                to.WriteLine($"      {left[i..Math.Min(i + width - 2, left.Length)].PadRight(width - 2)} |");
        }
        void Go(int row)
        {
            if (row > next)
                to.WriteLine($"      ... {row - next} the same");
            if (row < _rows.Count)
                Line(_rows[row].Mark, _rows[row].Old, _rows[row].New);
            next = row + 1;
        }
        Line(' ', old, now);
        for (int i = 0; i < _rows.Count; i++)
        {
            part = _rows[i].Part ? i : part;
            if (shown[i] && part >= next && part < i)
                Go(part);
            if (shown[i])
                Go(i);
        }
        Go(_rows.Count);
    }

    /// <summary>The most that can be lined up in order. What is gone and what came in its place are put together; -1 where there is nothing to go with.</summary>
    private static List<(int Old, int New, bool Alike)> LineUp(string[] old, string[] now)
    {
        int start = 0, end = 0;
        while (start < old.Length && start < now.Length && old[start] == now[start])
            start++;
        while (end < old.Length - start && end < now.Length - start && old[^(end + 1)] == now[^(end + 1)])
            end++;
        int olds = old.Length - end, nows = now.Length - end;
        int[,] most = new int[olds - start + 1, nows - start + 1];
        for (int o = olds - 1; o >= start; o--)
            for (int n = nows - 1; n >= start; n--)
                most[o - start, n - start] = old[o] == now[n] ? most[o - start + 1, n - start + 1] + 1 : Math.Max(most[o - start + 1, n - start], most[o - start, n - start + 1]);
        List<(int, int, bool)> lines = [.. Enumerable.Range(0, start).Select(i => (i, i, true))];
        List<int> gone = [], added = [];
        void Settle()
        {
            for (int i = 0; i < Math.Max(gone.Count, added.Count); i++)
                lines.Add((i < gone.Count ? gone[i] : -1, i < added.Count ? added[i] : -1, false));
            gone.Clear();
            added.Clear();
        }
        for (int o = start, n = start; o < olds || n < nows;)
            if (o < olds && n < nows && old[o] == now[n])
            {
                Settle();
                lines.Add((o++, n++, true));
            }
            else if (n == nows || o < olds && most[o - start + 1, n - start] >= most[o - start, n - start + 1])
                gone.Add(o++);
            else
                added.Add(n++);
        Settle();
        return [.. lines, .. Enumerable.Range(0, end).Select(i => (olds + i, nows + i, true))];
    }

    /// <summary>Which local, which place to jump to of the new is which of the old: one goes with one, from the first time on.</summary>
    private sealed class Pairs
    {
        private readonly Dictionary<string, string> _there = new(), _here = new();

        /// <summary>Each mark of the new, and what it is in the old.</summary>
        public IReadOnlyDictionary<string, string> There => _there;

        /// <summary>Whether two instructions that read alike are about the same things too.</summary>
        public bool Same(Step old, Step now)
        {
            bool same = true;
            foreach ((string there, string here) in Numbering.In(old.Text).Zip(Numbering.In(now.Text)))
                if (!_there.ContainsKey(here) && !_here.ContainsKey(there))
                    (_there[here], _here[there]) = (there, here);
                else
                    same &= _there.GetValueOrDefault(here) == there;
            return same;
        }
    }
}
