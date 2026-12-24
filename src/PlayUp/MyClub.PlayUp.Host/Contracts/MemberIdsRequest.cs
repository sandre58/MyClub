// -----------------------------------------------------------------------
// <copyright file="MemberIdsRequest.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Text.Json.Serialization;

namespace MyClub.PlayUp.Host.Contracts;

/// <summary>
/// HTTP body for a named declared-member lot command.
/// </summary>
/// <param name="MemberIds">Declared member identities in the lot.</param>
public sealed record MemberIdsRequest([property: JsonRequired] IReadOnlyList<Guid> MemberIds);
