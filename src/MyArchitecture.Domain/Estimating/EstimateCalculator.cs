using MyArchitecture.Domain.Briefs;
using MyArchitecture.Domain.Buildings;

namespace MyArchitecture.Domain.Estimating;

/// <summary>Считает материалы по геометрии проекта: каждая цифра берётся из плана, а не из средней цены за метр.</summary>
public sealed class EstimateCalculator
{
    private const string Frame = "Фундамент и каркас";
    private const string Walls = "Стены и фасад";
    private const string Roof = "Крыша";
    private const string Openings = "Окна и двери";
    private const string Finish = "Отделка";
    private const string Systems = "Инженерия";
    private const string Extras = "Участок и дополнения";
    private const double ClearHeight = 2.8;

    private readonly PriceBook _prices;
    private readonly List<EstimateLine> _lines = [];

    private EstimateCalculator(PriceBook prices) => _prices = prices;

    public static Estimate Calculate(DesignBrief brief, Building building, Site? site, PriceBook prices)
    {
        var calculator = new EstimateCalculator(prices);
        if (brief.Kind == PropertyKind.House) calculator.Shell(brief, building);
        calculator.Interior(brief, building);
        calculator.Additions(brief, building, site);
        return calculator.Total(building);
    }

    private void Add(string section, string key, double quantity)
    {
        if (quantity <= 0) return;
        var item = _prices.Items[key];
        var rounded = (decimal)(quantity < 20 && item.Unit != "шт" ? Math.Round(quantity, 1) : Math.Ceiling(quantity - 0.001));
        if (rounded == 0) rounded = 0.1m;
        _lines.Add(new EstimateLine(section, key, item.Name, item.Unit, rounded, item.PriceUsd, Math.Round(rounded * item.PriceUsd, 0)));
    }

    private void Shell(DesignBrief brief, Building b)
    {
        var footprint = b.Width * b.Depth;
        var perimeter = 2 * (b.Width + b.Depth);
        var garage = b.Rooms.Where(r => r.Type == RoomType.Garage).Sum(r => r.Bounds.Area);
        var above = b.Levels.Where(l => l.Index >= 0).ToList();
        var basement = b.Levels.Any(l => l.Index < 0);
        var exterior = above.SelectMany(l => l.Walls).Where(w => w.IsExterior).ToList();
        var wallArea = exterior.Sum(w => w.Length * b.LevelHeight - w.Openings.Sum(o => o.Area));

        var foundation = perimeter * 0.45 * 1.1 + (footprint + garage) * 0.15;
        var basementWalls = basement ? perimeter * 0.3 * b.LevelHeight + footprint * 0.25 : 0;
        var slabs = footprint * 0.2 * (above.Count - 1 + (basement ? 1 : 0)) + (b.Roof == RoofKind.Flat ? footprint * 0.18 : 0) + garage * 0.18;
        var monolith = brief.WallMaterial == WallMaterial.Concrete ? wallArea * 0.2 : 0;
        var concrete = foundation + basementWalls + slabs + monolith;
        Add(Frame, "concrete", concrete);
        Add(Frame, "rebar", concrete * 0.085);
        Add(Frame, "gravel", (footprint + garage) * 0.25);
        Add(Frame, "waterproofing", footprint + garage + (basement ? perimeter * b.LevelHeight : perimeter * 0.8));
        Add(Frame, "excavation", basement ? footprint * 3.1 : perimeter * 0.6 * 1.1 + footprint * 0.3);

        switch (brief.WallMaterial)
        {
            case WallMaterial.Brick:
                Add(Walls, "brick", wallArea * 0.38 * 394);
                Add(Walls, "mortar", wallArea * 0.38 * 0.23);
                break;
            case WallMaterial.Wood:
                Add(Walls, "timber", wallArea * 0.2);
                Add(Walls, "woodCare", wallArea * 2);
                break;
            case WallMaterial.Concrete:
                Add(Walls, "facadePlaster", wallArea);
                break;
            default:
                Add(Walls, "aeratedBlock", wallArea * 0.3 * 1.05);
                Add(Walls, "blockGlue", wallArea * 0.3 * 1.1);
                Add(Walls, "facadePlaster", wallArea);
                break;
        }
        Add(Walls, "insulation", wallArea);

        if (b.Roof == RoofKind.Flat) Add(Roof, "membrane", (footprint + garage) * 1.12);
        else
        {
            Add(Roof, "roofTile", footprint * 1.38);
            Add(Roof, "rafters", footprint * 1.38 * 0.045);
            Add(Roof, "membrane", garage * 1.12);
        }
        Add(Roof, "roofInsulation", footprint * 1.1);
        Add(Roof, "gutters", perimeter);

        var openings = above.SelectMany(l => l.Walls).SelectMany(w => w.Openings).ToList();
        Add(Openings, "window", openings.Where(o => o.Kind is OpeningKind.Window or OpeningKind.GlassDoor).Sum(o => o.Area));
        Add(Openings, "garageGate", b.Levels.SelectMany(l => l.Walls).SelectMany(w => w.Openings).Count(o => o.Kind == OpeningKind.GarageGate));
        if (b.Staircase is { } stairs) Add(Frame, "stairs", stairs.TopLevel - stairs.BottomLevel);
    }

    private void Interior(DesignBrief brief, Building b)
    {
        var walls = b.Levels.SelectMany(l => l.Walls).ToList();
        var partitions = walls.Where(w => !w.IsExterior).Sum(w => w.Length * ClearHeight - w.Openings.Sum(o => o.Area));
        Add(Walls, "partitionBlock", partitions);

        var openings = walls.SelectMany(w => w.Openings).ToList();
        Add(Openings, "entranceDoor", openings.Count(o => o.Kind == OpeningKind.EntranceDoor));
        Add(Openings, "door", openings.Count(o => o.Kind == OpeningKind.Door));

        var finishes = b.Rooms.Where(r => !r.IsOutdoor && !r.IsForCars).Select(r => RoomFinish.Measure(r, b)).ToList();
        Add(Finish, "plaster", finishes.Sum(f => f.Plaster));
        Add(Finish, "paint", finishes.Sum(f => f.Paint));
        Add(Finish, "parquet", finishes.Sum(f => f.Parquet));
        Add(Finish, "tile", finishes.Sum(f => f.Tile));
        Add(Finish, "ceiling", finishes.Sum(f => f.Ceiling));

        Add(Systems, "electrics", b.LivingArea);
        Add(Systems, "heating", b.LivingArea);
        Add(Systems, "bathroomSet", finishes.Count(f => f.IsBathroom));
        Add(Systems, "kitchenPlumbing", b.Rooms.Count(r => r.Type == RoomType.Kitchen));
        if (brief.Wants(Feature.UnderfloorHeating)) Add(Systems, "underfloorHeating", b.LivingArea * 0.6);
        if (brief.Wants(Feature.SmartHome)) Add(Systems, "smartHome", 1);
        if (brief.Wants(Feature.SolarPanels) && brief.Kind == PropertyKind.House) Add(Systems, "solarPanels", 1);
        if (brief.Kind == PropertyKind.House) Add(Systems, "boiler", 1);
    }

    private void Additions(DesignBrief brief, Building b, Site? site)
    {
        if (brief.Wants(Feature.Fireplace)) Add(Extras, "fireplace", 1);
        Add(Extras, "sauna", b.Rooms.Count(r => r.Type == RoomType.Sauna));
        // Вокруг чаши остаётся дорожка, поэтому вода занимает не всю комнату.
        Add(Extras, "indoorPool", b.Rooms.Where(r => r.Type == RoomType.Pool).Sum(r => (r.Bounds.Width - 1.8) * (r.Bounds.Depth - 1.6)));
        var outdoor = b.Rooms.Where(r => r.IsOutdoor).ToList();
        if (brief.Kind == PropertyKind.House) Add(Extras, "decking", outdoor.Sum(r => r.Bounds.Area));
        if (site is null) return;

        double Area(SiteItemType type) => site.Items.Where(i => i.Type == type).Sum(i => i.Bounds.Area);
        Add(Extras, "pool", Area(SiteItemType.Pool));
        Add(Extras, "gazebo", Area(SiteItemType.Gazebo));
        Add(Extras, "barbecue", site.Items.Count(i => i.Type == SiteItemType.Barbecue));
        Add(Extras, "playground", site.Items.Count(i => i.Type == SiteItemType.Playground));
        Add(Extras, "yardSauna", Area(SiteItemType.Sauna));
        Add(Extras, "jacuzzi", site.Items.Count(i => i.Type == SiteItemType.Jacuzzi));
        Add(Extras, "fountain", site.Items.Count(i => i.Type == SiteItemType.Fountain));
        Add(Extras, "sportsCourt", Area(SiteItemType.SportsCourt));
        Add(Extras, "parking", Area(SiteItemType.Parking));
        Add(Extras, "carLift", site.Items.Count(i => i.Type == SiteItemType.CarLift));
        Add(Extras, "garden", Area(SiteItemType.Garden));
        if (site.HasFence) Add(Extras, "fence", 2 * (site.Plot.Width + site.Plot.Depth) - 4);
        Add(Extras, "paving", (site.Plot.Bottom - b.Depth) * (b.Rooms.Any(r => r.Type == RoomType.Garage) ? 5.5 : 2));
    }

    private Estimate Total(Building building)
    {
        var sections = _lines.GroupBy(l => l.Section).Select(g =>
        {
            var materials = g.Sum(l => l.TotalUsd);
            return new EstimateSection(g.Key, materials, Math.Round(materials * _prices.LaborShare[g.Key], 0), [.. g]);
        }).ToList();
        string[] order = [Frame, Walls, Roof, Openings, Finish, Systems, Extras];
        sections = [.. sections.OrderBy(s => Array.IndexOf(order, s.Name))];
        var total = sections.Sum(s => s.MaterialsUsd);
        var labor = sections.Sum(s => s.LaborUsd);
        var rooms = building.Rooms.ToDictionary(r => r.Id, r => RoomCost(r, building));
        return new Estimate(sections, total, labor, total + labor, rooms, _prices.Currencies);
    }

    private decimal RoomCost(Room room, Building building)
    {
        decimal Price(string key, double quantity) => _prices.Items[key].PriceUsd * (decimal)quantity;
        decimal WithLabor(string section, decimal value) => value * (1 + _prices.LaborShare[section]);

        if (room.IsOutdoor) return Math.Round(WithLabor(Extras, Price("decking", room.Bounds.Area)));
        var f = RoomFinish.Measure(room, building);
        var finish = Price("plaster", f.Plaster) + Price("paint", f.Paint) + Price("parquet", f.Parquet) + Price("tile", f.Tile) + Price("ceiling", f.Ceiling);
        var systems = Price("electrics", room.Bounds.Area) + (room.IsForCars ? 0 : Price("heating", room.Bounds.Area));
        if (f.IsBathroom) systems += Price("bathroomSet", 1);
        if (room.Type == RoomType.Kitchen) systems += Price("kitchenPlumbing", 1);
        return Math.Round(WithLabor(Finish, finish) + WithLabor(Systems, systems));
    }

    private sealed record RoomFinish(double Plaster, double Paint, double Parquet, double Tile, double Ceiling, bool IsBathroom)
    {
        public static RoomFinish Measure(Room room, Building building)
        {
            var area = room.Bounds.Area;
            var openings = building.Levels.SelectMany(l => l.Walls).Where(w => w.Touches(room.Id)).Sum(w => w.Openings.Sum(o => o.Area));
            var walls = Math.Max(0, 2 * (room.Bounds.Width + room.Bounds.Depth) * ClearHeight - openings);
            var bathroom = room.Type is RoomType.Bathroom or RoomType.Ensuite;
            var tiledWalls = bathroom || room.Type is RoomType.Sauna or RoomType.Pool ? walls : 0;
            var tiledFloor = room.IsWet || room.Type is RoomType.Kitchen or RoomType.Entrance or RoomType.Boiler || room.IsForCars;
            return new RoomFinish(walls, walls - tiledWalls, tiledFloor ? 0 : area, (tiledFloor ? area : 0) + tiledWalls, area, bathroom);
        }
    }
}
