// -----------------------------------------------------------------------
// <copyright file="ApplyFromDestination850RecetteChecks.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Development.Scenarios;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Development.Tests;

/// <summary>
/// Structure and overview reads for <c>apply-from-destination-850-recette</c> competitions.
/// </summary>
internal static class ApplyFromDestination850RecetteChecks
{
    public static readonly string[] Names =
    [
        ApplyFromDestination850RecetteNames.QualWaitingOneMatch,
        ApplyFromDestination850RecetteNames.QualBannerApplicable,
        ApplyFromDestination850RecetteNames.ProgressionOverviewEntry,
        ApplyFromDestination850RecetteNames.ProgressionDestinationEntry,
        ApplyFromDestination850RecetteNames.CupInternalAdvance
    ];

    public static void Check(
        Competition competition,
        IReadOnlyList<Stage> stages,
        IReadOnlyDictionary<StageId, StageDraws> drawsByStage,
        IReadOnlyList<Match> matches)
    {
        var summaries = matches.GroupBy(match => match.StageId).ToDictionary(
            group => group.Key,
            group => (IReadOnlyList<MatchSummaryRow>)[
                .. group.Select(match => new MatchSummaryRow(
                    match.Id,
                    match.StageId,
                    match.Status,
                    match.HomeEntryId,
                    match.AwayEntryId,
                    match.Result,
                    match.HasObservedLive))
            ]);
        var matchesByStage = summaries.Keys.ToDictionary(
            id => id,
            id => (IReadOnlyList<Match>)matches.Where(match => match.StageId.Equals(id)).ToArray());
        var structure = StructureViewAssembler.Assemble(
            competition,
            stages,
            drawsByStage,
            new Dictionary<StageId, StageStandingPenalties>(),
            matchSummariesByStage: summaries);
        var overview = OverviewAssembler.Assemble(
            competition,
            stages,
            drawsByStage,
            matchesByStage,
            new Dictionary<StageId, StageSchedule>(),
            new Dictionary<StageId, StageStandingPenalties>());

        switch (competition.Name.Value)
        {
            case ApplyFromDestination850RecetteNames.QualWaitingOneMatch:
                var koWaiting = Hub(structure, "élimination");
                koWaiting.ApplicableQualificationSources.Should().BeNullOrEmpty();
                var groupsWaiting = Hub(structure, "groupes");
                groupsWaiting.MatchdayCount.Should().BeGreaterThan(0);
                matches.Count(match => match.StageId.Value == groupsWaiting.StageId)
                    .Should()
                    .BeGreaterThan(
                        matches.Count(match =>
                            match.StageId.Value == groupsWaiting.StageId && match.Status == MatchStatus.Finished));
                break;
            case ApplyFromDestination850RecetteNames.QualBannerApplicable:
                var semiApplicable = Hub(structure, "Demi-finale");
                semiApplicable.ApplicableQualificationSources.Should().ContainSingle();
                semiApplicable.BlockedInboundSources.Should().BeNullOrEmpty();
                break;
            case ApplyFromDestination850RecetteNames.ProgressionOverviewEntry:
            case ApplyFromDestination850RecetteNames.ProgressionDestinationEntry:
                var semiProg = Hub(structure, "Demi-finale");
                semiProg.ApplicableProgressionSources.Should().ContainSingle()
                    .Which.FixtureIds.Should().HaveCount(4);
                semiProg.ApplicableProgressionSources!.Single().AlsoAppliesToStageNames.Should()
                    .Contain(name => name.Contains("Repêchage", StringComparison.Ordinal));
                overview.AvailableActions.Should().Contain(action => action.Code == OverviewAssembler.ActionApplyProgression);
                break;
            case ApplyFromDestination850RecetteNames.CupInternalAdvance:
                var cupStage = structure.Stages.Single(stage => stage.Name.Contains("Coupe", StringComparison.Ordinal));
                cupStage.Status.Should().Be(StageStatus.Running);
                matches.Should().NotBeEmpty();
                matches.Count(match => match.Status == MatchStatus.Finished).Should().BeGreaterThanOrEqualTo(4);
                break;
            default:
                throw new InvalidOperationException($"Unexpected competition '{competition.Name.Value}'.");
        }
    }

    private static StructureStageHubSummaryDto Hub(StructureViewDto view, string stageNamePart) =>
        view.Stages.Single(stage => stage.Name.Contains(stageNamePart, StringComparison.OrdinalIgnoreCase));
}
