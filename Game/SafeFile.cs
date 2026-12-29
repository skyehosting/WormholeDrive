namespace WormholeDrive.Game;

/// <summary>Writes a settings file whole or not at all: never half a file if the game or the server is stopped while it writes.</summary>
internal static class SafeFile
{
    public static void Write(string path, string text)
    {
        // (A file its owner made read-only is left alone, also where the system would let it be replaced.)
        if (File.Exists(path) && (File.GetAttributes(path) & FileAttributes.ReadOnly) != 0)
            throw new UnauthorizedAccessException($"{Path.GetFileName(path)} is read-only");
        string next = $"{path}.{Guid.NewGuid():N}.writing"; // (its own for every write: two at once don't trip over each other)
        try
        {
            File.WriteAllText(next, text);
            File.Move(next, path, overwrite: true);
        }
        finally
        {
            if (File.Exists(next))
                File.Delete(next);
        }
    }

    /// <summary>
    /// Leaves what a file said beside it, before an update writes the file anew: as .old, or with the time in its name if there is one already,
    /// which an older version put back would otherwise write over. If it can't be, the update goes on all the same: it keeps every value.
    /// </summary>
    /// <returns>The name it has there.</returns>
    public static string KeepOld(string path, string text)
    {
        string old = path + ".old";
        try
        {
            if (File.Exists(old) && File.ReadAllText(old) != text)
                old = $"{path}.{DateTime.Now:yyyy-MM-dd-HHmmss}.old";
            File.WriteAllText(old, text);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
        return Path.GetFileName(old);
    }
}
