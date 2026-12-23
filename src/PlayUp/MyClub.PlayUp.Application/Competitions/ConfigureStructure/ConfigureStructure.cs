// -----------------------------------------------------------------------
// <copyright file="ConfigureStructure.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Competitions;

/// <summary>
/// Application use case: configure primary Stage structure from a typed format intent.
/// </summary>
/// <remarks>
/// Orchestrates Domain APIs only — not a generic Stage builder. Atomicity is the caller's
/// single SaveChanges (Stage create + Competition.AddStage + structure in one unit of work).
/// Does not generate Draw, Schedule, or Matches. Does not seed DrawRules.
/// Rebuild of an already-structured primary stage is same-kind only.
/// </remarks>
public static class ConfigureStructure
{
    /// <summary>
    /// Ensures a primary stage exists, clears prior structure, and builds the intent skeleton.
    /// </summary>
    /// <param name="competition">Owning competition.</param>
    /// <param name="primaryStage">Existing first stage when present; otherwise null.</param>
    /// <param name="intent">Typed format intent.</param>
    /// <param name="clock">Clock for domain events.</param>
    /// <param name="competitionStages">All competition stages (cross-phase progression context).</param>
    /// <param name="drawsByStage">Draws keyed by stage.</param>
    /// <returns>Stage (possibly new) ready for persistence.</returns>
    public static ConfigureStructureResult Execute(
        Competition competition,
        Stage? primaryStage,
        StructureIntent intent,
        IClock clock,
        IReadOnlyList<Stage> competitionStages,
        IReadOnlyDictionary<StageId, StageDraws> drawsByStage)
    {
        ArgumentNullException.ThrowIfNull(competition);
        ArgumentNullException.ThrowIfNull(intent);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(competitionStages);

        if (competition.Status is CompetitionStatus.Running
            or CompetitionStatus.Suspended
            or CompetitionStatus.Completed
            or CompetitionStatus.Archived)
        {
            throw new ApplicationFailureException(
                $"Structure cannot be configured while competition status is '{competition.Status}'.",
                ApplicationErrorCodes.StructureNotMutable);
        }

        var stageCreated = false;
        StructureRebuildImpact? rebuildImpact = null;
        Stage stage;
        if (primaryStage is null)
        {
            if (competition.StageIds.Count > 0)
            {
                throw new ApplicationFailureException(
                    "Competition references stages that were not loaded for ConfigureStructure.",
                    ApplicationErrorCodes.StageNotFound);
            }

            var isClassifying = intent.Format is not StructureFormatKind.Cup;
            stage = Stage.Create(
                competition.Id,
                new StageName(intent.StageName),
                StageRegulation.MaterializeFrom(competition.Regulation, isClassifying),
                DefaultsBinding.AllBound(isClassifying),
                clock);
            competition.AddStage(stage.Id, clock);
            stageCreated = true;
        }
        else
        {
            if (competition.StageIds.Count == 0 || !competition.StageIds[0].Equals(primaryStage.Id))
            {
                throw new ApplicationFailureException(
                    $"Stage '{primaryStage.Id}' is not the primary stage of competition '{competition.Id}'.",
                    ApplicationErrorCodes.StageNotInCompetition);
            }

            if (StructureSkeleton.CountAttachedMatches(primaryStage) > 0)
            {
                throw new ApplicationFailureException(
                    $"Stage '{primaryStage.Id}' cannot be rebuilt while matches are attached.",
                    ApplicationErrorCodes.StructureNotMutable);
            }

            StructureSkeleton.EnsureSameKind(primaryStage, intent.Format);

            if (primaryStage.HasCupShape
                && intent.Format is StructureFormatKind.Cup
                && !intent.IsCupTree)
            {
                throw new ApplicationFailureException(
                    "Cup tree stages require firstRoundConfrontations, roundCount, and thirdPlace on rebuild — bracketSize alone is not allowed.",
                    ApplicationErrorCodes.CupTreeRebuildRequiresShape);
            }

            stage = primaryStage;
            if (!string.Equals(stage.Name.Value, intent.StageName, StringComparison.Ordinal))
            {
                stage.Rename(new StageName(intent.StageName));
            }

            StageStructureEditGuard.EnsureEditable(stage, competition);
            rebuildImpact = StructureSkeleton.Rebuild(
                competition,
                stage,
                drawsByStage.For(stage.Id),
                intent,
                clock,
                competitionStages);
        }

        if (stageCreated)
        {
            StructureSkeleton.Apply(
                competition,
                stage,
                drawsByStage.For(stage.Id),
                intent,
                competition.Regulation.EntryRules,
                competition.Regulation.StandingRules,
                clock,
                [stage]);
        }

        return new ConfigureStructureResult(stage, stageCreated, rebuildImpact);
    }
}
