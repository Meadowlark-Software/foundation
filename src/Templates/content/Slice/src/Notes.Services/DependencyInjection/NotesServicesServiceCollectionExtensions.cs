using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Meadowlark.Starling.Notes.Services.DependencyInjection;

// Static because extension methods must be.
public static class NotesServicesServiceCollectionExtensions
{
    public static IServiceCollection AddNotesServices(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddScoped<INoteService, NoteService>();
        return services;
    }
}
