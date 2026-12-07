using Meadowlark.Foundation.Persistence.Postgres.Migrations;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Meadowlark.Foundation.Persistence.Postgres.DependencyInjection;

/// <summary>Gives a developer's database rows to start with.</summary>
/// <remarks>Static because extension methods must be.</remarks>
public static class DevelopmentDataHostApplicationBuilderExtensions
{
    /// <summary>
    /// In <c>Development</c>, has the migration job add <typeparamref name="TData"/>'s rows to
    /// <typeparamref name="TContext"/> after migrating every context, in the order they are added; in any other
    /// environment it registers nothing, so the rows never reach a shared database. <typeparamref name="TData"/> is
    /// resolved from the job's scope, so it takes what it needs through its constructor. The context must be added with
    /// <c>AddPostgresMigration</c>, or the job fails before migrating anything.
    /// </summary>
    /// <exception cref="InvalidOperationException">The same development data is already added.</exception>
    public static IHostApplicationBuilder AddPostgresDevelopmentData<TContext, TData>(this IHostApplicationBuilder builder)
        where TContext : DbContext
        where TData : class, IDevelopmentData<TContext>
    {
        if (!builder.Environment.IsDevelopment())
        {
            return builder;
        }

        if (builder.Services.Any(service => service.ServiceType == typeof(TData)))
        {
            throw new InvalidOperationException($"{typeof(TData).Name} is already added as development data.");
        }

        builder.Services.AddScoped<TData>();
        builder.Services.AddScoped<IDevelopmentSeed, DevelopmentSeed<TContext, TData>>();
        return builder;
    }
}
