// -----------------------------------------------------------------------
// <copyright file="SeedLifecycle.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Development.Runtime;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.TestKit;

namespace MyClub.PlayUp.Development.Orchestration;

/// <summary>
/// Seeds prepare / start / progress / complete lifecycle for development scenarios.
/// </summary>
internal static class SeedLifecycle
{
    public static void PrepareAndStart(
        ScenarioContext context,
        Competition competition,
        Stage stage,
        IReadOnlyList<Stage> competitionStages,
        IReadOnlyList<Match> stageMatches)
    {
        ArgumentNullException.ThrowIfNull(stageMatches);
        StageMaterializationTestSupport.EnsureReadyForMaterialize(
            competition,
            stage,
            competitionStages,
            context.Clock);
        PrepareCompetition.Execute(competition, context.Clock);
        StartStage.ExecuteForLoadedMatches(stage, context.Clock, stageMatches);
        StartCompetition.Execute(competition, context.Clock);
    }

    /// <summary>
    /// Prepares and starts a stage without transitioning the competition (keeps Draft for later Prepare).
    /// </summary>
    public static void PrepareAndStartStageOnly(
        ScenarioContext context,
        Competition competition,
        Stage stage,
        IReadOnlyList<Stage> competitionStages,
        IReadOnlyList<Match> stageMatches)
    {
        ArgumentNullException.ThrowIfNull(stageMatches);
        StageMaterializationTestSupport.EnsureReadyForMaterialize(
            competition,
            stage,
            competitionStages,
            context.Clock);
        StartStage.ExecuteForLoadedMatches(stage, context.Clock, stageMatches);
    }

    /// <summary>
    /// Transitions stage + competition to Ready without starting.
    /// </summary>
    public static void PrepareOnly(
        ScenarioContext context,
        Competition competition,
        Stage stage,
        IReadOnlyList<Stage> competitionStages)
    {
        StageMaterializationTestSupport.EnsureReadyForMaterialize(
            competition,
            stage,
            competitionStages,
            context.Clock);
        PrepareCompetition.Execute(competition, context.Clock);
    }

    public static void CompleteRunning(ScenarioContext context, Competition competition, Stage stage) =>
        CompleteAllRunning(context, competition, [stage]);

    /// <summary>
    /// Completes every Running/Suspended stage, then the competition (Normal).
    /// </summary>
    public static void CompleteAllRunning(
        ScenarioContext context,
        Competition competition,
        IEnumerable<Stage> stages)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(competition);
        ArgumentNullException.ThrowIfNull(stages);

        foreach (var stage in stages)
        {
            if (stage.Status is StageStatus.Running or StageStatus.Suspended)
            {
                stage.Complete(context.Clock);
            }
        }

        competition.Complete(CompletionMode.Normal, context.Clock);
    }

    internal static void ApplyStructuredLifecycle(
        ScenarioContext context,
        Competition competition,
        Stage stage,
        IReadOnlyList<Match> matches,
        StructuredSeedLifecycle lifecycle)
    {
        switch (lifecycle)
        {
            case StructuredSeedLifecycle.Ready:
                PrepareOnly(context, competition, stage, [stage]);
                return;
            case StructuredSeedLifecycle.Suspended:
                PrepareAndStart(context, competition, stage, [stage], matches);
                ApplyProgress(context, competition, stage, matches, SeedProgress.Running);
                stage.Suspend(context.Clock);
                competition.Suspend(context.Clock);
                return;
            case StructuredSeedLifecycle.Archived:
                PrepareAndStart(context, competition, stage, [stage], matches);
                ApplyProgress(context, competition, stage, matches, SeedProgress.Finished);
                competition.Archive(context.Clock);
                return;
            case StructuredSeedLifecycle.Progressive:
                PrepareAndStart(context, competition, stage, [stage], matches);
                ApplyProgress(context, competition, stage, matches, context.Progress);
                return;
            default:
                throw new InvalidOperationException($"Unsupported structured lifecycle '{lifecycle}'.");
        }
    }

    internal static void ApplyStructuredLifecycleSwiss(
        ScenarioContext context,
        Competition competition,
        Stage stage,
        StructuredSeedLifecycle lifecycle)
    {
        switch (lifecycle)
        {
            case StructuredSeedLifecycle.Ready:
                PrepareOnly(context, competition, stage, [stage]);
                return;
            case StructuredSeedLifecycle.Suspended:
                ApplySwissProgress(
                    context,
                    competition,
                    stage,
                    SeedProgress.Running,
                    StartSwissFromCases(context, competition, stage));
                stage.Suspend(context.Clock);
                competition.Suspend(context.Clock);
                return;
            case StructuredSeedLifecycle.Archived:
                ApplySwissProgress(
                    context,
                    competition,
                    stage,
                    SeedProgress.Finished,
                    StartSwissFromCases(context, competition, stage));
                competition.Archive(context.Clock);
                return;
            case StructuredSeedLifecycle.Progressive:
                ApplySwissProgress(
                    context,
                    competition,
                    stage,
                    context.Progress,
                    StartSwissFromCases(context, competition, stage));
                return;
            default:
                throw new InvalidOperationException($"Unsupported structured lifecycle '{lifecycle}'.");
        }
    }

    public static void ApplyProgress(
        ScenarioContext context,
        Competition competition,
        Stage stage,
        IReadOnlyList<Match> matches,
        SeedProgress progress)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(competition);
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(matches);

        switch (progress)
        {
            case SeedProgress.Prepared:
                ScenarioOrchestration.PlayMatches(context, competition, matches, count: 0);
                return;
            case SeedProgress.Running:
                ScenarioOrchestration.PlayMatches(context, competition, matches, count: matches.Count / 2);
                return;
            case SeedProgress.Finished:
                ScenarioOrchestration.PlayMatches(context, competition, matches, count: matches.Count);
                CompleteRunning(context, competition, stage);
                return;
            default:
                throw new InvalidOperationException($"Unsupported seed progress '{progress}'.");
        }
    }

    /// <summary>
    /// Swiss progress after round 1 matches exist. Later rounds still use GenerateNextRound.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item><c>prepared</c> — Running, round 1 created from cases and unplayed.</item>
    /// <item><c>running</c> — round 1 finished + round 2 generated, half played (awaiting results).</item>
    /// <item><c>finished</c> — all planned rounds generated and finished; competition Completed.</item>
    /// </list>
    /// </remarks>
    public static void ApplySwissProgress(
        ScenarioContext context,
        Competition competition,
        Stage stage,
        SeedProgress progress,
        IReadOnlyList<Match> roundOneMatches)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(competition);
        ArgumentNullException.ThrowIfNull(stage);
        if (!stage.IsSwiss || stage.SwissSettings is null)
        {
            throw new InvalidOperationException("ApplySwissProgress requires a Swiss stage with SwissSettings.");
        }

        var planned = stage.SwissSettings.RoundCount;
        var allMatches = new List<Match>();

        switch (progress)
        {
            case SeedProgress.Prepared:
                return;
            case SeedProgress.Running:
                {
                    var round1 = roundOneMatches.ToList();
                    ScenarioOrchestration.PlayMatches(context, competition, round1, count: round1.Count);
                    allMatches.AddRange(round1);
                    var round2 = GenerateSwissRound(context, competition, stage, allMatches);
                    ScenarioOrchestration.PlayMatches(context, competition, round2, count: Math.Max(1, round2.Count / 2));
                    return;
                }

            case SeedProgress.Finished:
                {
                    var round1 = roundOneMatches.ToList();
                    ScenarioOrchestration.PlayMatches(context, competition, round1, count: round1.Count);
                    allMatches.AddRange(round1);
                    for (var round = 2; round <= planned; round++)
                    {
                        var created = GenerateSwissRound(context, competition, stage, allMatches);
                        ScenarioOrchestration.PlayMatches(context, competition, created, count: created.Count);
                    }

                    CompleteRunning(context, competition, stage);
                    return;
                }

            default:
                throw new InvalidOperationException($"Unsupported seed progress '{progress}'.");
        }
    }

    private static IReadOnlyList<Match> StartSwissFromCases(
        ScenarioContext context,
        Competition competition,
        Stage stage)
    {
        PlaceSwissEntriesOnCases(stage);
        PrepareOnly(context, competition, stage, [stage]);
        var round1 = MaterializeSwissRoundOne(context, competition, stage);
        StartStage.ExecuteForLoadedMatches(stage, context.Clock, round1);
        StartCompetition.Execute(competition, context.Clock);
        return round1;
    }

    private static void PlaceSwissEntriesOnCases(Stage stage)
    {
        var slots = stage.Slots
            .OrderBy(slot => int.Parse(slot.SlotKey[1..], System.Globalization.CultureInfo.InvariantCulture))
            .ToArray();
        var entries = stage.CompositionEntries.Select(entry => entry.EntryId).ToArray();
        var count = Math.Min(slots.Length, entries.Length);
        for (var index = 0; index < count; index++)
        {
            stage.AssignEntryToSlot(slots[index].SlotKey, entries[index], [stage]);
        }
    }

    private static IReadOnlyList<Match> MaterializeSwissRoundOne(
        ScenarioContext context,
        Competition competition,
        Stage stage)
    {
        var result = MaterializeCupFromOccupiedSlots.Execute(
            competition,
            stage,
            pairKeys: null,
            existingMatches: [],
            context.Clock,
            competitionStages: [stage],
            planEntireRound: true);
        foreach (var match in result.CreatedMatches)
        {
            context.Matches.Add(match);
        }

        MatchEnrichment.ApplyKickoffs(context, competition, stage, result.CreatedMatches);
        return result.CreatedMatches;
    }

    internal static IReadOnlyList<Match> GenerateSwissRound(
        ScenarioContext context,
        Competition competition,
        Stage stage,
        List<Match> accumulated)
    {
        var result = GenerateNextRound.Execute(competition, stage, accumulated, context.Clock, [stage]);
        foreach (var match in result.CreatedMatches)
        {
            context.Matches.Add(match);
            accumulated.Add(match);
        }

        MatchEnrichment.ApplyKickoffs(context, competition, stage, result.CreatedMatches);
        return result.CreatedMatches;
    }

    internal static void PrepareAndStartStage(
        ScenarioContext context,
        Competition competition,
        Stage stage,
        IReadOnlyList<Stage> competitionStages,
        IReadOnlyList<Match> stageMatches)
    {
        ArgumentNullException.ThrowIfNull(stageMatches);
        StageMaterializationTestSupport.EnsureReadyForMaterialize(
            competition,
            stage,
            competitionStages,
            context.Clock);
        StartStage.ExecuteForLoadedMatches(stage, context.Clock, stageMatches);
    }

    /// <summary>
    /// Registers materialized matches on the situation so Start can pass participant snapshots.
    /// </summary>
    internal static void RegisterMaterializedMatches(
        TestCompetition situation,
        IEnumerable<Match> matches)
    {
        ArgumentNullException.ThrowIfNull(situation);
        ArgumentNullException.ThrowIfNull(matches);
        foreach (var match in matches)
        {
            situation.TrackMatch(match);
        }
    }
}
