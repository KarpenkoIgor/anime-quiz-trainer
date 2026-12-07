using AnimeQuizTrainer.Application.Services;
using Microsoft.Extensions.DependencyInjection;

namespace AnimeQuizTrainer.Application.Extensions;

public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers the use-case services. IAuthService is still implemented in Infrastructure
    /// and registered by AddInfrastructure().
    /// </summary>
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<IFranchiseService, FranchiseService>();
        services.AddScoped<IAnimeService, AnimeService>();
        services.AddScoped<IAnimeEntryService, AnimeEntryService>();
        services.AddScoped<ISongService, SongService>();
        services.AddScoped<IArtistService, ArtistService>();
        services.AddScoped<ITagService, TagService>();
        services.AddScoped<IQuizService, QuizService>();
        services.AddScoped<IProgressService, ProgressService>();

        return services;
    }
}
