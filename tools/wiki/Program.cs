using System.Globalization;
using WormholeDrive.Wiki;

// Makes the site's wiki:   dotnet run -c Release --project tools/wiki -- <repo folder>
CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
string root = args.Length > 0 ? args[0] : ".";
string version = File.ReadAllText(Path.Combine(root, "WormholeDrive.csproj")).Split("<Version>")[1].Split('<')[0];
string page = new WikiPage(version, new IceStorages(root)).Fill(File.ReadAllText(Path.Combine(root, "tools", "wiki", "wiki.template.html")));
File.WriteAllText(Path.Combine(root, "docs", "wiki.html"), page.Replace("\r\n", "\n"));
Console.WriteLine($"docs/wiki.html for {version}: {page.Length / 1024} KB");
