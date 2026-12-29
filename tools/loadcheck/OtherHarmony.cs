using System.Buffers.Binary;
using System.IO;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;

/// <summary>
/// The Harmonies other plugins may bring: real ones, which the project file lays out, and two made here of a real one. No plugin is known that brings
/// either of those: they stand for all that are too old for us, and for a later one that no longer has something we use.
/// </summary>
static class OtherHarmony
{
    public const string Folder = "others", TooOld = "2.3.5", Lacking = "2.10.0";
    private const string Name = "0Harmony.dll";

    public static void MakeAll(string folder)
    {
        Make(Path.Combine(folder, "2.3.6", Name), Path.Combine(folder, TooOld, Name), new Version(TooOld), without: null);
        Make(Path.Combine(folder, "2.4.3", Name), Path.Combine(folder, Lacking, Name), new Version(Lacking), without: "Patch");
    }

    /// <summary>The same file under another version, and with a method of that name under another one.</summary>
    private static void Make(string real, string copy, Version version, string without)
    {
        byte[] file = File.ReadAllBytes(real);
        using var program = new PEReader(new MemoryStream(file));
        MetadataReader inside = program.GetMetadataReader();
        int begins = program.PEHeaders.MetadataStartOffset;
        // An assembly's own row: four bytes for how it is signed, then the parts of its version, two bytes each.
        int row = begins + inside.GetTableMetadataOffset(TableIndex.Assembly) + 4;
        foreach (int part in new[] { version.Major, version.Minor, version.Build, 0 })
        {
            BinaryPrimitives.WriteUInt16LittleEndian(file.AsSpan(row), (ushort)part);
            row += 2;
        }
        if (without != null)
        {
            StringHandle name = inside.MethodDefinitions.Select(m => inside.GetMethodDefinition(m).Name).First(n => inside.GetString(n) == without);
            file[begins + inside.GetHeapMetadataOffset(HeapIndex.String) + inside.GetHeapOffset(name)] = (byte)'_';
        }
        Directory.CreateDirectory(Path.GetDirectoryName(copy));
        File.WriteAllBytes(copy, file);
    }
}
