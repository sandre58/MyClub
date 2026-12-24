// -----------------------------------------------------------------------
// <copyright file="StoredMediaFile.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

namespace MyClub.Media.Application.Abstractions;

/// <summary>
/// A file present in Media storage.
/// </summary>
/// <param name="StorageKey">File name under the storage root.</param>
/// <param name="LastWrittenAt">Last write time.</param>
public sealed record StoredMediaFile(string StorageKey, DateTimeOffset LastWrittenAt);
