// -----------------------------------------------------------------------
// <copyright file="CupSlotPlacementParityTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Reads;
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
/// <see cref="CupSlotPlacement"/> and the schematic cases agree on which cup slots are filled.
/// </summary>
public sealed class CupSlotPlacementParityTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 12, 20, 10, 0, 0, TimeSpan.Zero));

    [Fact]
    public void Entries_fill_their_slot_and_leave_the_others_empty()
    {
        var (competition, source, destination) = CreateStages();
        var entry = AddEntry.Execute(competition, "T1", _clock).Id;
        destination.ApplyResolvedEntry("A", entry, _clock, ResolutionProvenance.Unverified());

        AssertFilled(competition, destination, [source, destination], "A");
    }

    [Fact]
    public void Inbound_progression_feed_fills_the_targeted_slot()
    {
        var (competition, source, destination) = CreateStages();
        Feed(source, destination, ("P1", "B"));

        AssertFilled(competition, destination, [source, destination], "B");
    }

    [Fact]
    public void Conflicting_feeds_do_not_fill_the_slot()
    {
        var (competition, source, destination) = CreateStages();
        var other = CreateSource(competition, "SF bis");
        Feed(source, destination, ("P1", "B"));
        Feed(other, destination, ("P1", "B"));

        AssertFilled(competition, destination, [source, other, destination]);
    }

    [Fact]
    public void Intra_phase_feeds_fill_the_next_round_slots()
    {
        var competition = CreateCompetition.Execute("Cup", _clock);
        var stage = ConfigureStructure.Execute(
            competition,
            null,
            StructureIntent.Cup(8),
            _clock,
            [],
            TestStageDraws.Empty).Stage;
        var fedSlots = stage.BracketPairs
            .SelectMany(pair => new[]
            {
                pair.SlotAFeed is null ? null : (string)pair.SlotAKey,
                pair.SlotBFeed is null ? null : (string)pair.SlotBKey
            })
            .OfType<string>()
            .ToArray();

        AssertFilled(competition, stage, [stage], fedSlots);
    }

    private static void AssertFilled(
        Competition competition,
        Stage stage,
        IReadOnlyList<Stage> stages,
        params string[] expected)
    {
        var filled = CupSlotPlacement.FilledSlotKeys(stage, stage.DrawsOf(), stages);
        var schematic = StageSchematicAssembler.Assemble(
            stage,
            stage.DrawsOf(),
            competition,
            stages,
            new Dictionary<StageId, StageStandingPenalties>());

        filled.Should().BeEquivalentTo(expected);
        schematic.Cases
            .Where(StructurePlaceOccupancyIssues.IsSchematicCaseOccupied)
            .Select(place => place.FormPosition.SlotKey)
            .Should()
            .BeEquivalentTo(filled);
    }

    private void Feed(Stage source, Stage destination, params (string Pair, string Slot)[] paths) =>
        CompetitionInboundFeeds.ReplaceProgressionRules(
            source,
            new ProgressionRules(
            [
                .. paths.Select(path => new ProgressionPath(
                    path.Pair,
                    ProgressionOutcome.Winner,
                    PathDestination.ForSlot(destination.Id, path.Slot)))
            ]),
            _clock,
            [source, destination]);

    private (Competition Competition, Stage Source, Stage Destination) CreateStages()
    {
        var competition = CreateCompetition.Execute("Cup", _clock);
        var source = CreateSource(competition, "SF");

        var destination = Stage.Create(competition.Id, new StageName("F"), SampleRegulations.Standard(), _clock);
        competition.AddStage(destination.Id, _clock);
        var final = destination.AddRound("F", null, _clock);
        destination.AddSlot("A");
        destination.AddSlot("B");
        destination.ReplaceBracketPairs([new BracketPair("P1", "A", "B")]);
        destination.AddFixture(final.Id, _clock, "A", "B", "P1");
        return (competition, source, destination);
    }

    private Stage CreateSource(Competition competition, string name)
    {
        var source = Stage.Create(competition.Id, new StageName(name), SampleRegulations.Standard(), _clock);
        competition.AddStage(source.Id, _clock);
        var round = source.AddRound("SF", null, _clock);
        foreach (var slot in new[] { "S1", "S2", "S3", "S4" })
        {
            source.AddSlot(slot);
        }

        source.ReplaceBracketPairs([new BracketPair("P1", "S1", "S2"), new BracketPair("P2", "S3", "S4")]);
        source.AddFixture(round.Id, _clock, "S1", "S2", "P1");
        source.AddFixture(round.Id, _clock, "S3", "S4", "P2");
        return source;
    }
}
