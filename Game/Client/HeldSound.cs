using Keen.VRage.Library.Mathematics;
using WormholeDrive.Game.Effects;

namespace WormholeDrive.Game.Client;

/// <summary>A sound that something in the world makes for as long as it is there, louder and quieter. It is played again if the game has made its sound engine anew (a headset plugged in, say).</summary>
/// <param name="near">Up to where it is at its loudest, and <paramref name="reach"/> how far off it is heard, in metres.</param>
internal sealed class HeldSound(SoundBoard sounds, string name, float near, float reach)
{
    private const double TryAgain = 2; // s until one that couldn't be played is tried again

    private SoundBoard.Voice? _voice;
    private double _tried = double.NegativeInfinity;

    /// <param name="perSecond">How much louder or quieter it gets in a second.</param>
    public void Play(Vector3D place, float loud, float perSecond, double now)
    {
        if (_voice is { Over: true })
            _voice = null;
        if (_voice == null && loud > 0 && (now - _tried > TryAgain || now < _tried))
        {
            _tried = now;
            _voice = sounds.Play(name, place, loud, loop: true, near: near, reach: reach, fadeIn: 1f);
        }
        if (_voice == null)
            return;
        _voice.Place = place;
        _voice.SetVolume(loud, perSecond);
    }

    public void FadeOut(float seconds)
    {
        _voice?.FadeOut(seconds);
        _voice = null;
    }
}
