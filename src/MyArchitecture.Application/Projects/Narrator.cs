using System.Globalization;
using System.Text;
using MyArchitecture.Domain.Briefs;
using MyArchitecture.Domain.Buildings;
using MyArchitecture.Domain.Projects;

namespace MyArchitecture.Application.Projects;

/// <summary>Составляет рассказ о проекте: числа и единицы записаны словами, которые синтезатор речи читает правильно.</summary>
public static class Narrator
{
    private static readonly CultureInfo Russian = CultureInfo.GetCultureInfo("ru-RU");
    private static readonly string[] SpokenMaterials = ["concrete", "rebar", "brick", "aeratedBlock", "timber", "roofTile", "membrane", "window", "parquet", "tile", "paint"];

    public static string Describe(HouseProject project)
    {
        var building = project.Building;
        var text = new StringBuilder();
        var above = building.Levels.Count(l => l.Index >= 0);

        if (project.Brief.Kind == PropertyKind.House)
        {
            text.Append($"Готово. Дом {Meters(building.LivingArea)} на участке {Number(project.Site!.Sotkas)} {Plural(project.Site.Sotkas, "сотка", "сотки", "соток")}, ");
            text.Append($"{above} {Plural(above, "этаж", "этажа", "этажей")}");
            text.Append(building.Levels.Any(l => l.Index < 0) ? " и подвал. " : ". ");
        }
        else
        {
            text.Append($"Готово. Квартира {Meters(building.LivingArea)}");
            text.Append(project.Brief.ApartmentFloor is { } floor ? $", этаж {floor}. " : ". ");
        }
        text.Append($"Стиль: {project.Design.Name.ToLower(Russian)}. ");

        foreach (var level in building.Levels)
        {
            var rooms = level.Rooms.Where(r => r.Type is not (RoomType.Hall or RoomType.Stairs))
                .Select(r => $"{r.Name.ToLower(Russian)} {Number(Math.Round(r.Area))}");
            text.Append($"{level.Name}: {string.Join(", ", rooms)}. ");
        }

        var items = project.Site?.Items.Select(i => i.Name.ToLower(Russian)).ToList() ?? [];
        if (items.Count > 0) text.Append($"Во дворе: {string.Join(", ", items)}. ");

        var materials = project.Estimate.Sections.SelectMany(s => s.Lines)
            .Where(l => SpokenMaterials.Contains(l.Key)).Take(6)
            .Select(l => $"{l.Name.ToLower(Russian)} {Number((double)l.Quantity)} {SpokenUnit(l.Unit)}");
        text.Append($"Основные материалы: {string.Join(", ", materials)}. ");
        text.Append($"Примерная стоимость с работой: {Number(RoundPrice(project.Estimate.TotalUsd))} долларов. ");
        text.Append("Можно зайти внутрь и пройтись по комнатам.");
        return text.ToString();
    }

    private static double RoundPrice(decimal value) => (double)(Math.Round(value / 1000) * 1000);
    private static string Meters(double area) => $"{Number(area)} {Plural(area, "квадратный метр", "квадратных метра", "квадратных метров")}";
    private static string Number(double value) => value.ToString("0.#", Russian);

    private static string SpokenUnit(string unit) => unit switch
    {
        "м³" => "кубометров",
        "м²" => "квадратных метров",
        "т" => "тонн",
        "шт" => "штук",
        "л" => "литров",
        _ => unit
    };

    private static string Plural(double value, string one, string few, string many)
    {
        if (value != Math.Floor(value)) return few;
        var n = (int)value;
        if (n % 100 is >= 11 and <= 14) return many;
        return (n % 10) switch { 1 => one, 2 or 3 or 4 => few, _ => many };
    }
}
