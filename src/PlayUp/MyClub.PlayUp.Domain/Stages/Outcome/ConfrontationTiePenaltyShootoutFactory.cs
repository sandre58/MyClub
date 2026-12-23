// -----------------------------------------------------------------------
// <copyright file="ConfrontationTiePenaltyShootoutFactory.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Rules;

namespace MyClub.PlayUp.Domain.Stages;

/// <summary>
/// First-leg play facts needed to validate a confrontation-tie shootout on the return leg.
/// </summary>
public readonly record struct FirstLegPlayResult(
    EntryId HomeEntryId,
    EntryId AwayEntryId,
    MatchStatus Status,
    Score Score,
    ResultType? ResultType = null);

/// <summary>
/// Return-leg play and shootout facts for a confrontation-tie penalty shootout.
/// </summary>
public readonly record struct ReturnLegShootoutCandidate(
    EntryId HomeEntryId,
    EntryId AwayEntryId,
    Score Score,
    bool ExtraTimePlayed,
    PenaltyShootoutScore PenaltyShootoutScore);

/// <summary>
/// Validates two-leg confrontation eligibility and builds a flagged <see cref="MatchResult"/>.
/// </summary>
public static class ConfrontationTiePenaltyShootoutFactory
{
    /// <summary>
    /// Creates a confrontation-tie flagged result when format and leg facts satisfy every domain rule.
    /// </summary>
    public static MatchResult Create(
        TieFormat tieFormat,
        FirstLegPlayResult firstLeg,
        ReturnLegShootoutCandidate returnLeg)
    {
        ArgumentNullException.ThrowIfNull(tieFormat);

        if (tieFormat.NumberOfLegs != TieFormat.TwoLegs || !tieFormat.AggregateScoring)
        {
            throw new DomainException(
                "Confrontation tie penalty shootout requires a two-leg aggregate format.",
                MatchErrorCodes.InvalidResult);
        }

        if (tieFormat.PenaltyShootoutRule is null)
        {
            throw new DomainException(
                "Confrontation tie penalty shootout requires a penalty shootout rule.",
                MatchErrorCodes.InvalidResult);
        }

        if (firstLeg.Status != MatchStatus.Finished)
        {
            throw new DomainException(
                "Confrontation tie penalty shootout requires a finished first leg with a score.",
                MatchErrorCodes.InvalidResult);
        }

        if (firstLeg.ResultType is ResultType.Forfeit or ResultType.WalkOver)
        {
            throw new DomainException(
                "Confrontation tie penalty shootout is not allowed when the first leg is a forfeit or walkover.",
                MatchErrorCodes.InvalidResult);
        }

        if (firstLeg.HomeEntryId.Equals(firstLeg.AwayEntryId))
        {
            throw new DomainException(
                "Fixture confrontation requires exactly two distinct entries across all legs.",
                MatchErrorCodes.InvalidResult);
        }

        if (returnLeg.Score.HomeGoals == returnLeg.Score.AwayGoals)
        {
            throw new DomainException(
                "Confrontation tie penalty shootout requires an unequal play score on the final leg.",
                MatchErrorCodes.InvalidResult);
        }

        if (returnLeg.PenaltyShootoutScore.HomeGoals == returnLeg.PenaltyShootoutScore.AwayGoals)
        {
            throw new DomainException(
                "Penalty shootout score must be decisive (home ≠ away).",
                MatchErrorCodes.InvalidResult);
        }

        if (!returnLeg.HomeEntryId.Equals(firstLeg.AwayEntryId) || !returnLeg.AwayEntryId.Equals(firstLeg.HomeEntryId))
        {
            throw new DomainException(
                "Confrontation tie penalty shootout requires home and away entries to swap on the return leg.",
                MatchErrorCodes.InvalidResult);
        }

        var entryA = firstLeg.HomeEntryId;
        var entryB = firstLeg.AwayEntryId;
        return !TwoLegAggregateEvaluator.AfterTwoLegPlayScores( tieFormat, entryA, entryB, firstLeg.HomeEntryId, firstLeg.AwayEntryId, firstLeg.Score, returnLeg.HomeEntryId, returnLeg.AwayEntryId, returnLeg.Score) ? throw new DomainException( "Confrontation tie penalty shootout requires a level aggregate after play scores.", MatchErrorCodes.InvalidResult) : MatchResult.CreateConfrontationTieShootout( returnLeg.Score, returnLeg.ExtraTimePlayed, returnLeg.PenaltyShootoutScore);
    }
}
