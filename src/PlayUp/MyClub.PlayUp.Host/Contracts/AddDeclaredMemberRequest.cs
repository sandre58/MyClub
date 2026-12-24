// -----------------------------------------------------------------------
// <copyright file="AddDeclaredMemberRequest.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Text.Json.Serialization;
using MyClub.PlayUp.Domain.Competitions;

namespace MyClub.PlayUp.Host.Contracts;

/// <summary>
/// HTTP body for adding a declared member to an entry roster.
/// </summary>
/// <param name="DisplayName">Member display name.</param>
/// <param name="Role">Player or staff for this participation.</param>
public sealed record AddDeclaredMemberRequest(
    [property: JsonRequired] string DisplayName,
    [property: JsonRequired] DeclaredMemberRole Role);
