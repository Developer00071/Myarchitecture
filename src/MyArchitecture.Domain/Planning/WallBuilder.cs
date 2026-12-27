using MyArchitecture.Domain.Buildings;

namespace MyArchitecture.Domain.Planning;

/// <summary>Строит стены по прямоугольникам комнат и прорезает в них проёмы.</summary>
internal sealed class WallBuilder
{
    private sealed class Draft(double x1, double z1, double x2, double z2, string? a, string? b)
    {
        public double X1 = x1, Z1 = z1, X2 = x2, Z2 = z2;
        public readonly string? A = a, B = b;
        public readonly List<Opening> Openings = [];
        public double Length => (X2 - X1) + (Z2 - Z1);
        public bool Vertical => X1 == X2;
        public Wall ToWall() => new(X1, Z1, X2, Z2, A, B, [.. Openings.OrderBy(o => o.Offset)]);
    }

    private const double Clearance = 0.12;
    private readonly List<Draft> _walls = [];

    public WallBuilder(IEnumerable<Room> rooms)
    {
        var indoor = rooms.Where(r => !r.IsOutdoor).ToList();
        foreach (var x in indoor.SelectMany(r => new[] { r.Bounds.X, r.Bounds.Right }).Select(Snap).Distinct())
            AddLine(indoor, x, true);
        foreach (var z in indoor.SelectMany(r => new[] { r.Bounds.Z, r.Bounds.Bottom }).Select(Snap).Distinct())
            AddLine(indoor, z, false);
    }

    public static double Snap(double value) => Math.Round(value, 2);

    private void AddLine(List<Room> rooms, double at, bool vertical)
    {
        double Near(Room r) => Snap(vertical ? r.Bounds.X : r.Bounds.Z);
        double Far(Room r) => Snap(vertical ? r.Bounds.Right : r.Bounds.Bottom);
        double From(Room r) => Snap(vertical ? r.Bounds.Z : r.Bounds.X);
        double To(Room r) => Snap(vertical ? r.Bounds.Bottom : r.Bounds.Right);

        var before = rooms.Where(r => Far(r) == at).ToList();
        var after = rooms.Where(r => Near(r) == at).ToList();
        var cuts = before.Concat(after).SelectMany(r => new[] { From(r), To(r) }).Distinct().Order().ToList();

        Draft? last = null;
        for (var i = 0; i + 1 < cuts.Count; i++)
        {
            var middle = (cuts[i] + cuts[i + 1]) / 2;
            var a = before.FirstOrDefault(r => From(r) < middle && middle < To(r))?.Id;
            var b = after.FirstOrDefault(r => From(r) < middle && middle < To(r))?.Id;
            if (a is null && b is null) { last = null; continue; }

            if (last is not null && last.A == a && last.B == b)
            {
                if (vertical) last.Z2 = cuts[i + 1]; else last.X2 = cuts[i + 1];
                continue;
            }
            last = vertical ? new Draft(at, cuts[i], at, cuts[i + 1], a, b) : new Draft(cuts[i], at, cuts[i + 1], at, a, b);
            _walls.Add(last);
        }
    }

    /// <summary>Соединяет две комнаты. align: 0 — у начала стены, 0.5 — по центру, 1 — у конца.</summary>
    public void Connect(Room a, Room b, OpeningKind kind, double width, double align = 0.5, double height = 2.1)
    {
        var wall = _walls.Where(w => (w.A == a.Id && w.B == b.Id) || (w.A == b.Id && w.B == a.Id)).MaxBy(w => w.Length)
            ?? throw new InvalidOperationException($"Нет общей стены: {a.Name} и {b.Name}");
        Cut(wall, kind, width, 0, height, align);
    }

    /// <summary>Проём с точными координатами вдоль стены (для лестницы).</summary>
    public void ConnectAt(Room a, Room b, double from, double to, double height)
    {
        var wall = _walls.Single(w => (w.A == a.Id && w.B == b.Id) || (w.A == b.Id && w.B == a.Id));
        var start = wall.Vertical ? wall.Z1 : wall.X1;
        wall.Openings.Add(new Opening(OpeningKind.Passage, Round(from - start), Round(to - from), 0, height));
    }

    public enum Side { Back, Front, Left, Right }

    public double ExteriorLength(Room room, Side side) => Exterior(room, side)?.Length ?? 0;

    public bool OpenOutside(Room room, Side side, OpeningKind kind, double width, double sill, double height, double align = 0.5)
    {
        var wall = Exterior(room, side);
        if (wall is null || wall.Length < 0.9) return false;
        return Cut(wall, kind, width, sill, height, align);
    }

    private Draft? Exterior(Room room, Side side) => _walls
        .Where(w => side switch
        {
            Side.Back => !w.Vertical && w.A is null && w.B == room.Id,
            Side.Front => !w.Vertical && w.B is null && w.A == room.Id,
            Side.Left => w.Vertical && w.A is null && w.B == room.Id,
            _ => w.Vertical && w.B is null && w.A == room.Id
        })
        .MaxBy(w => w.Length);

    private static bool Cut(Draft wall, OpeningKind kind, double width, double sill, double height, double align)
    {
        var room = wall.Length - 2 * Clearance;
        width = Math.Min(width, room);
        if (width < 0.4) return false;
        var offset = Clearance + (room - width) * align;
        if (wall.Openings.Any(o => offset < o.Offset + o.Width + 0.2 && o.Offset < offset + width + 0.2)) return false;
        wall.Openings.Add(new Opening(kind, Round(offset), Round(width), sill, height));
        return true;
    }

    private static double Round(double v) => Math.Round(v, 3);

    public IReadOnlyList<Wall> Build() => [.. _walls.Select(w => w.ToWall())];
}
