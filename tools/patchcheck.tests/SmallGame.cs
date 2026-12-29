using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Runtime.Loader;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;

/// <summary>
/// A game of one small program file, compiled from source into a folder of its own. It is called VRage.Core like the real one's: that is
/// where a game says its version.
/// </summary>
internal sealed class SmallGame : IDisposable
{
    /// <summary>A bit of everything that a method of the game can have in it.</summary>
    public static readonly string Source = """
        using System;
        using System.Collections.Generic;
        using System.Runtime.CompilerServices;
        using System.Threading.Tasks;

        namespace Small.Ships;

        public interface ILoads<A, B> { Task<int> Load(string label); }

        public static class Log
        {
            public static void Write(string text, [CallerLineNumber] int line = 0, [CallerFilePath] string file = "") { }
            public static void Warn(string text, [CallerLineNumber] int line = 0, [CallerFilePath] string file = "") { }
        }

        public class Ship : ILoads<int, string>
        {
            private readonly List<float> _speeds = new();
            public float Speed;

            public void Step(int ticks, float push)
            {
                float gained = 0;
                if (ticks > 10)
                    Log.Write("long step");
                for (int i = 0; i < ticks; i++)
                    gained += push * 0.5f;
                float lost = gained / 4, kept = gained - lost;
                Speed += kept;
                Speed -= lost;
                _speeds.RemoveAll(s => s < gained);
                _speeds.Add(Near(Speed, lost, kept));
                float Near(float speed, float low, float high) => speed > high ? high : speed + low + gained;
            }

            public int Read(string text)
            {
                try
                {
                    return Math.Max(int.Parse(text), Table()[0]);
                }
                catch (FormatException)
                {
                    return -1;
                }
                finally
                {
                    Log.Write("read");
                }
            }

            public int[] Table() => new[] { 3, 1, 4, 1, 5, 9, 2, 6 };

            public IEnumerable<int> Count(int limit)
            {
                for (int i = 0; i < limit; i++)
                    yield return i * 3;
            }

            public List<T> Pick<T>(List<T> all, T not) where T : class => all.FindAll(one => one != not);

            public Func<Task> Later(int wait) => async () =>
            {
                int half = wait / 2;
                await Task.Delay(wait);
                Log.Write("later" + half);
            };

            async Task<int> ILoads<int, string>.Load(string label)
            {
                int had = label.Length;
                Log.Write("loading " + label);
                await Task.Delay(20);
                return had - label.Length + 1;
            }
        }
        """.ReplaceLineEndings("\n");

    private static readonly MetadataReference[] DotNet =
        [.. new[] { "System.Private.CoreLib", "System.Runtime", "System.Collections" }.Select(n => MetadataReference.CreateFromFile(Path.Combine(Path.GetDirectoryName(typeof(object).Assembly.Location)!, n + ".dll")))];
    private readonly ProgramFiles _files;

    /// <param name="at">Where its source lay when it was built.</param>
    public SmallGame(string source = null, string version = "1.0.0.0", string at = "C:\\build\\Ship.cs")
    {
        SyntaxTree[] code = [CSharpSyntaxTree.ParseText(source ?? Source, path: at), CSharpSyntaxTree.ParseText($"[assembly: System.Reflection.AssemblyVersion(\"{version}\")]")];
        var made = CSharpCompilation.Create("VRage.Core", code, DotNet, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, optimizationLevel: OptimizationLevel.Release))
            .Emit(Path.Combine(Folder, "VRage.Core.dll"));
        Assert.True(made.Success, string.Join("\n", made.Diagnostics));
        _files = new ProgramFiles(Folder);
    }

    public string Folder { get; } = Directory.CreateTempSubdirectory("wormhole-patchcheck-").FullName;

    private ProgramFile File => _files.Open("VRage.Core");

    /// <summary>Every method in it, the compiler's own too.</summary>
    public IEnumerable<Inside> All => File.Data.MethodDefinitions.Select(m => new InsideReader(_files).Read(File, m));

    public Inside Inside(string method) => new InsideReader(_files).Read(File, Find(method));

    /// <summary>Its instructions as they stand in the file, with the file's own numbers in them.</summary>
    public byte[] Raw(string method) => File.Body(File.Data.GetMethodDefinition(Find(method))).GetILBytes();

    /// <summary>Some of its methods as a plugin would have them, each with a hook on it.</summary>
    public List<(MethodBase Method, List<string> By)> Hooked(params string[] methods)
    {
        Assembly loaded = new AssemblyLoadContext(null, true).LoadFromStream(new MemoryStream(System.IO.File.ReadAllBytes(Path.Combine(Folder, "VRage.Core.dll"))));
        return [.. methods.Select(m => (loaded.ManifestModule.ResolveMethod(MetadataTokens.GetToken(Find(m)))!, new List<string> { $"Hooks.After{m} runs after it" }))];
    }

    private MethodDefinitionHandle Find(string method) =>
        File.Data.MethodDefinitions.First(m => File.Data.GetMethodDefinition(m) is { RelativeVirtualAddress: > 0 } one && File.Data.GetString(one.Name).Split('.')[^1] == method);

    public void Dispose()
    {
        _files.Dispose();
        Directory.Delete(Folder, true);
    }
}
