using System.Diagnostics;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace WormholeDrive.Rules;

/// <summary>
/// Tells an error that has come again from one that is still on its way up. A hooked method throws it anew, so at the next one it begins at
/// the one before, where it went on from; where it begins anywhere else it was thrown again, though it be the very same object: one that is
/// kept and thrown with every step, or what .NET keeps of a class that couldn't start. Any thread may ask.
/// </summary>
/// <param name="method">The method a frame is in: for a hooked one what it stands for, as another runs in its place.</param>
public sealed class ErrorWay(Func<StackFrame, MethodBase?> method)
{
    private readonly ConditionalWeakTable<Exception, StrongBox<MethodBase?>> _wentOn = new();

    /// <summary>Whether it wasn't met on this way before. To be asked by every hooked method it comes to.</summary>
    /// <param name="frames">Its way so far: where it began first, the hooked method last.</param>
    public bool Begins(Exception ex, StackFrame[] frames)
    {
        Exception root = ex.GetBaseException(); // (on its way it may be put into another)
        bool met = _wentOn.TryGetValue(root, out StrongBox<MethodBase?>? last);
        _wentOn.AddOrUpdate(root, new(frames.Length > 0 ? method(frames[^1]) : null));
        if (!met)
            return true;
        // (Alone, it began in the hooked method itself and hasn't gone on from there yet.)
        if (frames.Length > 1 && Equals(method(frames[0]), last!.Value))
            return false;
        for (Exception? e = ex.InnerException; e != null; e = e.InnerException)
            if (new StackTrace(e, false).GetFrame(0) is { } first && Equals(method(first), last!.Value))
                return false;
        return true;
    }
}
