using FMOD;
using HarmonyLib;
using Keen.VRage.Core;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Library.Utils;
using SE2Core;

namespace WormholeDrive.Game.Effects;

/// <summary>
/// Plays the plugin's own sound files through the game's running sound engine, in its effects channel: the player's volume
/// sliders and the mute when the window loses focus apply to them like to any other sound.
/// </summary>
internal sealed class SoundBoard : IDisposable
{
    // (Looked up without throwing: a game patch that moved them leaves wormholes silent, not the whole effect switched off.)
    private static readonly Type? ManagerType = Type.GetType("Keen.VRage.Audio.AudioManager, VRage.Audio");
    private static readonly AccessTools.FieldRef<object, WorldTransform>? ListenerField = FindListener();

    private static AccessTools.FieldRef<object, WorldTransform>? FindListener()
    {
        try
        {
            return ManagerType == null ? null : AccessTools.FieldRefAccess<object, WorldTransform>(AccessTools.Field(ManagerType, "<ListenerTransform>k__BackingField"));
        }
        catch (Exception)
        {
            return null;
        }
    }

    /// <summary>Where the game hears from; the middle of the world if this game hides it (sounds are then placed from there).</summary>
    private WorldTransform Listener() => ListenerField != null && _manager != null ? ListenerField(_manager) : new WorldTransform(Vector3D.Zero, Quaternion.Identity);

    private readonly string _folder;
    private readonly Dictionary<(string Name, bool InWorld, bool Loop), Sound> _loaded = new();
    private readonly List<Voice> _voices = new();
    private object? _manager;
    private FMOD.System _core;
    private FMOD.Studio.System _studio;
    private FMOD.Studio.Bus _bus;
    private ChannelGroup _effects;
    private bool _paused;

    public SoundBoard(string folder) => _folder = folder;

    /// <summary>A sound that is playing. Keep it to stop it or change it.</summary>
    internal sealed class Voice
    {
        internal Channel Channel;
        /// <summary>One of the game's own sounds instead of a file of ours.</summary>
        internal FMOD.Studio.EventInstance Event;
        internal bool Placed;      // the game's sound fades with distance by itself
        internal bool Again;       // played over and over
        internal float Reach;
        internal required Vector3D? Place;
        internal float Volume;
        internal float Target;
        internal float FadePerSecond = 4f;

        public void SetVolume(float volume) => Target = volume;
        /// <param name="perSecond">How much louder or quieter it gets in a second. Without it, a sound goes on as it was faded in.</param>
        public void SetVolume(float volume, float perSecond)
        {
            if (Ending)
                return;
            (Target, FadePerSecond) = (volume, perSecond);
        }
        /// <summary>It plays no more, whoever still has it: it was stopped, or the game has made its sound engine anew.</summary>
        public bool Over { get; internal set; }
        public void FadeOut(float seconds) { Target = 0f; FadePerSecond = 1f / MathF.Max(0.02f, seconds); Ending = true; }
        internal bool Ending;
    }

    /// <param name="place">Where in the world it is, or null for a sound that is all around.</param>
    /// <param name="reach">How far away it can be heard, in metres.</param>
    public Voice? Play(string name, Vector3D? place, float volume, bool loop = false, float near = 40f, float reach = 2000f, float fadeIn = 0f)
    {
        if (name.StartsWith("event:", StringComparison.Ordinal))
            return PlayEvent(name, place, volume, loop, reach);
        Channel channel = default;
        try
        {
            Connect();
            Check(_core.playSound(Load(name, place != null, loop), _effects, true, out channel));
            var voice = new Voice { Channel = channel, Place = place, Target = volume, Volume = fadeIn > 0 ? 0 : volume };
            if (fadeIn > 0)
                voice.FadePerSecond = volume / fadeIn;
            Check(channel.setVolume(voice.Volume));
            if (place is { } at)
            {
                Check(channel.set3DMinMaxDistance(near, reach));
                Put(channel, at);
            }
            Check(channel.setPaused(_paused));
            _voices.Add(voice);
            return voice;
        }
        catch (Exception ex)
        {
            Complain(name, ex.Message);
            if (channel.hasHandle())
                channel.stop(); // started paused: never leave it holding a voice
            return null;
        }
    }

    /// <summary>A sound the game brings along, the way its sound block plays it.</summary>
    private Voice? PlayEvent(string path, Vector3D? place, float volume, bool loop, float reach)
    {
        FMOD.Studio.EventInstance sound = default;
        try
        {
            Connect();
            Check(_studio.getEvent(path, out FMOD.Studio.EventDescription described));
            Check(described.is3D(out bool placed));
            Check(described.createInstance(out sound));
            var voice = new Voice { Event = sound, Place = place, Target = volume, Volume = volume, Placed = placed, Again = loop, Reach = reach };
            Put(voice);
            Check(sound.start());
            _voices.Add(voice);
            return voice;
        }
        catch (Exception ex)
        {
            Complain(path, ex.Message);
            if (sound.hasHandle())
                sound.release(); // made, but never started: nobody else would let go of it
            return null;
        }
    }

    private void Put(Voice voice)
    {
        float near = 1f;
        if (voice.Place is { } place)
        {
            Vector3D seen = WorldTransform.GetRelativeTransform(new WorldTransform(place), Listener()).Position;
            if (voice.Placed)
                voice.Event.set3DAttributes(new FMOD.ATTRIBUTES_3D
                {
                    position = new VECTOR { x = (float)seen.X, y = (float)seen.Y, z = (float)seen.Z }, forward = new VECTOR { z = 1 }, up = new VECTOR { y = 1 },
                });
            else
                near = MathF.Pow((float)Math.Clamp(1 - seen.Length() / voice.Reach, 0, 1), 2);
        }
        voice.Event.setVolume(voice.Volume * near);
    }

    /// <summary>False once it is over.</summary>
    private bool Keep(Voice voice, bool paused)
    {
        if (!voice.Event.isValid() || voice.Ending && voice.Volume <= 0.001f)
            return false;
        voice.Event.getPlaybackState(out FMOD.Studio.PLAYBACK_STATE state);
        if (state == FMOD.Studio.PLAYBACK_STATE.STOPPED && (!voice.Again || voice.Ending || voice.Event.start() != RESULT.OK))
            return false;
        voice.Event.setPaused(paused);
        Put(voice);
        return true;
    }

    private static void Stop(Voice voice)
    {
        if (!voice.Event.isValid())
            return;
        voice.Event.stop(FMOD.Studio.STOP_MODE.IMMEDIATE);
        voice.Event.release();
    }

    /// <summary>Keeps sounds where they are in the world while the listener moves, and runs the fades. Once a frame.</summary>
    public void Tick(float seconds, bool paused)
    {
        for (int i = _voices.Count - 1; i >= 0; i--)
        {
            Voice voice = _voices[i];
            float step = voice.FadePerSecond * seconds;
            voice.Volume += Math.Clamp(voice.Target - voice.Volume, -step, step);
            if (voice.Event.hasHandle())
            {
                if (Keep(voice, paused))
                    continue;
                Stop(voice);
                voice.Over = true;
                _voices.RemoveAt(i);
                continue;
            }
            bool alive = voice.Channel.isPlaying(out bool playing) == RESULT.OK && playing && !(voice.Ending && voice.Volume <= 0.001f);
            if (!alive)
            {
                voice.Channel.stop();
                voice.Over = true;
                _voices.RemoveAt(i);
                continue;
            }
            voice.Channel.setVolume(voice.Volume);
            if (paused != _paused)
                voice.Channel.setPaused(paused);
            if (voice.Place is { } at)
                Put(voice.Channel, at);
        }
        _paused = paused;
    }

    private void Connect()
    {
        Type kind = ManagerType ?? throw new InvalidOperationException("this game keeps its sound engine where we can't find it");
        object manager = AccessTools.Property(typeof(DisposableSingleton<>).MakeGenericType(kind), "Instance").GetValue(null)
            ?? throw new InvalidOperationException("the game has no sound running");
        // The game rebuilds its sound engine when the audio device changes: everything we hold is then dead.
        if (ReferenceEquals(manager, _manager) && _core.hasHandle() && _core.getVersion(out _) == RESULT.OK && _effects.getNumChannels(out _) == RESULT.OK)
            return;
        Forget();
        _manager = manager;
        _studio = (FMOD.Studio.System)AccessTools.Field(kind, "_system").GetValue(manager)!;
        Check(_studio.getCoreSystem(out _core));
        Check(_studio.getBus("bus:/SFX", out _bus));
        // Locked once already (an earlier connect, before the game rebuilt the group it hands out): that is fine, it only
        // keeps the group alive. Treating it as a failure left every sound after it unplayed until the game restarted.
        RESULT locked = _bus.lockChannelGroup();
        if (locked != RESULT.ERR_ALREADY_LOCKED)
            Check(locked);
        Check(_studio.flushCommands());
        Check(_bus.getChannelGroup(out _effects));
    }

    private Sound Load(string name, bool inWorld, bool loop)
    {
        // Kept apart by how they play: the same file as a 3D sound and as an all-round one are two sounds to FMOD.
        if (_loaded.TryGetValue((name, inWorld, loop), out Sound sound))
            return sound;
        MODE mode = MODE.CREATESAMPLE | (inWorld ? MODE._3D | MODE._3D_LINEARSQUAREROLLOFF : MODE._2D) | (loop ? MODE.LOOP_NORMAL : MODE.LOOP_OFF);
        // Read here, not by FMOD: its file calls don't take every path a player's folder can have.
        byte[] data = File.ReadAllBytes(Path.Combine(_folder, name + ".ogg"));
        var info = new CREATESOUNDEXINFO { cbsize = System.Runtime.InteropServices.Marshal.SizeOf<CREATESOUNDEXINFO>(), length = (uint)data.Length };
        Check(_core.createSound(data, mode | MODE.OPENMEMORY, ref info, out sound));
        return _loaded[(name, inWorld, loop)] = sound;
    }

    /// <summary>
    /// Where to put a sound so that it is heard where it is against the view as drawn (<paramref name="eye"/>), whichever frame the game's
    /// listener is still on. They are the same but on a frame the view is moved across the world with its ship: there the game may move
    /// its listener a frame later, and a sound placed for the new place would be a world away for that frame and drop out.
    /// </summary>
    public Vector3D AgainstView(Vector3D place, Vector3D eye) => _manager == null || ListenerField == null ? place : place - eye + Listener().Position;

    /// <summary>Like the game does: the sound engine's listener stays at zero and sounds are placed relative to the game's.</summary>
    private void Put(Channel channel, Vector3D place)
    {
        Vector3D seen = WorldTransform.GetRelativeTransform(new WorldTransform(place), Listener()).Position;
        var position = new VECTOR { x = (float)seen.X, y = (float)seen.Y, z = (float)seen.Z };
        var still = new VECTOR(); // no doppler: a ship leaving a wormhole would shriek
        channel.set3DAttributes(ref position, ref still);
    }

    private void Forget()
    {
        foreach (Voice voice in _voices)
            voice.Over = true;
        _voices.Clear();
        _loaded.Clear();
    }

    // One line per sound and reason a minute: a sound that can't play is asked for many times a second.
    private readonly Dictionary<string, long> _complained = new();
    private void Complain(string name, string why)
    {
        long now = Environment.TickCount64;
        if (_complained.TryGetValue(name, out long last) && now - last < 60_000)
            return;
        _complained[name] = now;
        Log.Write($"Sound '{name}' not played: {why}");
    }

    private static void Check(RESULT result)
    {
        if (result != RESULT.OK)
            throw new InvalidOperationException($"FMOD {result}: {Error.String(result)}");
    }

    private float? _dipFrom;
    private float _dipSet;

    /// <summary>
    /// Turns the game's sound effects (ours with them) down to this share of where the player has them, for the hush before a
    /// wormhole tears open; 1 puts them back. Only the volume the game's own slider sets is touched, never the player's saved settings,
    /// and if they move the slider meanwhile, theirs is kept.
    /// </summary>
    public void Dip(float share)
    {
        if (_manager == null || !_bus.isValid())
            return;
        if (share >= 0.999f)
        {
            if (_dipFrom is { } was && _bus.getVolume(out float now) == RESULT.OK && MathF.Abs(now - _dipSet) < 1e-4f)
                _bus.setVolume(was);
            _dipFrom = null;
            return;
        }
        if (_bus.getVolume(out float current) != RESULT.OK)
            return;
        if (_dipFrom == null || MathF.Abs(current - _dipSet) > 1e-4f)
            _dipFrom = current; // (first, or the player moved the slider meanwhile: theirs is where it goes back to)
        _dipSet = _dipFrom.Value * Math.Clamp(share, 0f, 1f);
        _bus.setVolume(_dipSet);
    }

    public void Dispose()
    {
        Dip(1f);
        foreach (Voice voice in _voices)
            if (voice.Event.hasHandle())
                Stop(voice);
            else
                voice.Channel.stop();
        foreach (Sound sound in _loaded.Values)
            sound.release();
        if (_manager != null && _bus.isValid())
            _bus.unlockChannelGroup();
        Forget();
        _manager = null;
    }
}
