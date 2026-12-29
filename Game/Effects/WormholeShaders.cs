using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using HarmonyLib;
using Keen.VRage.Library.Filesystem;
using SE2Core;

namespace WormholeDrive.Game.Effects;

/// <summary>
/// Gives the renderer our HLSL, under a project id of our own. It comes out of the DLL itself, so it is always there and always
/// the one this DLL was built with, whatever was copied or loaded along with it. The renderer compiles it in the background the
/// first time and keeps the result; a shader that fails to compile shows as the game's error material, never as a crash.
/// <para>The renderer builds its list of shader folders once, at start. Installed from the plugin's constructor we are in it
/// from the beginning; a plugin loader that brings us in later finds it built, and we are added before anything of ours is drawn.</para>
/// </summary>
internal static class WormholeShaders
{
    public static readonly Guid Project = new("5b0f1c52-7d7e-4a55-9b0b-6a9a3f5d1e01");
    public const string Pixel = @"wormhole\wormholepixel.hlsl";
    /// <summary>The glass of those who go through an opening (<see cref="CutGlass"/>).</summary>
    public const string Glass = @"wormhole\wormholeglass.hlsl";
    /// <summary>The lights of the drives with models of our own (<see cref="LightShader"/>).</summary>
    public const string Light = @"wormhole\drivelight.hlsl";

    /// <summary>What each of them is called in the DLL.</summary>
    private static readonly Dictionary<string, string> Files = new(StringComparer.OrdinalIgnoreCase) { [Pixel] = "WormholePixel.hlsl", [Glass] = "WormholeGlass.hlsl", [Light] = "DriveLight.hlsl" };
    private static readonly IFileReader Reader = new Inside();
    private static bool _added;
    private static int _tries;

    /// <summary>Why our shader can't be used; null while it can.</summary>
    public static string? Why { get; private set; } = "the renderer hasn't started";

    /// <summary>Whether the renderer knows our shader. Asked before anything is drawn with it: puts it right if it can be.</summary>
    public static bool Available
    {
        get
        {
            if (!_added && _tries < 5)
            {
                _tries++;
                try
                {
                    AddLate();
                }
                catch (Exception ex)
                {
                    Why = ex.Message;
                }
                Log.Write(_added
                    ? "The renderer had started before this plugin was loaded: the wormhole shader was added to it now."
                    : $"The wormhole shader can't be used, try {_tries}: {Why}.");
            }
            return _added;
        }
    }

    public static void Install(Harmony harmony)
    {
        if (Type.GetType("Keen.VRage.Render12.Resources.Shaders.ShaderFileReaderManager, VRage.Render12") is not { } readers)
        {
            Why = "this version of the game keeps its shaders another way";
            return;
        }
        harmony.Patch(AccessTools.GetDeclaredConstructors(readers).Single(),
            postfix: new HarmonyMethod(typeof(WormholeShaders), nameof(AddReader)));
    }

    private static void AddReader(Dictionary<Guid, IFileReader> ____fileReadersByGuid)
    {
        ____fileReadersByGuid[Project] = Reader;
        (_added, Why) = (true, null);
    }

    private static void AddLate() =>
        AddTo(Type.GetType("Keen.VRage.Render12.Core.CoreSystems, VRage.Render12") is { } core ? AccessTools.Field(core, "ShaderFileReaders")?.GetValue(null) : null);

    /// <summary>The renderer's list is replaced by one with ours in it. (Not added to: its other threads are reading it.)</summary>
    private static void AddTo(object? manager)
    {
        FieldInfo? list = manager == null ? null : AccessTools.Field(manager.GetType(), "_fileReadersByGuid");
        if (list?.GetValue(manager) is not Dictionary<Guid, IFileReader> had)
        {
            Why = "the renderer's list of shaders wasn't found";
            return;
        }
        list.SetValue(manager, new Dictionary<Guid, IFileReader>(had) { [Project] = Reader });
        (_added, Why) = (true, null);
    }

    /// <summary>A folder with our shaders in it, as far as the renderer can tell; what those include is the engine's own.</summary>
    private sealed class Inside : IFileReader
    {
        public bool FileExists(string path) => Files.ContainsKey(path.Replace('/', '\\'));
        public bool DirectoryExists(string path) => path.Length == 0;
        public IEnumerable<string> EnumerateFiles(string path, bool includeHiddenEntries = false) => [];
        public IEnumerable<string> EnumerateDirectories(string path, bool includeHiddenEntries = false) => [];
        public FileSystemEntryInfo GetInfo(string path, PathType type) => default;

        public Stream OpenRead(string file, FileShare share = FileShare.Read, AdvancedFileOptions options = 0) =>
            (Files.TryGetValue(file.Replace('/', '\\'), out string? name) ? typeof(WormholeShaders).Assembly.GetManifestResourceStream(name) : null) ?? throw new FileNotFoundException(file);

        public bool TryOpenReadSafeHandle(string file, [MaybeNullWhen(false)] out AccessHandle handle, FileShare share = FileShare.Read, AdvancedFileOptions options = 0)
        {
            handle = default;
            return false; // it isn't a file: whoever asks for a handle falls back to OpenRead
        }
    }
}
