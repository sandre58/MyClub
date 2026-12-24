// -----------------------------------------------------------------------
// <copyright file="StageMaterializeGuardTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Application.Tests.Common;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.TestKit;
using Xunit;

namespace MyClub.PlayUp.Application.Tests.Stages;

public sealed class StageMaterializeGuardTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 10, 12, 10, 0, 0, TimeSpan.Zero));

    [Fact]
    public void EnsureCupStageMaterializable_allows_registered_cup_tree_when_running()
    {
        var situation = TestCompetition.Create("CupTree", _clock)
            .WithTeams("A", "B", "C", "D", "E", "F", "G", "H")
            .WithStructure(StructureIntent.CupTree(4, 2, false));
        var stage = situation.RequirePrimaryStage();
        var competition = situation.Competition;
        var entries = competition.Entries.Select(entry => entry.Id).ToArray();
        stage.ReplaceManualEntries(entries, _clock);
        for (var i = 0; i < entries.Length; i++)
        {
            stage.ApplyResolvedEntry($"S{i + 1}", entries[i], _clock, ResolutionProvenance.Unverified());
        }

        stage.Prepare(_clock);
        var materialized = MaterializeCupFromOccupiedSlots.Execute(
            competition,
            stage,
            stage.DrawsOf(),
            null,
            [],
            _clock,
            [stage],
            new Dictionary<StageId, StageStandingPenalties>(),
            planEntireRound: true);
        StartStageTestSupport.ExecuteForLoadedMatches(stage, _clock, materialized.CreatedMatches);
        stage.CupShape.Should().NotBeNull();
        stage.Status.Should().Be(StageStatus.Running);

        var act = () => StageMaterializeGuard.EnsureCupStageMaterializable(stage);
        act.Should().NotThrow();
    }

    [Fact]
    public void EnsureCupStageMaterializable_legacy_cup_requires_ready()
    {
        var stage = Stage.Create(
            CompetitionId.New(),
            new StageName("SF"),
            SampleRegulations.Standard(),
            _clock);
        stage.AddRound("SF", null, _clock);
        stage.AddSlot("SF1-A");
        stage.AddSlot("SF1-B");
        stage.SeedEntryRoundBracketPairs();
        var home = EntryId.New();
        var away = EntryId.New();
        stage.ApplyResolvedEntry("SF1-A", home, _clock, ResolutionProvenance.Unverified());
        stage.ApplyResolvedEntry("SF1-B", away, _clock, ResolutionProvenance.Unverified());
        stage.Prepare(_clock);
        stage.Start(_clock, []);
        stage.CupShape.Should().BeNull();

        var act = () => StageMaterializeGuard.EnsureCupStageMaterializable(stage);
        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.StructureNotMutable);
    }

    [Fact]
    public void Materialize_rejects_draft_stage()
    {
        var situation = TestCompetition.Create("M", _clock)
            .WithTeams("A", "B", "C", "D")
            .WithStructure(StructureIntent.Championship());
        var stage = situation.RequirePrimaryStage();

        var act = () => MaterializeMatches.Execute(situation.Competition, stage, stage.DrawsOf(), [], _clock, situation.Stages);
        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.StructureNotMutable);
    }
}
