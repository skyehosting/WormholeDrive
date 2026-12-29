using WormholeDrive.Rules;

namespace WormholeDrive.Tests;

/// <summary>One situation from beginning to end: the server at 60 steps a second, and every player's game in its own uneven frames.</summary>
sealed class Scene(Crossing world, Net net, double fps, int seed)
{
    private readonly Random _chance = new(seed);
    private readonly List<double> _next = [];

    public Crossing World => world;
    public List<Client> Clients { get; } = [];
    public List<Judge> Judges { get; } = [];
    public List<Between> Pairs { get; } = [];
    public Action<Client, double>? Each { get; set; }
    /// <summary>When the first ship's nose is at the opening: time 0 of the charts.</summary>
    public double Zero => world.Ships.Select(s => s.TouchedAt).Where(t => !double.IsNaN(t)).DefaultIfEmpty(0).Min();

    /// <summary>This one looks at all the others.</summary>
    public Client Watch(Traveller me, bool behind = false, bool fly = true, bool sky = true, bool masked = false)
    {
        var client = new Client(world, me, behind ? Hulls.Behind(me.Hull) : Hulls.Cockpit(me.Hull), net, seed + Clients.Count, fly) { SkyLeavesShips = sky, Masked = masked, JoinsAt = world.JoinsAt };
        Clients.Add(client);
        List<Traveller> others = world.Ships.Where(s => s != me).ToList();
        // (Ships of other wormholes are only watched for being left alone.)
        Judges.AddRange(others.Select(o => new Judge(client, o)));
        others.RemoveAll(s => s.Stranger != null);
        for (int i = 0; i < others.Count; i++)
            for (int j = i + 1; j < others.Count; j++)
                Pairs.Add(new Between(client, others[i], others[j]));
        return client;
    }

    public Scene Run(double after = 6, double longest = 200)
    {
        double end = double.PositiveInfinity;
        _next.AddRange(Clients.Select(_ => _chance.NextDouble() / fps));
        while (world.Now < Math.Min(longest, end))
        {
            world.Tick(net.Local ? Frame() : Crossing.Usual);
            if (double.IsInfinity(end) && world.Ships.All(s => s.StopsAt != null || s.Where >= Stretch.Exit))
                end = world.Now + after;
            foreach (Client c in Clients)
                c.Sample();
            for (int i = 0; i < Clients.Count; i++)
                if (net.Local)
                    Show(Clients[i], world.Now);
                else
                    for (; _next[i] <= world.Now + Crossing.Usual; _next[i] += Frame())
                        if (_next[i] >= world.Now)
                            Show(Clients[i], _next[i]);
        }
        return this;
    }

    /// <summary>How long the next frame is: uneven, and now and then one that hangs.</summary>
    private double Frame() => (1 + 0.35 * (2 * _chance.NextDouble() - 1)) / fps + (_chance.NextDouble() < 0.004 ? 0.05 : 0);

    private void Show(Client client, double now)
    {
        client.Frame(now);
        foreach (Judge j in Judges)
            if (j.Client == client)
                j.See(now);
        foreach (Between p in Pairs)
            if (p.Of(client))
                p.See(now);
        Each?.Invoke(client, now);
    }
}
