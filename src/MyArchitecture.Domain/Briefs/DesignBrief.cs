using MyArchitecture.Domain.Buildings;

namespace MyArchitecture.Domain.Briefs;

public enum PropertyKind { House, Apartment }

public enum DesignStyle { Modern, Minimalism, Classic, Scandinavian, Loft, Eastern }

public enum WallMaterial { AeratedConcrete, Brick, Wood, Concrete }

public enum RoofKind { Flat, Gable, Hip }

/// <summary>Дополнительные пожелания, которые можно назвать голосом.</summary>
public enum Feature
{
    Basement, Attic, Terrace, Balcony, Garage,
    Pool, Jacuzzi, Fountain, Gazebo, Barbecue, Garden, Playground, SportsCourt, Parking, YardSauna, Fence,
    Office, GuestRoom, Gym, Sauna, Cinema, Library, GameRoom, PrayerRoom, WinterGarden,
    Laundry, Pantry, Wardrobe, Fireplace,
    SolarPanels, SmartHome, UnderfloorHeating
}

/// <summary>Просьба поставить спальни, детские или санузлы на этаж. Count = null означает «все».</summary>
/// <param name="Level">−1 — подвал, 0 — первый этаж.</param>
public sealed record RoomPlacement(RoomType Type, int Level, int? Count);

/// <summary>
/// Техническое задание, извлечённое из речи. Незаполненные поля — то, чего человек не назвал:
/// решение по ним принимает планировщик и сообщает о нём в заметках.
/// </summary>
public sealed record DesignBrief
{
    public PropertyKind Kind { get; init; } = PropertyKind.House;
    public double? LandSotkas { get; init; }
    public double? TotalArea { get; init; }
    public int? Floors { get; init; }
    public int? ApartmentFloor { get; init; }
    public int? Rooms { get; init; }
    public int? Bedrooms { get; init; }
    public int? ChildrenRooms { get; init; }
    public int? Bathrooms { get; init; }
    public int GarageCars { get; init; } = 1;
    public int ParkingCars { get; init; } = 2;
    public DesignStyle Style { get; init; } = DesignStyle.Modern;
    public WallMaterial WallMaterial { get; init; } = WallMaterial.AeratedConcrete;
    public RoofKind? Roof { get; init; }
    public IReadOnlyList<Feature> Features { get; init; } = [];
    public IReadOnlyList<Feature> Excluded { get; init; } = [];
    /// <summary>Пожелания к площади отдельных комнат, м².</summary>
    public IReadOnlyDictionary<RoomType, double> RoomAreas { get; init; } = new Dictionary<RoomType, double>();

    /// <summary>Этаж, на который просили поставить комнату: −1 — подвал, 0 — первый.</summary>
    public IReadOnlyDictionary<RoomType, int> RoomLevels { get; init; } = new Dictionary<RoomType, int>();

    /// <summary>То же для комнат, которых в доме бывает несколько.</summary>
    public IReadOnlyList<RoomPlacement> Placements { get; init; } = [];

    public bool Wants(Feature feature) => Features.Contains(feature);
    public bool Refuses(Feature feature) => Excluded.Contains(feature);

    /// <summary>Бассейн внутри дома, а не во дворе.</summary>
    public bool HasIndoorPool => Wants(Feature.Pool) && RoomLevels.ContainsKey(RoomType.Pool);
    public bool WantsUndergroundParking => Wants(Feature.Parking) && RoomLevels.GetValueOrDefault(RoomType.Parking) < 0;
}
