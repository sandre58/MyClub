// -----------------------------------------------------------------------
// <copyright file="RenameStageRequest.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Text.Json.Serialization;

namespace MyClub.PlayUp.Host.Contracts;

/// <summary>HTTP body for renaming a stage.</summary>
/// <param name="Name">New display name.</param>
public sealed record RenameStageRequest([property: JsonRequired] string Name);
