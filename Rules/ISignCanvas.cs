namespace WormholeDrive.Rules;

/// <summary>What a sign is drawn on: the player's screen, or a picture made outside the game. Measured in a screen of 1920 x 1080.</summary>
public interface ISignCanvas
{
    /// <param name="shape">The same one each frame: a canvas may keep what it made of it.</param>
    void Fill(SignShape shape, double x, double y, SignColour colour);

    /// <summary>A line of words, <paramref name="x"/> in its middle and <paramref name="y"/> at its top.</summary>
    /// <param name="spread">Between its letters.</param>
    void Words(string line, double x, double y, double size, double spread, SignColour colour);
}
