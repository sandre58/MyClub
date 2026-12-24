// -----------------------------------------------------------------------
// <copyright file="AddStageRound.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Stages;

/// <summary>
/// Application use case: add a Round (optional TieFormat) to a Stage.
/// </summary>
public static class AddStageRound
{
    /// <summary>
    /// Adds a round with an optional explicit tie format.
    /// </summary>
    /// <param name="stage">Target stage.</param>
    /// <param name="competition">Owning competition.</param>
    /// <param name="name">Round display name.</param>
    /// <param name="tieFormat">
    /// Optional explicit override; <see langword="null" /> stores no override and live inheritance
    /// from the stage default applies (not a copy at add time).
    /// </param>
    /// <param name="clock">Clock for domain events.</param>
    /// <returns>The created round.</returns>
    public static Round Execute(
        Stage stage,
        Competition competition,
        string name,
        TieFormat? tieFormat,
        IClock clock)
    {
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(competition);
        ArgumentNullException.ThrowIfNull(clock);

        EnsureStageMutable(stage, competition);
        return stage.HasCupShape
            ? throw new ApplicationFailureException(
                "Manual round addition is not allowed on a multi-round cup tree.",
                ApplicationErrorCodes.CupTreeManualRoundForbidden)
            : RequestedRuleValue.Build(
                () => tieFormat is null
                    ? stage.AddRound(name, clock)
                    : stage.AddRound(name, tieFormat, clock),
                StageErrorCodes.InvalidDisplayName);
    }

    /// <summary>
    /// Builds a TieFormat from HTTP-friendly parameters, or null when legs omitted.
    /// </summary>
    public static TieFormat? BuildTieFormat(int? numberOfLegs, bool? aggregateScoring)
    {
        if (numberOfLegs is null)
        {
            return null;
        }

        var legs = numberOfLegs.Value;
        if (legs is not (TieFormat.SingleLeg or TieFormat.TwoLegs))
        {
            throw new ApplicationFailureException(
                "NumberOfLegs must be 1 or 2.",
                ApplicationErrorCodes.InvalidStructureIntent);
        }

        var aggregate = aggregateScoring
                        ?? legs == TieFormat.TwoLegs;
        if (legs == TieFormat.SingleLeg)
        {
            aggregate = false;
        }

        return RequestedRuleValue.Build(() => new TieFormat(legs, aggregate));
    }

    private static void EnsureStageMutable(Stage stage, Competition competition) =>
        StageStructureEditGuard.EnsureEditable(stage, competition);
}
