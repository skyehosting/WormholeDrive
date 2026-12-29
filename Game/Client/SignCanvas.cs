using System.Globalization;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Media.TextFormatting;
using WormholeDrive.Rules;

namespace WormholeDrive.Game.Client;

/// <summary>Draws a sign with the game's screen. What it can do is little (no blur, no masks), so shapes and words come ready made and only change place and colour.</summary>
internal sealed class SignCanvas : ISignCanvas
{
    private readonly Dictionary<SignShape, StreamGeometry> _shapes = new();
    private readonly Dictionary<double, (string Key, TextLayout Text)> _words = new(); // by their size and height: one line each
    private DrawingContext? _on;
    private FontFamily _font = FontFamily.Default;

    /// <summary>For the frame that is drawn now.</summary>
    public void On(DrawingContext context, FontFamily font) => (_on, _font) = (context, font);

    public void Fill(SignShape shape, double x, double y, SignColour colour)
    {
        if (_on == null || colour.A < 0.004)
            return;
        using (_on.PushTransform(Matrix.CreateTranslation(x, y)))
            _on.DrawGeometry(new ImmutableSolidColorBrush(Of(colour)), null, Made(shape));
    }

    public void Words(string line, double x, double y, double size, double spread, SignColour colour)
    {
        if (_on == null || line.Length == 0 || colour.A < 0.004)
            return;
        // (In steps, so that a line is only set anew when it says something else or has visibly changed its colour.)
        var ink = new SignColour(Step(colour.R), Step(colour.G), Step(colour.B));
        string key = string.Create(CultureInfo.InvariantCulture, $"{line}|{size}|{spread}|{ink}|{_font.Name}");
        if (!_words.TryGetValue(y, out var set) || set.Key != key)
        {
            set.Text?.Dispose();
            _words[y] = set = (key, new TextLayout(line, new Typeface(_font, FontStyle.Normal, FontWeight.Bold), size, new ImmutableSolidColorBrush(Of(ink)), TextAlignment.Left, TextWrapping.NoWrap,
                TextTrimming.None, null, FlowDirection.LeftToRight, double.PositiveInfinity, double.PositiveInfinity, double.NaN, spread, 0, null));
        }
        using (_on.PushOpacity(colour.A))
            set.Text.Draw(_on, new Point(x - (set.Text.WidthIncludingTrailingWhitespace - spread) / 2, y));
    }

    private StreamGeometry Made(SignShape shape)
    {
        if (_shapes.TryGetValue(shape, out StreamGeometry? made))
            return made;
        made = new StreamGeometry();
        using (StreamGeometryContext pen = made.Open())
            foreach ((double X, double Y)[] piece in shape.Pieces)
            {
                pen.BeginFigure(new Point(piece[0].X, piece[0].Y), true);
                foreach ((double x, double y) in piece.Skip(1))
                    pen.LineTo(new Point(x, y));
                pen.EndFigure(true);
            }
        return _shapes[shape] = made;
    }

    private static double Step(double part) => Math.Round(part * 24) / 24;

    private static Color Of(SignColour c) => Color.FromArgb(Byte(c.A), Byte(c.R), Byte(c.G), Byte(c.B));

    private static byte Byte(double part) => (byte)Math.Round(255 * Math.Clamp(part, 0, 1));
}
