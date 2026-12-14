// -----------------------------------------------------------------------
// <copyright file="SwissRoundOneDrawTestSupport.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.TestKit;

/// <summary>
/// Creates and publishes a Swiss round 1 draw for tests and development seeds.
/// </summary>
public static class SwissRoundOneDrawTestSupport
{
    /// <summary>
    /// Creates, generates, and publishes a random Swiss round 1 draw for the stage roster.
    /// </summary>
    public static Draw CreateDraftRandomDraw(
        Competition competition,
        Stage stage,
        IReadOnlyList<Stage> competitionStages,
        IClock clock,
        int seed = 1)
    {
        ArgumentNullException.ThrowIfNull(competition);
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(competitionStages);
        ArgumentNullException.ThrowIfNull(clock);

        var entries = stage.CompositionEntries
            .Select(compositionEntry => compositionEntry.EntryId)
            .Where(entryId => competition.Entries
                .FirstOrDefault(candidate => candidate.Id.Equals(entryId))
                ?.Status == EntryStatus.Active)
            .ToList();
        var draw = CreateDraw.Execute(stage, DrawResolutionKind.Swiss, clock, competitionStages);
        ConfigureDrawInputs.Execute(stage, draw.Id, DrawInputs.ForSwiss(entries), competitionStages);
        GenerateSwissDrawResolution.Execute(competition, stage, draw.Id, clock, competitionStages, seed);
        return stage.Draws.Single(candidate =>
            candidate is { Kind: DrawResolutionKind.Swiss, Status: DrawStatus.Draft });
    }

    /// <summary>
    /// Creates, generates, and publishes a random Swiss round 1 draw for the stage roster.
    /// </summary>
    public static Draw CreatePublishRandomDraw(
        Competition competition,
        Stage stage,
        IReadOnlyList<Stage> competitionStages,
        IClock clock,
        int seed = 1)
    {
        ArgumentNullException.ThrowIfNull(competition);
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(competitionStages);
        ArgumentNullException.ThrowIfNull(clock);

        var draw = CreateDraftRandomDraw(competition, stage, competitionStages, clock, seed);
        PublishDraw.Execute(stage, draw.Id, clock, competition: competition, competitionStages: competitionStages);
        return stage.GetDraw(draw.Id);
    }
}
