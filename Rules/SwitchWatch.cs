using System.Runtime.CompilerServices;

namespace WormholeDrive.Rules;

/// <summary>
/// Notices when a block's own switch goes from on to off, by looking at it every moment. The first look is only noted: a block that
/// was off when the world was loaded, or that a ship which broke in two brought along as a new one, was not switched off just now.
/// </summary>
public sealed class SwitchWatch
{
    private readonly ConditionalWeakTable<object, StrongBox<bool>> _last = new();

    public bool WentOff(object block, bool on)
    {
        if (!_last.TryGetValue(block, out StrongBox<bool>? was))
        {
            _last.Add(block, new StrongBox<bool>(on));
            return false;
        }
        bool off = was.Value && !on;
        was.Value = on;
        return off;
    }
}
