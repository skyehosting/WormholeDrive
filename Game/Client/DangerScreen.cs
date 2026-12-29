using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Keen.VRage.UI.Screens;

namespace WormholeDrive.Game.Client;

/// <summary>The screen the warning stands on (<see cref="DangerSignView"/>): as wide as the player's, whatever its size or shape, and measured in 1920 x 1080 from the top.</summary>
internal sealed class DangerScreen : ScreenView
{
    private readonly DangerSignView _sign = new() { Width = 1920, Height = 1080 };
    private DangerSignModel? _model;

    public DangerScreen()
    {
        IsHitTestVisible = false;
        Content = new Viewbox { Stretch = Stretch.Uniform, VerticalAlignment = VerticalAlignment.Top, IsHitTestVisible = false, Child = _sign };
        OnDisposing += _ => Listen(null);
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        Listen(DataContext as DangerSignModel);
    }

    private void Listen(DangerSignModel? to)
    {
        if (_model != null)
            _model.Drawn -= Step;
        _model = to;
        if (_model != null)
            _model.Drawn += Step;
    }

    private void Step()
    {
        if (_model is { } model)
            _sign.Step(model.Now);
    }
}
