// -----------------------------------------------------------------------
// <copyright file="LiveMatchScorer.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Pipeline;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;

namespace MyClub.PlayUp.Development.Tests.Support;

/// <summary>
/// A scorer for RecordGoal measures: the first declared participant of the match, or a home player the test declares
/// itself (<c>AddDeclaredParticipation</c>) when the seed left it without a lineup. A lineup is declared before
/// kickoff,
/// so call this before <c>StartMatch</c>.
/// </summary>
internal static class LiveMatchScorer
{
    /// <summary>Returns a member declared on <paramref name="matchId" />, declaring one on a scheduled match without lineup.</summary>
    /// <param name="executor">Product use cases.</param>
    /// <param name="competitions">Competition reads.</param>
    /// <param name="matches">Match reads.</param>
    /// <param name="unitOfWork">The scope's unit of work (tracking is cleared before the write).</param>
    /// <param name="matchId">Scheduled or live match.</param>
    /// <returns>The scorer's member id.</returns>
    internal static async Task<MemberId> EnsureAsync(
        UseCaseExecutor executor,
        ICompetitionRepository competitions,
        IMatchRepository matches,
        IUnitOfWork unitOfWork,
        MatchId matchId)
    {
        unitOfWork.ClearTrackedChanges();
        var match = (await matches.GetByIdReadOnlyAsync(matchId).ConfigureAwait(false))!;
        if (match.DeclaredParticipations.Count > 0)
        {
            return match.DeclaredParticipations[0].Id;
        }

        var competition = (await competitions.GetByIdReadOnlyAsync(match.CompetitionId).ConfigureAwait(false))!;
        var player = competition.GetEntry(match.HomeEntryId!.Value).DeclaredMembers
            .FirstOrDefault(member => member.Role == DeclaredMemberRole.Player);
        player.Should().NotBeNull("the seed declares a roster on every team");
        await executor.AddDeclaredParticipationAsync(matchId, player.Id, Side.Home, CompositionStatus.Starter)
            .ConfigureAwait(false);
        unitOfWork.ClearTrackedChanges();
        return player.Id;
    }
}
