namespace MyArchitecture.Domain.Estimating;

public sealed record PriceItem(string Name, string Unit, decimal PriceUsd);

/// <param name="PerUsd">Сколько единиц валюты в одном долларе.</param>
public sealed record Currency(string Code, string Symbol, decimal PerUsd);

/// <summary>Справочник цен. Загружается снаружи, чтобы цены можно было менять без пересборки.</summary>
/// <param name="LaborShare">Доля работ от стоимости материалов по каждому разделу.</param>
public sealed record PriceBook(
    IReadOnlyDictionary<string, PriceItem> Items,
    IReadOnlyDictionary<string, decimal> LaborShare,
    IReadOnlyList<Currency> Currencies);

public sealed record EstimateLine(string Section, string Key, string Name, string Unit, decimal Quantity, decimal PriceUsd, decimal TotalUsd);

public sealed record EstimateSection(string Name, decimal MaterialsUsd, decimal LaborUsd, IReadOnlyList<EstimateLine> Lines);

/// <param name="RoomCostsUsd">Отделка и инженерия каждой комнаты с работой, по id комнаты.</param>
public sealed record Estimate(
    IReadOnlyList<EstimateSection> Sections,
    decimal MaterialsUsd, decimal LaborUsd, decimal TotalUsd,
    IReadOnlyDictionary<string, decimal> RoomCostsUsd,
    IReadOnlyList<Currency> Currencies);
