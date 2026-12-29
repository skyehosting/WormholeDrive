using System.Collections.ObjectModel;

namespace WormholeDrive.Rules;

/// <summary>Makes a list that is on screen like another one with as few changes as it takes, so that what stands still isn't drawn anew and nothing jumps.</summary>
public static class InPlace
{
    public static void Make<T>(ObservableCollection<T> shown, IReadOnlyList<T> wanted) where T : class
    {
        var there = new HashSet<T>(wanted);
        for (int i = shown.Count - 1; i >= 0; i--)
            if (!there.Contains(shown[i]))
                shown.RemoveAt(i);
        for (int i = 0; i < wanted.Count; i++)
        {
            if (i < shown.Count && ReferenceEquals(shown[i], wanted[i]))
                continue;
            int at = shown.IndexOf(wanted[i]);
            if (at >= 0)
                shown.RemoveAt(at);
            shown.Insert(i, wanted[i]);
        }
    }
}
