// -----------------------------------------------------------------------
// <copyright file="RebuildStageStructure.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Competitions;

/// <summary>
/// Application use case: rebuild a stage skeleton (same format kind only).
/// </summary>
public static class RebuildStageStructure
{
    /// <summary>
    /// Clears and rematerializes the stage form from <paramref name="intent" />.
    /// </summary>
    /// <param name="competition">Owning competition.</param>
    /// <param name="stage">Target stage (must belong to the competition).</param>
    /// <param name="draws">Draws of the stage.</param>
    /// <param name="intent">Same-kind skeleton intent.</param>
    /// <param name="clock">Clock for domain events.</param>
    /// <param name="competitionStages">All competition stages (cross-phase progression context).</param>
    /// <returns>Cleared topology impact.</returns>
    public static StructureRebuildImpact Execute(
        Competition competition,
        Stage stage,
        StageDraws draws,
        StructureIntent intent,
        IClock clock,
        IReadOnlyList<Stage> competitionStages)
    {
        ArgumentNullException.ThrowIfNull(competition);
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(intent);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(competitionStages);

        if (competition.Status is CompetitionStatus.Running
            or CompetitionStatus.Suspended
            or CompetitionStatus.Completed
            or CompetitionStatus.Archived)
        {
            throw new ApplicationFailureException(
                $"Structure cannot be rebuilt while competition status is '{competition.Status}'.",
                ApplicationErrorCodes.StructureNotMutable);
        }

        if (!competition.StageIds.Contains(stage.Id))
        {
            throw new ApplicationFailureException(
                $"Stage '{stage.Id}' is not part of competition '{competition.Id}'.",
                ApplicationErrorCodes.StageNotInCompetition);
        }

        if (StructureSkeleton.CountAttachedMatches(stage) > 0)
        {
            throw new ApplicationFailureException(
                $"Stage '{stage.Id}' cannot be rebuilt while matches are attached.",
                ApplicationErrorCodes.StructureNotMutable);
        }

        StageStructureEditGuard.EnsureEditable(stage, competition);

        StructureSkeleton.EnsureSameKind(stage, intent.Format);

        if (stage.HasCupShape && intent.Format is StructureFormatKind.Cup && !intent.IsCupTree)
        {
            throw new ApplicationFailureException(
                "Cup tree stages require firstRoundConfrontations, roundCount, and thirdPlace on rebuild — bracketSize alone is not allowed.",
                ApplicationErrorCodes.CupTreeRebuildRequiresShape);
        }

        if (!string.Equals(stage.Name.Value, intent.StageName, StringComparison.Ordinal))
        {
            stage.Rename(new StageName(intent.StageName));
        }

        var impact = StructureSkeleton.Clear(competition, stage, draws, clock, competitionStages);
        StructureSkeleton.Apply(
            competition,
            stage,
            draws,
            intent,
            competition.Regulation.EntryRules,
            competition.Regulation.StandingRules,
            clock,
            competitionStages);
        return impact;
    }
}
