namespace MyArchitecture.Domain.Buildings;

/// <summary>Прямоугольник в плане, метры. X — вправо, Z — от заднего фасада к главному.</summary>
public readonly record struct Rect(double X, double Z, double Width, double Depth)
{
    public double Right => X + Width;
    public double Bottom => Z + Depth;
    public double Area => Width * Depth;

    public bool Overlaps(Rect other, double tolerance = 0.001) =>
        X < other.Right - tolerance && other.X < Right - tolerance &&
        Z < other.Bottom - tolerance && other.Z < Bottom - tolerance;

    public bool Contains(Rect other, double tolerance = 0.001) =>
        other.X >= X - tolerance && other.Right <= Right + tolerance &&
        other.Z >= Z - tolerance && other.Bottom <= Bottom + tolerance;
}
