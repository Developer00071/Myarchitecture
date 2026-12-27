using MyArchitecture.Domain.Briefs;

namespace MyArchitecture.Domain.Buildings;

public enum RoomType
{
    Entrance, Hall, Stairs, Living, Studio, Kitchen, Lounge,
    MasterBedroom, Bedroom, ChildrenRoom, GuestRoom,
    Bathroom, Ensuite, Wardrobe, Laundry, Pantry, Boiler,
    Office, Library, Gym, Sauna, Cinema, GameRoom, PrayerRoom, WinterGarden, Workshop,
    Garage, Terrace, Balcony,
    Pool, Parking
}

public sealed record Room(string Id, string Name, RoomType Type, Rect Bounds)
{
    public double Area => Math.Round(Bounds.Area, 1);
    /// <summary>Терраса и балкон: пол есть, стен и потолка нет.</summary>
    public bool IsOutdoor => Type is RoomType.Terrace or RoomType.Balcony;
    public bool IsWet => Type is RoomType.Bathroom or RoomType.Ensuite or RoomType.Laundry or RoomType.Sauna or RoomType.Pool;
    /// <summary>Место для машин: без отопления и чистовой отделки, в жилую площадь не входит.</summary>
    public bool IsForCars => Type is RoomType.Garage or RoomType.Parking;
}

public enum OpeningKind { Passage, Door, EntranceDoor, GlassDoor, GarageGate, Window }

/// <param name="Offset">Расстояние от начала стены до проёма.</param>
public sealed record Opening(OpeningKind Kind, double Offset, double Width, double Sill, double Height)
{
    public double Area => Width * Height;
}

/// <summary>Участок стены между двумя помещениями; null означает улицу (или соседнюю квартиру).</summary>
/// <param name="RoomA">Помещение со стороны меньшей координаты (слева или сзади).</param>
/// <param name="RoomB">Помещение со стороны большей координаты (справа или спереди).</param>
public sealed record Wall(double X1, double Z1, double X2, double Z2, string? RoomA, string? RoomB, IReadOnlyList<Opening> Openings)
{
    public bool IsVertical => X1 == X2;
    public bool IsExterior => RoomA is null || RoomB is null;
    public double Length => Math.Round(Math.Abs(X2 - X1) + Math.Abs(Z2 - Z1), 3);

    public bool Joins(string a, string b) => (RoomA == a && RoomB == b) || (RoomA == b && RoomB == a);
    public bool Touches(string room) => RoomA == room || RoomB == room;
}

public sealed record Level(int Index, string Name, double Elevation, IReadOnlyList<Room> Rooms, IReadOnlyList<Wall> Walls);

/// <summary>Двухмаршевая лестница: левый марш идёт вверх от холла, правый возвращается к холлу этажом выше.</summary>
public sealed record Staircase(Rect Bounds, double LandingDepth, int BottomLevel, int TopLevel);

public sealed record Building(
    double Width, double Depth, double LevelHeight,
    IReadOnlyList<Level> Levels, Staircase? Staircase, RoofKind Roof)
{
    public IEnumerable<Room> Rooms => Levels.SelectMany(l => l.Rooms);

    /// <summary>Площадь помещений без гаража, террас и балконов.</summary>
    public double LivingArea => Math.Round(Rooms.Where(r => !r.IsOutdoor && !r.IsForCars).Sum(r => r.Bounds.Area));
}

public enum SiteItemType { Pool, Gazebo, Barbecue, Garden, Playground, Jacuzzi, Fountain, SportsCourt, Parking, Sauna, CarLift }

public sealed record SiteItem(SiteItemType Type, string Name, Rect Bounds);

/// <summary>Участок в тех же координатах, что и дом (угол дома — начало координат).</summary>
public sealed record Site(double Sotkas, Rect Plot, bool HasFence, IReadOnlyList<SiteItem> Items);
