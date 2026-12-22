// -----------------------------------------------------------------------
// <copyright file="ThinAuthoringTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Application.Tests.Common;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.TestKit;
using Xunit;

namespace MyClub.PlayUp.Application.Tests.Stages;

/// <summary>
/// Composition of AddStage, AddRound, AddSlot, and ReplaceProgressionRules.
/// </summary>
public sealed class ThinAuthoringTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 8, 26, 14, 0, 0, TimeSpan.Zero));

    private static string PathKey(Fixture fixture) =>
        fixture.BracketPairKey ?? throw new InvalidOperationException("missing BracketPairKey");

    [Fact]
    public void Composition_authors_qf_to_sf_chain()
    {
        var competition = CreateCompetition.Execute("Cup-D1", _clock);

        var qf = AddEmptyStage(competition, "Quarter-Finals");
        var qfRound = AddStageRound.Execute(
            qf,
            competition,
            "QF",
            new TieFormat(TieFormat.SingleLeg, false),
            _clock);
        AddStageSlot.Execute(qf, competition, "QF1-A");
        AddStageSlot.Execute(qf, competition, "QF1-B");
        qf.SeedEntryRoundBracketPairs();
        qf.AddFixture(qfRound.Id, _clock, "QF1-A", "QF1-B", "P1");

        var sf = AddEmptyStage(competition, "Semi-Finals");
        var sfRound = AddStageRound.Execute(
            sf,
            competition,
            "SF",
            AddStageRound.BuildTieFormat(2, true),
            _clock);
        AddStageSlot.Execute(sf, competition, "SF1-A");
        AddStageSlot.Execute(sf, competition, "SF1-B");

        ReplaceStageProgressionRules.Execute(
            qf,
            [
                new ProgressionPathSpec(
                    "P1",
                    ProgressionOutcome.Winner,
                    sf.Id),
                new ProgressionPathSpec(
                    "P1",
                    ProgressionOutcome.Loser,
                    sf.Id)
            ],
            _clock,
            CompetitionInboundFeeds.CompetitionOwning(_clock, [qf]),
            [qf],
            new[] { qf }.DrawsByStage());

        competition.StageIds.Should().HaveCount(2);
        competition.StageIds.Should().Contain([qf.Id, sf.Id]);
        qf.Rounds.Should().ContainSingle().Which.Name.Should().Be("QF");
        sfRound.TieFormat.Should().NotBeNull();
        sfRound.TieFormat.NumberOfLegs.Should().Be(2);
        sfRound.TieFormat.AggregateScoring.Should().BeTrue();
        sf.Slots.Select(s => s.SlotKey).Should().BeEquivalentTo("SF1-A", "SF1-B");
        qf.Regulation.ProgressionRules.Should().NotBeNull();
        qf.Regulation.ProgressionRules.Paths.Should().HaveCount(2);
        qf.Regulation.ProgressionRules.Paths[0].Destination.StageId.Should().Be(sf.Id);
        qf.Regulation.ProgressionRules.Paths[0].Destination.SlotKey.Should().BeNull();
        qf.Regulation.ProgressionRules.Paths.Should().OnlyContain(p => p.Destination.TargetsPopulation);
    }

    [Fact]
    public void ReplaceStageQualificationIntents_authors_positions_and_clears()
    {
        var competition = CreateCompetition.Execute("Cup-Qualif", _clock);
        var groups = AddCompetitionStage.Execute(competition, StructureIntent.Groups(2, 2, "Groups"), _clock);
        var ko = AddEmptyStage(competition, "KO");
        AddStageSlot.Execute(ko, competition, "QF1");

        ReplaceStageQualificationRules.Execute(
            groups,
            groups.DrawsOf(),
            [
                new QualificationIntentSpec(Guid.NewGuid(), 1, QualificationIntentSourceKind.Overall, 1, 2, ko.Id.Value)
            ],
            _clock,
            [groups, ko]);

        groups.Regulation.QualificationRules.Should().NotBeNull();
        groups.Regulation.QualificationRules.Paths.Should().HaveCount(2);
        groups.Regulation.QualificationRules.Paths.Should().OnlyContain(p => p.Destination.StageId.Equals(ko.Id));

        ReplaceStageQualificationRules.Execute(
            groups,
            groups.DrawsOf(),
            (IReadOnlyList<QualificationIntentSpec>?)null,
            _clock,
            [groups, ko]);
        groups.Regulation.QualificationRules.Should().BeNull();
    }

    [Fact]
    public void AddCompetitionStage_rejects_when_competition_running()
    {
        var competition = CreateCompetition.Execute("Cup-D1-Run", _clock);
        AddCompetitionStage.Execute(competition, StructureIntent.Cup(2, "Only"), _clock);
        competition.AddEntry(TeamId.New(), "Team A", _clock);
        competition.AddEntry(TeamId.New(), "Second", _clock);
        competition.Prepare(_clock);
        competition.Start(_clock);

        var act = () => AddCompetitionStage.Execute(competition, StructureIntent.Cup(2, "TooLate"), _clock);

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.StructureNotMutable);
    }

    [Fact]
    public void AddStageRound_rejects_when_stage_running()
    {
        var competition = CreateCompetition.Execute("Cup-D1-Lock", _clock);
        var stage = AddEmptyStage(competition, "Locked");
        AddStageRound.Execute(stage, competition, "R1", null, _clock);
        stage.Prepare(_clock);
        stage.Start(_clock, []);

        var act = () => AddStageRound.Execute(stage, competition, "R2", null, _clock);

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.StructureNotMutable);
    }

    [Fact]
    public void AddStageSlot_rejects_when_stage_running()
    {
        var competition = CreateCompetition.Execute("Cup-D1-SlotLock", _clock);
        var stage = AddEmptyStage(competition, "Locked");
        AddStageRound.Execute(stage, competition, "R1", null, _clock);
        stage.Prepare(_clock);
        stage.Start(_clock, []);

        var act = () => AddStageSlot.Execute(stage, competition, "X");

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.StructureNotMutable);
    }

    [Fact]
    public void ReplacePlacementAwardRules_authors_final_ranks_on_PairKey()
    {
        var competition = CreateCompetition.Execute("Cup-Awards", _clock);
        var stage = AddEmptyStage(competition, "Final");
        var round = AddStageRound.Execute(stage, competition, "Final", null, _clock);
        AddStageSlot.Execute(stage, competition, "F-A");
        AddStageSlot.Execute(stage, competition, "F-B");
        stage.ReplaceBracketPairs([new BracketPair("P1", "F-A", "F-B")]);
        var fixture = stage.AddFixture(round.Id, _clock, "F-A", "F-B", "P1");

        ReplaceStagePlacementAwardRules.Execute(
            stage,
            [
                new PlacementAwardPathSpec(PathKey(fixture), ProgressionOutcome.Winner, 1),
                new PlacementAwardPathSpec(PathKey(fixture), ProgressionOutcome.Loser, 2)
            ],
            _clock);

        stage.Regulation.PlacementAwardRules.Should().NotBeNull();
        stage.Regulation.PlacementAwardRules.Paths.Should().HaveCount(2);
        stage.Regulation.PlacementAwardRules.Paths.Should().OnlyContain(p => p.SourcePairKey == "P1");
        stage.Regulation.PlacementAwardRules.Paths.Should().Contain(p =>
            p.Outcome == ProgressionOutcome.Winner && p.Rank == 1);
        stage.Regulation.PlacementAwardRules.Paths.Should().Contain(p =>
            p.Outcome == ProgressionOutcome.Loser && p.Rank == 2);
    }

    [Fact]
    public void ReplacePlacementAwardRules_clears_when_paths_empty()
    {
        var competition = CreateCompetition.Execute("Cup-Awards-Clear", _clock);
        var stage = AddEmptyStage(competition, "Final");
        var round = AddStageRound.Execute(stage, competition, "Final", null, _clock);
        AddStageSlot.Execute(stage, competition, "F-A");
        AddStageSlot.Execute(stage, competition, "F-B");
        stage.ReplaceBracketPairs([new BracketPair("P1", "F-A", "F-B")]);
        var fixture = stage.AddFixture(round.Id, _clock, "F-A", "F-B", "P1");
        ReplaceStagePlacementAwardRules.Execute(
            stage,
            [
                new PlacementAwardPathSpec(PathKey(fixture), ProgressionOutcome.Winner, 1)
            ],
            _clock);

        ReplaceStagePlacementAwardRules.Execute(stage, [], _clock);

        stage.Regulation.PlacementAwardRules.Should().BeNull();
    }

    [Fact]
    public void ReplacePlacementAwardRules_rejects_when_stage_running()
    {
        var competition = CreateCompetition.Execute("Cup-Awards-Lock", _clock);
        var stage = AddEmptyStage(competition, "Final");
        var round = AddStageRound.Execute(stage, competition, "R1", null, _clock);
        AddStageSlot.Execute(stage, competition, "F-A");
        AddStageSlot.Execute(stage, competition, "F-B");
        stage.ReplaceBracketPairs([new BracketPair("P1", "F-A", "F-B")]);
        var fixture = stage.AddFixture(round.Id, _clock, "F-A", "F-B", "P1");
        stage.ApplyResolvedEntry("F-A", EntryId.New(), _clock, ResolutionProvenance.NonVerifiee());
        stage.ApplyResolvedEntry("F-B", EntryId.New(), _clock, ResolutionProvenance.NonVerifiee());
        stage.Prepare(_clock);
        stage.Start(_clock, []);

        var act = () => ReplaceStagePlacementAwardRules.Execute(
            stage,
            [
                new PlacementAwardPathSpec(PathKey(fixture), ProgressionOutcome.Winner, 1)
            ],
            _clock);

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.StructureNotMutable);
    }

    [Fact]
    public void ReplaceProgressionRules_rejects_when_stage_running()
    {
        var competition = CreateCompetition.Execute("Cup-D1-ProgLock", _clock);
        var stage = AddEmptyStage(competition, "QF");
        var round = AddStageRound.Execute(stage, competition, "R1", null, _clock);
        stage.AddFixture(round.Id, _clock);
        stage.Prepare(_clock);
        stage.Start(_clock, []);

        var act = () => ReplaceStageProgressionRules.Execute(
            stage,
            [
                new ProgressionPathSpec(
                    "P1",
                    ProgressionOutcome.Winner,
                    stage.Id,
                    "A")
            ],
            _clock,
            CompetitionInboundFeeds.CompetitionOwning(_clock, [stage]),
            [stage],
            new[] { stage }.DrawsByStage());

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.StructureNotMutable);
    }

    [Fact]
    public void BuildTieFormat_rejects_invalid_legs()
    {
        var act = () => AddStageRound.BuildTieFormat(3, true);

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.InvalidStructureIntent);
    }

    /// <summary>
    /// Empty Draft stage (identity only) — thin authoring builds rounds/slots itself.
    /// </summary>
    private Stage AddEmptyStage(Competition competition, string name)
    {
        var stage = Stage.Create(
            competition.Id,
            new StageName(name),
            StageRegulation.MaterializeFrom(competition.Regulation, false),
            DefaultsBinding.AllBound(false),
            _clock);
        competition.AddStage(stage.Id, _clock);
        return stage;
    }
}
