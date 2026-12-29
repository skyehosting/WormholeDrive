// Whether a game gets past its start with our DLL in it, whichever Harmony another plugin has brought before us. No game is started.
//   loadcheck <Game2 folder> <WormholeDrive.dll as it ships, with all that lies beside it> <scratch folder>
// All plugins of a game share one Harmony, that of whichever is loaded first. A plugin .NET won't give that one to ends the game before it has a
// window: 0.13.12 did, after SE2 Online. So the game's own plugin host loads the other's Harmony and then us, runs our start as the game does, and
// every method of ours is compiled and every hook set with that Harmony. Each case is a process of its own: what is loaded can't be unloaded.
using System.Diagnostics;
using System.IO;
using System.Runtime.Loader;

const string ByItself = "case";
if (args is [ByItself, ..])
{
    AssemblyLoadContext.Default.Resolving += (context, name) =>
        Path.Combine(args[2], name.Name + ".dll") is var file && File.Exists(file) ? context.LoadFromAssemblyPath(file) : null;
    return OneStart.Run(LoadCase.All.Single(c => c.Name == args[1]), args[3], args[4]);
}
if (args.Length != 3)
{
    Console.WriteLine("loadcheck <Game2 folder> <WormholeDrive.dll> <scratch folder>");
    return 2;
}
OtherHarmony.MakeAll(Path.Combine(AppContext.BaseDirectory, OtherHarmony.Folder));
int good = 0;
foreach (LoadCase one in LoadCase.All)
{
    var start = new ProcessStartInfo(Environment.ProcessPath) { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true };
    foreach (string a in args.Prepend(one.Name).Prepend(ByItself)) start.ArgumentList.Add(a);
    using Process child = Process.Start(start);
    Task<string> said = child.StandardOutput.ReadToEndAsync(), wrong = child.StandardError.ReadToEndAsync();
    bool ended = child.WaitForExit(TimeSpan.FromMinutes(3));
    if (!ended) child.Kill();
    Console.Write(said.Result);
    if (ended && child.ExitCode == 0) good++;
    // (1: it has said itself what is wrong. Anything else is what .NET says of an error nobody caught: in the game the start picture closes without a word.)
    else if (!ended || child.ExitCode != 1) Console.WriteLine($"FAIL|{one.Name}|{(ended ? $"the game would end here, code {child.ExitCode}" : "hangs")}|{Why(wrong.Result)}");
}
Console.WriteLine(good == LoadCase.All.Count ? "LOADS WITH EVERY HARMONY" : $"FAIL|{LoadCase.All.Count - good} of {LoadCase.All.Count} starts");
return good == LoadCase.All.Count ? 0 : 1;

static string Why(string error) => (error.Split('\n') is var lines ? lines.LastOrDefault(l => l.Contains("--->")) ?? lines[0] : "").Trim();
