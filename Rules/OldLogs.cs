using System.Text.RegularExpressions;

namespace WormholeDrive.Rules;

/// <summary>
/// Tidies the folder our logs are in: each start of the game writes one, and nothing ever took them away. Only files named as our own logs
/// are looked at (never settings, their backups, or what another plugin or the player put there).
/// </summary>
public static partial class OldLogs
{
    /// <summary>So many of the newest with something in them stay, however old they are.</summary>
    public const int Kept = 10;
    /// <summary>Days: after how many a log goes, and after how many one with nothing in it.</summary>
    public const double Stays = 30, EmptyStays = 1;

    /// <summary>One file of the folder. Written: when it was last written to.</summary>
    public readonly record struct Entry(string Name, long Size, DateTime Written);

    [GeneratedRegex(@"^WormholeDrive_\d{8}_\d{6}_\d+\.log$", RegexOptions.CultureInvariant)]
    private static partial Regex OurLog();

    /// <summary>The names of those that may go.</summary>
    public static IReadOnlyList<string> Of(IEnumerable<Entry> files, DateTime now)
    {
        List<Entry> ours = files.Where(f => OurLog().IsMatch(f.Name)).ToList();
        IEnumerable<Entry> empty = ours.Where(f => f.Size == 0 && now - f.Written > TimeSpan.FromDays(EmptyStays));
        IEnumerable<Entry> old = ours.Where(f => f.Size > 0).OrderByDescending(f => f.Written).Skip(Kept).Where(f => now - f.Written > TimeSpan.FromDays(Stays));
        return [.. empty.Concat(old).Select(f => f.Name)];
    }

    /// <summary>Takes them away, but for any that is open somewhere (another game or server on this PC). Says how many went.</summary>
    public static int Clear(string folder, DateTime now)
    {
        int gone = 0;
        foreach (string name in Of(new DirectoryInfo(folder).EnumerateFiles().Select(f => new Entry(f.Name, f.Length, f.LastWriteTime)), now))
            try
            {
                // Opened for nobody else first, which fails while anyone has it open, and gone as it is closed. (Linux would delete an open one.)
                using var last = new FileStream(Path.Combine(folder, name), FileMode.Open, FileAccess.ReadWrite, FileShare.None, 1, FileOptions.DeleteOnClose);
                gone++;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // (in use, or not ours to delete: it stays)
            }
        return gone;
    }
}
