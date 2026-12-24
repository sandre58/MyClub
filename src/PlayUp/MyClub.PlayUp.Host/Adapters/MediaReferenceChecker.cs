// -----------------------------------------------------------------------
// <copyright file="MediaReferenceChecker.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.Media.Application;
using MyClub.Media.Domain;
using MyClub.PlayUp.Application.Abstractions;

namespace MyClub.PlayUp.Host.Adapters;

/// <summary>
/// Resolves Play'Up logo Media references through the Media service (composition root).
/// </summary>
internal sealed class MediaReferenceChecker(MediaService mediaService) : IMediaReferenceChecker
{
    /// <inheritdoc />
    public Task<bool> ExistsAsync(Guid mediaId, CancellationToken cancellationToken = default) =>
        mediaService.ExistsAsync(new MediaId(mediaId), cancellationToken);
}
