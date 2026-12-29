namespace WormholeDrive.Rules;

/// <summary>A colour of light on the screen, each part 0 to 1.</summary>
public readonly record struct SignColour(double R, double G, double B, double A = 1)
{
    public SignColour Faded(double by) => this with { A = Math.Clamp(A * by, 0, 1) };

    public SignColour Towards(SignColour other, double share) =>
        new(R + (other.R - R) * share, G + (other.G - G) * share, B + (other.B - B) * share, A + (other.A - A) * share);
}
