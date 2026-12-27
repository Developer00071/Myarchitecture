using MyArchitecture.Domain.Briefs;
using MyArchitecture.Domain.Estimating;
using MyArchitecture.Domain.Projects;

namespace MyArchitecture.Application.Abstractions;

public interface IBriefParser
{
    /// <summary>Разбирает речь. Если передан прежний бриф, фраза считается правкой к нему.</summary>
    /// <returns>null, если во фразе не нашлось ничего про дом или квартиру.</returns>
    DesignBrief? Parse(string text, DesignBrief? previous = null);
}

public interface IProjectRepository
{
    Task<HouseProject?> FindAsync(Guid id, CancellationToken cancellationToken);
    Task SaveAsync(HouseProject project, CancellationToken cancellationToken);
}

public interface IPriceBookProvider
{
    Task<PriceBook> GetAsync(CancellationToken cancellationToken);
}
