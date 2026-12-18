// -----------------------------------------------------------------------
// <copyright file="DeterministicIdentityGenerator.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Development.Runtime;
using MyClub.PlayUp.Domain.Common;

namespace MyClub.PlayUp.Development.Pipeline;

/// <summary>
/// Seed-side <see cref="IIdentityGenerator"/>: the n-th identity of each kind is a name-based
/// GUID scoped to the scenario run (<see cref="DeterministicIdFactory"/>). Same scenario + seed
/// → same entries → same fixtures, since materialization orders entries by id.
/// </summary>
/// <param name="ids">Scenario-scoped deterministic id factory.</param>
public sealed class DeterministicIdentityGenerator(DeterministicIdFactory ids) : IIdentityGenerator
{
    private readonly DeterministicIdFactory _ids = ids ?? throw new ArgumentNullException(nameof(ids));
    private int _competitions;
    private int _teams;
    private int _entries;
    private int _members;

    /// <inheritdoc />
    public CompetitionId NewCompetitionId() => _ids.Competition($"pipeline-competition-{_competitions++}");

    /// <inheritdoc />
    public TeamId NewTeamId() => _ids.Team($"pipeline-team-{_teams++}");

    /// <inheritdoc />
    public EntryId NewEntryId() => _ids.Entry($"pipeline-entry-{_entries++}");

    /// <inheritdoc />
    public MemberId NewMemberId() => _ids.Member($"pipeline-member-{_members++}");
}
