using Meadowlark.Foundation.Persistence.Postgres.Migrations;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Meadowlark.Foundation.Persistence.Postgres.DependencyInjection;

// Static because extension methods must be.

/// <summary>Provides extension methods that register rows a developer's database starts with.</summary>
public static class DevelopmentDataHostApplicationBuilderExtensions
{
    /// <summary>
    /// Registers development data that the migration job adds to <typeparamref name="TContext"/> after migrating every
    /// context, in the <c>Development</c> environment only.
    /// </summary>
    /// <typeparam name="TContext">The context the rows go in.</typeparam>
    /// <typeparam name="TData">The development data, resolved from the job's scope.</typeparam>
    /// <param name="builder">The host application builder.</param>
    /// <returns>The same builder, so calls can be chained.</returns>
    /// <exception cref="InvalidOperationException">The same development data is already added.</exception>
    /// <remarks>
    /// In any other environment it registers nothing, so the rows never reach a shared database. Data is added in the
    /// order it is registered. The context must be added with <c>AddPostgresMigration</c>, or the job fails before
    /// migrating anything.
    /// </remarks>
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
