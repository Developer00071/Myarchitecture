using System.Text.Json;
using MyArchitecture.Application.Abstractions;
using MyArchitecture.Domain.Estimating;

namespace MyArchitecture.Infrastructure.Pricing;

/// <summary>Читает prices.json при каждом расчёте: цены можно править на работающем сервере.</summary>
public sealed class JsonPriceBookProvider(string path) : IPriceBookProvider
{
    public async Task<PriceBook> GetAsync(CancellationToken cancellationToken)
    {
        await using var file = File.OpenRead(path);
        return await JsonSerializer.DeserializeAsync<PriceBook>(file, JsonSerializerOptions.Web, cancellationToken)
            ?? throw new InvalidDataException($"Пустой файл цен: {path}");
    }
}
