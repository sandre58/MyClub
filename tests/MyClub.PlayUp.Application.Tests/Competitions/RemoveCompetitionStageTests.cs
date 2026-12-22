// -----------------------------------------------------------------------
// <copyright file="RemoveCompetitionStageTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Application.Tests.Common;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.TestKit;
using Xunit;

namespace MyClub.PlayUp.Application.Tests.Competitions;

/// <summary>
/// Structure: remove stage + scrub inbound Qualif/Prog dependencies.
/// </summary>
public sealed class RemoveCompetitionStageTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 9, 10, 11, 0, 0, TimeSpan.Zero));

    [Fact]
    public void Execute_scrubs_peer_progression_paths_targeting_removed_stage()
    {
        var competition = CreateCompetition.Execute("Cup-Remove", _clock);
        var qf = AddCompetitionStage.Execute(competition, StructureIntent.Cup(2, "Quarter-Finals"), _clock);
        var pair = qf.BracketPairs.Should().ContainSingle().Subject;
        qf.AddFixture(qf.Rounds[0].Id, _clock, pair.SlotAKey, pair.SlotBKey, pair.PairKey);

        var sf = AddCompetitionStage.Execute(competition, StructureIntent.Cup(2, "Semi-Finals"), _clock);

        ReplaceStageProgressionRules.Execute(
            qf,
            [
                new ProgressionPathSpec(
                    pair.PairKey,
                    ProgressionOutcome.Winner,
                    sf.Id)
            ],
            _clock,
            CompetitionInboundFeeds.CompetitionOwning(_clock, [qf]),
            [qf],
            new[] { qf }.DrawsByStage());

        var impact = RemoveCompetitionStage.Execute(competition, sf, [qf, sf], _clock);

        impact.ScrubbedProgressionPaths.Should().Be(1);
        competition.StageIds.Should().Equal(qf.Id);
        qf.Regulation.ProgressionRules.Should().BeNull();
    }

    [Fact]
    public void Execute_scrubs_peer_qualification_paths_targeting_removed_stage()
    {
        var competition = CreateCompetition.Execute("Groups-Remove", _clock);
        var groups = AddCompetitionStage.Execute(competition, StructureIntent.Groups(2, 2, "Groups"), _clock);
        var knockout = AddCompetitionStage.Execute(competition, StructureIntent.Cup(2, "Knockout"), _clock);
        AddStageSlot.Execute(knockout, competition, "QF1");

        ReplaceStageQualificationRules.Execute(
            groups,
            groups.DrawsOf(),
            [
                new QualificationIntentSpec(Guid.NewGuid(), 1, QualificationIntentSourceKind.Overall, 1, 1, knockout.Id.Value)
            ],
            _clock,
            [groups]);

        var impact = RemoveCompetitionStage.Execute(competition, knockout, [groups, knockout], _clock);

        impact.ScrubbedQualificationPaths.Should().Be(1);
        groups.Regulation.QualificationRules.Should().BeNull();
        competition.StageIds.Should().Equal(groups.Id);
    }

    [Fact]
    public void Execute_rejects_removing_last_stage()
    {
        var competition = CreateCompetition.Execute("Solo", _clock);
        var only = AddCompetitionStage.Execute(competition, StructureIntent.Cup(2, "Only"), _clock);

        var act = () => RemoveCompetitionStage.Execute(competition, only, [only], _clock);

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.LastStageCannotBeRemoved);
    }

    [Fact]
    public void Execute_rejects_scrubbing_qualification_paths_when_the_referencing_stage_is_Ready()
    {
        var competition = CreateCompetition.Execute("Groups-Remove-Ready", _clock);
        var groups = AddCompetitionStage.Execute(competition, StructureIntent.Groups(2, 2, "Groups"), _clock);
        var knockout = AddCompetitionStage.Execute(competition, StructureIntent.Cup(2, "Knockout"), _clock);
        AddStageSlot.Execute(knockout, competition, "QF1");

        ReplaceStageQualificationRules.Execute(
            groups,
            groups.DrawsOf(),
            [
                new QualificationIntentSpec(Guid.NewGuid(), 1, QualificationIntentSourceKind.Overall, 1, 1, knockout.Id.Value)
            ],
            _clock,
            [groups, knockout]);

        groups.Prepare(_clock);
        groups.Status.Should().Be(StageStatus.Ready);

        var act = () => RemoveCompetitionStage.Execute(competition, knockout, [groups, knockout], _clock);

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.StructureNotMutable);
        competition.StageIds.Should().Equal(groups.Id, knockout.Id);
        groups.Regulation.QualificationRules.Should().NotBeNull();
        groups.Status.Should().Be(StageStatus.Ready);
    }

    [Fact]
    public void Execute_rejects_scrubbing_progression_paths_when_the_referencing_stage_is_Ready()
    {
        var competition = CreateCompetition.Execute("Cup-Remove-Ready", _clock);
        var qf = AddCompetitionStage.Execute(competition, StructureIntent.Cup(2, "Quarter-Finals"), _clock);
        var pair = qf.BracketPairs.Should().ContainSingle().Subject;
        qf.AddFixture(qf.Rounds[0].Id, _clock, pair.SlotAKey, pair.SlotBKey, pair.PairKey);

        var sf = AddCompetitionStage.Execute(competition, StructureIntent.Cup(2, "Semi-Finals"), _clock);

        ReplaceStageProgressionRules.Execute(
            qf,
            [
                new ProgressionPathSpec(
                    pair.PairKey,
                    ProgressionOutcome.Winner,
                    sf.Id)
            ],
            _clock,
            CompetitionInboundFeeds.CompetitionOwning(_clock, [qf, sf]),
            [qf, sf],
            new[] { qf, sf }.DrawsByStage());

        qf.Prepare(_clock);
        qf.Status.Should().Be(StageStatus.Ready);

        var act = () => RemoveCompetitionStage.Execute(competition, sf, [qf, sf], _clock);

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.StructureNotMutable);
        competition.StageIds.Should().Equal(qf.Id, sf.Id);
        qf.Regulation.ProgressionRules.Should().NotBeNull();
        qf.Status.Should().Be(StageStatus.Ready);
    }
}
