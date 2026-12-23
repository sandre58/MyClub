// -----------------------------------------------------------------------
// <copyright file="PlayUpOutboxServiceCollectionExtensions.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using Microsoft.Extensions.DependencyInjection;
using MyClub.PlayUp.Infrastructure.Persistence.Outbox;
using MyClub.PlayUp.Infrastructure.Persistence.SaveInterceptors;

namespace MyClub.PlayUp.Infrastructure.DependencyInjection;

/// <summary>
/// Registers the transactional outbox interceptor. Call from the Host composition root only.
/// </summary>
public static class PlayUpOutboxServiceCollectionExtensions
{
    /// <summary>
    /// Adds the scoped outbox SaveChanges interceptor and retention purge.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="retentionOptions">Optional retention override.</param>
    /// <returns>The same service collection.</returns>
    public static IServiceCollection AddPlayUpOutbox(
        this IServiceCollection services,
        PlayUpOutboxRetentionOptions? retentionOptions = null)
    {
        ArgumentNullException.ThrowIfNull(services);

        var options = retentionOptions ?? new PlayUpOutboxRetentionOptions();
        options.Validate();
        services.AddSingleton(options);
        services.AddScoped<OutboxSaveChangesInterceptor>();
        services.AddScoped<OutboxRetentionPurge>();
        return services;
    }
}
