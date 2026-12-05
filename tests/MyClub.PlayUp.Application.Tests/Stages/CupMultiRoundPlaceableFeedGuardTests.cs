// -----------------------------------------------------------------------
// <copyright file="CupMultiRoundPlaceableFeedGuardTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Application;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Application.Tests.Common;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Domain.Standings;
using Xunit;

namespace MyClub.PlayUp.Application.Tests.Stages;

public sealed class CupMultiRoundPlaceableFeedGuardTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 12, 5, 14, 0, 0, TimeSpan.Zero));

    [Fact]
    public void ReplaceQualificationRules_unknown_slot_does_not_raise_CupBeyondEntryRoundSlot()
    {
        var competition = CreateCompetition.Execute("Qual unknown slot", _clock);
        var entries = Enumerable.Range(0, 4).Select(i => AddEntry.Execute(competition, $"T{i}", _clock).Id).ToArray();
        var cup = ConfigureStructure.Execute(
            competition,
            null,
            StructureIntent.CupTree(4, 3, thirdPlaceEnabled: false),
            _clock,
            []).Stage;
        var groups = AddCompetitionStage.Execute(competition, StructureIntent.Groups(2, 2), _clock);
        groups.ReplaceAffectationAuthoring(entries, _clock);

        var act = () => ReplaceStageQualificationRules.Execute(
            groups,
            [
                new QualificationIntentSpec(
                    Guid.NewGuid(),
                    1,
                    QualificationIntentSourceKind.Overall,
                    1,
                    1,
                    cup.Id.Value,
                    DestinationSlotKeys: ["NO-SUCH-SLOT"])
            ],
            _clock,
            [groups, cup],
            []);

        var exception = Record.Exception(act);
        if (exception is DomainException domain)
        {
            domain.Code.Should().NotBe(StageErrorCodes.CupBeyondEntryRoundSlot);
        }
    }

    [Fact]
    public void ApplyQualification_rejects_slot_destination_outside_entry_round_on_multi_round_tree()
    {
        var (groups, cup, standing) = GroupsOverallStanding();

        groups.ReplaceQualificationRules(
            new QualificationRules(
            [
                new QualificationPath(
                    1,
                    QualificationSource.Overall(),
                    new QualificationSelection(SelectionMode.Position, 1),
                    QualificationDestination.ForSlot(cup.Id, "T2-S1"))
            ]),
            _clock);

        var act = () => ApplyQualification.Execute(groups, standing, [groups, cup], _clock);

        act.Should().Throw<DomainException>()
            .Which.Code.Should().Be(StageErrorCodes.CupBeyondEntryRoundSlot);
    }

    [Fact]
    public void ApplyQualification_rejects_third_place_slot_on_multi_round_tree_with_PF()
    {
        var (groups, cup, standing) = GroupsOverallStanding(thirdPlace: true);

        groups.ReplaceQualificationRules(
            new QualificationRules(
            [
                new QualificationPath(
                    1,
                    QualificationSource.Overall(),
                    new QualificationSelection(SelectionMode.Position, 1),
                    QualificationDestination.ForSlot(cup.Id, "PF-S1"))
            ]),
            _clock);

        var act = () => ApplyQualification.Execute(groups, standing, [groups, cup], _clock);

        act.Should().Throw<DomainException>()
            .Which.Code.Should().Be(StageErrorCodes.CupBeyondEntryRoundSlot);
    }

    [Fact]
    public void ReplaceProgressionRules_rejects_cross_phase_slot_outside_entry_round_at_record()
    {
        var (source, destination) = KnockoutFeedingMultiRoundCup();

        var act = () => source.ReplaceProgressionRules(
            new ProgressionRules(
            [
                new ProgressionPath(
                    "P1",
                    ProgressionOutcome.Winner,
                    ProgressionDestination.ForSlot(destination.Id, "T2-S1"))
            ]),
            _clock,
            [source, destination]);

        act.Should().Throw<DomainException>()
            .Which.Code.Should().Be(StageErrorCodes.CupBeyondEntryRoundSlot);
    }

    [Fact]
    public void ReplaceProgressionRules_rejects_third_place_cross_phase_slot_at_record()
    {
        var competition = CreateCompetition.Execute("Prog PF", _clock);
        var destination = ConfigureStructure.Execute(
            competition,
            null,
            StructureIntent.CupTree(4, 3, thirdPlaceEnabled: true),
            _clock,
            []).Stage;
        var source = AddCompetitionStage.Execute(competition, StructureIntent.Cup(2, "Playoff"), _clock);

        var act = () => source.ReplaceProgressionRules(
            new ProgressionRules(
            [
                new ProgressionPath(
                    "P1",
                    ProgressionOutcome.Winner,
                    ProgressionDestination.ForSlot(destination.Id, "PF-S1"))
            ]),
            _clock,
            [source, destination]);

        act.Should().Throw<DomainException>()
            .Which.Code.Should().Be(StageErrorCodes.CupBeyondEntryRoundSlot);
    }

    [Fact]
    public void ApplyProgressionOutcome_rejects_cross_phase_slot_outside_entry_round()
    {
        var competition = CreateCompetition.Execute("Prog apply guard", _clock);
        var home = AddEntry.Execute(competition, "Home", _clock).Id;
        var away = AddEntry.Execute(competition, "Away", _clock).Id;
        var destination = ConfigureStructure.Execute(
            competition,
            null,
            StructureIntent.CupTree(4, 3, thirdPlaceEnabled: false),
            _clock,
            []).Stage;
        var source = AddCompetitionStage.Execute(competition, StructureIntent.Cup(2, "Playoff"), _clock);
        source.ReplaceAffectationAuthoring([home, away], _clock);
        var fixture = source.BracketPairs.Count > 0
            ? source.FindFixtureByBracketPairKey(source.BracketPairs[0].PairKey)
            : null;
        fixture ??= source.AddFixture(source.Rounds[0].Id, _clock, source.Slots[0].SlotKey, source.Slots[1].SlotKey, "P1");
        var match = Match.Create(source.CompetitionId, source.Id, home, away, _clock);
        source.AttachMatch(fixture.Id, match.Id, legIndex: 1, _clock);
        match.Start(_clock);
        match.Finish(new MatchResult(ResultType.Played, new Score(2, 0)), _clock);
        source.ReplaceRegulation(
            source.Regulation.WithProgressionRules(
                new ProgressionRules(
                [
                    new ProgressionPath(
                        fixture.BracketPairKey ?? "P1",
                        ProgressionOutcome.Winner,
                        ProgressionDestination.ForSlot(destination.Id, "T2-S1"))
                ])),
            _clock);

        var act = () => ApplyProgressionOutcome.Execute(
            source,
            fixture.Id,
            [match],
            [source, destination],
            _clock);

        act.Should().Throw<DomainException>()
            .Which.Code.Should().Be(StageErrorCodes.CupBeyondEntryRoundSlot);
    }

    private static Standing OverallStanding(EntryId[] entries) =>
        new(
        [
            .. entries.Select((entryId, index) => new StandingRow(
                entryId,
                index + 1,
                played: 0,
                wins: 0,
                draws: 0,
                losses: 0,
                goalsFor: 0,
                goalsAgainst: 0,
                points: (entries.Length - index) * 3))
        ]);

    private (Stage Groups, Stage Cup, Standing Standing) GroupsOverallStanding(bool thirdPlace = false)
    {
        var competition = CreateCompetition.Execute("Groups cup", _clock);
        var entries = Enumerable.Range(0, 8).Select(i => AddEntry.Execute(competition, $"T{i}", _clock).Id).ToArray();
        var cup = ConfigureStructure.Execute(
            competition,
            null,
            StructureIntent.CupTree(4, 3, thirdPlaceEnabled: thirdPlace),
            _clock,
            []).Stage;
        var groups = AddCompetitionStage.Execute(competition, StructureIntent.Groups(2, 4), _clock);
        groups.ReplaceAffectationAuthoring(entries, _clock);
        var standing = OverallStanding(entries);
        return (groups, cup, standing);
    }

    private (Stage Source, Stage Destination) KnockoutFeedingMultiRoundCup()
    {
        var competition = CreateCompetition.Execute("Prog record", _clock);
        var destination = ConfigureStructure.Execute(
            competition,
            null,
            StructureIntent.CupTree(4, 3, thirdPlaceEnabled: false),
            _clock,
            []).Stage;
        var source = AddCompetitionStage.Execute(competition, StructureIntent.Cup(2, "Playoff"), _clock);
        return (source, destination);
    }
}
