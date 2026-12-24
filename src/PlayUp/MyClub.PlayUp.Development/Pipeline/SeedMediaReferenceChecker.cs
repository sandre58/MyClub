// -----------------------------------------------------------------------
// <copyright file="SeedMediaReferenceChecker.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.Media.Application.Media;
using MyClub.Media.Domain;
using MyClub.PlayUp.Application.Abstractions;

namespace MyClub.PlayUp.Development.Pipeline;

/// <summary>
/// Media existence check for the seed pipeline (same rule as the Host checker).
/// </summary>
internal sealed class SeedMediaReferenceChecker(MediaService mediaService) : IMediaReferenceChecker
{
    /// <inheritdoc />
    public Task<bool> ExistsAsync(Guid mediaId, CancellationToken cancellationToken = default) =>
        mediaService.ExistsAsync(new MediaId(mediaId), cancellationToken);
}
