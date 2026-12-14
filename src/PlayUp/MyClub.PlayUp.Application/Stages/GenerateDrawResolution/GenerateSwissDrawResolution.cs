// -----------------------------------------------------------------------
// <copyright file="GenerateSwissDrawResolution.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Security.Cryptography;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Stages;

/// <summary>
/// Generates a complete random Swiss round 1 draw resolution.
/// </summary>
public static class GenerateSwissDrawResolution
{
    /// <summary>
    /// Shuffles the photographed entry list, records seed and origin, and stores case assignments.
    /// </summary>
    public static DrawGenerationResult Execute(
        Competition competition,
        Stage stage,
        DrawId drawId,
        IClock clock,
        IReadOnlyList<Stage> competitionStages,
        int? seed = null,
        IRandomSource? randomSource = null,
        IReadOnlyList<Match>? stageMatches = null)
    {
        ArgumentNullException.ThrowIfNull(competition);
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(competitionStages);
        StructureOperationalExitEditGuard.Ensure(stage, stageMatches, "Draw");

        var draw = stage.GetDraw(drawId);
        var requiresFreshLine = draw.Resolution.State == DrawResolutionState.Resolved;

        if (draw.Kind != DrawResolutionKind.Swiss)
        {
            throw new ApplicationFailureException(
                "GenerateSwissDrawResolution requires a Swiss draw.",
                ApplicationErrorCodes.DrawGenerationFailure);
        }

        if (draw.Inputs is null)
        {
            throw new ApplicationFailureException(
                $"Draw '{draw.Id}' requires configured inputs before generation.",
                ApplicationErrorCodes.DrawGenerationFailure);
        }

        if (SwissRoundOneDrawConsumption.HasRoundOneMaterialization(stage))
        {
            throw new ApplicationFailureException(
                "Swiss round 1 draw cannot be regenerated while round 1 exists.",
                ApplicationErrorCodes.SwissRoundOneDrawConsumed);
        }

        if (!SwissRoundOneDrawSupport.DrawEntrySetMatchesActiveRoster(draw, competition, stage, competitionStages))
        {
            throw new ApplicationFailureException(
                "Swiss draw is obsolete for consumption on this stage.",
                ApplicationErrorCodes.DrawObsoleteForConsumption);
        }

        if (requiresFreshLine)
        {
            draw = SwissDrawLineSupport.ReplaceWithFreshSwissDraftLine(
                stage,
                competition,
                competitionStages,
                clock,
                stageMatches);
            drawId = draw.Id;
        }

        if (draw.Inputs is null)
        {
            throw new ApplicationFailureException(
                $"Draw '{draw.Id}' requires configured inputs before generation.",
                ApplicationErrorCodes.DrawGenerationFailure);
        }

        var resolvedSeed = seed ?? RandomNumberGenerator.GetInt32(int.MinValue, int.MaxValue);
        randomSource ??= new SeededRandomSource(resolvedSeed);
        var (cases, metadata) = SwissDrawGenerator.GenerateRandom(
            draw.Inputs.Entries,
            randomSource,
            resolvedSeed,
            clock.UtcNow);
        var resolution = DrawResolution.ResolvedSwiss(cases, metadata);
        stage.RecordDrawResolution(drawId, resolution, clock);
        return DrawGenerationResult.Resolved(resolution, []);
    }
}
