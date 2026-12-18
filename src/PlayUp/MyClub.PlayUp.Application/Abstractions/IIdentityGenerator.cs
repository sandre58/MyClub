// -----------------------------------------------------------------------
// <copyright file="IIdentityGenerator.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;

namespace MyClub.PlayUp.Application.Abstractions;

/// <summary>
/// Issues the identities that <see cref="Pipeline.UseCaseExecutor"/> creates itself
/// (competition, team, entry, declared member). Identities created inside aggregates
/// (stages, fixtures, matches, goals…) keep their Domain <c>New()</c> factories.
/// </summary>
/// <remarks>
/// Production uses <see cref="VersionSevenIdentityGenerator"/>. The Development Workspace swaps in
/// a deterministic generator so a seed yields the same entries, hence the same fixtures
/// (materialization orders entries by id), on every run.
/// </remarks>
public interface IIdentityGenerator
{
    /// <summary>Returns a new competition identity.</summary>
    /// <returns>A non-empty identity.</returns>
    CompetitionId NewCompetitionId();

    /// <summary>Returns a new team identity.</summary>
    /// <returns>A non-empty identity.</returns>
    TeamId NewTeamId();

    /// <summary>Returns a new entry identity.</summary>
    /// <returns>A non-empty identity.</returns>
    EntryId NewEntryId();

    /// <summary>Returns a new declared member identity.</summary>
    /// <returns>A non-empty identity.</returns>
    MemberId NewMemberId();
}
