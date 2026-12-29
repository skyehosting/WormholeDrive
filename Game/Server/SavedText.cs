using System.Runtime.CompilerServices;
using System.Text;
using Keen.VRage.Core.Game.Systems;
using SE2Core;

namespace WormholeDrive.Game.Server;

/// <summary>A text of ours that lies in the world's save: what a load found of it, and how to make the one the next save holds.</summary>
/// <param name="what">What it holds, for the log.</param>
/// <param name="keeps">Should it ever not be written down, the save gets it as it was the last time. Else it gets none: old trips would be worse than no trips.</param>
internal sealed class SavedText(string file, string what, bool keeps)
{
    private sealed class Slot
    {
        public bool Loaded;      // a world was loaded from a save this session (false for a brand-new world)
        public string? Text;     // what that save held of it, null when it had none
        public Func<string>? Dump;
    }

    // Keyed by the game session, so one process loading several worlds never crosses them. The loose slot is a fallback for the
    // rare case a load or save can't yet name its world's session; a server runs one world, so that is safe enough.
    private readonly ConditionalWeakTable<Session, Slot> _slots = new();
    private readonly Slot _loose = new();

    public string File => file;

    private Slot Of(Session? session) => session == null ? _loose : _slots.GetValue(session, _ => new Slot());

    /// <summary>
    /// Whoever keeps it registers how to write it down, and learns what a load found: <c>Loaded</c> is whether a save was loaded at
    /// all, <c>Text</c> what it carried (null if it had none).
    /// </summary>
    public (bool Loaded, string? Text) Register(Session session, Func<string> dump)
    {
        Slot slot = Of(session);
        slot.Dump = dump;
        if (slot.Loaded)
            return (true, slot.Text);
        if (!_loose.Loaded)
            return (false, null);
        (slot.Loaded, slot.Text) = (true, _loose.Text); // (kept with the world: whoever fails after this asks again)
        (_loose.Loaded, _loose.Text) = (false, null);   // for this world only, never for the next one
        return (true, slot.Text);
    }

    /// <summary>As it is at this moment. If nobody has asked for it yet, as the save had it.</summary>
    public byte[] Now(Session? session)
    {
        Slot slot = Of(session);
        string text = slot.Text ?? ""; // (a save before anybody has asked for it hands on what was loaded)
        try
        {
            text = slot.Dump?.Invoke() ?? text;
            if (keeps)
                slot.Text = text;
        }
        catch (Exception ex)
        {
            if (!keeps)
                text = "";
            Log.Write($"{what} couldn't be written into this save; the world itself is saved: {ex.Message}");
        }
        return Encoding.UTF8.GetBytes(text);
    }

    public void Found(Session? session, string? text)
    {
        // Built later (first tick), so the find is stashed for its Register to pick up; set anew so a reload replaces it.
        Slot slot = Of(session);
        slot.Loaded = true;
        slot.Text = text;
    }
}
