using MyArchitecture.Domain.Buildings;

namespace MyArchitecture.Domain.Planning;

/// <summary>Нормативы помещения: ширина по коридору и желаемая площадь.</summary>
internal sealed record RoomNorm(string Name, double MinWidth, double TargetArea, double MaxWidth, bool PrefersFront);

internal static class RoomCatalog
{
    private static readonly Dictionary<RoomType, RoomNorm> Norms = new()
    {
        [RoomType.Kitchen] = new("Кухня", 2.6, 16, 5.0, false),
        [RoomType.Living] = new("Гостиная", 3.0, 30, 7.0, true),
        [RoomType.MasterBedroom] = new("Главная спальня", 2.9, 20, 5.6, true),
        [RoomType.Bedroom] = new("Спальня", 2.6, 16, 5.0, true),
        [RoomType.ChildrenRoom] = new("Детская", 2.6, 16, 5.0, true),
        [RoomType.GuestRoom] = new("Гостевая", 2.6, 15, 5.4, true),
        [RoomType.Lounge] = new("Комната отдыха", 2.8, 18, 6.5, true),
        [RoomType.Office] = new("Кабинет", 2.2, 12, 4.4, true),
        [RoomType.Library] = new("Библиотека", 2.2, 12, 4.6, true),
        [RoomType.Gym] = new("Спортзал", 2.8, 22, 7.0, true),
        [RoomType.Cinema] = new("Кинозал", 3.0, 22, 6.5, false),
        [RoomType.GameRoom] = new("Игровая", 2.8, 20, 6.5, true),
        [RoomType.Pool] = new("Бассейн", 4.2, 32, 9.0, true),
        [RoomType.Parking] = new("Парковка", 3.2, 40, 6.0, true),
        [RoomType.WinterGarden] = new("Зимний сад", 2.4, 14, 5.0, true),
        [RoomType.PrayerRoom] = new("Молитвенная комната", 2.0, 9, 3.6, false),
        [RoomType.Workshop] = new("Мастерская", 2.4, 14, 5.5, false),
        [RoomType.Sauna] = new("Сауна", 1.9, 8, 3.2, false),
        [RoomType.Bathroom] = new("Санузел", 1.6, 6, 2.6, false),
        [RoomType.Laundry] = new("Постирочная", 1.6, 5.5, 2.6, false),
        [RoomType.Boiler] = new("Котельная", 1.5, 5.5, 2.4, false),
        [RoomType.Pantry] = new("Кладовая", 1.3, 5, 2.4, false),
        [RoomType.Wardrobe] = new("Гардеробная", 1.5, 6, 2.8, false)
    };

    public static RoomNorm For(RoomType type) => Norms[type];
}
