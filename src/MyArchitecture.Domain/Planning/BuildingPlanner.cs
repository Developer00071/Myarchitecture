using MyArchitecture.Domain.Briefs;
using MyArchitecture.Domain.Buildings;
using Side = MyArchitecture.Domain.Planning.WallBuilder.Side;

namespace MyArchitecture.Domain.Planning;

public sealed record PlanResult(Building Building, Site? Site, IReadOnlyList<string> Notes);

/// <summary>
/// Превращает задание в план. Схема каждого этажа одна: слева торцевой блок на всю глубину
/// (гостиная с кухней или спальня с гардеробной), правее холл, а по обе стороны холла — ряды комнат.
/// Поэтому в каждую комнату можно войти, а у жилых комнат всегда есть окно.
/// </summary>
public sealed class BuildingPlanner
{
    private const double LevelHeight = 3.0;
    private const int MaxFloors = 4;

    private sealed record RoomSpec(RoomType Type, string Name, double Min, double Target, double Max, int Level, bool Front, bool Optional, bool Pinned = false);

    private sealed class LevelDraft
    {
        public required int Index { get; init; }
        public required string Name { get; init; }
        public required double FrontLength { get; init; }
        public required double BackLength { get; init; }
        public List<RoomSpec> Front { get; } = [];
        public List<RoomSpec> Back { get; } = [];

        public bool TryAdd(RoomSpec spec, bool front)
        {
            var row = front ? Front : Back;
            if (row.Sum(r => r.Min) + spec.Min > (front ? FrontLength : BackLength) + 0.001) return false;
            row.Add(spec);
            return true;
        }
    }

    /// <summary>Общие размеры, одинаковые на всех этажах.</summary>
    private sealed record Frame(double Width, double Depth, double BackDepth, double HallDepth, double EndWidth, double EntranceWidth, double StairWidth)
    {
        public double FrontZ => WallBuilder.Snap(BackDepth + HallDepth);
        public double FrontDepth => WallBuilder.Snap(Depth - FrontZ);
        public double RowLength => WallBuilder.Snap(Width - EndWidth);
    }

    private static readonly HashSet<Feature> HouseOnly =
    [
        Feature.Basement, Feature.Attic, Feature.Terrace, Feature.Garage, Feature.Pool, Feature.Jacuzzi, Feature.Fountain, Feature.Gazebo,
        Feature.Barbecue, Feature.Garden, Feature.Playground, Feature.SportsCourt, Feature.Parking, Feature.YardSauna, Feature.SolarPanels
    ];

    private readonly DesignBrief _brief;
    private readonly List<string> _notes = [];
    private readonly bool _isHouse;
    private int _levelsAbove;
    private bool _basement;
    /// <summary>Этажи, где торцевой блок занимает спальня с гардеробной.</summary>
    private readonly List<int> _suiteLevels = [];
    private int _masterLevel = -1;
    private int _ensuites;
    private int _kitchenLevel;
    private int _livingLevel;
    private bool _underground;
    private int _balconyLevel = -1;
    private RoomType _basementMain;
    private bool _basementHall;
    private double _garageWidth;
    private double _terraceDepth;
    private double _land;
    private Frame _frame = null!;

    private BuildingPlanner(DesignBrief brief)
    {
        _brief = brief;
        _isHouse = brief.Kind == PropertyKind.House;
    }

    public static PlanResult Plan(DesignBrief brief) => new BuildingPlanner(brief).Run();

    private bool HasStairs => _levelsAbove > 1 || _basement;

    private PlanResult Run()
    {
        var (area, areaIsFixed) = _isHouse ? ResolveHouse() : ResolveApartment();
        var specs = BuildProgram(area);
        var drafts = Arrange(area / _levelsAbove, areaIsFixed, specs);
        var building = Assemble(drafts);
        CheckRoomAreas(building);
        CheckRoomLevels(building);
        CheckPlacements(building);
        return new PlanResult(building, _isHouse ? BuildSite() : null, _notes);
    }

    // ───── Размеры ─────

    private (double Area, bool Fixed) ResolveHouse()
    {
        var b = _brief;
        var wantedRooms = (b.Bedrooms ?? (b.Rooms - 1) ?? 0) + (b.ChildrenRooms ?? 0);
        var floors = b.Floors ?? (b.TotalArea > 150 || wantedRooms >= 4 || (b.TotalArea is null && (b.LandSotkas ?? 6) <= 8) ? 2 : 1);
        if (floors > MaxFloors)
            _notes.Add($"Частный дом проектируем не выше {MaxFloors} этажей, поэтому этажей {MaxFloors}, а не {floors}.");
        floors = Math.Clamp(floors, 1, MaxFloors);
        if (b.Floors is null) _notes.Add($"Вы не назвали этажность. Взяли: {Plural(floors, "этаж", "этажа", "этажей")}.");

        _levelsAbove = Math.Min(MaxFloors, floors + (b.Wants(Feature.Attic) ? 1 : 0));
        _basement = b.Wants(Feature.Basement);

        var area = b.TotalArea ?? 0;
        if (b.TotalArea is null)
        {
            var byLand = Math.Clamp((b.LandSotkas ?? 6) * 100 * 0.2, 64, 150) * _levelsAbove;
            area = Math.Max(byLand, 50 + 26 * wantedRooms);
        }

        _land = b.LandSotkas ?? Math.Max(4, Math.Ceiling(area / _levelsAbove / 20));
        if (b.LandSotkas is null) _notes.Add($"Вы не назвали размер участка. Взяли {_land:0.#} сот.");
        if (_land < 1)
        {
            _notes.Add("Для дома нужна хотя бы одна сотка, считаем на 1 сотку.");
            _land = 1;
        }

        var footprint = area / _levelsAbove;
        var limited = Math.Clamp(footprint, 50, Math.Min(320, Math.Max(50, _land * 45)));
        if (b.TotalArea is not null && Math.Abs(limited - footprint) > 1)
            _notes.Add(limited < footprint
                ? $"{b.TotalArea:0} м² не помещаются на этом участке при такой этажности, площадь уменьшена."
                : $"{b.TotalArea:0} м² слишком мало для {Plural(_levelsAbove, "этажа", "этажей", "этажей")}, площадь увеличена.");

        _garageWidth = b.Wants(Feature.Garage) ? (b.GarageCars >= 2 ? 6.8 : 4.2) : 0;
        _terraceDepth = b.Wants(Feature.Terrace) ? 3.5 : 0;
        _underground = _basement && b.WantsUndergroundParking;
        limited = FitToLand(limited);
        return (limited * _levelsAbove, b.TotalArea is not null);
    }

    private double FitToLand(double footprint)
    {
        var wanted = footprint;
        while (!FitsLand(MakeFrame(footprint)))
        {
            if (_terraceDepth > 2) _terraceDepth = 2;
            else if (_garageWidth > 4.2)
            {
                _garageWidth = 4.2;
                _notes.Add("На участке хватает места только для гаража на одну машину.");
            }
            else if (_garageWidth > 0)
            {
                _garageWidth = 0;
                _notes.Add("Гараж не помещается на этом участке.");
            }
            else if (_terraceDepth > 0)
            {
                _terraceDepth = 0;
                _notes.Add("Терраса не помещается на этом участке.");
            }
            else if (footprint > 46) footprint *= 0.96;
            else if (_underground)
            {
                _underground = false;
                _notes.Add("Подъёмнику в подземную парковку нужно 6 м перед домом, столько на участке нет. Парковку перенесли во двор.");
                return FitToLand(wanted);
            }
            else break;
        }
        return footprint;
    }

    private bool FitsLand(Frame f) => (f.Width + _garageWidth + 2) * (f.Depth + _terraceDepth + 2 + (_underground ? LiftYard - 1 : 0)) <= _land * 100;

    private (double Area, bool Fixed) ResolveApartment()
    {
        var b = _brief;
        _levelsAbove = Math.Clamp(b.Floors ?? 1, 1, 2);
        var area = b.TotalArea ?? (b.Rooms ?? (b.Bedrooms + 1) ?? 3) * 22 + 12.0;
        if (b.TotalArea is null) _notes.Add($"Вы не назвали площадь квартиры. Взяли {area:0} м².");
        var limited = Math.Clamp(area, _levelsAbove > 1 ? 104 : 26, 320 * _levelsAbove);
        if (Math.Abs(limited - area) > 0.5) _notes.Add($"Площадь {area:0} м² изменена до {limited:0} м², иначе планировка не складывается.");
        if (b.Features.Any(HouseOnly.Contains))
            _notes.Add("Подвал, гараж, терраса и всё, что стоит во дворе, бывают только у дома. В план квартиры они не вошли.");
        return (limited, b.TotalArea is not null);
    }

    private Frame MakeFrame(double footprint)
    {
        var stairs = HasStairs;
        var depth = _isHouse
            ? Math.Clamp(Math.Sqrt(footprint / 1.4), stairs ? 7.4 : 6.6, 12.5)
            : Math.Clamp(Math.Sqrt(footprint / 1.35), stairs ? 7.4 : 5, 10.5);
        return MakeFrame(footprint / depth, depth);
    }

    private Frame MakeFrame(double width, double depth)
    {
        var footprint = width * depth;
        var hall = footprint < 70 ? 1.2 : footprint < 130 ? 1.4 : 1.7;
        var back = (depth - hall) * 0.46;
        if (HasStairs) back = Math.Clamp(back, 3.2, 5);
        var end = Math.Clamp(width * 0.38, Math.Min(3.1, width * 0.5), 8);
        // В студии одна комната и для сна, и для гостей, поэтому ей достаётся большая часть площади.
        if (!_isHouse && !HasStairs && (_brief.Bedrooms ?? _brief.Rooms - 1 ?? (footprint < 40 ? 0 : 1)) == 0) end = Math.Max(end, width - 2.7);
        if (_brief.RoomAreas.TryGetValue(RoomType.Living, out var living))
            end = Math.Clamp(living / (depth - back), end * 0.8, width * 0.52);

        // Двум машинам рядом нужна ширина 5,5 м.
        if (_underground && _brief.ParkingCars > 1) end = Math.Max(end, 5.5);

        // Справа обязаны поместиться прихожая с комнатой и лестница с санузлом.
        if (_isHouse || HasStairs) end = Math.Min(end, width - (HasStairs ? 3.9 : 3.4));

        var rest = width - end;
        return new Frame(
            WallBuilder.Snap(width), WallBuilder.Snap(depth), WallBuilder.Snap(back), WallBuilder.Snap(hall), WallBuilder.Snap(end),
            _isHouse ? WallBuilder.Snap(Math.Clamp(rest * 0.3, 1.8, 3.2)) : 0,
            HasStairs ? (footprint > 150 ? 2.6 : 2.2) : 0);
    }

    // ───── Состав помещений ─────

    private List<RoomSpec> BuildProgram(double area)
    {
        var b = _brief;
        var specs = new List<RoomSpec>();
        var upper = _levelsAbove - 1;

        var bedrooms = b.Bedrooms ?? (b.Rooms is { } rooms
            ? Math.Max(0, rooms - 1 - (b.ChildrenRooms ?? 0))
            : _isHouse ? Math.Clamp((int)Math.Round(area / 60), 1, 6) : area < 40 ? 0 : area < 62 ? 1 : area < 90 ? 2 : area < 130 ? 3 : 4);
        if (_isHouse) bedrooms = Math.Max(1, bedrooms);
        if (_isHouse && b.Bedrooms is null && b.Rooms is null)
            _notes.Add($"Вы не назвали число спален. Взяли: {Plural(bedrooms, "спальня", "спальни", "спален")}.");

        _kitchenLevel = LevelOf(RoomType.Kitchen, _basement && !_underground ? -1 : 0);
        _livingLevel = LevelOf(RoomType.Living, 0);
        if (_underground && b.RoomLevels.GetValueOrDefault(RoomType.Kitchen) < 0)
            _notes.Add("В подвале кухня занимает то же место, что и парковка, поэтому кухня осталась на первом этаже.");

        // Спальни: сначала те, которым назвали этаж, остальные распределяем сами.
        var masters = Spread(RoomType.MasterBedroom, bedrooms);
        var rest = Spread(RoomType.Bedroom, bedrooms - masters.Count);
        var sleeping = masters.Select(l => (Level: l, Master: true)).Concat(rest.Select(l => (Level: l, Master: false))).ToList();
        bedrooms = sleeping.Count;
        for (var level = 1; level <= upper; level++)
        {
            if (level == _kitchenLevel || level == _livingLevel) continue;
            var at = sleeping.FindIndex(s => s.Level == level);
            if (at < 0) at = sleeping.FindIndex(s => s.Level is null);
            if (at < 0) continue;
            _suiteLevels.Add(level);
            if (sleeping[at].Master) _masterLevel = level;
            sleeping.RemoveAt(at);
        }
        if (masters.Count == 0 && _suiteLevels.Count > 0) _masterLevel = _suiteLevels[0];

        var suites = _suiteLevels.Count;
        var baseBaths = Math.Min(b.Bathrooms ?? _levelsAbove, _levelsAbove);
        _ensuites = b.Bathrooms is { } m ? Math.Clamp(m - baseBaths, 0, suites) : suites;
        var extraBaths = Math.Max(0, (b.Bathrooms ?? 0) - baseBaths - _ensuites);
        if (!_isHouse && b.Bathrooms is null && area >= 95 && upper == 0) extraBaths = 1;

        var baths = Enumerable.Range(0, baseBaths).Concat(Enumerable.Range(0, extraBaths).Select(i => i % _levelsAbove)).ToList();
        MoveBathrooms(baths);
        specs.AddRange(baths.Select(level => Spec(RoomType.Bathroom, level) with { Pinned = AsksFor(RoomType.Bathroom, level) }));

        // Спальни, которым не досталось торцевого блока, расходятся по верхним этажам.
        AddRooms(sleeping.Select((s, i) => (s.Master || (masters.Count == 0 && suites == 0 && i == 0) ? RoomType.MasterBedroom : RoomType.Bedroom, s.Level)));
        AddRooms(Spread(RoomType.ChildrenRoom, b.ChildrenRooms ?? 0).Select(level => (RoomType.ChildrenRoom, level)));

        void AddRooms(IEnumerable<(RoomType Type, int? Level)> rooms)
        {
            var free = 0;
            foreach (var (type, level) in rooms)
                specs.Add(Spec(type, level ?? (upper == 0 ? 0 : 1 + free++ % upper)) with { Pinned = level is not null });
        }

        (Feature Feature, RoomType Type)[] wishes =
        [
            (Feature.Pool, RoomType.Pool), (Feature.Gym, RoomType.Gym), (Feature.Cinema, RoomType.Cinema), (Feature.GameRoom, RoomType.GameRoom),
            (Feature.Sauna, RoomType.Sauna), (Feature.Laundry, RoomType.Laundry), (Feature.Pantry, RoomType.Pantry),
            (Feature.GuestRoom, RoomType.GuestRoom), (Feature.Office, RoomType.Office), (Feature.Library, RoomType.Library),
            (Feature.PrayerRoom, RoomType.PrayerRoom), (Feature.WinterGarden, RoomType.WinterGarden), (Feature.Wardrobe, RoomType.Wardrobe)
        ];
        _basementMain = _underground ? RoomType.Parking : RoomType.Lounge;
        foreach (var (feature, type) in wishes.Where(w => w.Feature == Feature.Pool ? b.HasIndoorPool && _isHouse : b.Wants(w.Feature)))
        {
            var pinned = b.RoomLevels.TryGetValue(type, out var place) && _isHouse;
            // В торцевом блоке верхнего этажа гардеробная уже есть.
            if (type == RoomType.Wardrobe && suites > 0 && !pinned) continue;
            var belongsBelow = type is RoomType.Gym or RoomType.Cinema or RoomType.GameRoom or RoomType.Sauna or RoomType.Laundry or RoomType.Pantry;
            // Самое большое пожелание занимает торцевой блок подвала.
            if (_basement && (!pinned || place < 0) && _basementMain == RoomType.Lounge && type is (RoomType.Pool or RoomType.Gym or RoomType.Cinema or RoomType.GameRoom))
            {
                _basementMain = type;
                continue;
            }
            var level = pinned ? Math.Clamp(place, _basement ? -1 : 0, upper) : _basement && belongsBelow ? -1 : 0;
            specs.Add(Spec(type, level) with { Pinned = pinned });
        }
        if (_basement && b.RoomLevels.GetValueOrDefault(RoomType.Living) < 0)
        {
            _notes.Add("В подвале нет окон, поэтому зал там дополнительный, а гостиная осталась на первом этаже.");
            if (_basementMain == RoomType.Lounge) _basementHall = true;
            else specs.Add(Spec(RoomType.Lounge, -1) with { Name = "Зал", Pinned = true });
        }
        if (_isHouse) specs.Add(Spec(RoomType.Boiler, _basement ? -1 : 0, optional: true));

        _balconyLevel = b.Refuses(Feature.Balcony) ? -1
            : _isHouse ? (upper > 0 ? 1 : -1)
            : b.Wants(Feature.Balcony) || area >= 38 ? 0 : -1;
        if (_isHouse && upper == 0 && b.Wants(Feature.Balcony)) _notes.Add("В одноэтажном доме балкона нет: ему нужен второй этаж.");
        return specs;
    }

    /// <summary>Этаж кухни или гостиной: по умолчанию первый.</summary>
    private int LevelOf(RoomType type, int lowest) =>
        _isHouse && _brief.RoomLevels.TryGetValue(type, out var level) ? level < lowest ? 0 : Math.Min(level, _levelsAbove - 1) : 0;

    private IEnumerable<RoomPlacement> PlacementsOf(RoomType type) =>
        _isHouse ? _brief.Placements.Where(p => p.Type == type && (p.Level >= 0 || (type == RoomType.Bathroom && _basement))) : [];

    private bool AsksFor(RoomType type, int level) => PlacementsOf(type).Any(p => Math.Min(p.Level, _levelsAbove - 1) == level);

    /// <summary>Этаж каждой комнаты; null — этаж не назвали. Названных может оказаться больше, чем total.</summary>
    private List<int?> Spread(RoomType type, int total)
    {
        var levels = new List<int?>();
        var placements = PlacementsOf(type).ToList();
        foreach (var p in placements.Where(p => p.Count is not null))
            levels.AddRange(Enumerable.Repeat<int?>(Math.Min(p.Level, _levelsAbove - 1), p.Count!.Value));
        if (type == RoomType.MasterBedroom) return levels;
        int? everyone = placements.FirstOrDefault(p => p.Count is null) is { } all ? Math.Min(all.Level, _levelsAbove - 1) : null;
        while (levels.Count < total) levels.Add(everyone);
        return levels;
    }

    /// <summary>Переносит санузлы на названные этажи; если число не задано, добавляет недостающие.</summary>
    private void MoveBathrooms(List<int> baths)
    {
        var wanted = PlacementsOf(RoomType.Bathroom).GroupBy(p => Math.Min(p.Level, _levelsAbove - 1)).ToDictionary(g => g.Key, g => g.Sum(p => p.Count ?? baths.Count));
        foreach (var (level, count) in wanted)
            while (baths.Count(l => l == level) < count)
            {
                var spare = _brief.Bathrooms is null ? -1 : baths.FindLastIndex(l => l != level && baths.Count(x => x == l) > wanted.GetValueOrDefault(l));
                if (spare >= 0) baths[spare] = level;
                else baths.Add(level);
            }
    }

    private RoomSpec Spec(RoomType type, int level, bool optional = false)
    {
        var norm = RoomCatalog.For(type);
        return new RoomSpec(type, norm.Name, norm.MinWidth, _brief.RoomAreas.GetValueOrDefault(type, norm.TargetArea), norm.MaxWidth, level, norm.PrefersFront, optional);
    }

    // ───── Раскладка по рядам ─────

    private List<LevelDraft> Arrange(double footprint, bool areaIsFixed, List<RoomSpec> specs)
    {
        _frame = MakeFrame(footprint);
        Frame? compact = null;
        var ordered = specs.OrderBy(s => s.Optional).ThenByDescending(s => s.Type is RoomType.Bathroom).ThenByDescending(s => s.Pinned).ThenByDescending(s => s.Min).ToList();
        while (true)
        {
            var drafts = CreateDrafts();
            var (missing, misplaced) = Pack(drafts, ordered);
            if ((missing.Count > 0 || misplaced) && !areaIsFixed && _frame != compact)
            {
                // Всё помещается, но не на названном этаже: попробуем расширить дом, а не выйдет — вернёмся к этому размеру.
                if (missing.Count == 0) compact ??= _frame;
                var wider = MakeFrame(_frame.Width + 0.4, _frame.Depth);
                if (wider.Width * wider.Depth <= 340 && (!_isHouse || FitsLand(wider)))
                {
                    _frame = wider;
                    continue;
                }
                if (compact is not null)
                {
                    _frame = compact;
                    areaIsFixed = true;
                    continue;
                }
            }
            if (missing.Count > 0)
                _notes.Add($"Не хватило места: {string.Join(", ", missing.Select(m => m.Name.ToLowerInvariant()))}. Увеличьте площадь или добавьте этаж.");
            foreach (var draft in drafts) FillGaps(draft, drafts);
            return drafts;
        }
    }

    private List<LevelDraft> CreateDrafts()
    {
        var drafts = new List<LevelDraft>();
        for (var i = _basement ? -1 : 0; i < _levelsAbove; i++)
            drafts.Add(new LevelDraft
            {
                Index = i,
                Name = i == -1 ? "Подвал" : i > 0 && i == _levelsAbove - 1 && _isHouse && _brief.Wants(Feature.Attic) ? "Мансарда" : _isHouse ? $"{i + 1} этаж" : _levelsAbove > 1 ? $"{i + 1} уровень" : "Квартира",
                FrontLength = _frame.RowLength - (i == 0 ? _frame.EntranceWidth : 0),
                BackLength = _frame.RowLength - _frame.StairWidth
            });
        return drafts;
    }

    private static (List<RoomSpec> Missing, bool Misplaced) Pack(List<LevelDraft> drafts, List<RoomSpec> specs)
    {
        var missing = new List<RoomSpec>();
        var misplaced = false;
        foreach (var spec in specs)
        {
            var needsWindow = spec.Type is RoomType.MasterBedroom or RoomType.Bedroom or RoomType.ChildrenRoom or RoomType.GuestRoom;
            var placed = drafts
                .Where(d => d.Index >= 0 || !needsWindow)
                .OrderBy(d => Math.Abs(d.Index - spec.Level))
                .FirstOrDefault(d => d.TryAdd(spec, spec.Front) || d.TryAdd(spec, !spec.Front));
            if (placed is null && !spec.Optional) missing.Add(spec);
            if (spec.Pinned && placed is not null && placed.Index != spec.Level) misplaced = true;
        }
        return (missing, misplaced);
    }

    private void FillGaps(LevelDraft draft, List<LevelDraft> all)
    {
        foreach (var front in new[] { true, false })
        {
            var row = front ? draft.Front : draft.Back;
            var length = front ? draft.FrontLength : draft.BackLength;
            RoomType[] options = (draft.Index, front) switch
            {
                (-1, _) => [RoomType.Pantry, RoomType.Workshop, RoomType.Laundry, RoomType.GameRoom],
                (0, true) when _isHouse => [RoomType.GuestRoom, RoomType.Office, RoomType.Library, RoomType.Lounge],
                (0, false) when _isHouse => [RoomType.Pantry, RoomType.Laundry, RoomType.Office, RoomType.Workshop],
                (_, true) => [RoomType.Office, RoomType.Wardrobe, RoomType.Library, RoomType.Lounge],
                _ => [RoomType.Wardrobe, RoomType.Laundry, RoomType.Library, RoomType.Lounge]
            };
            foreach (var type in options)
            {
                if (row.Sum(MaxWidth) >= length) break;
                if (Refused(type) || all.Any(d => d.Front.Concat(d.Back).Any(r => r.Type == type))) continue;
                draft.TryAdd(Spec(type, draft.Index), front);
            }
            // Длинный ряд добираем жилыми комнатами, иначе раздуются санузлы и кладовые.
            RoomType[] spacious = draft.Index < 0 ? [RoomType.Workshop, RoomType.GameRoom] : [RoomType.Lounge, RoomType.Library, RoomType.Office, RoomType.GuestRoom];
            foreach (var type in spacious.OrderBy(t => all.Count(d => d.Front.Concat(d.Back).Any(r => r.Type == t))))
            {
                if (row.Sum(MaxWidth) >= length) break;
                if (!Refused(type)) draft.TryAdd(Spec(type, draft.Index), front);
            }
            if (row.Count == 0) row.Add(Spec(length < 2.6 ? RoomType.Pantry : RoomType.Lounge, draft.Index));
        }

        double MaxWidth(RoomSpec s) => Math.Max(s.Max, s.Target / _frame.BackDepth);
    }

    private bool Refused(RoomType type) => type switch
    {
        RoomType.Office => _brief.Refuses(Feature.Office),
        RoomType.GuestRoom => _brief.Refuses(Feature.GuestRoom),
        RoomType.Library => _brief.Refuses(Feature.Library),
        RoomType.Pantry => _brief.Refuses(Feature.Pantry),
        RoomType.Laundry => _brief.Refuses(Feature.Laundry),
        RoomType.Wardrobe => _brief.Refuses(Feature.Wardrobe),
        RoomType.GameRoom => _brief.Refuses(Feature.GameRoom),
        _ => false
    };

    /// <summary>Делит длину ряда между комнатами: сначала минимум, остаток — по желаемой площади.</summary>
    private static double[] Distribute(List<RoomSpec> row, double length, double depth)
    {
        var widths = row.Select(r => r.Min).ToArray();
        var limits = row.Select(r => Math.Max(r.Min, Math.Max(r.Max, r.Target / depth))).ToArray();
        var weights = row.Select(r => Math.Max(0.15, r.Target / depth - r.Min)).ToArray();
        for (var pass = 0; pass < 8; pass++)
        {
            var left = length - widths.Sum();
            if (left < 0.005) break;
            var open = Enumerable.Range(0, row.Count).Where(i => widths[i] < limits[i] - 0.005).ToList();
            var ignoreLimits = open.Count == 0;
            if (ignoreLimits) open = [.. Enumerable.Range(0, row.Count)];
            var total = open.Sum(i => weights[i]);
            foreach (var i in open)
            {
                var next = widths[i] + left * weights[i] / total;
                widths[i] = ignoreLimits ? next : Math.Min(next, limits[i]);
            }
        }
        var scale = length / widths.Sum();
        return [.. widths.Select(w => w * scale)];
    }

    // ───── Сборка этажей ─────

    private Building Assemble(List<LevelDraft> drafts)
    {
        var levels = new List<(LevelDraft Draft, List<Room> Rooms, Action<WallBuilder> Openings)>();
        foreach (var draft in drafts)
        {
            var rooms = new List<Room>();
            levels.Add((draft, rooms, LayOut(draft, rooms, drafts[0].Index, drafts[^1].Index)));
        }

        NumberDuplicates(levels.Select(l => l.Rooms).ToList());

        var result = levels.Select(l =>
        {
            var walls = new WallBuilder(l.Rooms);
            l.Openings(walls);
            return new Level(l.Draft.Index, l.Draft.Name, l.Draft.Index * LevelHeight, l.Rooms, walls.Build());
        }).ToList();

        var stairs = HasStairs
            ? new Staircase(new Rect(_frame.EndWidth, 0, _frame.StairWidth, _frame.BackDepth), 1.0, drafts[0].Index, drafts[^1].Index)
            : null;
        return new Building(_frame.Width, _frame.Depth, LevelHeight, result, stairs, RoofFor());
    }

    private RoofKind RoofFor() => _brief.Roof ?? (!_isHouse ? RoofKind.Flat : _brief.Style switch
    {
        DesignStyle.Classic => RoofKind.Hip,
        DesignStyle.Eastern => RoofKind.Hip,
        DesignStyle.Scandinavian => RoofKind.Gable,
        _ => _brief.Wants(Feature.Attic) ? RoofKind.Gable : RoofKind.Flat
    });

    private static void NumberDuplicates(List<List<Room>> levels)
    {
        var repeated = levels.SelectMany(l => l).GroupBy(r => r.Name).Where(g => g.Count() > 1).Select(g => g.Key)
            .Except(["Холл", "Лестница"]).ToHashSet();
        var counters = new Dictionary<string, int>();
        foreach (var rooms in levels)
            for (var i = 0; i < rooms.Count; i++)
                if (repeated.Contains(rooms[i].Name))
                {
                    var number = counters[rooms[i].Name] = counters.GetValueOrDefault(rooms[i].Name) + 1;
                    rooms[i] = rooms[i] with { Name = $"{rooms[i].Name} {number}" };
                }
    }

    /// <summary>Размещает комнаты этажа и возвращает действие, которое прорежет проёмы в его стенах.</summary>
    private Action<WallBuilder> LayOut(LevelDraft draft, List<Room> rooms, int bottom, int top)
    {
        var f = _frame;
        var level = draft.Index;
        var ground = level == 0;
        var openings = new List<Action<WallBuilder>>();
        var panoramic = _brief.Style is DesignStyle.Modern or DesignStyle.Minimalism or DesignStyle.Loft;

        Room Add(RoomType type, string name, double x, double z, double width, double depth)
        {
            var left = WallBuilder.Snap(x);
            var back = WallBuilder.Snap(z);
            var room = new Room($"{(level < 0 ? "B" : $"L{level + 1}")}-{rooms.Count + 1}", name, type,
                new Rect(left, back, WallBuilder.Snap(WallBuilder.Snap(x + width) - left), WallBuilder.Snap(WallBuilder.Snap(z + depth) - back)));
            rooms.Add(room);
            return room;
        }

        void Window(Room room, Side side, double maxWidth, bool large = false)
        {
            if (level < 0) return;
            openings.Add(w =>
            {
                var length = w.ExteriorLength(room, side);
                var wide = large && panoramic;
                var (sill, height) = wide ? (0.1, 2.5) : (0.85, 1.55);
                if (!wide && length > 5.4)
                {
                    w.OpenOutside(room, side, OpeningKind.Window, 1.7, sill, height, 0.18);
                    w.OpenOutside(room, side, OpeningKind.Window, 1.7, sill, height, 0.82);
                }
                else w.OpenOutside(room, side, OpeningKind.Window, Math.Min(maxWidth, length - 0.8), sill, height);
            });
        }

        void SmallWindow(Room room, Side side)
        {
            if (level >= 0) openings.Add(w => w.OpenOutside(room, side, OpeningKind.Window, 0.7, 1.5, 0.8));
        }

        var hall = Add(RoomType.Hall, "Холл", f.EndWidth, f.BackDepth, f.RowLength, f.HallDepth);

        // Торцевой блок.
        var kitchenHere = level == _kitchenLevel;
        if (level < 0)
        {
            var z = kitchenHere ? f.BackDepth : 0;
            var main = Add(_basementMain, _basementHall ? "Зал" : RoomCatalog.For(_basementMain).Name, 0, z, f.EndWidth, f.Depth - z);
            openings.Add(w => w.Connect(main, hall, OpeningKind.Door, 0.9));
            if (kitchenHere) AddKitchen(main);
            if (_underground) openings.Add(w => w.OpenOutside(main, Side.Front, OpeningKind.GarageGate, 2.6, 0, 2.3));
        }
        else if (kitchenHere || level == _livingLevel)
        {
            var z = kitchenHere ? f.BackDepth : 0;
            var studio = !_isHouse && !HasBedrooms(draft) && _suiteLevels.Count == 0;
            var living = level == _livingLevel
                ? Add(studio ? RoomType.Studio : RoomType.Living, studio ? "Жилая комната" : "Гостиная", 0, z, f.EndWidth, f.Depth - z)
                : Add(RoomType.Lounge, "Семейная гостиная", 0, z, f.EndWidth, f.Depth - z);
            openings.Add(w => w.Connect(living, hall, OpeningKind.Passage, f.HallDepth - 0.24, 0.5, 2.4));
            LookBack(kitchenHere ? AddKitchen(living) : living);

            if (_balconyLevel == level) AddBalcony(living);
            else Window(living, Side.Front, Math.Min(4.2, f.EndWidth - 1), large: true);
            if (_isHouse) Window(living, Side.Left, 2.4, large: true);
        }
        else if (_suiteLevels.Contains(level))
        {
            var bedroom = Add(level == _masterLevel ? RoomType.MasterBedroom : RoomType.Bedroom, level == _masterLevel ? "Главная спальня" : "Спальня", 0, f.BackDepth, f.EndWidth, f.Depth - f.BackDepth);
            openings.Add(w => w.Connect(bedroom, hall, OpeningKind.Door, 0.9));
            var hasEnsuite = _suiteLevels.IndexOf(level) < _ensuites;
            var bathWidth = hasEnsuite ? Math.Clamp(f.EndWidth * 0.5, 1.5, 3) : 0;
            if (hasEnsuite)
            {
                var bath = Add(RoomType.Ensuite, "Ванная при спальне", 0, 0, bathWidth, f.BackDepth);
                openings.Add(w => w.Connect(bedroom, bath, OpeningKind.Door, 0.8, 0.5));
                SmallWindow(bath, Side.Back);
            }
            var wardrobe = Add(RoomType.Wardrobe, "Гардеробная", bathWidth, 0, f.EndWidth - bathWidth, f.BackDepth);
            openings.Add(w => w.Connect(bedroom, wardrobe, OpeningKind.Door, 0.8, 0.5));
            SmallWindow(wardrobe, Side.Back);
            if (_balconyLevel == level) AddBalcony(bedroom);
            else Window(bedroom, Side.Front, 2.4);
            if (_isHouse) Window(bedroom, Side.Left, 1.6);
        }
        else
        {
            var lounge = Add(RoomType.Lounge, "Семейная гостиная", 0, 0, f.EndWidth, f.Depth);
            openings.Add(w => w.Connect(lounge, hall, OpeningKind.Passage, f.HallDepth - 0.24, 0.5, 2.4));
            if (_balconyLevel == level) AddBalcony(lounge);
            else Window(lounge, Side.Front, 3.4, large: true);
            LookBack(lounge);
        }

        Room AddKitchen(Room front)
        {
            var kitchen = Add(RoomType.Kitchen, f.EndWidth * f.BackDepth > 12 ? "Кухня-столовая" : "Кухня", 0, 0, f.EndWidth, f.BackDepth);
            openings.Add(w => w.Connect(front, kitchen, OpeningKind.Passage, f.EndWidth * 0.55, 1, 2.4));
            return kitchen;
        }

        // На первом этаже из торцевого блока выходят на террасу.
        void LookBack(Room room)
        {
            if (ground && _isHouse && _terraceDepth > 0)
            {
                Add(RoomType.Terrace, "Терраса", 0, -_terraceDepth, Math.Min(f.Width, f.EndWidth + 2.5), _terraceDepth);
                openings.Add(w => w.OpenOutside(room, Side.Back, OpeningKind.GlassDoor, Math.Min(2.4, f.EndWidth - 1), 0, 2.4));
            }
            else Window(room, Side.Back, 2.4);
        }

        void AddBalcony(Room owner)
        {
            Add(RoomType.Balcony, "Балкон", owner.Bounds.X, f.Depth, owner.Bounds.Width, 1.4);
            openings.Add(w => w.OpenOutside(owner, Side.Front, OpeningKind.GlassDoor, Math.Min(2.6, f.EndWidth - 0.9), 0, 2.4));
        }

        // Лестница напротив входа.
        if (HasStairs)
        {
            var stairs = Add(RoomType.Stairs, "Лестница", f.EndWidth, 0, f.StairWidth, f.BackDepth);
            var middle = f.EndWidth + f.StairWidth / 2;
            var from = level < top ? f.EndWidth + 0.1 : middle + 0.05;
            var to = level > bottom ? f.EndWidth + f.StairWidth - 0.1 : middle - 0.05;
            openings.Add(w => w.ConnectAt(stairs, hall, from, to, 2.5));
            if (level >= 0) openings.Add(w => w.OpenOutside(stairs, Side.Back, OpeningKind.Window, 1.1, level < top ? 1.95 : 0.9, level < top ? 0.8 : 1.5));
        }

        if (ground && _isHouse)
        {
            var entrance = Add(RoomType.Entrance, "Прихожая", f.EndWidth, f.FrontZ, f.EntranceWidth, f.FrontDepth);
            openings.Add(w => w.Connect(entrance, hall, OpeningKind.Passage, Math.Min(1.6, f.EntranceWidth - 0.4), 0.5, 2.4));
            openings.Add(w => w.OpenOutside(entrance, Side.Front, OpeningKind.EntranceDoor, 1.1, 0, 2.2));
        }

        PlaceRow(draft.Back, f.EndWidth + f.StairWidth, draft.BackLength, 0, f.BackDepth, Side.Back);
        PlaceRow(draft.Front, f.EndWidth + f.RowLength - draft.FrontLength, draft.FrontLength, f.FrontZ, f.FrontDepth, Side.Front);

        void PlaceRow(List<RoomSpec> row, double x, double length, double z, double depth, Side side)
        {
            row.Sort((a, b) => a.Min.CompareTo(b.Min));
            var widths = Distribute(row, length, depth);
            for (var i = 0; i < row.Count; i++)
            {
                var room = Add(row[i].Type, row[i].Name, x, z, widths[i], depth);
                x += widths[i];
                openings.Add(w => w.Connect(room, hall, OpeningKind.Door, room.IsWet ? 0.8 : 0.9, 0.06));
                if ((room.IsWet && room.Type != RoomType.Pool) || room.Type is RoomType.Boiler or RoomType.Pantry or RoomType.Wardrobe) SmallWindow(room, side);
                else Window(room, side, 2.2, large: room.Type is RoomType.WinterGarden or RoomType.Pool or RoomType.Gym or RoomType.Lounge);
                if (_isHouse && i == row.Count - 1 && !room.IsWet && depth > 3) Window(room, Side.Right, 1.4);
            }
        }

        if (!_isHouse && ground)
            openings.Add(w => w.OpenOutside(hall, Side.Right, OpeningKind.EntranceDoor, 0.95, 0, 2.1));
        else if (ground && _garageWidth > 0)
        {
            var z = Math.Min(f.BackDepth, f.Depth - 6.4);
            var garage = Add(RoomType.Garage, _garageWidth > 5 ? "Гараж на 2 машины" : "Гараж", f.Width, z, _garageWidth, f.Depth - z);
            openings.Add(w => w.Connect(hall, garage, OpeningKind.Door, 0.9));
            openings.Add(w => w.OpenOutside(garage, Side.Front, OpeningKind.GarageGate, _garageWidth - 0.9, 0, 2.4));
            openings.Add(w => w.OpenOutside(garage, Side.Back, OpeningKind.Window, 1.2, 1.4, 0.8));
        }
        else if (level >= 0 && _isHouse)
            openings.Add(w => w.OpenOutside(hall, Side.Right, OpeningKind.Window, 0.9, 0.9, 1.5));

        return walls => openings.ForEach(open => open(walls));
    }

    private static bool HasBedrooms(LevelDraft draft) => draft.Front.Concat(draft.Back)
        .Any(r => r.Type is RoomType.Bedroom or RoomType.MasterBedroom or RoomType.ChildrenRoom);

    private void CheckRoomAreas(Building building)
    {
        foreach (var (type, wanted) in _brief.RoomAreas)
        {
            var closest = building.Rooms.Where(r => r.Type == type).OrderBy(r => Math.Abs(r.Area - wanted)).FirstOrDefault();
            if (closest is not null && Math.Abs(closest.Area - wanted) > wanted * 0.15)
                _notes.Add($"{closest.Name}: просили {wanted:0} м², в этих размерах получилось {closest.Area:0.#} м².");
        }
    }

    private void CheckRoomLevels(Building building)
    {
        if (!_isHouse) return;
        foreach (var (type, wanted) in _brief.RoomLevels)
        {
            // Об этих случаях уже сказано отдельно.
            if (type == RoomType.Parking || (wanted < 0 && type is RoomType.Living or RoomType.Kitchen)) continue;
            var levels = building.Levels.Where(l => l.Rooms.Any(r => r.Type == type)).ToList();
            if (levels.Count == 0 || levels.Any(l => l.Index == wanted)) continue;
            _notes.Add($"{RoomCatalog.For(type).Name}: просили {(wanted < 0 ? "в подвале" : $"на {wanted + 1} этаже")}, но там нет места. Комната здесь: {levels[0].Name.ToLowerInvariant()}.");
        }
    }

    private void CheckPlacements(Building building)
    {
        if (!_isHouse) return;
        if (_brief.Placements.Any(p => p.Level < 0 && p.Type != RoomType.Bathroom))
            _notes.Add("Спальни в подвал не ставим: там нет окон. Они остались наверху.");
        foreach (var p in _brief.Placements.Where(p => p.Level >= 0 || p.Type == RoomType.Bathroom))
        {
            bool Same(Room r) => r.Type == p.Type || (p.Type == RoomType.Bedroom && r.Type == RoomType.MasterBedroom);
            var here = building.Levels.FirstOrDefault(l => l.Index == p.Level)?.Rooms.Count(Same) ?? 0;
            var wanted = p.Count ?? building.Rooms.Count(Same) - _brief.Placements.Where(o => o.Type == p.Type && o.Count is not null).Sum(o => o.Count!.Value);
            if (here >= wanted) continue;
            var name = p.Type switch { RoomType.Bathroom => "санузлов", RoomType.ChildrenRoom => "детских", RoomType.MasterBedroom => "главных спален", _ => "спален" };
            _notes.Add($"{(p.Level < 0 ? "В подвале" : $"На {p.Level + 1} этаже")} поместилось {name}: {here}, а не {wanted}. Остальные на других этажах.");
        }
    }

    // ───── Участок ─────

    private Site BuildSite()
    {
        var f = _frame;
        var square = _land * 100;
        var built = f.Width + _garageWidth;
        var frontage = Math.Max(built + 2, Math.Sqrt(square / 1.35));
        var length = square / frontage;
        var needed = f.Depth + _terraceDepth + (_underground ? LiftYard + 1 : 2);
        if (length < needed)
        {
            length = needed;
            frontage = square / length;
        }

        (Feature Feature, SiteItemType Type, string Name, double Width, double Depth, double AtX, double AtZ)[] wishes =
        [
            (Feature.Pool, SiteItemType.Pool, "Бассейн", 8, 4, 0.55, 0.25),
            (Feature.SportsCourt, SiteItemType.SportsCourt, "Спортплощадка", 12, 7, 0.5, 1),
            (Feature.Jacuzzi, SiteItemType.Jacuzzi, "Джакузи", 2.4, 2.4, 0.2, 0.1),
            (Feature.YardSauna, SiteItemType.Sauna, "Баня", 5, 4, 0.9, 0.7),
            (Feature.Gazebo, SiteItemType.Gazebo, "Беседка", 4, 4, 0.1, 0.8),
            (Feature.Fountain, SiteItemType.Fountain, "Фонтан", 2.6, 2.6, 0.8, 0.2),
            (Feature.Barbecue, SiteItemType.Barbecue, "Зона барбекю", 2.6, 2, 0.35, 0.8),
            (Feature.Playground, SiteItemType.Playground, "Детская площадка", 5, 4, 0.9, 0.5),
            (Feature.Garden, SiteItemType.Garden, "Сад и огород", 6, 5, 0.9, 1)
        ];
        var wanted = wishes.Where(w => _brief.Wants(w.Feature) && !(w.Feature == Feature.Pool && _brief.HasIndoorPool)).ToList();

        var spare = length - f.Depth - _terraceDepth;
        var front = Math.Clamp(spare * (wanted.Count > 0 ? 0.25 : 0.4), 1, 9);
        var parking = _brief.Wants(Feature.Parking) && !_underground;
        if (_underground) front = Math.Max(front, LiftYard);
        // Машине нужно место между домом и улицей.
        if (parking) front = Math.Max(front, Math.Min(ParkingLength + 1.2, spare - 1));
        var plot = new Rect(Math.Round(-(frontage - built) / 2, 2), Math.Round(f.Depth + front - length, 2), Math.Round(frontage, 2), Math.Round(length, 2));

        var house = new Rect(-1, -1 - _terraceDepth, built + 2, f.Depth + _terraceDepth + 20);
        var items = new List<SiteItem>();
        var skipped = new List<string>();
        if (_underground)
        {
            items.Add(new SiteItem(SiteItemType.CarLift, "Подъёмник для машин", new Rect(Math.Round((f.EndWidth - LiftWidth) / 2, 2), Math.Round(f.Depth + 0.3, 2), LiftWidth, LiftYard - 0.6)));
            _notes.Add("В подземную парковку машина спускается на подъёмнике перед домом: пологий съезд занял бы около 17 м участка.");
            var cars = f.EndWidth >= 5.4 ? 2 : 1;
            if (cars < _brief.ParkingCars) _notes.Add($"В подземную парковку помещается машин: {cars}, а не {_brief.ParkingCars}.");
        }
        if (parking)
        {
            if (FindParking(plot, built) is { } place)
            {
                items.Add(new SiteItem(SiteItemType.Parking, "Парковка", place));
                var fits = (int)Math.Round(place.Width / ParkingWidth);
                if (fits < _brief.ParkingCars) _notes.Add($"На парковку помещается машин: {fits}, а не {_brief.ParkingCars}.");
            }
            else skipped.Add("парковка");
        }
        foreach (var wish in wanted)
        {
            var goalX = plot.X + plot.Width * wish.AtX;
            var goalZ = -_terraceDepth + (plot.Z + _terraceDepth) * wish.AtZ;
            var spot = new[] { 1.0, 0.8, 0.62 }
                .Select(scale => FindSpot(plot, house, items, wish.Width * scale, wish.Depth * scale, goalX, goalZ))
                .FirstOrDefault(r => r is not null);
            if (spot is { } bounds) items.Add(new SiteItem(wish.Type, wish.Name, bounds));
            else skipped.Add(wish.Name.ToLowerInvariant());
        }
        if (skipped.Count > 0) _notes.Add($"Во дворе не хватило места: {string.Join(", ", skipped)}.");
        return new Site(Math.Round(_land, 2), plot, !_brief.Refuses(Feature.Fence), items);
    }

    /// <summary>Глубина двора перед домом, которую занимает подъёмник.</summary>
    private const double LiftYard = 6.2;
    private const double LiftWidth = 2.9;
    private const double ParkingWidth = 2.7;
    private const double ParkingLength = 5.2;

    /// <summary>Парковка примыкает к улице и не перекрывает дорожку к двери и въезд в гараж.</summary>
    private Rect? FindParking(Rect plot, double built)
    {
        var f = _frame;
        var door = f.EndWidth + f.EntranceWidth / 2;
        var z = Math.Round(plot.Bottom - ParkingLength - 0.2, 2);
        List<Rect> busy = [new(-0.8, -50, built + 1.6, 50 + f.Depth + 0.8), new(door - 1.3, f.Depth, 2.6, 50)];
        if (_garageWidth > 0) busy.Add(new Rect(f.Width, f.Depth, _garageWidth, 50));
        for (var cars = _brief.ParkingCars; cars > 0; cars--)
        {
            var width = Math.Round(cars * ParkingWidth, 2);
            for (var x = plot.X + 0.4; x + width <= plot.Right - 0.4; x += 0.25)
            {
                var spot = new Rect(Math.Round(x, 2), z, width, ParkingLength);
                if (z > plot.Z && !busy.Any(b => spot.Overlaps(b))) return spot;
            }
        }
        return null;
    }

    private static Rect? FindSpot(Rect plot, Rect house, List<SiteItem> items, double width, double depth, double goalX, double goalZ)
    {
        Rect? best = null;
        var bestDistance = double.MaxValue;
        for (var x = plot.X + 0.8; x + width <= plot.Right - 0.8; x += 0.5)
            for (var z = plot.Z + 0.8; z + depth <= plot.Bottom - 0.8; z += 0.5)
            {
                var distance = Math.Pow(x + width / 2 - goalX, 2) + Math.Pow(z + depth / 2 - goalZ, 2);
                if (distance >= bestDistance) continue;
                var spot = new Rect(Math.Round(x, 2), Math.Round(z, 2), Math.Round(width, 2), Math.Round(depth, 2));
                var padded = new Rect(x - 0.6, z - 0.6, width + 1.2, depth + 1.2);
                if (spot.Overlaps(house) || items.Any(i => i.Bounds.Overlaps(padded))) continue;
                (best, bestDistance) = (spot, distance);
            }
        return best;
    }

    private static string Plural(int n, string one, string few, string many)
    {
        var form = n % 100 is >= 11 and <= 14 ? many : (n % 10) switch { 1 => one, 2 or 3 or 4 => few, _ => many };
        return $"{n} {form}";
    }
}
