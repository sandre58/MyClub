// -----------------------------------------------------------------------
// <copyright file="WithdrawnEntryForfeit.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Matches.Events;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Competitions;

/// <summary>
/// Records the forfeit owed by a withdrawn entry once both sides of a match are known.
/// </summary>
internal static class WithdrawnEntryForfeit
{
    /// <summary>
    /// Settles the matches the current unit of work created or placed an entry in.
    /// Other matches are left as they are.
    /// </summary>
    public static void SettlePlacedMatches(
        Competition competition,
        IReadOnlyList<Stage> stages,
        IEnumerable<Match> matches,
        IClock clock)
    {
        ArgumentNullException.ThrowIfNull(competition);
        ArgumentNullException.ThrowIfNull(stages);
        ArgumentNullException.ThrowIfNull(matches);
        ArgumentNullException.ThrowIfNull(clock);

        var withdrawn = competition.Entries
            .Where(entry => entry.Status == EntryStatus.Withdrawn)
            .Select(entry => entry.Id)
            .ToHashSet();
        if (withdrawn.Count == 0)
        {
            return;
        }

        foreach (var match in matches)
        {
            if (match.Status is not (MatchStatus.Scheduled or MatchStatus.Postponed)
                || match.HomeEntryId is not { } home
                || match.AwayEntryId is not { } away
                || !WasPlaced(match))
            {
                continue;
            }

            var homeWithdrawn = withdrawn.Contains(home);
            var awayWithdrawn = withdrawn.Contains(away);
            if (!homeWithdrawn && !awayWithdrawn)
            {
                continue;
            }

            var policy = stages.First(stage => stage.Id.Equals(match.StageId))
                .Regulation.MatchRules.AdministrativeResultPolicy;
            var result = homeWithdrawn && awayWithdrawn
                ? ForfeitMatchResult.ForBothSides()
                : ForfeitMatchResult.ForWithdrawnSide(match, homeWithdrawn ? home : away, policy);
            match.Finish(result, clock);
        }
    }

    private static bool WasPlaced(Match match) =>
        match.DomainEvents.Any(domainEvent =>
            domainEvent is MatchCreated or MatchParticipantResolved or MatchParticipantReplaced);
}
