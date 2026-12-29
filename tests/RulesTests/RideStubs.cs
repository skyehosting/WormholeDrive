// Stand-ins for the game's side of a ride, so the plugin's own RideView (Game/Client/RideView.cs) runs here as it is.
using Keen.VRage.Library.Mathematics;
using WormholeDrive.Rules;

namespace Keen.Game2.Client.UI.InGame
{
    public sealed class InGameUI { public IDisposable DisplayNotification(object what) => null!; }
}

namespace Keen.Game2.Client.UI.Shared.SystemNotification
{
    public sealed class NotificationViewModel(string title, string content, TimeSpan? lasts) { public string Title = title, Content = content; public TimeSpan? Lasts = lasts; }
}

namespace WormholeDrive.Game.Effects
{
    /// <summary>A material, and what it was made for: the dark tunnel, and the sky beyond the exit (Rules/FarSky.cs).</summary>
    internal sealed class FieldMaterial(bool dark = false, Quaternion? farSky = null) : IDisposable
    {
        public bool Dark => dark;
        public Quaternion? FarSky => farSky;
        /// <summary>A tunnel drawn with it is in the Citizen style.</summary>
        public bool Citizen { get; init; }
        public bool Disposed { get; private set; }
        public void Dispose() => Disposed = true;
    }

    internal sealed class SoundBoard
    {
        internal sealed class Voice { public void FadeOut(float seconds) { } }
        public Voice? Play(string name, Vector3D? place, float volume, bool loop = false, float near = 40f, float reach = 2000f, float fadeIn = 0f) => new();
    }

    internal sealed class MouthView(Vector3D stands, Vector3D axis, double radius)
    {
        public Vector3D Stands => stands;
        public Vector3D Axis => axis;
        public double Radius => radius;
        public double? TouchedFor => null;
        public double Stage { get; set; } = 1;
        public int Seed => 22;
    }

    /// <summary>Remembers what it was told to draw, read back the way the shader does.</summary>
    internal sealed class TunnelView : IDisposable
    {
        public static TunnelView? Last;
        public TunnelView(FieldMaterial material) => (Last, Material) = (this, material);
        public bool Shown { get; private set; }
        /// <summary>What it is drawn with now, and how often that changed.</summary>
        public FieldMaterial Material { get; private set; }
        public int Changes { get; private set; }
        public bool Use(FieldMaterial material)
        {
            if (material != Material)
                (Material, Changes) = (material, Changes + 1);
            return true;
        }
        public bool Paused { get; set; }
        public Vector3D At, Axis;
        public float Size;
        public uint State;
        public TunnelAnchor Anchor => (TunnelAnchor)(BitConverter.SingleToUInt32Bits(Size) & 3);
        public int Stretches => (int)((BitConverter.SingleToUInt32Bits(Size) >> 2) & 63);
        /// <summary>How old the ripple over an end is.</summary>
        public double? Ripple => Stretches == 0 && (State & 0x3FFFF) != 0 ? ((State & 0x3FFFF) - 1) / 1024.0 : null;
        /// <summary>The ship is back in the world, and the last field says how far the light in the exit has cleared.</summary>
        public bool Landed => (BitConverter.SingleToUInt32Bits(Size) & 0x20FC) == 0x2000;
        public double? Cleared => Landed ? ((State >> 18) & 127) / 127.0 : null;
        public double Held => Landed ? 0 : (State >> 18) / 160.0 * ((int)Anchor < 2 ? -1 : 1);
        /// <summary>The turn on top of how it faces (a ship held still: the tunnel sways and leans round it).</summary>
        public Quaternion Turned = Quaternion.Identity;
        public void Show(Vector3D at, Vector3D axis, float size, uint state, Quaternion? turned = null, float? runsOn = null, double begins = 0) =>
            (At, Axis, Size, State, Shown, Turned, RunsOn, Begins) = (at, axis, size, state, true, turned ?? Quaternion.Identity, runsOn, begins);
        /// <summary>Where on the way that all in there fly its trip begins.</summary>
        public double Begins;
        /// <summary>What its walls run on by between two steps of the world.</summary>
        public float? RunsOn;
        public void Hide() => Shown = false;
        public void Dispose() => Shown = false;
    }
}
