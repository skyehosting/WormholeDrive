using Keen.VRage.Core;
using Keen.VRage.Core.Model;
using Keen.VRage.Core.Render.Materials;
using Keen.VRage.DCS.Components;
using Keen.VRage.Library.Definitions;
using Keen.VRage.Library.Extensions;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Library.Utils;
using SE2Core;
using WormholeDrive.Game.Effects;
using WormholeDrive.Rules;

namespace WormholeDrive.Game.Client;

/// <summary>
/// The windows and canopies of a ship that goes through an opening, and the visors of those aboard. The shroud covers what is solid,
/// which it finds by its depth, and glass has none: what had gone in went on mirroring the sky and the sun past the edge of the
/// opening, on panes that hung in empty space. So while they go through they wear glass that is cut off there, to the pixel
/// (<see cref="CutGlass"/>). Only on this player's screen, and only what is drawn: the game never hears of it, and everything is as
/// it was once they are through.
/// </summary>
internal sealed class PassingGlass : IDisposable
{
    private const double LookEvery = 1; // s between looks for the glass on somebody: they are built on, broken and climbed into meanwhile
    private const double Keep = 10;     // s they go on wearing ours once they are through, or longer while in the lanes: they come out of an opening next
    private const int AtOnce = 48;      // models that are changed in one frame: the renderer goes over all the materials of each

    /// <summary>Somebody who goes through, or did a moment ago.</summary>
    private sealed class Wearer
    {
        /// <summary>When they last went through.</summary>
        public double PassedAt { get; set; }
        public double LookedAt { get; set; } = double.NegativeInfinity;
        /// <summary>Of theirs, what is still to be changed, and what wears ours.</summary>
        public Queue<DrawnModels.Drawn> Waiting { get; } = new();
        public Dictionary<RenderId, DrawnModels.Drawn> Worn { get; } = new();
    }

    private readonly List<GlassCut> _openings = new();
    private readonly Dictionary<Entity, Wearer> _wearers = new();
    /// <summary>All that wear ours now: somebody in a seat is found with the ship as well as by themselves.</summary>
    private readonly HashSet<RenderId> _worn = new();
    /// <summary>Whether a kind of model has glass in it, for those met so far.</summary>
    private readonly Dictionary<ResourceHandle, bool> _glazed = new();
    private CutGlass? _glass;
    private bool _broken;
    private int _said;
    private double _saidAt = double.NegativeInfinity;

    /// <summary>As a world is shown: the game compiles the shader for it, which can take a while the first time. (Else it is made as somebody first goes through.)</summary>
    public void Prepare()
    {
        if (_broken || _glass != null)
            return;
        if (Hooks.GlassGoesIn?.On != true)
        {
            _broken = true; // (the log says why, with the other features)
            return;
        }
        try
        {
            _glass = new CutGlass();
        }
        catch (Exception ex)
        {
            Fail(ex);
        }
    }

    /// <summary>For every mouth somebody goes through, each frame, after <see cref="WhoPasses.Room"/> for it.</summary>
    /// <param name="passers">Who goes through it (<see cref="WhoPasses.Passers"/>).</param>
    public void Passes(GlassCut opening, IEnumerable<Entity> passers, double now)
    {
        if (_broken)
            return;
        _openings.Add(opening);
        foreach (Entity who in passers)
        {
            if (!_wearers.TryGetValue(who, out Wearer? wearer))
                _wearers[who] = wearer = new Wearer();
            wearer.PassedAt = now;
        }
    }

    /// <summary>Once a frame, after every mouth.</summary>
    public void Settle(Vector3D eye, double now)
    {
        try
        {
            if (_broken || _glass == null && _openings.Count == 0)
                return;
            Prepare();
            _glass?.Ask(now);
            if (_glass is not { Ready: true })
                return; // (nobody may wear it yet, and it is as it always was)
            _glass.Tell(GlassCut.Told(_openings, eye));
            int left = AtOnce;
            // (One of them is looked over in a frame, whoever has waited longest: a big ship takes a moment, and a convoy as many.)
            Wearer? next = _wearers.Values.Where(w => w.PassedAt == now && now - w.LookedAt > LookEvery).MinBy(w => w.LookedAt);
            foreach ((Entity who, Wearer wearer) in _wearers.ToList())
                if (wearer.PassedAt == now)
                    PutOn(who, wearer, wearer == next, now, ref left);
                // (Where somebody is gone, so are their models; but not whoever sat in a ship that is lost and got away.)
                else if (who.Gone() || now - wearer.PassedAt > Keep && !InLane(who))
                {
                    TakeOff(wearer, ref left);
                    if (wearer.Worn.Count == 0)
                        _wearers.Remove(who);
                }
            Say(now);
        }
        catch (Exception ex)
        {
            Fail(ex);
        }
        finally
        {
            _openings.Clear();
        }
    }

    private static bool InLane(Entity who) => who.Data.TryGet<WorldTransform>(out WorldTransform at) && TransitLanes.LaneAt(at.Position) >= 0;

    private void PutOn(Entity who, Wearer wearer, bool look, double now, ref int left)
    {
        if (look)
        {
            wearer.LookedAt = now;
            Look(who, wearer);
        }
        while (left > 0 && wearer.Waiting.TryDequeue(out DrawnModels.Drawn? model))
            if (model.Alive && _worn.Add(model.Model.Id))
            {
                wearer.Worn[model.Model.Id] = model;
                model.Model.ChangeMaterialStates(_glass!.Swaps);
                left--;
            }
    }

    /// <summary>What glass there is on them now. What wears ours goes on doing so, if it is still there.</summary>
    private void Look(Entity who, Wearer wearer)
    {
        List<DrawnModels.Drawn> found;
        try
        {
            found = DrawnModels.On(who, Glazed, IsGlass);
        }
        catch (InvalidOperationException)
        {
            return; // (the game was just changing something on them: what was found last holds a while longer)
        }
        foreach (RenderId old in wearer.Worn.Where(w => !w.Value.Alive).Select(w => w.Key).ToList())
        {
            wearer.Worn.Remove(old);
            _worn.Remove(old);
        }
        wearer.Waiting.Clear();
        foreach (DrawnModels.Drawn model in found)
            if (!_worn.Contains(model.Model.Id))
                wearer.Waiting.Enqueue(model);
    }

    private bool Glazed(ResourceHandle kind)
    {
        if (!_glazed.TryGetValue(kind, out bool has))
            // (Of one the game says nothing about it is taken to have some: to be told so for nothing does a model no harm.)
            _glazed[kind] = has = !kind.IsGuid() || !kind.TryGetMetadata(out AssetModelMetadata about) || about.MaterialAssignment.Values.Any(IsGlass);
        return has;
    }

    private bool IsGlass(Guid material) => Singleton<DefinitionManager>.Instance.TryGetDefinition(material, out Definition? known) && known is MaterialDefinition drawn && IsGlass(drawn);

    private bool IsGlass(MaterialDefinition material) => material.DefaultState is { } state && _glass!.GamesStates.Contains(state.Guid);

    private void TakeOff(Wearer wearer, ref int left)
    {
        foreach ((RenderId id, DrawnModels.Drawn model) in wearer.Worn.ToList())
        {
            if (left <= 0)
                break;
            wearer.Worn.Remove(id);
            _worn.Remove(id);
            if (!model.Alive)
                continue;
            model.Model.UndoMaterialStateChanges(_glass!.Swaps);
            left--;
        }
    }

    /// <summary>A line in the log once all of theirs is changed, and once it is changed back, so it can be told afterwards what was cut off.</summary>
    private void Say(double now)
    {
        if (_worn.Count == _said || now - _saidAt < 2 || _wearers.Values.Any(w => w.Waiting.Count > 0))
            return;
        (_said, _saidAt) = (_worn.Count, now);
        Log.Write(_said == 0 ? "View: the windows and visors of those who went through wormholes are the game's own again."
            : $"View: {_said} models with windows or visors, on {_wearers.Values.Count(w => w.Worn.Count > 0)} who go through wormholes, are cut off at the opening.");
    }

    /// <summary>The old look, panes in empty space, is better than a wormhole that fails every frame: it is said once, and all glass is the game's own from then on.</summary>
    private void Fail(Exception ex)
    {
        _broken = true;
        Log.Write($"The windows and visors of ships going through wormholes can't be cut off at the opening in this game, so what they mirror may show past it: {ex.Message}");
        Dispose();
    }

    public void Dispose()
    {
        _openings.Clear();
        foreach (Wearer wearer in _wearers.Values)
            foreach (DrawnModels.Drawn model in wearer.Worn.Values)
                try
                {
                    if (_glass != null && model.Alive)
                        model.Model.UndoMaterialStateChanges(_glass.Swaps);
                }
                catch (Exception)
                {
                    // (one that can't be changed back is no reason to leave the others)
                }
        _wearers.Clear();
        _worn.Clear();
        (CutGlass? glass, _glass) = (_glass, null);
        glass?.Dispose();
    }
}
