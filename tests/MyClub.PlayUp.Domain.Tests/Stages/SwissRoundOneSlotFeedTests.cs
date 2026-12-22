// -----------------------------------------------------------------------
// <copyright file="SwissRoundOneSlotFeedTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Domain.Tests.Common;
using Xunit;

namespace MyClub.PlayUp.Domain.Tests.Stages;

public sealed class SwissRoundOneSlotFeedTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 12, 17, 9, 0, 0, TimeSpan.Zero));

    [Fact]
    public void ApplyResolvedEntry_refuses_a_second_swiss_case_and_names_the_occupied_one()
    {
        var stage = CreateSwiss(4);
        var entry = EntryId.New();
        var other = EntryId.New();
        var draw = DrawId.New();
        stage.ApplyResolvedEntry("S1", entry, _clock, ResolutionProvenance.Draw(draw, "S1", entry));
        stage.ApplyResolvedEntry("S2", other, _clock, ResolutionProvenance.Direct("S2", other));

        var moveDraw = () =>
            stage.ApplyResolvedEntry("S3", entry, _clock, ResolutionProvenance.Draw(draw, "S3", entry));
        var moveDirect = () => stage.ApplyResolvedEntry("S4", other, _clock, ResolutionProvenance.Direct("S4", other));

        moveDraw.Should().Throw<DomainException>()
            .Which.Should().Match<DomainException>(ex =>
                ex.Code == StageErrorCodes.DuplicateEntry && ex.Message.Contains("S1"));
        moveDirect.Should().Throw<DomainException>()
            .Which.Should().Match<DomainException>(ex =>
                ex.Code == StageErrorCodes.DuplicateEntry && ex.Message.Contains("S2"));
        stage.FindSlot("S1")!.EntryId.Should().Be(entry);
        stage.FindSlot("S2")!.EntryId.Should().Be(other);
        stage.FindSlot("S3")!.EntryId.Should().BeNull();
        stage.FindSlot("S4")!.EntryId.Should().BeNull();
    }

    [Fact]
    public void Direct_assignment_without_occupant_does_not_fill_a_swiss_case()
    {
        var stage = CreateSwiss(4);
        var entry = EntryId.New();
        stage.ReplaceManualEntries([entry], _clock);
        stage.AssignEntryToSlot("S1", entry, CompetitionStructureFixture.For(stage, [stage]), _clock);
        stage.FindSlot("S1")!.ClearEntry();

        stage.DirectAssignments.Should().ContainSingle(assignment => assignment.SlotKey == "S1");
        CupEntryRoundStartRules.FirstEmptySwissCase(stage).Should().Be("S1");
        CupEntryRoundStartRules.IsPairPlacementComplete(stage, stage.BracketPairs.First(pair => pair.SlotAKey == "S1"))
            .Should().BeFalse();
    }

    [Fact]
    public void A_cup_direct_assignment_without_an_occupant_still_fills_the_pair()
    {
        var stage = Stage.Create(CompetitionId.New(), new StageName("Cup"), SampleRegulations.Standard(), _clock);
        stage.AddSlot("S1");
        stage.AddSlot("S2");
        stage.ReplaceBracketPairs([new BracketPair("P1", "S1", "S2")]);
        var home = EntryId.New();
        var away = EntryId.New();
        stage.ReplaceManualEntries([home, away], _clock);
        stage.AssignEntryToSlot("S1", home, CompetitionStructureFixture.For(stage, [stage]), _clock);
        stage.AssignEntryToSlot("S2", away, CompetitionStructureFixture.For(stage, [stage]), _clock);
        stage.FindSlot("S1")!.ClearEntry();

        CupEntryRoundStartRules.IsPairPlacementComplete(stage, stage.BracketPairs.Single()).Should().BeTrue();
    }

    [Fact]
    public void A_missing_match_snapshot_stays_a_coherence_conflict_while_running()
    {
        var (stage, home, away, _, snapshots) = MaterializeOddSwiss();
        stage.Prepare(_clock);
        stage.Start(_clock, snapshots);
        var proposed = MaterializedOpponentCoherenceValidator.CopySlotOccupants(stage);
        proposed["S1"] = EntryId.New();

        var act = () => MaterializedOpponentCoherenceValidator.EnsureCupPairsCoherent(stage, proposed, []);

        act.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.MaterializedOpponentConflict);
        stage.FindSlot("S1")!.EntryId.Should().Be(home);
        stage.FindSlot("S2")!.EntryId.Should().Be(away);
    }

    [Fact]
    public void AssignEntryToSlot_refuses_a_swiss_case_fed_by_qualification_or_progression()
    {
        var swiss = CreateSwiss(4);
        var entry = EntryId.New();
        swiss.ReplaceManualEntries([entry], _clock);
        var qualification = FeedByQualification(swiss, "S1");
        var progression = FeedByProgression(swiss, "S2");

        var qual = () => swiss.AssignEntryToSlot("S1", entry, CompetitionStructureFixture.For(swiss, [swiss, qualification]), _clock);
        var prog = () => swiss.AssignEntryToSlot("S2", entry, CompetitionStructureFixture.For(swiss, [swiss, progression]), _clock);

        qual.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.SlotFeedConflict);
        prog.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.SlotFeedConflict);
        swiss.FindSlot("S1")!.EntryId.Should().BeNull();
        swiss.FindSlot("S2")!.EntryId.Should().BeNull();
    }

    [Fact]
    public void AssignEntryToSlot_refuses_a_cup_case_fed_by_qualification()
    {
        var competitionId = CompetitionId.New();
        var cup = Stage.Create(competitionId, new StageName("Cup"), SampleRegulations.Standard(), _clock);
        cup.AddSlot("S1");
        cup.AddSlot("S2");
        cup.SeedEntryRoundBracketPairs();
        var entry = EntryId.New();
        cup.ReplaceManualEntries([entry], _clock);
        var source = FeedByQualification(cup, "S1");

        var act = () => cup.AssignEntryToSlot("S1", entry, CompetitionStructureFixture.For(cup, [cup, source]), _clock);

        act.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.SlotFeedConflict);
        cup.FindSlot("S1")!.EntryId.Should().BeNull();
    }

    [Fact]
    public void ReplaceSlotOccupantKeepingPosition_keeps_the_case_for_draw_and_direct_provenance()
    {
        var stage = CreateSwiss(4);
        var drawn = EntryId.New();
        var manual = EntryId.New();
        var nextDraw = EntryId.New();
        var nextManual = EntryId.New();
        var draw = DrawId.New();
        stage.ApplyResolvedEntry("S1", drawn, _clock, ResolutionProvenance.Draw(draw, "S1", drawn));
        stage.ReplaceManualEntries([manual], _clock);
        stage.AssignEntryToSlot("S2", manual, CompetitionStructureFixture.For(stage, [stage]), _clock);

        stage.ReplaceSlotOccupantKeepingPosition(
            "S1",
            nextDraw,
            _clock,
            ResolutionProvenance.Draw(draw, "S1", nextDraw));
        stage.ReplaceSlotOccupantKeepingPosition(
            "S2",
            nextManual,
            _clock,
            ResolutionProvenance.Direct("S2", nextManual));

        stage.FindSlot("S1")!.EntryId.Should().Be(nextDraw);
        stage.FindSlot("S1")!.ResolutionProvenance!.Kind.Should().Be(ResolutionProvenanceKind.Draw);
        stage.FindSlot("S2")!.EntryId.Should().Be(nextManual);
        stage.DirectAssignments.Should().ContainSingle(assignment =>
            assignment.SlotKey == "S2" && assignment.EntryId.Equals(nextManual));
        stage.Slots.Count(slot => slot.EntryId is not null).Should().Be(2);
    }

    [Fact]
    public void Exempt_case_change_is_refused_once_the_round_one_bye_is_recorded()
    {
        var (stage, _, _, exempt, snapshots) = MaterializeOddSwiss();
        stage.RecordSwissBye(1, exempt);
        var proposed = MaterializedOpponentCoherenceValidator.CopySlotOccupants(stage);
        proposed["S3"] = EntryId.New();

        var act = () => MaterializedOpponentCoherenceValidator.EnsureCupPairsCoherent(stage, proposed, snapshots);

        act.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.MaterializedOpponentConflict);
    }

    [Fact]
    public void Exempt_case_change_while_running_names_the_played_round()
    {
        var (stage, home, away, exempt, snapshots) = MaterializeOddSwiss();
        stage.RecordSwissBye(1, exempt);
        stage.Prepare(_clock);
        stage.Start(_clock, snapshots);
        var proposed = MaterializedOpponentCoherenceValidator.CopySlotOccupants(stage);
        proposed["S3"] = EntryId.New();

        var act = () => MaterializedOpponentCoherenceValidator.EnsureCupPairsCoherent(stage, proposed, snapshots);

        act.Should().Throw<DomainException>()
            .Which.Should().Match<DomainException>(ex =>
                ex.Code == StageErrorCodes.SwissRoundOnePlayed
                && ex.Message.Contains("round 1 has been played", StringComparison.Ordinal));
        stage.FindSlot("S1")!.EntryId.Should().Be(home);
        stage.FindSlot("S2")!.EntryId.Should().Be(away);
        stage.FindSlot("S3")!.EntryId.Should().Be(exempt);
    }

    private Stage CreateSwiss(int teamCount)
    {
        var stage = Stage.Create(CompetitionId.New(), new StageName("Swiss"), SampleRegulations.Standard(), _clock);
        stage.SetSwissSettings(new SwissSettings(3, teamCount));
        return stage;
    }

    private Stage FeedByQualification(Stage destination, string slotKey)
    {
        var source = Stage.Create(
            destination.CompetitionId,
            new StageName("Groups"),
            SampleRegulations.Standard(),
            _clock);
        var group = source.AddGroup("A", _clock);
        var path = new QualificationPath(
            1,
            QualificationSource.FromGroup(group.Id),
            new QualificationSelection(SelectionMode.Top, 1),
            PathDestination.ForSlot(destination.Id, slotKey));
        source.ReplaceQualificationRules(new QualificationRules([path]), _clock);
        return source;
    }

    private Stage FeedByProgression(Stage destination, string slotKey)
    {
        var source = Stage.Create(
            destination.CompetitionId,
            new StageName("Cup"),
            SampleRegulations.Standard(),
            _clock);
        source.AddSlot("A");
        source.AddSlot("B");
        source.AddRound("Final", _clock);
        source.SeedEntryRoundBracketPairs();
        var pair = source.BracketPairs.Single();
        CompetitionStructureFixture.ReplaceProgressionRules(
            source,
            new ProgressionRules(
            [
                new ProgressionPath(
                    pair.PairKey,
                    ProgressionOutcome.Winner,
                    PathDestination.ForSlot(destination.Id, slotKey))
            ]),
            _clock,
            [source, destination]);
        return source;
    }

    private (Stage Stage, EntryId Home, EntryId Away, EntryId Exempt, IReadOnlyList<MatchParticipantSnapshot> Snapshots)
        MaterializeOddSwiss()
    {
        var competitionId = CompetitionId.New();
        var stage = Stage.Create(competitionId, new StageName("Swiss"), SampleRegulations.Standard(), _clock);
        stage.SetSwissSettings(new SwissSettings(3, 3));
        var home = EntryId.New();
        var away = EntryId.New();
        var exempt = EntryId.New();
        stage.ApplyResolvedEntry("S1", home, _clock, ResolutionProvenance.Unverified());
        stage.ApplyResolvedEntry("S2", away, _clock, ResolutionProvenance.Unverified());
        stage.ApplyResolvedEntry("S3", exempt, _clock, ResolutionProvenance.Unverified());
        var pair = stage.BracketPairs.Single();
        var matchday = stage.AddMatchday(1, _clock);
        var fixture = stage.AddFixture(matchday.Id, _clock, pair.SlotAKey, pair.SlotBKey, pair.PairKey);
        var match = Match.Create(competitionId, stage.Id, home, away, _clock);
        stage.AttachMatch(fixture.Id, match.Id, 1, _clock);
        return (stage, home, away, exempt, [new MatchParticipantSnapshot(match.Id, home, away)]);
    }
}
