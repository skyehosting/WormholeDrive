using Keen.VRage.Library.Mathematics;
using WormholeDrive.Rules;

namespace Eyes;

/// <summary>What a player saw go wrong with one other ship: the worst of each kind, how often, and when.</summary>
sealed class Fault { public int Times; public double Worst; public string When = ""; public double Seconds; }

/// <summary>
/// My own measuring, by the eye: a ship is a box, seen through holes and mist at nine points of it; a jump counts in metres and in pixels of a 1080-line screen
/// seen 70 degrees high. Everything is told against the player's own ship, along and across the tunnel as it is drawn.
/// </summary>
sealed class Watcher(Game game, Craft other, bool masked)
{
    private const double Pixel = 70 * Math.PI / 180 / 1080;
    public Craft Other => other;
    public Dictionary<string, Fault> Faults { get; } = [];
    public bool Ever;
    /// <summary>Every time it came or went at once, what happened in that frame, how far off it was and how big.</summary>
    public List<(string Kind, string Why, double Off, double Px, double At)> Changes { get; } = [];
    private Craft? _mine;
    private bool _eyesIn, _aboard, _ownExit; private double _near;
    public double CarriedFor, FastestNear, HardestPush;

    private bool _had, _carried, _far; private double _open;
    private Vector3D _at, _v; private double _t, _dt, _s, _px; private bool _hasV;
    private Quaternion _turn, _trueTurn, _inIt = Quaternion.Identity; private Leg _leg; private Stage _stage; private Vector3D _trueRel; private bool _together;
    private double _backSince = double.NaN, _standSince = double.NaN, _ghostSince = double.NaN, _unseenSince = double.NaN;
    private readonly Queue<(double T, double S)> _past = new();

    /// <summary>By how much its picture points another way than the tunnel leads.</summary>
    public double TurnedBy => Angle(_turn, Quaternion.Identity);
    public Vector3D Rel { get; private set; }
    public double Sight { get; private set; }
    public bool Carried => _carried;
    public double TrueZ { get; private set; }
    public double GapToMe { get; private set; }

    private void Add(string kind, double size, double now, string what, double seconds = 0)
    {
        if (!Faults.TryGetValue(kind, out Fault? f)) Faults[kind] = f = new Fault();
        f.Times++;
        f.Seconds += seconds;
        if (size > f.Worst) (f.Worst, f.When) = (size, $"t={now:0.00} {what}");
    }

    public void See(double now)
    {
        Craft me = game.Me;
        if (me == other || me.Stage == Stage.Early || game.True(me) is not { } self) { _had = false; return; }
        if (game.Where(other) is not { } w)
        {
            _had = false; Sight = 0; _carried = false;
            return;
        }
        Way line = game.Drawn;
        Quaternion back = Quaternion.Inverse(Flying.Frame(line.Axis)), turn = Quaternion.Normalize(back * w.Turn), trueTurn = game.True(other)!.Value.Turn;
        Vector3D Local(Vector3D v) { Vector3D l = line.Across(v); return new Vector3D(l.X, l.Y, Vector3D.Dot(v, line.Axis)); }
        Vector3D rel = Local(w.At - self.Seen.At), trueRel = Local(w.True.At - self.Seen.At);
        bool together = trueRel.Length() < 3e4;
        double dist = (w.At - game.EyeAt).Length();
        Rel = rel; TrueZ = together ? trueRel.Z : double.NaN;
        double sight = 0, open = dist < 4000 ? 0 : 1; // open: how much of it no edge and no wall hides
        if (dist < 4000)
            for (int i = 0; i < 3; i++)
                for (int j = 0; j < 3; j++)
                {
                    double c = game.Clear(w.At + Vector3D.Transform(new Vector3D((j - 1) * 0.35 * other.X, (j - 1) * 0.35 * other.Y, (i - 1) * 0.9 * other.Half), w.Turn), masked);
                    (sight, open) = (sight + Math.Max(0, c) / 9, open + (c < 0 ? 0 : 1 / 9.0));
                }
        double nearEnd = Math.Max(1, dist - other.Half), px = Math.Max(Math.Sqrt(other.X * other.Y), 1) / nearEnd / Pixel;
        double dt = now - _t;
        string Here() => $"{game.Leg}/{other.Stage} {(w.Carried ? "picture" : "itself")} at {rel.Z:+0.0;-0.0} m, {new Vector3D(rel.X, rel.Y, 0).Length():0.0} aside, {px:0} px, seen {100 * sight:0}%";
        bool stepsOver = _had && (game.Leg != _leg || other.Stage != _stage);
        double tunnel = game.Leg == Leg.Lane ? 6 * game.Wide : Vector3D.Dot(self.Seen.Speed, line.Axis);
        if (w.Carried) { CarriedFor += _had ? dt : 0; Ever = true; }

        // (Crossed over to another ship: from here on all is told from that one.)
        if (_mine != null && _mine != me && _had && game.True(_mine) is { } old) { Vector3D by = Local(old.Seen.At - self.Seen.At); if (by.Length() < 3e4) (_at, _hasV) = (_at + by, false); else _had = false; }
        _mine = me;
        if (_had && dt > 0)
        {
            // 1. There one frame and gone the next, or the other way round. (Not what an edge or a wall comes before.)
            double size = dist < 4000 ? _far ? px : Math.Max(px, _px) : _px;
            string why = $"{_leg}/{_stage} {(_carried ? "picture" : "itself")} -> {(game.Leg == _leg && other.Stage == _stage && w.Carried == _carried ? "same" : $"{game.Leg}/{other.Stage} {(w.Carried ? "picture" : "itself")}")}{(game.EyesIn && !_eyesIn ? ", eyes go in" : !game.EyesIn && _eyesIn ? ", eyes come out" : "")}{(game.Aboard && !_aboard ? ", becomes own" : "")}{(!game.OwnExit && _ownExit ? ", exit no longer own" : "")}{(other.Stage == Stage.Dead ? ", dead" : "")}{(!me.WasTold ? ", who looks was never let in" : "")}";
            double nearer = _s >= 0.4 ? _near : nearEnd;
            if (size >= 6 && _s - sight >= 0.4 && sight < 0.2 && open > 0.5) { Add("VANISH", size * _s, now, $"{100 * _s:0}% -> {Here()}, was {_leg}/{_stage} {(_carried ? "picture" : "itself")} at {_at.Z:+0;-0}"); Changes.Add(("VANISH", why, nearer, size, now)); }
            if (size >= 6 && sight - _s >= 0.4 && _s < 0.2 && _open > 0.5) { Add("APPEAR", size * sight, now, $"{100 * _s:0}% -> {Here()}, was {_leg}/{_stage} {(_carried ? "picture" : "itself")} at {_at.Z:+0;-0}"); Changes.Add(("APPEAR", why, nearer, size, now)); }
            // 2. A jump, or a jerk.
            Vector3D v = (rel - _at) / dt;
            if (v.Length() > 5000) _hasV = false; // (it was, or is, a world away: that is seen above)
            if (_hasV && (w.Carried || _carried) && Math.Max(sight, _s) > 0.05)
            {
                Vector3D off = rel - _at - _v * dt;
                double push = off.Length() * 2 / (dt * (dt + _dt)), pixels = (off.Length() - Math.Abs(off.Z) * 0.8) / Math.Max(1, nearEnd) / Pixel + Math.Abs(off.Z) / nearEnd * px;
                // (What a push of 200 m/s2 does in so long a frame is no jump.)
                double more = off.Length() - 0.5 * 200 * dt * (dt + _dt) / 1;
                if (off.Length() > 0.25 && more > 0 && pixels > 4) Add("JUMP", off.Length(), now, $"by {off.X:0.0},{off.Y:0.0},{off.Z:0.0} m, {pixels:0} px, frame {1000 * dt:0} ms, {Here()}, was {(_carried ? "picture" : "itself")}");
                if (w.Carried && _carried && dt < 0.05 && Math.Max(sight, _s) > 0.3) HardestPush = Math.Max(HardestPush, push);
            }
            if (!_carried && !w.Carried) { Vector3D tv = Local(w.True.Speed - self.Seen.Speed); v = tv; }
            (_v, _hasV) = (v, v.Length() < 5000);
            // 3. Turned in one frame by more than the ship itself was.
            // (With the tunnel as it is drawn swaying is no turning either.)
            Quaternion inIt = Quaternion.Normalize(back * (game.Leg == Leg.Lane && !game.Tilt.IsNone ? Quaternion.Inverse(game.Tilt.Still(Quaternion.Identity)) * w.Turn : w.Turn));
            double turned = Math.Min(Angle(_turn, turn), Angle(_inIt, inIt)), truly = _stage == other.Stage && _leg == game.Leg ? Angle(_trueTurn, trueTurn) : 0;
            if ((w.Carried || _carried) && Math.Max(sight, _s) > 0.05 && turned - truly > 3) Add("TURNS", turned, now, $"by {turned:0} degrees in a frame, {Here()}");
            // 4. Against the walls.
            if (w.Carried && _carried && sight > 0.3 && px > 6)
            {
                double z = game.Self + rel.Z;
                bool inside = game.Leg == Leg.Before ? z > other.Half : game.Leg == Leg.Lane ? z > game.EntranceZ && z < game.ExitZ : z < -other.Half;
                double against = v.Z + tunnel;
                Time(ref _backSince, inside && against < -1.5, "BACKWARDS", 0.25, $"{against:0} m/s against the walls");
                Time(ref _standSince, inside && Math.Abs(against) < 2, "STANDS", 0.5, "in the tunnel");
                if (dist < 200) FastestNear = Math.Max(FastestNear, Math.Abs(v.Z));
            }
            else (_backSince, _standSince) = (double.NaN, double.NaN);
        }
        else _hasV = false;

        // 5. In the player's own ship.
        double Gap(Vector3D at, Craft a) => Math.Max(Math.Abs(at.Z) - other.Half - a.Half, Math.Max(Math.Abs(at.X) - (other.X + a.X) / 2, Math.Abs(at.Y) - (other.Y + a.Y) / 2));
        double gap = Gap(rel, me), trueGap = together ? Gap(trueRel, me) : double.PositiveInfinity;
        GapToMe = gap;
        if (w.Carried && sight > 0.02 && gap < 0 && trueGap > gap + 0.5) Add("IN MY SHIP", -gap, now, Here());
        // 6. Within reach in the picture and not in truth, or the other way round.
        Time(ref _ghostSince, w.Carried && sight > 0.3 && gap < 20 && trueGap > gap + 10, "SEEN, NOT THERE", 0.3, $"gap {gap:0} m drawn, {(double.IsInfinity(trueGap) ? "elsewhere" : $"{trueGap:0} m")} in truth", Math.Max(0, gap));
        Time(ref _unseenSince, w.Carried && trueGap < 20 && gap > trueGap + 10, "THERE, NOT SEEN", 0.3, $"gap {trueGap:0} m in truth, {gap:0} m drawn");
        // 7. Through the edge of a ring, or the wall.
        if (sight > 0.1 && px > 6 && dist < 4000 && (w.Carried || game.Leg == Leg.Lane))
        {
            Vector3D c = w.At;
            if (game.Leg == Leg.Lane && !game.Tilt.IsNone) c = game.Tilt.Swayed(game.Pivot, c);
            double z = line.Along(c), edge = 0;
            Vector3D a = line.Aside(c);
            for (int i = 0; i < 4; i++) edge = Math.Max(edge, new Vector3D(a.X + ((i & 1) == 0 ? 1 : -1) * other.X / 2, a.Y + ((i & 2) == 0 ? 1 : -1) * other.Y / 2, 0).Length());
            foreach ((double ring, double wide, string which) in game.Leg == Leg.Lane ? new[] { (game.ExitZ, game.Wide, "exit"), (game.EntranceZ, game.Wide, "entrance") } : [(0.0, game.Wide, game.Leg == Leg.Before ? "entrance" : "exit")])
                if (Math.Abs(z - ring) < other.Half && edge > wide * 1.02) Add("RING'S EDGE", edge - wide, now, $"{edge - wide:0.0} m out of the {which}'s ring of {wide:0} m, {Here()}");
            bool within = game.Leg == Leg.Lane ? z > game.EntranceZ + other.Half && z < game.ExitZ - other.Half : game.Leg == Leg.Before ? z > other.Half : z < -other.Half;
            if (within && edge > game.Wide * 1.02) Add("WALL", edge - game.Wide, now, $"{edge - game.Wide:0.0} m out of the wall of {game.Wide:0} m, {Here()}");
        }
        // 8. Away from its place long after.
        bool over = game.Leg == Leg.After && other.Stage == Stage.Out || other.Stage == Stage.World && game.Leg == Leg.Before;
        double offBy = w.Carried ? together ? (rel - trueRel).Length() : 1e9 : 0;
        if (over && offBy > 0.5 && now - Math.Max(double.IsNaN(other.OutAt) ? 0 : other.OutAt, double.IsNaN(me.OutAt) ? 0 : me.OutAt) / game.Pace > 6) Add("STAYS AWAY", offBy, now, Here());
        if (over && w.Carried && now - Math.Max(double.IsNaN(other.OutAt) ? 0 : other.OutAt, double.IsNaN(me.OutAt) ? 0 : me.OutAt) / game.Pace > 40) Add("NEVER ENDS", offBy, now, $"truly {trueRel.Z:+0;-0}, {Here()}");
        if (w.Carried && !game.EverPassage) Add("OUTSIDER", offBy, now, Here());

        _inIt = Quaternion.Normalize(back * (game.Leg == Leg.Lane && !game.Tilt.IsNone ? Quaternion.Inverse(game.Tilt.Still(Quaternion.Identity)) * w.Turn : w.Turn));
        (_far, _open, _eyesIn, _aboard, _ownExit, _near) = (dist >= 4000, open, game.EyesIn, game.Aboard, game.OwnExit, nearEnd);
        (_had, _at, _t, _dt, _s, _px, _carried, _turn, _trueTurn, _leg, _stage, _trueRel, _together) = (true, rel, now, dt, sight, px, w.Carried, turn, trueTurn, game.Leg, other.Stage, trueRel, together);
        Sight = sight;

        void Time(ref double since, bool now1, string kind, double least, string what, double nearer = 0)
        {
            if (!now1) { since = double.NaN; return; }
            if (double.IsNaN(since)) since = now;
            if (now - since >= least) Add(kind, now - since, now, $"for {now - since:0.0} s: {what}, {Here()}", dt);
        }
    }

    public static double Angle(Quaternion a, Quaternion b) => 2 * Math.Acos(Math.Min(1, Math.Abs((double)Quaternion.Dot(a, b)))) * 180 / Math.PI;
}
