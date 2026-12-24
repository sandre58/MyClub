// -----------------------------------------------------------------------
// <copyright file="LogoMediaReferences.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using Microsoft.EntityFrameworkCore;
using MyClub.PlayUp.Domain.Competitions;

namespace MyClub.PlayUp.Infrastructure.Persistence;

/// <summary>
/// Lists the media that Play'Up data references. Every new place that stores a media identity must be added
/// here, otherwise the media purge deletes it.
/// </summary>
public sealed class LogoMediaReferences(PlayUpDbContext context)
{
    /// <summary>
    /// Lists the media used as a competition or entry logo.
    /// </summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The referenced media identities.</returns>
    public async Task<IReadOnlyCollection<Guid>> ListAsync(CancellationToken cancellationToken = default)
    {
        var competitionLogos = await context.Set<Competition>()
            .AsNoTracking()
            .Where(competition => competition.LogoMediaId != null)
            .Select(competition => competition.LogoMediaId)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        var entryLogos = await context.Set<Competition>()
            .AsNoTracking()
            .SelectMany(competition => competition.Entries)
            .Where(entry => entry.LogoMediaId != null)
            .Select(entry => entry.LogoMediaId)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return competitionLogos.Concat(entryLogos).Select(logo => logo!.Value.Value).ToHashSet();
    }
}
