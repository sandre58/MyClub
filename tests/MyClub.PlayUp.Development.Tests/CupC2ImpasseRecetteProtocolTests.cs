// -----------------------------------------------------------------------
// <copyright file="CupC2ImpasseRecetteProtocolTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using MyClub.PlayUp.Application;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Pipeline;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Development.Runtime;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.TestKit;
using Xunit;

namespace MyClub.PlayUp.Development.Tests;

/// <summary>
/// Executable recette for Cup impasse Start guards.
/// <see cref="C2_A3_at_one_of_two_without_manual_assign_start_blocked_as_incomplete_entry_roundAsync"/>,
/// <see cref="C2_A5_after_all_eligible_materialized_start_still_blocked_incomplete_entry_roundAsync"/>.
/// Manual assign before Start at 1/2 is out of scope for this protocol.
/// </summary>
[Collection("DevelopmentPostgres")]
[Trait("Category", "Integration")]
public sealed class CupC2ImpasseRecetteProtocolTests(DevelopmentPostgresFixture fixture)
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 10, 17, 19, 0, 0, TimeSpan.Zero));

    [Fact]
    public async Task C2_A3_at_one_of_two_without_manual_assign_start_blocked_as_incomplete_entry_roundAsync()
    {
        var scope = await OpenRecetteCupScopeAsync("RECETTE C2");
        await using var _ = scope;
        var (competition, stage, hub, _) = scope;
        EnsureRecetteCupReady(competition, stage);

        hub.Materialize!.MaterializedCount.Should().Be(1);
        hub.Materialize.DeterminedCount.Should().Be(2);
        hub.Materialize.EligibleCount.Should().Be(3);

        // No manual assign before Start. The incomplete-entry-round guard runs before the production-gap check on this seed.
        hub.Lifecycle!.Transition.DisabledReasonCode.Should()
            .Be(StructureStageLifecycleAssembler.DisabledIncompleteEntryRound);
        hub.PresentedIssueCodes.Should().Contain(
            StructureStageLifecycleAssembler.DisabledIncompleteEntryRound);
        hub.PresentedIssueCodes.Should().NotContain(
            StructureStageLifecycleAssembler.DisabledUnmaterializedConfrontations);

        var unitOfWorkForStart = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        unitOfWorkForStart.ClearTrackedChanges();
        var executor = scope.ServiceProvider.GetRequiredService<UseCaseExecutor>();
        var startAct = async () => await executor.StartStageAsync(stage.Id);
        (await startAct.Should().ThrowAsync<ApplicationFailureException>())
            .Which.Code.Should().Be(ApplicationErrorCodes.StartBlockedIncompleteEntryRound);
    }

    [Fact]
    public async Task C2_A5_after_all_eligible_materialized_start_still_blocked_incomplete_entry_roundAsync()
    {
        var scope = await OpenRecetteCupScopeAsync("RECETTE C2");
        await using var _ = scope;
        var (competition, stage, hub, matches) = scope;
        EnsureRecetteCupReady(competition, stage);

        hub.Should().NotBeNull();

        var materializeSecond = MaterializeCupFromOccupiedSlots.Execute(
            competition,
            stage,
            scope.DrawsByStage.For(stage.Id),
            null,
            matches,
            _clock,
            [stage],
            new Dictionary<StageId, StageStandingPenalties>(),
            planEntireRound: true);
        materializeSecond.CreatedMatches.Should().HaveCount(3);
        foreach (var created in materializeSecond.CreatedMatches)
        {
            scope.MatchRepository.Add(created);
        }

        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        await unitOfWork.SaveChangesAsync();
        matches = await scope.ReloadMatchesAsync();
        hub = AssembleHub(competition, [stage], scope.DrawsByStage, matches);

        hub.Materialize!.MaterializedCount.Should().Be(4);
        hub.Materialize.DeterminedCount.Should().Be(2);
        hub.Materialize.EligibleCount.Should().Be(0);
        hub.Materialize.Confrontations.Count(row => !row.Determined).Should().Be(2);

        hub.Lifecycle!.Transition.Enabled.Should().BeFalse();
        hub.Lifecycle.Transition.DisabledReasonCode.Should()
            .Be(StructureStageLifecycleAssembler.DisabledIncompleteEntryRound);
        hub.PresentedIssueCodes.Should().Contain(
            StructureStageLifecycleAssembler.DisabledIncompleteEntryRound);
        hub.PresentedIssueCodes.Should().NotContain(
            StructureStageLifecycleAssembler.DisabledUnmaterializedConfrontations);

        unitOfWork.ClearTrackedChanges();
        var executor = scope.ServiceProvider.GetRequiredService<UseCaseExecutor>();
        var startAct = async () => await executor.StartStageAsync(stage.Id);
        (await startAct.Should().ThrowAsync<ApplicationFailureException>())
            .Which.Code.Should().Be(ApplicationErrorCodes.StartBlockedIncompleteEntryRound);
        stage.Status.Should().Be(StageStatus.Ready);
    }

    private static StructureStageHubSummaryDto AssembleHub(
        Competition competition,
        IReadOnlyList<Stage> stages,
        IReadOnlyDictionary<StageId, StageDraws> drawsByStage,
        IReadOnlyList<Match> matches)
    {
        var stage = stages[0];
        var rows = matches
            .Select(match => new MatchSummaryRow(
                match.Id,
                match.StageId,
                match.Status,
                match.HomeEntryId,
                match.AwayEntryId,
                match.Result,
                match.HasObservedLive))
            .ToArray();
        var view = StructureViewAssembler.Assemble(
            competition,
            stages,
            drawsByStage,
            new Dictionary<StageId, StageStandingPenalties>(),
            matchSummariesByStage: new Dictionary<StageId, IReadOnlyList<MatchSummaryRow>> { [stage.Id] = rows });
        return view.Stages.Single(s => s.StageId == stage.Id.Value);
    }

    private void EnsureRecetteCupReady(Competition competition, Stage stage)
    {
        StageMaterializationTestSupport.EnsureReadyForMaterialize(competition, stage, new Dictionary<StageId, StageDraws>(), [stage], _clock);
        PrepareCompetition.Execute(competition, _clock);
        stage.Status.Should().Be(StageStatus.Ready);
    }

    private async Task<RecetteCupScope> OpenRecetteCupScopeAsync(string namePrefix)
    {
        await fixture.ResetAndRunAsync([SeedSpec.Parse("structure-materialize-recette")]);

        var scope = fixture.Services.CreateScope();
        var competitions = scope.ServiceProvider.GetRequiredService<ICompetitionRepository>();
        var stages = scope.ServiceProvider.GetRequiredService<IStageRepository>();
        var matches = scope.ServiceProvider.GetRequiredService<IMatchRepository>();

        var summary = (await competitions.ListAsync())
            .Should()
            .ContainSingle(c => c.Name.Value.StartsWith(namePrefix, StringComparison.Ordinal))
            .Subject;
        var competition = (await competitions.GetByIdForUpdateAsync(summary.Id))!;
        var stage = (await stages.GetByIdsForUpdateAsync(competition.StageIds)).Single();
        var matchList = await matches.ListByStageForUpdateAsync(stage.Id);
        var drawsByStage = await scope.LoadDrawsAsync([stage]);
        var hub = AssembleHub(competition, [stage], drawsByStage, matchList);
        return new RecetteCupScope(scope, competition, stage, drawsByStage, hub, matchList, matches);
    }

    private sealed class RecetteCupScope(
        IServiceScope scope,
        Competition competition,
        Stage stage,
        IReadOnlyDictionary<StageId, StageDraws> drawsByStage,
        StructureStageHubSummaryDto hub,
        IReadOnlyList<Match> matches,
        IMatchRepository matchRepository) : IAsyncDisposable
    {
        private readonly StageId _stageId = stage.Id;

        public Competition Competition { get; } = competition;
        public Stage Stage { get; } = stage;
        public IReadOnlyDictionary<StageId, StageDraws> DrawsByStage { get; } = drawsByStage;
        public StructureStageHubSummaryDto Hub { get; } = hub;
        public IReadOnlyList<Match> Matches { get; } = matches;
        public IServiceProvider ServiceProvider { get; } = scope.ServiceProvider;
        public IMatchRepository MatchRepository => matchRepository;

        public ValueTask DisposeAsync()
        {
            scope.Dispose();
            return ValueTask.CompletedTask;
        }

        public void Deconstruct(
            out Competition competition,
            out Stage stage,
            out StructureStageHubSummaryDto hub,
            out IReadOnlyList<Match> matches)
        {
            competition = Competition;
            stage = Stage;
            hub = Hub;
            matches = Matches;
        }

        public async Task<IReadOnlyList<Match>> ReloadMatchesAsync() =>
            await matchRepository.ListByStageForUpdateAsync(_stageId);
    }
}
