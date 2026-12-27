using System.Globalization;
using System.Text.RegularExpressions;
using MyArchitecture.Application.Abstractions;
using MyArchitecture.Domain.Briefs;
using MyArchitecture.Domain.Buildings;

namespace MyArchitecture.Infrastructure.Speech;

/// <summary>Разбирает русскую речь (и транслит) по правилам: без внешних сервисов, ключей и интернета.</summary>
public sealed class RussianBriefParser : IBriefParser
{
    private static readonly (Feature Feature, string Pattern)[] Features =
    [
        (Feature.Basement, @"\b(?:под[вв][ао]л|цокол|погреб)"),
        (Feature.Attic, @"\bманс[ао]рд"),
        (Feature.Terrace, @"\b(?:терр?ас|веранд)"),
        (Feature.Balcony, @"\b(?:балкон|лоджи)"),
        (Feature.Garage, @"\bгараж"),
        (Feature.Pool, @"\bбасс?ейн"),
        (Feature.Jacuzzi, @"\b(?:джакуз|гидромассаж)"),
        (Feature.Fountain, @"\bфонтан"),
        (Feature.SportsCourt, @"\b(?:спорт\w* ?площадк|баскетбол|футбол|волейбол|теннисн|корт\b|турник|воркаут)"),
        (Feature.Parking, @"\b(?:парков|паркинг|стоянк|навес\w* для (?:машин|авто))"),
        (Feature.Gazebo, @"\b(?:бес[ея]дк|т[ао]пчан)"),
        (Feature.Barbecue, @"\b(?:мангал|барбекю|гриль|тандыр)"),
        (Feature.Garden, @"(?<!зимн\w+ )(?:\bсад(?:ом|а|ик\w*|у)?\b|\bогород|\bдеревь|\bгрядк|\bтеплиц)"),
        (Feature.Playground, @"\b(?:детск\w+ площадк|качел|песочниц)"),
        (Feature.Fence, @"\bзабор"),
        (Feature.Office, @"\b(?:кабинет|офис)"),
        (Feature.GuestRoom, @"\b(?:гостев|мехмон|комнат\w* для гостей)"),
        (Feature.Gym, @"\b(?:спорт\s?зал|спортивн\w+ зал|тренаж|фитнес)"),
        (Feature.Sauna, @"\b(?:саун|бан[яюией]\b|хамам|парилк)"),
        (Feature.Cinema, @"\b(?:кинотеатр|кинозал|домашн\w+ кино)"),
        (Feature.Library, @"\bбиблиотек"),
        (Feature.GameRoom, @"\b(?:игров|бильярд)"),
        (Feature.PrayerRoom, @"\b(?:молитв|молельн|намаз)"),
        (Feature.WinterGarden, @"\b(?:зимн\w+ сад|оранжере)"),
        (Feature.Laundry, @"\b(?:прачечн|постирочн)"),
        (Feature.Pantry, @"\bкладов"),
        (Feature.Wardrobe, @"\bгардероб"),
        (Feature.Fireplace, @"\bкамин"),
        (Feature.SolarPanels, @"\bсолнечн\w+ (?:панел|батаре|станц)"),
        (Feature.SmartHome, @"\bумн\w+ дом"),
        (Feature.UnderfloorHeating, @"\bтепл\w+ пол")
    ];

    private static readonly (DesignStyle Style, string Pattern)[] Styles =
    [
        (DesignStyle.Minimalism, @"\bминимал"), (DesignStyle.Classic, @"\bкласс?ич|\bкласс?ик"), (DesignStyle.Scandinavian, @"\bсканд"),
        (DesignStyle.Loft, @"\bлофт"), (DesignStyle.Eastern, @"\b(?:восточн|националь|узбекск|таджикск)"),
        (DesignStyle.Modern, @"\b(?:современн|модерн|хай.?тек)")
    ];

    private static readonly (WallMaterial Material, string Pattern)[] Materials =
    [
        (WallMaterial.Brick, @"\bкирпич"), (WallMaterial.AeratedConcrete, @"\b(?:газо|пено)(?:блок|бетон)"),
        (WallMaterial.Wood, @"\b(?:деревян|из дерева|брус|сруб|бревен)"), (WallMaterial.Concrete, @"\b(?:монолит|бетон)")
    ];

    private static readonly (RoofKind Roof, string Pattern)[] Roofs =
    [
        (RoofKind.Hip, @"\b(?:вальм|(?:четырех|4\s?-?х?\s?)скат)"), (RoofKind.Gable, @"\b(?:двух?скат|2\s?-?х?\s?скат)"), (RoofKind.Flat, @"\bплоск")
    ];

    private static readonly (RoomType Type, string Pattern)[] RoomsWithArea =
    [
        (RoomType.Living, @"гостин(?:ая|ую|ой)|зал"), (RoomType.Kitchen, @"кухн(?:я|ю|ей)"), (RoomType.Bedroom, @"спаль?н(?:я|ю|ей)"),
        (RoomType.ChildrenRoom, @"детск(?:ая|ую|ой)"), (RoomType.Office, @"кабинет(?:ом)?"), (RoomType.GuestRoom, @"гостев(?:ая|ую|ой)"),
        (RoomType.Gym, @"спортзал(?:ом)?"), (RoomType.Cinema, @"кинозал(?:ом)?"), (RoomType.Bathroom, @"ванн(?:ая|ую|ой)|санузел"), (RoomType.Sauna, @"саун(?:а|у|ой)")
    ];

    /// <summary>Дополнения, которые являются комнатами: им можно назвать этаж.</summary>
    private static readonly Dictionary<Feature, RoomType> FeatureRooms = new()
    {
        [Feature.Sauna] = RoomType.Sauna, [Feature.Gym] = RoomType.Gym, [Feature.Cinema] = RoomType.Cinema, [Feature.GameRoom] = RoomType.GameRoom,
        [Feature.Office] = RoomType.Office, [Feature.Library] = RoomType.Library, [Feature.GuestRoom] = RoomType.GuestRoom, [Feature.PrayerRoom] = RoomType.PrayerRoom,
        [Feature.WinterGarden] = RoomType.WinterGarden, [Feature.Laundry] = RoomType.Laundry, [Feature.Pantry] = RoomType.Pantry, [Feature.Wardrobe] = RoomType.Wardrobe
    };

    private const int Yard = int.MaxValue;
    private const string Places = @"(?<yard>\bво дворе|\bна улице|\bна участке|\bотдельн\w*)|(?<below>\bв[о]? (?:самом )?(?:подв[ао]л|цокол|погреб)\w*(?: этаж\w*)?|\bподв[ао]л\w*(?= со? ))|\bна (?<floor>\d+)-й этаж\w*";

    private const string Number = @"(\d+(?:\.\d+)?)";
    private const string SquareMeters = @"\s*(?:квадрат\w*|кв\b(?: м\w*)?|м2|м²|метр\w* квадратн\w*)";
    private const string Negative = @"(?:\bбез|\bубер\w*|\bубрать|\bудали\w*|\bне нуж\w*|\bне надо|\bне хочу|\bисключ\w*)";
    private const string Positive = @"(?:\bс|\bсо|\bно|\bдобав\w*|\bхочу|\bплюс|\bнужн?\w*|\bпусть|\bсделай\w*)";

    public DesignBrief? Parse(string text, DesignBrief? previous = null)
    {
        var s = SpeechNormalizer.Normalize(text);
        var brief = previous ?? new DesignBrief();
        var found = false;

        void Set(Func<DesignBrief, DesignBrief> change)
        {
            brief = change(brief);
            found = true;
        }

        // ── Дом или квартира
        if (Has(s, @"\bквартир|\bстуди[яюи]\b|\b(?:однуш|двуш|треш)к")) Set(b => b with { Kind = PropertyKind.Apartment });
        else if (Has(s, @"(?<!умн\w+ )\bдом|\bкоттедж|\bвилл|\bучаст|\bсот(?:ок|к\w*)\b")) Set(b => b with { Kind = PropertyKind.House });
        var apartment = brief.Kind == PropertyKind.Apartment;

        // ── Земля
        if (Find(s, Number + @"\s*сот(?:ок|к\w*|ых)?\b") is { } sotkas) Set(b => b with { LandSotkas = sotkas });
        else if (Find(s, Number + @"\s*гектар") is { } hectares) Set(b => b with { LandSotkas = hectares * 100 });
        var plot = Regex.Match(s, @"\b(?:участ|земл)\w*(?: [^\d,\s]+){0,3} (\d+) (?:на|х) (\d+)");
        if (plot.Success) Set(b => b with { LandSotkas = Value(plot, 1) * Value(plot, 2) / 100 });

        // ── Этажи
        if (apartment)
        {
            if (Find(s, @"\b(\d+)(?:-й)? этаж[еу]?\b") is { } at) Set(b => b with { ApartmentFloor = (int)at });
            else if (Find(s, $@"\bэтаж\w* (\d+)(?!\.|\d|{SquareMeters}| комн| спал)") is { } after) Set(b => b with { ApartmentFloor = (int)after });
            if (Find(s, @"\b([12]) (?:этажа|этажн\w*|уров\w*)") is { } levels) Set(b => b with { Floors = (int)levels });
        }
        else
        {
            if (Find(s, @"\b(\d+) (?:этаж\w*|уров\w*)") is { } floors) Set(b => b with { Floors = (int)floors });
            else if (Find(s, $@"\bэтаж\w* (\d+)(?!\.|\d|-й|{SquareMeters}| комн| спал)") is { } after) Set(b => b with { Floors = (int)after });
            else if (previous is not null && Has(s, $@"{Negative} (?:\S+ )?этаж")) Set(b => b with { Floors = Math.Max(1, (b.Floors ?? 2) - 1) });
            else if (previous is not null && Has(s, @"\b(?:добав\w*|еще) (?:1 )?этаж")) Set(b => b with { Floors = (b.Floors ?? 1) + 1 });
            else
            {
                // «На втором этаже балкон» означает, что этажей минимум два.
                var highest = Regex.Matches(s, @"\b(\d+)-й этаж").Select(m => (int)Value(m, 1)).DefaultIfEmpty(0).Max();
                if (highest > (brief.Floors ?? 1)) Set(b => b with { Floors = highest });
            }
        }

        // ── Площади
        ParseAreas(s, Set);
        var house = Regex.Match(s, @"\b(?:дом|коттедж)\w*(?: [^\d,\s]+){0,3} (\d+) (?:на|х) (\d+)");
        if (house.Success) Set(b => b with { TotalArea = Value(house, 1) * Value(house, 2) * (b.Floors ?? 1) });
        if (Find(s, @"этаж\w* по " + Number) is { } perFloor) Set(b => b with { TotalArea = perFloor * (b.Floors ?? 1) });
        if (previous is not null && brief.TotalArea is { } current && brief.TotalArea == previous.TotalArea)
        {
            if (Has(s, @"\b(?:побольше|увелич\w*|просторнее)")) Set(b => b with { TotalArea = Math.Round(current * 1.2) });
            else if (Has(s, @"\b(?:поменьше|уменьш\w*|компактнее)")) Set(b => b with { TotalArea = Math.Round(current * 0.8) });
        }

        // ── Комнаты
        if (Has(s, @"\bстуди[яюи]\b|\bоднушк")) Set(b => b with { Rooms = 1 });
        else if (Has(s, @"\bдвушк")) Set(b => b with { Rooms = 2 });
        else if (Has(s, @"\bтрешк")) Set(b => b with { Rooms = 3 });
        else if (Find(s, @"\b(\d+) комнат") is { } rooms) Set(b => b with { Rooms = (int)rooms });

        if (Count(s, @"спал(?:ь|е)?н\w*", previous?.Bedrooms) is { } bedrooms) Set(b => b with { Bedrooms = bedrooms });
        if (Count(s, @"детск\w*(?! площадк)(?:\b)", previous?.ChildrenRooms) is { } children) Set(b => b with { ChildrenRooms = children });
        else if (Has(s, @"\bдетск(?:ая|ую|ой|ие|их)\b(?! площадк)") && !IsRefused(s, @"\bдетск(?:ая|ую|ой|ие|их)\b(?! площадк)"))
            Set(b => b with { ChildrenRooms = Math.Max(1, b.ChildrenRooms ?? 0) });
        if (Count(s, @"(?:санузл\w*|сан узл\w*|туалет\w*|ванн\w*)", previous?.Bathrooms) is { } baths) Set(b => b with { Bathrooms = Math.Max(1, baths) });
        if (Find(s, @"\b(\d+) (?:человек|чел\b)") is { } people && brief.Bedrooms is null && brief.Rooms is null)
            Set(b => b with { Bedrooms = Math.Clamp((int)people - 1, 1, 8) });
        // «Гараж на 1 машину и парковка на 3 машины»: числа относятся к разным местам.
        const string parkingCars = @"\b(?:парков|паркинг|стоянк)\w*(?: [^\d\s,]+){0,2} (\d+) (?:машин|авто)";
        if (Find(s, parkingCars) is { } parked) Set(b => b with { ParkingCars = (int)Math.Clamp(parked, 1, 4) });
        if (Find(Regex.Replace(s, parkingCars, ""), @"\b(\d+) (?:машин|авто)") is { } cars) Set(b => b with { GarageCars = (int)Math.Clamp(cars, 1, 2) });

        // ── Стиль и материалы
        foreach (var (style, pattern) in Styles)
            if (Has(s, pattern)) { Set(b => b with { Style = style }); break; }
        foreach (var (material, pattern) in Materials)
            if (Has(s, pattern)) { Set(b => b with { WallMaterial = material }); break; }
        foreach (var (roof, pattern) in Roofs)
            if (Has(s, pattern)) { Set(b => b with { Roof = roof }); break; }

        // ── Дополнения
        foreach (var (feature, pattern) in Features)
        {
            if (!Has(s, pattern)) continue;
            var refused = IsRefused(s, pattern);
            Set(b => b with
            {
                Features = refused ? [.. b.Features.Where(f => f != feature && !(feature == Feature.Sauna && f == Feature.YardSauna))] : [.. b.Features.Union([feature])],
                Excluded = refused ? [.. b.Excluded.Union([feature])] : [.. b.Excluded.Where(f => f != feature)]
            });
        }

        if (!apartment) PlaceRooms(s, Set);
        if (brief.Refuses(Feature.Basement) && brief.RoomLevels.Values.Any(l => l < 0))
            brief = brief with { RoomLevels = brief.RoomLevels.Where(p => p.Value >= 0).ToDictionary() };

        return found ? brief : null;
    }

    /// <summary>«Сауна в подвале», «в подвале сауна и спортзал», «кабинет на втором этаже», «баня во дворе».</summary>
    private static void PlaceRooms(string s, Action<Func<DesignBrief, DesignBrief>> set)
    {
        foreach (var clause in s.Split(','))
        {
            var places = Regex.Matches(clause, Places).ToList();
            var rooms = Features.Where(f => FeatureRooms.ContainsKey(f.Feature)).Select(f => (f.Feature, Match: Regex.Match(clause, f.Pattern), f.Pattern))
                .Where(r => r.Match.Success && !IsRefused(clause, r.Pattern)).OrderBy(r => r.Match.Index).ToList();
            foreach (var room in rooms)
            {
                var at = room.Match.Index;
                var before = places.LastOrDefault(p => p.Index < at);
                var after = places.FirstOrDefault(p => p.Index > at);
                if (after is not null)
                {
                    // Место после другой комнаты относится к обеим, только если они соединены союзом «и».
                    var between = clause[at..after.Index];
                    if (rooms.Any(r => r.Match.Index > at && r.Match.Index < after.Index) && !between.Contains(" и ")) after = null;
                }
                // Если фраза начинается с места («в подвале сауна…»), дальше идёт перечисление того, что там стоит.
                var placeFirst = places.Count > 0 && places[0].Index < rooms[0].Match.Index;
                var place = placeFirst ? before ?? after : after ?? before;
                if (place is null) continue;

                var level = place.Groups["yard"].Success ? Yard : place.Groups["below"].Success ? -1 : (int)Value(place, "floor") - 1;
                set(b => Move(b, room.Feature, level));
            }
        }
    }

    private static DesignBrief Move(DesignBrief brief, Feature feature, int level)
    {
        var type = FeatureRooms[feature];
        var levels = brief.RoomLevels.Where(p => p.Key != type).ToDictionary();
        if (level == Yard)
            return feature == Feature.Sauna
                ? brief with { RoomLevels = levels, Features = [.. brief.Features.Where(f => f != Feature.Sauna).Union([Feature.YardSauna])] }
                : brief;

        levels[type] = level;
        return brief with
        {
            RoomLevels = levels,
            Features = [.. brief.Features.Where(f => f != Feature.YardSauna || feature != Feature.Sauna).Union(level < 0 ? [Feature.Basement] : [])],
            Excluded = level < 0 ? [.. brief.Excluded.Where(f => f != Feature.Basement)] : brief.Excluded,
            Floors = level > 0 ? Math.Max(brief.Floors ?? 0, level + 1) : brief.Floors
        };
    }

    private static void ParseAreas(string s, Action<Func<DesignBrief, DesignBrief>> set)
    {
        double? total = null;
        foreach (Match match in Regex.Matches(s, Number + SquareMeters))
        {
            var value = Value(match, 1);
            var clause = s[..match.Index];
            clause = clause[(clause.LastIndexOf(',') + 1)..];
            var context = string.Join(' ', clause.Split(' ', StringSplitOptions.RemoveEmptyEntries).TakeLast(3));

            if (Has(context, @"\b(?:участ|земл)"))
            {
                set(b => b with { LandSotkas = value / 100 });
                continue;
            }
            var room = RoomsWithArea.FirstOrDefault(r => Regex.IsMatch(context, $@"(?<!\d )\b(?:{r.Pattern})\b"));
            if (room.Pattern is not null && value <= 120)
                set(b => b with { RoomAreas = new Dictionary<RoomType, double>(b.RoomAreas) { [room.Type] = value } });
            else total = Math.Max(total ?? 0, value);
        }
        if (total is { } area) set(b => b with { TotalArea = area });
    }

    /// <summary>«3 спальни» — ровно столько; «ещё одну спальню» и «убери спальню» — относительно прежнего числа.</summary>
    private static int? Count(string s, string noun, int? previous)
    {
        if (previous is { } before)
        {
            if (Regex.Match(s, $@"\b(?:добав\w*|еще) (?:еще )?(?:(\d+) )?{noun}") is { Success: true } more)
                return before + (more.Groups[1].Success ? (int)Value(more, 1) : 1);
            if (Regex.Match(s, $@"{Negative} (?:(\d+) )?{noun}") is { Success: true } less)
                return Math.Max(0, before - (less.Groups[1].Success ? (int)Value(less, 1) : 1));
        }
        return Find(s, $@"\b(\d+) (?:\w+ы[ехй] )?{noun}") is { } count ? (int)Math.Min(count, 12) : null;
    }

    /// <summary>Отрицание относится к слову, если стоит перед ним ближе, чем «с», «добавь», «хочу».</summary>
    private static bool IsRefused(string s, string pattern)
    {
        var match = Regex.Match(s, pattern);
        if (Regex.IsMatch(s[match.Index..], @"^\w+ не (?:нуж|над)")) return true;
        var before = s[Math.Max(0, match.Index - 45)..match.Index];
        int End(string p) => Regex.Matches(before, p + @"\b").Select(m => m.Index + m.Length).DefaultIfEmpty(-1).Max();
        var negative = End(Negative);
        return negative >= 0 && negative >= End(Positive);
    }

    private static bool Has(string s, string pattern) => Regex.IsMatch(s, pattern);

    private static double? Find(string s, string pattern) =>
        Regex.Match(s, pattern) is { Success: true } match ? Value(match, 1) : null;

    private static double Value(Match match, int group) => double.Parse(match.Groups[group].Value, CultureInfo.InvariantCulture);
    private static double Value(Match match, string group) => double.Parse(match.Groups[group].Value, CultureInfo.InvariantCulture);
}
