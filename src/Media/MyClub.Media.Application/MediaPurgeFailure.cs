// -----------------------------------------------------------------------
// <copyright file="MediaPurgeFailure.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

namespace MyClub.Media.Application;

/// <summary>
/// A file that a purge pass could not delete.
/// </summary>
/// <param name="StorageKey">Key of the stored payload.</param>
/// <param name="Exception">Cause of the failure.</param>
public sealed record MediaPurgeFailure(string StorageKey, Exception Exception);
