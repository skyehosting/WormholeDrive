using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Keen.VRage.UI.Shared.ObjectInspector.PropertyElements;
using Keen.VRage.UI.Shared.ObjectInspector.PropertyElements.Interfaces;
using WormholeDrive.Game.Drive;

namespace WormholeDrive.Game.Client;

/// <summary>
/// The box of known signatures as a row in the middle of a drive's panel. The game makes every row there from a member of the drive's
/// page; the two members that stand for the box (<see cref="WormholeDriveDetailModel.KnownSignatures"/> for ships,
/// <see cref="WormholeDriveDetailModel.GateSignatures"/> for stations) get this in place of the line of text the game would make.
/// </summary>
internal static class PlacesRow
{
    /// <param name="row">What the game is making a row for.</param>
    /// <returns>Null: not one of ours.</returns>
    public static object? Create(object? row)
    {
        if (row is not (PropertyElement and IValuePropertyElement value)
            || value.Member.Name is not (nameof(WormholeDriveDetailModel.KnownSignatures) or nameof(WormholeDriveDetailModel.GateSignatures))
            || value.Member.Manipulator.Instance is not WormholeDriveDetailModel drive)
            return null;
        var places = new PlacesView(drive.Ask, DriveStatusView.TextSize(), value.Member.Name == nameof(WormholeDriveDetailModel.GateSignatures) ? value.Label : null);
        var frame = new Panel { Children = { places.View } };
        frame.Bind(Visual.IsVisibleProperty, new Binding(nameof(PropertyElement.IsVisibleInInspector))); // (as the game's own rows)
        frame.PropertyChanged += (_, change) =>
        {
            if (change.Property == Visual.IsVisibleProperty)
                places.Look();
        };
        return frame;
    }
}
