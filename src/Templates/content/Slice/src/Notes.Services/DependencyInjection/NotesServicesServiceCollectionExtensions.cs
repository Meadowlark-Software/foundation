using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Meadowlark.Starling.Notes.Services.DependencyInjection;

/// <summary>Registers the notes slice's services.</summary>
/// <remarks>Static because extension methods must be.</remarks>
public static class NotesServicesServiceCollectionExtensions
{
    /// <summary>Registers <see cref="INoteService"/>, and <see cref="TimeProvider.System"/> when no clock is registered.</summary>
    public static IServiceCollection AddNotesServices(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddScoped<INoteService, NoteService>();
        return services;
    }
}
