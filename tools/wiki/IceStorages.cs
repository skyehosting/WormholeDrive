using System.Globalization;
using System.Text.Json;
using WormholeDrive.Rules;

namespace WormholeDrive.Wiki;

/// <summary>How much ice fits into each generator itself, read out of the content that goes into the game: it is no setting.</summary>
internal sealed class IceStorages(string root)
{
    public string Of(DriveSize size)
    {
        string file = Path.Combine(root, "WormholeContent", "Content", "Blocks", "WormholeDrive", $"WormholeDrive{size}_IceStorage.def");
        using JsonDocument read = JsonDocument.Parse(File.ReadAllText(file));
        return read.RootElement.GetProperty("$Value").GetProperty("MaxMass").GetDouble().ToString("N0", CultureInfo.InvariantCulture) + " kg";
    }
}
