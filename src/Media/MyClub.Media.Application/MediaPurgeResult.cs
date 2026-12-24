// -----------------------------------------------------------------------
// <copyright file="MediaPurgeResult.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

namespace MyClub.Media.Application;

/// <summary>
/// Outcome of one purge pass.
/// </summary>
/// <param name="DeletedMedia">Identities of the media whose metadata was deleted.</param>
/// <param name="DeletedOrphanFiles">Storage keys of the deleted files that had no metadata.</param>
/// <param name="Failures">Files that could not be deleted.</param>
public sealed record MediaPurgeResult(
    IReadOnlyList<Guid> DeletedMedia,
    IReadOnlyList<string> DeletedOrphanFiles,
    IReadOnlyList<MediaPurgeFailure> Failures);
