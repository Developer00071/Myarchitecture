using MyArchitecture.Domain.Briefs;
using MyArchitecture.Domain.Buildings;
using MyArchitecture.Infrastructure.Speech;

namespace MyArchitecture.Tests;

public class BriefParserTests
{
    private static readonly RussianBriefParser Parser = new();
    private static DesignBrief Parse(string text, DesignBrief? previous = null) => Parser.Parse(text, previous)!;

    [Theory]
    [InlineData("у меня 6 соток земли хочу двухэтажный дом", 6, 2)]
    [InlineData("У меня шесть соток, дом в два этажа", 6, 2)]
    [InlineData("шесть с половиной соток, одноэтажный дом", 6.5, 1)]
    [InlineData("двенадцать соток 3 этажа", 12, 3)]
    [InlineData("участок 20 на 30, дом 2-этажный", 6, 2)]
    [InlineData("участок 800 квадратов, трёхэтажный коттедж", 8, 3)]
    [InlineData("u menya 6 sotok zemli, dva etazha", 6, 2)]
    [InlineData("shest sotok, dvuhetazhniy dom", 6, 2)]
    [InlineData("полторы сотки и 2 этажа", 1.5, 2)]
    public void Reads_land_and_floors(string text, double sotkas, int floors)
    {
        var brief = Parse(text);
        Assert.Equal(PropertyKind.House, brief.Kind);
        Assert.Equal(sotkas, brief.LandSotkas);
        Assert.Equal(floors, brief.Floors);
    }

    [Theory]
    [InlineData("квартира 80 квадратов на пятом этаже, трёхкомнатная", 80, 5, 3)]
    [InlineData("трёхкомнатная квартира, этаж 5, сто двадцать квадратных метров", 120, 5, 3)]
    [InlineData("квартира на двадцать первом этаже 64,5 м² двухкомнатная", 64.5, 21, 2)]
    [InlineData("kvartira 5 etazh 80 kvadratov 3 komnaty", 80, 5, 3)]
    [InlineData("двушка 54 кв м, 9 этаж", 54, 9, 2)]
    public void Reads_apartment(string text, double area, int floor, int rooms)
    {
        var brief = Parse(text);
        Assert.Equal(PropertyKind.Apartment, brief.Kind);
        Assert.Equal(area, brief.TotalArea);
        Assert.Equal(floor, brief.ApartmentFloor);
        Assert.Equal(rooms, brief.Rooms);
        Assert.Null(brief.Floors);
    }

    [Fact]
    public void Reads_wishes_and_refusals()
    {
        var brief = Parse("8 соток, дом 240 квадратов из кирпича в классическом стиле, четыре спальни, 3 санузла, подвал, терраса, гараж на две машины, сауна и бассейн, без балкона и забора, но с беседкой");
        Assert.Equal(240, brief.TotalArea);
        Assert.Equal(4, brief.Bedrooms);
        Assert.Equal(3, brief.Bathrooms);
        Assert.Equal(2, brief.GarageCars);
        Assert.Equal(WallMaterial.Brick, brief.WallMaterial);
        Assert.Equal(DesignStyle.Classic, brief.Style);
        Assert.Equal([Feature.Basement, Feature.Terrace, Feature.Garage, Feature.Pool, Feature.Gazebo, Feature.Sauna], brief.Features);
        Assert.Equal([Feature.Balcony, Feature.Fence], brief.Excluded);
    }

    [Fact]
    public void Reads_transliterated_wishes_with_typos()
    {
        var brief = Parse("dom 10 sotok s podvolom, terasa, garazh, 3 spalni, bez basseyna");
        Assert.Equal([Feature.Basement, Feature.Terrace, Feature.Garage], brief.Features);
        Assert.Contains(Feature.Pool, brief.Excluded);
        Assert.Equal(3, brief.Bedrooms);
    }

    [Fact]
    public void Room_area_is_not_house_area()
    {
        var brief = Parse("дом 200 квадратов, гостиная 45 квадратов, 6 соток");
        Assert.Equal(200, brief.TotalArea);
        Assert.Equal(45, brief.RoomAreas[RoomType.Living]);
    }

    [Fact]
    public void House_footprint_is_multiplied_by_floors() =>
        Assert.Equal(240, Parse("дом 10 на 12, два этажа").TotalArea);

    [Fact]
    public void Playground_is_not_a_children_room()
    {
        var brief = Parse("6 соток, детская площадка");
        Assert.Contains(Feature.Playground, brief.Features);
        Assert.Null(brief.ChildrenRooms);
    }

    [Fact]
    public void Reads_yard_extras()
    {
        var brief = Parse("10 соток, гараж на одну машину, парковка на три машины, джакузи, фонтан и спортплощадка");
        Assert.Equal([Feature.Garage, Feature.Jacuzzi, Feature.Fountain, Feature.SportsCourt, Feature.Parking], brief.Features);
        Assert.Equal((1, 3), (brief.GarageCars, brief.ParkingCars));
        Assert.Contains(Feature.Parking, Parse("dobav parkovku, sauna i basein", brief).Features);
    }

    [Theory]
    [InlineData("6 соток, сауна в подвале", RoomType.Sauna, -1)]
    [InlineData("6 соток два этажа сауна в подвале кабинет на втором этаже", RoomType.Sauna, -1)]
    [InlineData("6 соток два этажа сауна в подвале кабинет на втором этаже", RoomType.Office, 1)]
    [InlineData("8 соток, в подвале сауна и спортзал, на первом этаже кабинет", RoomType.Gym, -1)]
    [InlineData("8 соток, в подвале сауна и спортзал, на первом этаже кабинет", RoomType.Office, 0)]
    [InlineData("8 соток, сауна и спортзал в подвале", RoomType.Sauna, -1)]
    [InlineData("8 соток, подвал со спортзалом", RoomType.Gym, -1)]
    [InlineData("6 sotok, sauna v podvale", RoomType.Sauna, -1)]
    [InlineData("6 sotok, dva etazha, sauna na vtorom etazhe", RoomType.Sauna, 1)]
    public void Reads_where_a_room_should_stand(string text, RoomType room, int level)
    {
        var brief = Parse(text);
        Assert.Equal(level, brief.RoomLevels[room]);
        Assert.Equal(level < 0 || text.Contains("подвал"), brief.Features.Contains(Feature.Basement));
    }

    [Fact]
    public void Sauna_moves_between_basement_and_yard()
    {
        var inside = Parse("6 соток, сауна в подвале");
        var yard = Parse("баня во дворе", inside);
        Assert.Contains(Feature.YardSauna, yard.Features);
        Assert.DoesNotContain(Feature.Sauna, yard.Features);
        var back = Parse("сауна на первом этаже", yard);
        Assert.DoesNotContain(Feature.YardSauna, back.Features);
        Assert.Equal(0, back.RoomLevels[RoomType.Sauna]);
        Assert.DoesNotContain(Feature.YardSauna, Parse("убери баню", yard).Features);
    }

    [Theory]
    [InlineData("8 соток, два этажа, кухня на втором этаже", RoomType.Kitchen, 1)]
    [InlineData("8 sotok, dva etazha, kukhnya na vtorom etazhe", RoomType.Kitchen, 1)]
    [InlineData("8 соток, два этажа, кухня на 2 этаже", RoomType.Kitchen, 1)]
    [InlineData("8 соток, кухня в подвале", RoomType.Kitchen, -1)]
    [InlineData("8 соток, на втором этаже кухня и гостиная", RoomType.Living, 1)]
    [InlineData("8 соток, бассейн и парковка и сауна и зал в подвале", RoomType.Living, -1)]
    [InlineData("8 соток, бассейн и парковка и сауна и зал в подвале", RoomType.Pool, -1)]
    [InlineData("8 соток, бассейн и парковка и сауна и зал в подвале", RoomType.Parking, -1)]
    [InlineData("8 соток, бассейн, парковка, сауна и спортзал в подвале", RoomType.Pool, -1)]
    [InlineData("8 соток, в подвале сауна, бассейн, парковка", RoomType.Parking, -1)]
    [InlineData("8 sotok, basseyn i parkovka v podvale", RoomType.Parking, -1)]
    public void Reads_where_main_rooms_stand(string text, RoomType room, int level) => Assert.Equal(level, Parse(text).RoomLevels[room]);

    [Theory]
    [InlineData("8 соток, два этажа, все спальни на втором этаже", null, "Bedroom:1:*")]
    [InlineData("8 соток, спальни на втором этаже", null, "Bedroom:1:*")]
    [InlineData("8 соток, 3 спальни, спальня на первом этаже", 3, "Bedroom:0:1")]
    [InlineData("8 соток, две спальни на втором этаже и одна на первом", 3, "Bedroom:1:2 Bedroom:0:1")]
    [InlineData("8 соток, три спальни, одна на первом этаже", 3, "Bedroom:0:1")]
    [InlineData("8 sotok, dva etazha, spalni na pervom etazhe", null, "Bedroom:0:*")]
    [InlineData("8 sotok, tri spalni, glavnaya spalnya na pervom etazhe", 3, "MasterBedroom:0:1")]
    [InlineData("8 соток, на первом этаже кухня и две спальни", 2, "Bedroom:0:2")]
    [InlineData("8 соток, детская на втором этаже, санузел в подвале", null, "ChildrenRoom:1:1 Bathroom:-1:1")]
    [InlineData("8 соток, три спальни, сауна в подвале", 3, "")]
    [InlineData("8 соток два этажа в подвале сауна три спальни терраса", 3, "")]
    [InlineData("8 соток три спальни терраса кабинет на первом этаже", 3, "")]
    public void Reads_where_bedrooms_stand(string text, int? bedrooms, string expected)
    {
        var brief = Parse(text);
        Assert.Equal(expected, string.Join(' ', brief.Placements.Select(p => $"{p.Type}:{p.Level}:{p.Count?.ToString() ?? "*"}")));
        Assert.Equal(bedrooms, brief.Bedrooms);
    }

    [Fact]
    public void Bedrooms_can_be_moved_added_and_removed()
    {
        var brief = Parse("8 соток, два этажа, три спальни");
        brief = Parse("одна спальня на первом этаже", brief);
        Assert.Equal((3, 1), (brief.Bedrooms, brief.Placements.Single().Count));
        brief = Parse("добавь спальню на первый этаж", brief);
        Assert.Equal((4, 2), (brief.Bedrooms, brief.Placements.Single().Count));
        brief = Parse("убери спальню на первом этаже", brief);
        Assert.Equal((3, 1), (brief.Bedrooms, brief.Placements.Single().Count));
        brief = Parse("все спальни на втором этаже", brief);
        Assert.Equal(new RoomPlacement(RoomType.Bedroom, 1, null), brief.Placements.Single());
        Assert.Equal(2, brief.Floors);
    }

    [Fact]
    public void Pool_and_parking_move_between_basement_and_yard()
    {
        var inside = Parse("8 соток, бассейн и парковка в подвале");
        Assert.True(inside.HasIndoorPool && inside.WantsUndergroundParking && inside.Wants(Feature.Basement));
        var yard = Parse("бассейн во дворе, парковка во дворе", inside);
        Assert.True(yard.Wants(Feature.Pool) && yard.Wants(Feature.Parking) && !yard.HasIndoorPool && !yard.WantsUndergroundParking);
        Assert.False(Parse("добавь бассейн", Parse("убери бассейн", inside)).HasIndoorPool);
    }

    [Fact]
    public void Refinement_changes_only_what_was_said()
    {
        var first = Parse("6 соток, два этажа, три спальни, гараж");
        var second = Parse("добавь ещё одну спальню и бассейн, убери гараж", first);
        Assert.Equal(6, second.LandSotkas);
        Assert.Equal(4, second.Bedrooms);
        Assert.Equal([Feature.Pool], second.Features);
        Assert.Equal(3, Parse("добавь этаж", second).Floors);
        Assert.Equal(1, Parse("убери этаж", second).Floors);
    }

    [Theory]
    [InlineData("привет как дела")]
    [InlineData("...")]
    public void Returns_null_when_nothing_is_about_housing(string text) => Assert.Null(Parser.Parse(text));
}
