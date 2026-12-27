using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyArchitecture.Application.Abstractions;
using MyArchitecture.Application.Projects;
using MyArchitecture.Infrastructure.Persistence;
using MyArchitecture.Infrastructure.Pricing;
using MyArchitecture.Infrastructure.Speech;

namespace MyArchitecture.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddMyArchitecture(this IServiceCollection services, string connectionString)
    {
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IBriefParser, RussianBriefParser>();
        services.AddSingleton<IPriceBookProvider>(new JsonPriceBookProvider(Path.Combine(AppContext.BaseDirectory, "Pricing", "prices.json")));
        services.AddDbContext<ProjectsDbContext>(options => options.UseSqlite(connectionString));
        services.AddScoped<IProjectRepository, ProjectRepository>();
        services.AddScoped<ProjectService>();
        return services;
    }

    public static async Task PrepareDatabaseAsync(this IServiceProvider services)
    {
        await using var scope = services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<ProjectsDbContext>().Database.EnsureCreatedAsync();
    }
}
