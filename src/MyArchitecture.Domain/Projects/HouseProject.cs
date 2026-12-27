using MyArchitecture.Domain.Briefs;
using MyArchitecture.Domain.Buildings;
using MyArchitecture.Domain.Design;
using MyArchitecture.Domain.Estimating;
using MyArchitecture.Domain.Planning;

namespace MyArchitecture.Domain.Projects;

/// <summary>Агрегат: всё, что сайт знает об одном доме или квартире.</summary>
public sealed record HouseProject
{
    public required Guid Id { get; init; }
    public required DateTimeOffset CreatedAt { get; init; }
    public required DateTimeOffset UpdatedAt { get; init; }
    public required string Title { get; init; }
    /// <summary>Всё, что сказал человек, по порядку.</summary>
    public required IReadOnlyList<string> Utterances { get; init; }
    public required DesignBrief Brief { get; init; }
    public required Building Building { get; init; }
    public Site? Site { get; init; }
    public required DesignConcept Design { get; init; }
    public required Estimate Estimate { get; init; }
    /// <summary>Что планировщик решил сам или не смог выполнить.</summary>
    public required IReadOnlyList<string> Notes { get; init; }

    public static HouseProject Create(string utterance, DesignBrief brief, PriceBook prices, DateTimeOffset now) =>
        Build(Guid.NewGuid(), now, now, [utterance], brief, prices);

    public HouseProject Refine(string utterance, DesignBrief brief, PriceBook prices, DateTimeOffset now) =>
        Build(Id, CreatedAt, now, [.. Utterances, utterance], brief, prices);

    private static HouseProject Build(Guid id, DateTimeOffset createdAt, DateTimeOffset now,
        IReadOnlyList<string> utterances, DesignBrief brief, PriceBook prices)
    {
        var plan = BuildingPlanner.Plan(brief);
        return new HouseProject
        {
            Id = id,
            CreatedAt = createdAt,
            UpdatedAt = now,
            Title = TitleFor(brief, plan),
            Utterances = utterances,
            Brief = brief,
            Building = plan.Building,
            Site = plan.Site,
            Design = DesignConcept.For(brief.Style, brief.WallMaterial),
            Estimate = EstimateCalculator.Calculate(brief, plan.Building, plan.Site, prices),
            Notes = plan.Notes
        };
    }

    private static string TitleFor(DesignBrief brief, PlanResult plan) => brief.Kind == PropertyKind.Apartment
        ? $"Квартира {plan.Building.LivingArea:0} м²" + (brief.ApartmentFloor is { } floor ? $", {floor} этаж" : "")
        : $"Дом {plan.Building.LivingArea:0} м² на {plan.Site!.Sotkas:0.#} сот.";
}
