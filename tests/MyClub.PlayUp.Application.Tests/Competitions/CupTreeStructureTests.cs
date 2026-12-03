// -----------------------------------------------------------------------
// <copyright file="CupTreeStructureTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Application;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Tests.Common;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using Xunit;

namespace MyClub.PlayUp.Application.Tests.Competitions;

public sealed class CupTreeStructureTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 11, 29, 20, 0, 0, TimeSpan.Zero));

    [Theory]
    [InlineData(8, 4, true)]
    [InlineData(12, 3, false)]
    public void ConfigureStructure_cup_tree_materializes_shape(int firstRound, int roundCount, bool thirdPlace)
    {
        var expectedRounds = roundCount
            + (thirdPlace && CupShape.ThirdPlaceIsAvailable(firstRound, roundCount) ? 1 : 0);
        var expectedPairs = CupTreeMaterializer
            .Plan(CupShape.Create(firstRound, roundCount, thirdPlace)).BracketPairs.Count;
        var expectedEntrySlots = firstRound * 2;

        var competition = CreateCompetition.Execute("Tree", _clock);
        var intent = StructureIntent.CupTree(firstRound, roundCount, thirdPlace, "Arbre");

        var stage = ConfigureStructure.Execute(competition, primaryStage: null, intent, _clock, []).Stage;

        stage.HasCupShape.Should().BeTrue();
        stage.CupShape!.FirstRoundConfrontations.Should().Be(firstRound);
        stage.CupShape.RoundCount.Should().Be(roundCount);
        stage.CupShape.ThirdPlaceEnabled.Should().Be(thirdPlace);
        stage.Rounds.Should().HaveCount(expectedRounds);
        stage.BracketPairs.Should().HaveCount(expectedPairs);
        stage.Slots.Count(s => s.SlotKey.StartsWith('S', StringComparison.Ordinal)).Should().Be(expectedEntrySlots);
    }

    [Fact]
    public void StructureIntent_Cup_bracketSize_alone_remains_mono_round_without_shape()
    {
        var competition = CreateCompetition.Execute("Mono", _clock);
        var intent = StructureIntent.Cup(8);

        var stage = ConfigureStructure.Execute(competition, primaryStage: null, intent, _clock, []).Stage;

        stage.HasCupShape.Should().BeFalse();
        stage.Rounds.Should().ContainSingle();
        stage.BracketPairs.Should().HaveCount(4);
    }

    [Fact]
    public void ConfigureStructure_rejects_bracket_size_only_rebuild_on_cup_tree()
    {
        var competition = CreateCompetition.Execute("Tree", _clock);
        var born = ConfigureStructure.Execute(
            competition,
            primaryStage: null,
            StructureIntent.CupTree(4, 2, thirdPlaceEnabled: false),
            _clock,
            []);

        var act = () => ConfigureStructure.Execute(competition, born.Stage, StructureIntent.Cup(8), _clock, [born.Stage]);

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.CupTreeRebuildRequiresShape);
    }

    [Fact]
    public void RebuildStageStructure_rejects_bracket_size_only_on_cup_tree()
    {
        var competition = CreateCompetition.Execute("Tree", _clock);
        var born = ConfigureStructure.Execute(
            competition,
            primaryStage: null,
            StructureIntent.CupTree(4, 2, thirdPlaceEnabled: false),
            _clock,
            []);
        var stage = born.Stage;

        var act = () => RebuildStageStructure.Execute(competition, stage, StructureIntent.Cup(8), _clock, [stage]);

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.CupTreeRebuildRequiresShape);
    }

    [Fact]
    public void StructureIntent_CupTree_accepts_max_first_round_confrontations()
    {
        var maxRounds = CupShape.ComputeMaxCompetitiveRoundCount(
            CupShape.MaxFirstRoundConfrontations);

        var intent = StructureIntent.CupTree(
            CupShape.MaxFirstRoundConfrontations,
            maxRounds,
            thirdPlaceEnabled: false);

        intent.FirstRoundConfrontations.Should().Be(128);
    }

    [Fact]
    public void StructureIntent_CupTree_rejects_first_round_above_max()
    {
        var act = () => StructureIntent.CupTree(129, 1, thirdPlaceEnabled: false);

        var failure = act.Should().Throw<ApplicationFailureException>().Which;
        failure.Code.Should().Be(ApplicationErrorCodes.InvalidStructureIntent);
        failure.Message.Should().Contain("128");
    }

    [Fact]
    public void ConfigureStructure_rejects_cup_tree_when_first_round_exceeds_competition_maximum_teams()
    {
        var regulation = new Regulation(
            new EntryRules(2, 32),
            SampleRegulations.Standard().MatchRules,
            SampleRegulations.Standard().StandingRules);
        var competition = CreateCompetition.Execute("Tree", regulation, _clock);
        var intent = StructureIntent.CupTree(32, roundCount: 1, thirdPlaceEnabled: false);

        var act = () => ConfigureStructure.Execute(competition, primaryStage: null, intent, _clock, []);

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(RulesErrorCodes.EntryRulesInvalid);
    }

    [Fact]
    public void AddCompetitionStage_rejects_cup_tree_when_first_round_exceeds_maximum_teams()
    {
        var regulation = new Regulation(
            new EntryRules(2, 32),
            SampleRegulations.Standard().MatchRules,
            SampleRegulations.Standard().StandingRules);
        var competition = CreateCompetition.Execute("Tree", regulation, _clock);
        var intent = StructureIntent.CupTree(32, roundCount: 1, thirdPlaceEnabled: false);

        var act = () => AddCompetitionStage.Execute(competition, intent, _clock);

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(RulesErrorCodes.EntryRulesInvalid);
    }

    [Fact]
    public void RebuildStageStructure_rejects_cup_tree_when_first_round_exceeds_maximum_teams()
    {
        var regulation = new Regulation(
            new EntryRules(2, 32),
            SampleRegulations.Standard().MatchRules,
            SampleRegulations.Standard().StandingRules);
        var competition = CreateCompetition.Execute("Tree", regulation, _clock);
        var born = ConfigureStructure.Execute(
            competition,
            primaryStage: null,
            StructureIntent.CupTree(4, 1, thirdPlaceEnabled: false),
            _clock,
            []);
        var intent = StructureIntent.CupTree(32, roundCount: 1, thirdPlaceEnabled: false);

        var act = () => RebuildStageStructure.Execute(
            competition,
            born.Stage,
            intent,
            _clock,
            [born.Stage]);

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(RulesErrorCodes.EntryRulesInvalid);
    }

    [Fact]
    public void AddCompetitionStage_rejects_legacy_bracket_when_size_exceeds_maximum_teams()
    {
        var regulation = new Regulation(
            new EntryRules(2, 32),
            SampleRegulations.Standard().MatchRules,
            SampleRegulations.Standard().StandingRules);
        var competition = CreateCompetition.Execute("Mono", regulation, _clock);

        var act = () => AddCompetitionStage.Execute(competition, StructureIntent.Cup(64), _clock);

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(RulesErrorCodes.EntryRulesInvalid);
    }

    [Fact]
    public void ConfigureStructure_accepts_cup_tree_at_exact_maximum_teams()
    {
        var regulation = new Regulation(
            new EntryRules(2, 64),
            SampleRegulations.Standard().MatchRules,
            SampleRegulations.Standard().StandingRules);
        var competition = CreateCompetition.Execute("Tree", regulation, _clock);
        var intent = StructureIntent.CupTree(32, roundCount: 1, thirdPlaceEnabled: false);

        var stage = ConfigureStructure.Execute(competition, primaryStage: null, intent, _clock, []).Stage;

        stage.CupShape!.FirstRoundConfrontations.Should().Be(32);
    }

    [Fact]
    public void StructureIntent_CupTree_rejects_when_first_round_exceeds_competition_maximum_teams()
    {
        var act = () => StructureIntent.CupTree(
            32,
            roundCount: 1,
            thirdPlaceEnabled: false,
            competitionMaximumTeams: 32);

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(RulesErrorCodes.EntryRulesInvalid);
    }
}
