// -----------------------------------------------------------------------
// <copyright file="IMediaStorageInventory.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

namespace MyClub.Media.Application.Abstractions;

/// <summary>
/// Lists the payloads present in Media storage.
/// </summary>
public interface IMediaStorageInventory
{
    /// <summary>
    /// Lists the stored files, including files that are not Media payloads.
    /// </summary>
    /// <returns>The stored files.</returns>
    IReadOnlyList<StoredMediaFile> ListFiles();
}
