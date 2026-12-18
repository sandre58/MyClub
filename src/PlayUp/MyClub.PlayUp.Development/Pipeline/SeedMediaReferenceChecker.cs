// -----------------------------------------------------------------------
// <copyright file="SeedMediaReferenceChecker.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.Media.Application.Abstractions;
using MyClub.Media.Domain;
using MyClub.PlayUp.Application.Abstractions;

namespace MyClub.PlayUp.Development.Pipeline;

/// <summary>
/// Media existence check for the seed pipeline (same rule as the Host checker).
/// </summary>
internal sealed class SeedMediaReferenceChecker(IMediaRepository mediaRepository) : IMediaReferenceChecker
{
    /// <inheritdoc />
    public async Task<bool> ExistsAsync(Guid mediaId, CancellationToken cancellationToken = default) =>
        await mediaRepository.GetByIdAsync(new MediaId(mediaId), cancellationToken).ConfigureAwait(false) is not null;
}
