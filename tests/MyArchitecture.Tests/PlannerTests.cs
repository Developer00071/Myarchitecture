using MyArchitecture.Domain.Briefs;
using MyArchitecture.Domain.Buildings;
using MyArchitecture.Domain.Planning;

namespace MyArchitecture.Tests;

public class PlannerTests
{
    private static readonly Feature[] Everything = Enum.GetValues<Feature>();

    private static IEnumerable<DesignBrief> Briefs()
    {
        Feature[][] sets = [[], [Feature.Garage, Feature.Terrace], [Feature.Basement, Feature.Gym, Feature.Sauna], Everything];
        foreach (var land in new double?[] { null, 1, 2, 4, 6, 10, 25 })
            foreach (var floors in new int?[] { null, 1, 2, 3, 4 })
                foreach (var bedrooms in new int?[] { null, 1, 3, 7 })
                    foreach (var features in sets)
                        yield return new DesignBrief { LandSotkas = land, Floors = floors, Bedrooms = bedrooms, Features = features, GarageCars = 2 };
        RoomType[] movable = [RoomType.Kitchen, RoomType.Living, RoomType.Pool, RoomType.Parking, RoomType.Sauna, RoomType.Gym];
        foreach (var land in new double?[] { 1, 3, 6, 12 })
            foreach (var floors in new[] { 1, 2, 3 })
                foreach (var level in new[] { -1, 0, 1, 2 })
                    foreach (var count in new int?[] { null, 1, 3 })
                        foreach (var some in new RoomType[][] { movable, [RoomType.Kitchen], [RoomType.Living], [RoomType.Parking], [RoomType.Pool, RoomType.Gym] })
                            yield return new DesignBrief
                            {
                                LandSotkas = land, Floors = floors, ParkingCars = count ?? 2, ChildrenRooms = 1,
                                Features = [Feature.Basement, Feature.Terrace, Feature.Pool, Feature.Parking, Feature.Sauna, Feature.Gym],
                                RoomLevels = some.ToDictionary(t => t, _ => level),
                                Placements = [new(RoomType.Bedroom, level, count), new(RoomType.Bathroom, level, 1), new(RoomType.ChildrenRoom, 0, 1), new(RoomType.MasterBedroom, 1, 1)]
                            };
        foreach (var area in new double[] { 40, 80, 150, 300, 900 })
            foreach (var floors in new[] { 1, 2, 3 })
                foreach (var baths in new int?[] { null, 1, 5 })
                    yield return new DesignBrief { LandSotkas = 8, TotalArea = area, Floors = floors, Bathrooms = baths, ChildrenRooms = 2, RoomAreas = new Dictionary<RoomType, double> { [RoomType.Living] = 50 } };
        foreach (var area in new double?[] { null, 18, 30, 45, 80, 140, 300 })
            foreach (var rooms in new int?[] { null, 1, 2, 3, 5 })
                foreach (var levels in new int?[] { null, 2 })
                    yield return new DesignBrief { Kind = PropertyKind.Apartment, TotalArea = area, Rooms = rooms, Floors = levels, ApartmentFloor = 5 };
    }

    private static void ForEach(Action<DesignBrief, PlanResult> check)
    {
        var errors = new List<string>();
        foreach (var brief in Briefs())
        {
            try { check(brief, BuildingPlanner.Plan(brief)); }
            catch (Exception e)
            {
                errors.Add($"{brief.Kind} земля={brief.LandSotkas} площадь={brief.TotalArea} этажи={brief.Floors} спальни={brief.Bedrooms} комнаты={brief.Rooms} доп={brief.Features.Count}: {e.Message.Split('\n')[0]}");
            }
        }
        Assert.True(errors.Count == 0, $"Ошибок: {errors.Count}\n{string.Join('\n', errors.Take(12))}");
    }

    [Fact]
    public void Rooms_never_overlap_and_fill_the_footprint() => ForEach((_, plan) =>
    {
        foreach (var level in plan.Building.Levels)
        {
            var rooms = level.Rooms.ToList();
            for (var i = 0; i < rooms.Count; i++)
                for (var j = i + 1; j < rooms.Count; j++)
                    if (rooms[i].Bounds.Overlaps(rooms[j].Bounds, 0.011)) throw new Exception($"{level.Name}: {rooms[i].Name} и {rooms[j].Name}");
            var inside = rooms.Where(r => !r.IsOutdoor && r.Type != RoomType.Garage).Sum(r => r.Bounds.Area);
            var footprint = plan.Building.Width * plan.Building.Depth;
            if (Math.Abs(inside - footprint) > 0.5) throw new Exception($"{level.Name}: {inside:0.0} из {footprint:0.0}");
            if (rooms.Any(r => r.Bounds.Width < 1.2 || r.Bounds.Depth < 1.2))
                throw new Exception($"Слишком узко: {rooms.First(r => r.Bounds.Width < 1.2 || r.Bounds.Depth < 1.2)}");
        }
    });

    [Fact]
    public void Every_room_can_be_reached_on_foot() => ForEach((brief, plan) =>
    {
        foreach (var level in plan.Building.Levels)
        {
            var start = level.Rooms.First(r => r.Type == RoomType.Hall).Id;
            var reached = new HashSet<string> { start };
            var queue = new Queue<string>([start]);
            while (queue.TryDequeue(out var id))
                foreach (var wall in level.Walls.Where(w => w.Touches(id) && w.Openings.Any(o => o.Kind is OpeningKind.Door or OpeningKind.Passage)))
                    foreach (var next in new[] { wall.RoomA, wall.RoomB })
                        if (next is not null && reached.Add(next)) queue.Enqueue(next);
            var lost = level.Rooms.Where(r => !r.IsOutdoor && !reached.Contains(r.Id)).Select(r => r.Name).ToList();
            if (lost.Count > 0) throw new Exception($"{level.Name}: нет входа в {string.Join(", ", lost)}");
            foreach (var outdoor in level.Rooms.Where(r => r.IsOutdoor))
                if (!level.Walls.Any(w => w.IsExterior && w.Openings.Any(o => o.Kind == OpeningKind.GlassDoor))) throw new Exception($"Нет выхода: {outdoor.Name}");
        }
        var entrances = plan.Building.Levels.Single(l => l.Index == 0).Walls.SelectMany(w => w.Openings).Count(o => o.Kind == OpeningKind.EntranceDoor);
        if (entrances != 1) throw new Exception($"Входных дверей: {entrances}");
        if (plan.Building.Levels.Count > 1 && plan.Building.Staircase is null) throw new Exception("Нет лестницы");
    });

    [Fact]
    public void Openings_stay_inside_walls_and_do_not_collide() => ForEach((_, plan) =>
    {
        foreach (var wall in plan.Building.Levels.SelectMany(l => l.Walls))
        {
            var end = 0.0;
            foreach (var o in wall.Openings)
            {
                if (o.Offset < end || o.Offset + o.Width > wall.Length + 0.001) throw new Exception($"Проём {o} в стене {wall.Length}");
                end = o.Offset + o.Width;
            }
        }
    });

    [Fact]
    public void Bedrooms_have_windows_and_stand_above_ground() => ForEach((_, plan) =>
    {
        foreach (var level in plan.Building.Levels)
            foreach (var room in level.Rooms.Where(r => r.Type is RoomType.Bedroom or RoomType.MasterBedroom or RoomType.ChildrenRoom))
            {
                if (level.Index < 0) throw new Exception($"{room.Name} в подвале");
                if (!level.Walls.Any(w => w.Touches(room.Id) && w.IsExterior && w.Openings.Count > 0)) throw new Exception($"{room.Name} без окна");
            }
    });

    [Fact]
    public void Service_rooms_stay_small() => ForEach((_, plan) =>
    {
        var huge = plan.Building.Rooms.FirstOrDefault(r => r.Type is (RoomType.Bathroom or RoomType.Laundry or RoomType.Pantry or RoomType.Boiler) && r.Area > 18);
        if (huge is not null) throw new Exception($"{huge.Name}: {huge.Area} м²");
    });

    [Fact]
    public void House_and_yard_fit_the_plot() => ForEach((brief, plan) =>
    {
        if (plan.Site is not { } site) return;
        var ground = plan.Building.Levels.Single(l => l.Index == 0);
        foreach (var room in ground.Rooms)
            if (!site.Plot.Contains(room.Bounds)) throw new Exception($"{room.Name} за границей участка");
        foreach (var item in site.Items)
            if (!site.Plot.Contains(item.Bounds) || ground.Rooms.Any(r => r.Bounds.Overlaps(item.Bounds))) throw new Exception(item.Name);
        if (Math.Abs(site.Plot.Area / 100 - site.Sotkas) > 0.1) throw new Exception($"Участок {site.Plot.Area}");
    });

    [Fact]
    public void Requested_rooms_are_present()
    {
        var plan = BuildingPlanner.Plan(new DesignBrief
        {
            LandSotkas = 10, Floors = 2, Bedrooms = 4, ChildrenRooms = 1, Bathrooms = 4,
            Features = [Feature.Basement, Feature.Terrace, Feature.Balcony, Feature.Garage, Feature.Sauna, Feature.Gym, Feature.Office, Feature.Pool]
        });
        var types = plan.Building.Rooms.Select(r => r.Type).ToList();
        Assert.Equal(4, types.Count(t => t is RoomType.Bedroom or RoomType.MasterBedroom));
        Assert.Single(types, RoomType.ChildrenRoom);
        Assert.Equal(4, types.Count(t => t is RoomType.Bathroom or RoomType.Ensuite));
        foreach (var type in new[] { RoomType.Terrace, RoomType.Balcony, RoomType.Garage, RoomType.Sauna, RoomType.Gym, RoomType.Office })
            Assert.Contains(type, types);
        Assert.Equal(-1, plan.Building.Levels[0].Index);
        Assert.Contains(plan.Site!.Items, i => i.Type == SiteItemType.Pool);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(1)]
    public void Room_stands_on_the_requested_level(int level)
    {
        foreach (var (feature, type) in new[] { (Feature.Sauna, RoomType.Sauna), (Feature.Gym, RoomType.Gym), (Feature.Office, RoomType.Office) })
        {
            var building = BuildingPlanner.Plan(new DesignBrief
            {
                LandSotkas = 8, Floors = 2, Features = [Feature.Basement, feature], RoomLevels = new Dictionary<RoomType, int> { [type] = level }
            }).Building;
            Assert.Equal(level, building.Levels.Single(l => l.Rooms.Any(r => r.Type == type)).Index);
        }
    }

    private static Building House(params string[] phrases)
    {
        DesignBrief? brief = null;
        foreach (var phrase in phrases) brief = new Infrastructure.Speech.RussianBriefParser().Parse(phrase, brief);
        return BuildingPlanner.Plan(brief!).Building;
    }

    private static int Count(Building building, int level, params RoomType[] types) => building.Levels.Single(l => l.Index == level).Rooms.Count(r => types.Contains(r.Type));

    [Theory]
    [InlineData("8 соток, два этажа, кухня на втором этаже", 1, RoomType.Kitchen)]
    [InlineData("8 соток, два этажа, кухня в подвале", -1, RoomType.Kitchen)]
    [InlineData("8 соток, три этажа, кухня и гостиная на третьем этаже", 2, RoomType.Living)]
    [InlineData("8 соток, два этажа, главная спальня на первом этаже", 0, RoomType.MasterBedroom)]
    [InlineData("8 соток, два этажа, детская на первом этаже", 0, RoomType.ChildrenRoom)]
    [InlineData("8 соток, два этажа, санузел в подвале", -1, RoomType.Bathroom)]
    public void Main_room_stands_where_it_was_asked(string text, int level, RoomType type)
    {
        var building = House(text);
        Assert.Equal(1, Count(building, level, type));
        Assert.Equal(1, building.Rooms.Count(r => r.Type == RoomType.Kitchen));
        Assert.Equal(1, building.Rooms.Count(r => r.Type == RoomType.Living));
        Assert.Equal(1, building.Rooms.Count(r => r.Type == RoomType.MasterBedroom));
    }

    [Fact]
    public void Bedrooms_are_split_between_floors()
    {
        var split = House("10 соток, два этажа, две спальни на первом этаже и одна на втором");
        Assert.Equal((2, 1), (Count(split, 0, RoomType.Bedroom, RoomType.MasterBedroom), Count(split, 1, RoomType.Bedroom, RoomType.MasterBedroom)));
        var below = House("10 соток, два этажа, четыре спальни", "все спальни на первом этаже");
        Assert.Equal((4, 0), (Count(below, 0, RoomType.Bedroom, RoomType.MasterBedroom), Count(below, 1, RoomType.Bedroom, RoomType.MasterBedroom)));
    }

    [Fact]
    public void Basement_holds_pool_parking_sauna_and_hall()
    {
        var plan = BuildingPlanner.Plan(new Infrastructure.Speech.RussianBriefParser().Parse("8 соток, два этажа, бассейн и парковка и сауна и зал в подвале")!);
        var below = plan.Building.Levels.Single(l => l.Index == -1);
        foreach (var type in new[] { RoomType.Pool, RoomType.Parking, RoomType.Sauna }) Assert.Single(below.Rooms, r => r.Type == type);
        Assert.Single(below.Rooms, r => r.Name == "Зал");
        Assert.Contains(below.Walls, w => w.IsExterior && w.Openings.Any(o => o.Kind == OpeningKind.GarageGate));
        Assert.Single(plan.Site!.Items, i => i.Type == SiteItemType.CarLift);
        Assert.DoesNotContain(plan.Site.Items, i => i.Type is SiteItemType.Pool or SiteItemType.Parking);
        Assert.Contains(plan.Building.Levels.Single(l => l.Index == 0).Rooms, r => r.Type == RoomType.Living);
    }

    [Fact]
    public void Yard_extras_are_placed_and_parking_faces_the_street()
    {
        var site = BuildingPlanner.Plan(new DesignBrief
        {
            LandSotkas = 12, Floors = 2, ParkingCars = 3,
            Features = [Feature.Garage, Feature.Parking, Feature.Pool, Feature.Jacuzzi, Feature.Fountain, Feature.SportsCourt]
        }).Site!;
        Assert.Equal(5, site.Items.Count);
        var parking = site.Items.Single(i => i.Type == SiteItemType.Parking).Bounds;
        Assert.InRange(site.Plot.Bottom - parking.Bottom, 0, 0.5);
        for (var i = 0; i < site.Items.Count; i++)
            for (var j = i + 1; j < site.Items.Count; j++) Assert.False(site.Items[i].Bounds.Overlaps(site.Items[j].Bounds));
    }

    [Theory]
    [InlineData(80, 3)]
    [InlineData(54, 2)]
    [InlineData(33, 1)]
    public void Apartment_keeps_requested_area_and_rooms(double area, int rooms)
    {
        var building = BuildingPlanner.Plan(new DesignBrief { Kind = PropertyKind.Apartment, TotalArea = area, Rooms = rooms }).Building;
        Assert.InRange(building.LivingArea, area - 1, area + 1);
        Assert.Equal(rooms - 1, building.Rooms.Count(r => r.Type is RoomType.Bedroom or RoomType.MasterBedroom));
    }
}
