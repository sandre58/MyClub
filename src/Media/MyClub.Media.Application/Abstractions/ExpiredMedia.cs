// -----------------------------------------------------------------------
// <copyright file="ExpiredMedia.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.Media.Domain;

namespace MyClub.Media.Application.Abstractions;

/// <summary>
/// A media that stayed unreferenced long enough to be deleted.
/// </summary>
/// <param name="Id">Media identity.</param>
/// <param name="StorageKey">Key of the stored payload.</param>
public sealed record ExpiredMedia(MediaId Id, string StorageKey);
