// -----------------------------------------------------------------------
// <copyright file="NonFinalLegEtTabEntryGuard.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Matches;

/// <summary>
/// Refuses match results that record extra time or a penalty shootout where the confrontation tie format
/// does not allow them, including on non-final legs of a multi-leg tie.
/// </summary>
internal static class NonFinalLegEtTabEntryGuard
{
    /// <summary>
    /// Ensures <paramref name="result" /> may be entered for <paramref name="matchId" /> on <paramref name="stage" />.
    /// </summary>
    /// <param name="stage">Stage that may attach the match to a fixture.</param>
    /// <param name="matchId">Match being finished or corrected.</param>
    /// <param name="result">Proposed result.</param>
    public static void EnsureAllowed(Stage stage, MatchId matchId, MatchResult result)
    {
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(result);

        if (result is { ExtraTimePlayed: false, PenaltyShootoutScore: null })
        {
            return;
        }

        var fixtureId = stage.FindFixtureIdContainingMatch(matchId);
        if (fixtureId is null)
        {
            return;
        }

        var fixture = stage.FindFixture(fixtureId.Value)
                      ?? throw new InvalidOperationException(
                          $"Fixture '{fixtureId}' was reported for match '{matchId}' but is missing on stage '{stage.Id}'.");

        var legIndex = fixture.Attachments.Single(attachment => attachment.MatchId.Equals(matchId)).LegIndex;
        var expectedLegs = CupConfrontationMaterializer.ExpectedLegsForFixture(stage, fixture);
        if (legIndex < expectedLegs)
        {
            throw new DomainException(
                $"Extra time or penalty shootout is not allowed on non-final leg {legIndex}.",
                ApplicationErrorCodes.ExtraTimeOrShootoutOnNonFinalLeg);
        }

        EnsureAllowedByTieFormat(ResolveEffectiveTieFormat(stage, fixture), result);
    }

    private static TieFormat ResolveEffectiveTieFormat(Stage stage, Fixture fixture)
    {
        var round = stage.Rounds.FirstOrDefault(r => r.Fixtures.Any(f => f.Id.Equals(fixture.Id)));
        return round is null
            ? Stage.ResolveEffectiveDefault(stage.Regulation)
            : Stage.ResolveEffectiveTieFormat(round, stage.Regulation);
    }

    private static void EnsureAllowedByTieFormat(TieFormat tieFormat, MatchResult result)
    {
        if (result.ExtraTimePlayed && tieFormat.ExtraTimeRule is null)
        {
            throw new DomainException(
                "Extra time was played but the effective tie format does not allow extra time.",
                ApplicationErrorCodes.ExtraTimeNotAllowedByTieFormat);
        }

        if (result.PenaltyShootoutScore is not null && tieFormat.PenaltyShootoutRule is null)
        {
            throw new DomainException(
                "A penalty shootout was recorded but the effective tie format does not allow a shootout.",
                ApplicationErrorCodes.PenaltyShootoutNotAllowedByTieFormat);
        }
    }
}
