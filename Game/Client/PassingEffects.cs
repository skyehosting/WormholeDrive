using Keen.VRage.Core;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.DCS.Accessors;
using Keen.VRage.DCS.Components;
using Keen.VRage.Game.Client.Effects.Components;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Render.Contracts;
using SE2Core;
using WormholeDrive.Rules;

namespace WormholeDrive.Game.Client;

/// <summary>
/// The flames, fires and smoke on a ship that goes through an opening. The game draws them as see-through things of their own, which
/// it averages with the shroud's sky instead of letting that cover them, so they showed on the far side of the opening where the
/// ship itself no longer does. Each one that has gone in with the ship is now hidden on this screen only, as the hull is, and shown
/// again as soon as it is out, or seen through the opening.
/// It is the game's own way to hide an effect, the one its map uses: the game goes on running it all the while and never hears of
/// it. Only the renderer drops what it had drawn of it, so it grows back from where it hangs when shown: a flame within a fifth of a
/// second, smoke within a few. Its light goes out and comes back with it, and with that its glare.
/// </summary>
internal sealed class PassingEffects(DrawnPlaces places) : IDisposable
{
    private const double Slack = 1; // metres: once hidden, how far one may be out again before it is shown (GoneIn.Hidden)

    /// <summary>A mouth a ship goes through this frame, as the shroud has it.</summary>
    private sealed record Opening(Vector3D Centre, Vector3D Way, double Radius, double Deep, double Wide);

    /// <summary>One who goes through this frame, where they are, and through which of this frame's openings.</summary>
    private sealed record Passer(Entity Who, WorldTransform At, List<int> Openings);

    private readonly List<Opening> _openings = new();
    /// <summary>Those who go through, by what their effects hang on.</summary>
    private readonly Dictionary<DEntity, Passer> _passers = new();
    /// <summary>Those whose whole picture is off on this screen (<see cref="WhoPasses.Hidden"/>): all they have burning goes with it.</summary>
    private readonly Dictionary<DEntity, Entity> _wholes = new();
    /// <summary>What has gone in this frame, and on whom it hangs.</summary>
    private readonly Dictionary<ParticleEffectHandle, Entity> _toHide = new();
    /// <summary>What is hidden now, on whom it hangs, and whether the game had it going when last looked at (it lights it then).</summary>
    private readonly Dictionary<ParticleEffectHandle, (Entity Owner, bool Going)> _hidden = new();
    private readonly List<ParticleEffectHandle> _was = new();
    private Vector3D _eye;
    private bool _broken;
    private int _told;
    private long _toldAt;

    /// <summary>For every mouth a ship goes through, each frame, after <see cref="WhoPasses.Room"/> for it.</summary>
    /// <param name="way">From the opening to where the ship is hidden.</param>
    /// <param name="room">How deep and how wide all in there is theirs, in radii (<see cref="WhoPasses.Room"/>); nothing of it while nobody is.</param>
    /// <param name="passers">Who goes through it (<see cref="WhoPasses.Passers"/>).</param>
    public void Passes(Vector3D centre, Vector3D way, double radius, (double Deep, double Wide) room, Vector3D eye, IEnumerable<Entity> passers)
    {
        if (_broken || room.Deep <= 0)
            return; // (nobody in there yet: nothing is hidden)
        try
        {
            _eye = eye;
            _openings.Add(new Opening(centre, way, radius, room.Deep, room.Wide));
            foreach (Entity who in passers)
            {
                if (!_passers.TryGetValue(who.DEntity, out Passer? on))
                {
                    if (who.Gone() || !places.Of(who, out WorldTransform at))
                        continue;
                    _passers[who.DEntity] = on = new Passer(who, at, new List<int>());
                }
                on.Openings.Add(_openings.Count - 1);
            }
        }
        catch (Exception ex)
        {
            Fail(ex);
        }
    }

    /// <summary>Once a frame, after every mouth and after <see cref="WhoPasses.Settle"/>: hides and shows what has changed.</summary>
    /// <param name="wholes">
    /// Those <see cref="WhoPasses"/> has taken out of the picture whole. The renderer keeps drawing their effects all the same: it
    /// doesn't ask whether what they hang on is shown, and it no longer moves that along, so a hidden ship's flames would hang still
    /// where it was hidden.
    /// </param>
    public void Settle(IReadOnlySet<Entity> wholes)
    {
        if (_broken)
            return;
        try
        {
            foreach (Entity whole in wholes)
                if (!whole.Gone())
                    _wholes[whole.DEntity] = whole;
            if (_openings.Count + _wholes.Count > 0)
                Find();
            if (_toHide.Count + _hidden.Count > 0)
                Apply();
            Tell();
        }
        catch (Exception ex)
        {
            Fail(ex);
        }
        finally
        {
            _openings.Clear();
            _passers.Clear();
            _wholes.Clear();
            _toHide.Clear();
        }
    }

    /// <summary>The old look, flames and all, is better than a wormhole that fails every frame: it is said once, and nothing is hidden any more.</summary>
    private void Fail(Exception ex)
    {
        _broken = true;
        Log.Write($"The flames, fire and smoke of ships going through wormholes can't be hidden in this game, so they may show past the opening: {ex.Message}");
        _openings.Clear();
        _passers.Clear();
        _wholes.Clear();
        _toHide.Clear();
        ShowAll();
    }

    public void Dispose()
    {
        _openings.Clear();
        _passers.Clear();
        _wholes.Clear();
        _toHide.Clear();
        ShowAll();
    }

    /// <summary>Which of the effects that hang on those who pass have gone in, for this viewer; and all of those who are out of the picture whole.</summary>
    private void Find()
    {
        foreach ((ParticleEffectHandle effect, EffectPlaces.Place place) in EffectPlaces.All)
        {
            if (effect.RootEntity is not { } owner || !Alive(effect))
                continue;
            if (_wholes.TryGetValue(owner, out Entity? whole))
            {
                _toHide[effect] = whole;
                continue;
            }
            if (!_passers.TryGetValue(owner, out Passer? on))
                continue;
            var onIt = (Vector3D)place.OnIt.Position;
            Vector3D spot = on.At.Position + (place.Upright ? onIt : Vector3D.Transform(onIt, on.At.Orientation));
            double slack = _hidden.ContainsKey(effect) ? Slack : 0;
            foreach (int i in on.Openings)
            {
                Opening o = _openings[i];
                // (Never as one of the crew: while their eyes are in the tunnel nothing is asked for here, and past the opening but beside
                // the tunnel the shroud hides the hull from them as from anyone.)
                if (GoneIn.Hidden(_eye - o.Centre, spot - o.Centre, o.Way, o.Radius, o.Deep, o.Wide, aboard: false, slack))
                {
                    _toHide[effect] = on.Who;
                    break;
                }
            }
        }
    }

    private void Apply()
    {
        _was.Clear();
        _was.AddRange(_hidden.Keys);
        foreach (ParticleEffectHandle effect in _was)
        {
            (Entity owner, bool was) = _hidden[effect];
            bool going = effect.IsActive;
            if (!Alive(effect) || owner.Gone())
                _hidden.Remove(effect); // gone, or on its way out: the game clears what was drawn of it itself
            else if (!_toHide.ContainsKey(effect))
            {
                _hidden.Remove(effect);
                Show(effect);
            }
            else if (going != was)
            {
                // The game started it again while it was hidden, and with that switched its light back on.
                if (going)
                    Lights(effect, false);
                _hidden[effect] = (owner, going);
            }
        }
        foreach ((ParticleEffectHandle effect, Entity owner) in _toHide)
            if (!_hidden.ContainsKey(effect))
            {
                Hide(effect);
                _hidden[effect] = (owner, effect.IsActive);
            }
    }

    /// <summary>
    /// Whether the game still has it. Once it is gone, or burns out on its way to being gone, the renderer may have let go of it: the
    /// game itself sends nothing to such a one (its own hiding for the map passes them by), and neither does this.
    /// </summary>
    private static bool Alive(ParticleEffectHandle effect) => !effect.IsDisposed && !effect.IsWaitingForDispose;

    private static void Hide(ParticleEffectHandle effect)
    {
        effect.SetEmittersVisible(false);
        Lights(effect, false);
    }

    private static void Show(ParticleEffectHandle effect)
    {
        effect.SetEmittersVisible(true);
        // A light the game has off (its effect stopped) it turns on itself as it starts that again.
        if (effect.IsActive)
            Lights(effect, true);
    }

    /// <summary>The lights an effect has, such as an engine's glow and its glare: out, or on again.</summary>
    private static void Lights(ParticleEffectHandle effect, bool on)
    {
        ParticleEffectEntity drawn = effect.ParticleEffectEntity;
        var lights = effect.ResolvedDefinition.ParticleLight;
        if (!drawn.IsValid || lights.IsDefaultOrEmpty)
            return;
        for (int i = 0; i < lights.Length; i++)
            drawn.SetLightVisible(i, on);
    }

    private void ShowAll()
    {
        foreach ((ParticleEffectHandle effect, (Entity owner, _)) in _hidden)
            try
            {
                if (Alive(effect) && !owner.Gone())
                    Show(effect);
            }
            catch (Exception)
            {
                // (one that can't be shown any more is no reason to leave the others hidden)
            }
        _hidden.Clear();
    }

    /// <summary>A line in the log as the number hidden changes, at most every two seconds, so it can be told afterwards what was hidden.</summary>
    private void Tell()
    {
        long now = Environment.TickCount64;
        if (_hidden.Count == _told || (_hidden.Count > 0 && now - _toldAt < 2000))
            return;
        (_told, _toldAt) = (_hidden.Count, now);
        Log.Write(_told == 0 ? "View: the flames, fires and smoke of ships in wormholes are all shown again."
            : $"View: {_told} flames, fires and the like on ships going through wormholes are hidden from here: they have gone in.");
    }
}
