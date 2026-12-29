using System.Diagnostics;
using Avalonia.Controls;
using Avalonia.Media;
using WormholeDrive.Rules;

namespace WormholeDrive.Game.Client;

/// <summary>The warning itself (<see cref="DangerSign"/>), moved on and drawn once a frame of the screen.</summary>
internal sealed class DangerSignView : Control
{
    private readonly DangerSign _sign = new();
    private readonly SignCanvas _canvas = new();
    private long _last = Stopwatch.GetTimestamp();
    private string _line = "";

    public DangerSignView() => IsHitTestVisible = false;

    public void Step(DangerSignModel.State state)
    {
        double seconds = Stopwatch.GetElapsedTime(_last).TotalSeconds;
        _last = Stopwatch.GetTimestamp();
        bool seen = _sign.Seen;
        _sign.Step(seconds, state.On, state.Urgency);
        _line = state.Line;
        if (seen || _sign.Seen)
            InvalidateVisual();
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);
        _canvas.On(context, Avalonia.Controls.Documents.TextElement.GetFontFamily(this));
        _sign.Draw(_canvas, Bounds.Width / 2, DangerSign.Level, "TURN BACK", _line);
    }
}
