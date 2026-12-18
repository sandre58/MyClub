// -----------------------------------------------------------------------
// <copyright file="VersionSevenIdentityGenerator.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Domain.Common;

namespace MyClub.PlayUp.Application;

/// <summary>
/// Production identities: the Domain <c>New()</c> factories (GUID version 7).
/// </summary>
public sealed class VersionSevenIdentityGenerator : IIdentityGenerator
{
    /// <summary>Gets the shared stateless instance.</summary>
    public static VersionSevenIdentityGenerator Instance { get; } = new();

    /// <inheritdoc />
    public CompetitionId NewCompetitionId() => CompetitionId.New();

    /// <inheritdoc />
    public TeamId NewTeamId() => TeamId.New();

    /// <inheritdoc />
    public EntryId NewEntryId() => EntryId.New();

    /// <inheritdoc />
    public MemberId NewMemberId() => MemberId.New();
}
