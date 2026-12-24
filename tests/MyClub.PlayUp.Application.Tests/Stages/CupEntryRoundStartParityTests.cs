// -----------------------------------------------------------------------
// <copyright file="CupEntryRoundStartParityTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Application.Tests.Common;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.TestKit;
using Xunit;

namespace MyClub.PlayUp.Application.Tests.Stages;

/// <summary>
/// Parity: domain <see cref="Stage.Start"/>, <see cref="StartStage.Execute"/>, and
/// <see cref="StageStartReadinessGuard"/>.
/// </summary>
public sealed class CupEntryRoundStartParityTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 12, 7, 11, 0, 0, TimeSpan.Zero));

    [Fact]
    public void Mono_round_empty_entry_slot_rejected_by_domain_execute_and_guard()
    {
        var situation = TestCompetition.Create("mono-empty", _clock)
            .WithTeams(4)
            .WithStructure(StructureIntent.Cup(4));
        var stage = situation.RequirePrimaryStage();
        situation.PreparePrimaryStage();

        AssertRejectedByAllPaths(stage, situation, []);
    }

    [Fact]
    public void Cup_tree_single_round_empty_entry_slot_rejected_by_all_paths()
    {
        var situation = TestCompetition.Create("tree1-empty", _clock)
            .WithTeams(4)
            .WithStructure(StructureIntent.CupTree(2, 1, false));
        var stage = situation.RequirePrimaryStage();
        situation.PreparePrimaryStage();

        AssertRejectedByAllPaths(stage, situation, []);
    }

    [Fact]
    public void Cup_tree_multi_round_empty_entry_slot_rejected_by_all_paths()
    {
        var situation = TestCompetition.Create("tree2-empty", _clock)
            .WithTeams(8)
            .WithStructure(StructureIntent.CupTree(4, 2, false));
        var stage = situation.RequirePrimaryStage();
        situation.PreparePrimaryStage();

        AssertRejectedByAllPaths(stage, situation, []);
    }

    [Fact]
    public void Mono_round_materialized_match_missing_home_rejected_by_all_paths()
    {
        var (stage, situation, snapshots) = CreateMonoRoundWithPartialMaterializedMatch();
        AssertRejectedByAllPaths(stage, situation, snapshots);
    }

    [Fact]
    public void Cup_tree_single_round_materialized_match_missing_participant_rejected_by_all_paths()
    {
        var (stage, situation, snapshots) = CreateCupTreePartialMaterializedMatch(1, 2);
        AssertRejectedByAllPaths(stage, situation, snapshots);
    }

    [Fact]
    public void Cup_tree_multi_round_materialized_match_missing_participant_rejected_by_all_paths()
    {
        var (stage, situation, snapshots) = CreateCupTreePartialMaterializedMatch(2, 4);
        AssertRejectedByAllPaths(stage, situation, snapshots);
    }

    [Fact]
    public void Mono_round_complete_without_materialized_succeeds()
    {
        var situation = TestCompetition.Create("mono-ok-deferred", _clock)
            .WithTeams(4)
            .WithStructure(StructureIntent.Cup(4));
        var stage = situation.RequirePrimaryStage();
        FillAllEntrySlots(stage, situation.Competition, _clock);
        situation.PreparePrimaryStage();

        AssertAcceptedByDomainBlockedByUnmaterialized(stage, situation, []);
    }

    [Fact]
    public void Mono_round_complete_with_materialized_succeeds()
    {
        var situation = TestCompetition.Create("mono-ok-mat", _clock)
            .WithTeams(4)
            .WithStructure(StructureIntent.Cup(4));
        var stage = situation.RequirePrimaryStage();
        FillAllEntrySlots(stage, situation.Competition, _clock);
        situation.PreparePrimaryStage();
        var materialized = MaterializeCupFromOccupiedSlots.Execute(
            situation.Competition,
            stage,
            stage.DrawsOf(),
            null,
            [],
            _clock,
            [stage],
            new Dictionary<StageId, StageStandingPenalties>(),
            planEntireRound: true);
        var snapshots = materialized.CreatedMatches
            .Select(match => new MatchParticipantSnapshot(
                match.Id,
                match.HomeEntryId,
                match.AwayEntryId))
            .ToArray();

        AssertSucceededByAllPaths(
            stage,
            situation,
            snapshots,
            () => StartStageTestSupport.ExecuteForLoadedMatches(stage, _clock, materialized.CreatedMatches));
    }

    [Fact]
    public void Cup_tree_single_round_complete_without_materialized_succeeds()
    {
        var situation = TestCompetition.Create("tree1-ok-deferred", _clock)
            .WithTeams(4)
            .WithStructure(StructureIntent.CupTree(2, 1, false));
        var stage = situation.RequirePrimaryStage();
        FillAllEntrySlots(stage, situation.Competition, _clock);
        situation.PreparePrimaryStage();

        AssertAcceptedByDomainBlockedByUnmaterialized(stage, situation, []);
    }

    [Fact]
    public void Cup_tree_single_round_complete_with_materialized_succeeds()
    {
        var situation = TestCompetition.Create("tree1-ok-mat", _clock)
            .WithTeams(4)
            .WithStructure(StructureIntent.CupTree(2, 1, false));
        var stage = situation.RequirePrimaryStage();
        FillAllEntrySlots(stage, situation.Competition, _clock);
        situation.PreparePrimaryStage();
        var materialized = MaterializeCupFromOccupiedSlots.Execute(
            situation.Competition,
            stage,
            stage.DrawsOf(),
            null,
            [],
            _clock,
            [stage],
            new Dictionary<StageId, StageStandingPenalties>(),
            planEntireRound: true);
        var snapshots = materialized.CreatedMatches
            .Select(match => new MatchParticipantSnapshot(
                match.Id,
                match.HomeEntryId,
                match.AwayEntryId))
            .ToArray();

        AssertSucceededByAllPaths(
            stage,
            situation,
            snapshots,
            () => StartStageTestSupport.ExecuteForLoadedMatches(stage, _clock, materialized.CreatedMatches));
    }

    [Fact]
    public void Cup_tree_multi_round_complete_with_deferred_entry_matches_succeeds()
    {
        var situation = TestCompetition.Create("tree-deferred", _clock)
            .WithTeams(8)
            .WithStructure(StructureIntent.CupTree(4, 2, false));
        var stage = situation.RequirePrimaryStage();
        FillAllEntrySlots(stage, situation.Competition, _clock);
        situation.PreparePrimaryStage();

        AssertAcceptedByDomainBlockedByUnmaterialized(stage, situation, []);
    }

    [Fact]
    public void Cup_tree_multi_round_complete_with_materialized_entry_matches_succeeds()
    {
        var situation = TestCompetition.Create("tree2-ok-mat", _clock)
            .WithTeams(8)
            .WithStructure(StructureIntent.CupTree(4, 2, false));
        var stage = situation.RequirePrimaryStage();
        FillAllEntrySlots(stage, situation.Competition, _clock);
        situation.PreparePrimaryStage();
        var materialized = MaterializeCupFromOccupiedSlots.Execute(
            situation.Competition,
            stage,
            stage.DrawsOf(),
            null,
            [],
            _clock,
            [stage],
            new Dictionary<StageId, StageStandingPenalties>(),
            planEntireRound: true);
        var snapshots = materialized.CreatedMatches
            .Select(match => new MatchParticipantSnapshot(
                match.Id,
                match.HomeEntryId,
                match.AwayEntryId))
            .ToArray();

        AssertSucceededByAllPaths(
            stage,
            situation,
            snapshots,
            () => StartStageTestSupport.ExecuteForLoadedMatches(stage, _clock, materialized.CreatedMatches));
    }

    private static void FillAllEntrySlots(
        Stage stage,
        Competition competition,
        IClock clock)
    {
        var entries = competition.Entries.Select(entry => entry.Id).ToArray();
        stage.ReplaceManualEntries(entries, clock);
        var entryIndex = 0;
        foreach (var pair in CupEntryRoundStartRules.ResolveEntryRoundPairs(stage))
        {
            stage.ApplyResolvedEntry(pair.SlotAKey, entries[entryIndex++], clock, ResolutionProvenance.Unverified());
            stage.ApplyResolvedEntry(pair.SlotBKey, entries[entryIndex++], clock, ResolutionProvenance.Unverified());
        }
    }

    private static List<MatchSummaryRow> ToSummaryRows(
        Stage stage,
        IReadOnlyList<MatchParticipantSnapshot> snapshots) =>
    [
        .. snapshots
            .Select(snapshot => new MatchSummaryRow(
                snapshot.MatchId,
                stage.Id,
                MatchStatus.Scheduled,
                snapshot.HomeEntryId,
                snapshot.AwayEntryId,
                null))
    ];

    private static void AssertEntryRoundStartGuardClear(
        Stage stage,
        TestCompetition situation,
        IReadOnlyList<MatchSummaryRow> summaries,
        IReadOnlyList<MatchParticipantSnapshot> snapshots)
    {
        CupEntryRoundStartRules.EnsureEntryRoundReady(stage, snapshots);
        StageStartReadinessGuard.TryGetDisabledReasonCode(
                stage,
                stage.DrawsOf(),
                situation.Competition,
                summaries,
                situation.Stages,
                new Dictionary<StageId, StageStandingPenalties>())
            .Should()
            .NotBe(StageStartReadinessGuard.DisabledIncompleteEntryRound);
    }

    private static void AssertSucceededByAllPaths(
        Stage stage,
        TestCompetition situation,
        IReadOnlyList<MatchParticipantSnapshot> snapshots,
        Action executeStart)
    {
        var summaries = ToSummaryRows(stage, snapshots);
        AssertEntryRoundStartGuardClear(stage, situation, summaries, snapshots);
        var actGuard = () => StageStartReadinessGuard.EnsureReadyToStart(
            stage,
            stage.DrawsOf(),
            situation.Competition,
            summaries,
            situation.Stages,
            new Dictionary<StageId, StageStandingPenalties>());
        actGuard.Should().NotThrow();

        executeStart();
        stage.Status.Should().Be(StageStatus.Running);
    }

    private void AssertAcceptedByDomainBlockedByUnmaterialized(
        Stage stage,
        TestCompetition situation,
        IReadOnlyList<MatchParticipantSnapshot> snapshots)
    {
        var summaries = ToSummaryRows(stage, snapshots);
        AssertEntryRoundStartGuardClear(stage, situation, summaries, snapshots);
        var actGuard = () => StageStartReadinessGuard.EnsureReadyToStart(
            stage,
            stage.DrawsOf(),
            situation.Competition,
            summaries,
            situation.Stages,
            new Dictionary<StageId, StageStandingPenalties>());
        actGuard.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.StartBlockedUnmaterialized);

        StartStage.Execute(stage, _clock, snapshots);
        stage.Status.Should().Be(StageStatus.Running);
    }

    private void AssertRejectedByAllPaths(
        Stage stage,
        TestCompetition situation,
        IReadOnlyList<MatchParticipantSnapshot> snapshots)
    {
        var actDomain = () => StartStage.Execute(stage, _clock, snapshots);
        actDomain.Should().Throw<DomainException>()
            .Which.Code.Should().Be(StageErrorCodes.NotReady);

        var summaries = snapshots
            .Select(snapshot => new MatchSummaryRow(
                snapshot.MatchId,
                stage.Id,
                MatchStatus.Scheduled,
                snapshot.HomeEntryId,
                snapshot.AwayEntryId,
                null))
            .ToArray();

        var actGuard = () => StageStartReadinessGuard.EnsureReadyToStart(
            stage,
            stage.DrawsOf(),
            situation.Competition,
            summaries,
            situation.Stages,
            new Dictionary<StageId, StageStandingPenalties>());
        actGuard.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.StartBlockedIncompleteEntryRound);
    }

    private (Stage Stage, TestCompetition Situation, IReadOnlyList<MatchParticipantSnapshot> Snapshots)
        CreateMonoRoundWithPartialMaterializedMatch()
    {
        var situation = TestCompetition.Create("mono-partial", _clock)
            .WithTeams(4)
            .WithStructure(StructureIntent.Cup(4));
        var stage = situation.RequirePrimaryStage();
        FillAllEntrySlots(stage, situation.Competition, _clock);
        var pair = stage.BracketPairs[0];
        var fixture = stage.AddFixture(stage.Rounds[0].Id, _clock, pair.SlotAKey, pair.SlotBKey, pair.PairKey);
        var away = stage.FindSlot(pair.SlotBKey)!.EntryId!.Value;
        var match = Match.Create(situation.Competition.Id, stage.Id, null, away, _clock);
        stage.AttachMatch(fixture.Id, match.Id, 1, _clock);
        situation.PreparePrimaryStage();
        var snapshots = new[] { new MatchParticipantSnapshot(match.Id, null, away) };
        return (stage, situation, snapshots);
    }

    private (Stage Stage, TestCompetition Situation, IReadOnlyList<MatchParticipantSnapshot> Snapshots)
        CreateCupTreePartialMaterializedMatch(int roundCount, int confrontations)
    {
        var teamCount = confrontations * 2;
        var situation = TestCompetition.Create("tree-partial", _clock)
            .WithTeams(teamCount)
            .WithStructure(StructureIntent.CupTree(confrontations, roundCount, false));
        var stage = situation.RequirePrimaryStage();
        FillAllEntrySlots(stage, situation.Competition, _clock);
        var pair = CupBracketPairSelection.EntryRoundPairs(stage)[0];
        var entryRound = stage.Rounds.Single(round => round.CupTreeRoundNumber == 1);
        var fixture = stage.AddFixture(entryRound.Id, _clock, pair.SlotAKey, pair.SlotBKey, pair.PairKey);
        var away = stage.FindSlot(pair.SlotBKey)!.EntryId!.Value;
        var match = Match.Create(situation.Competition.Id, stage.Id, null, away, _clock);
        stage.AttachMatch(fixture.Id, match.Id, 1, _clock);
        situation.PreparePrimaryStage();
        var snapshots = new[] { new MatchParticipantSnapshot(match.Id, null, away) };
        return (stage, situation, snapshots);
    }
}
