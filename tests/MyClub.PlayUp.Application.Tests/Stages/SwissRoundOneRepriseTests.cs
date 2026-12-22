// -----------------------------------------------------------------------
// <copyright file="SwissRoundOneRepriseTests.cs" company="Stéphane ANDRE">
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
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using Xunit;

namespace MyClub.PlayUp.Application.Tests.Stages;

/// <summary>
/// Ten existing Swiss phases keep the same reader output after cases are stored, and a second pass does not change them.
/// </summary>
public sealed class SwissRoundOneRepriseTests
{
    private static class Check
    {
        internal static void AssertReadyWithoutRoundOne(Stage stage)
        {
            stage.Status.Should().Be(StageStatus.Ready);
            stage.Matchdays.Should().BeEmpty();
            stage.SwissSettings!.TeamCount.Should().Be(stage.CompositionEntries.Count);
            stage.Slots.Should().HaveCount(stage.SwissSettings.TeamCount!.Value);
            stage.Slots.Should().OnlyContain(slot => slot.EntryId == null);
            stage.BracketPairs.Should().HaveCount(SwissEntryRound.PairCount(stage.SwissSettings.TeamCount.Value));
            stage.DirectAssignments.Should().BeEmpty();
        }

        internal static void AssertEvenRoundOne(Built built)
        {
            AssertRoundOneKept(built, expectedTeams: 4, expectBye: false);
            built.Stage.Status.Should().Be(StageStatus.Ready);
            built.Stage.FindSlot("S1")!.EntryId.Should().Be(built.Matches[0].HomeEntryId);
            built.Stage.Matchdays.Single(matchday => matchday.Number == 1).Fixtures[0].BracketPairKey.Should().Be("P1");
        }

        internal static void AssertOddRoundOne(Built built)
        {
            AssertRoundOneKept(built, expectedTeams: 5, expectBye: true);
            var bye = built.Stage.SwissByeHistory.Should().ContainSingle(item => item.RoundIndex == 1).Subject;
            built.Stage.FindSlot("S5")!.EntryId.Should().Be(bye.EntryId);
            built.Stage.BracketPairs.SelectMany(pair => new[] { pair.SlotAKey, pair.SlotBKey }).Should().NotContain("S5");
        }

        internal static void AssertRoundOneKept(Built built, int expectedTeams, bool expectBye)
        {
            built.Stage.SwissSettings!.TeamCount.Should().Be(expectedTeams);
            built.Stage.Slots.Should().HaveCount(expectedTeams);
            built.Stage.BracketPairs.Should().HaveCount(SwissEntryRound.PairCount(expectedTeams));
            built.Stage.DirectAssignments.Should().BeEmpty();
            if (!expectBye)
            {
                built.Stage.SwissByeHistory.Should().NotContain(item => item.RoundIndex == 1);
            }

            built.Stage.CompositionEntries.Select(entry => entry.EntryId).Should().Equal(built.CompositionBefore);
        }

        internal static void AssertWithdrawnKeepsCase(Built built)
        {
            AssertRoundOneKept(built, expectedTeams: 4, expectBye: false);
            var withdrawn = built.Competition.Entries.Should().ContainSingle(entry => entry.Status == EntryStatus.Withdrawn).Subject;
            built.Stage.Slots.Should().Contain(slot => slot.EntryId == withdrawn.Id);
            built.Matches.Should().Contain(match => match.HomeEntryId == withdrawn.Id || match.AwayEntryId == withdrawn.Id);
            built.Matches.Should().OnlyContain(match => match.Status == MatchStatus.Scheduled);
        }

        internal static void AssertEntriesExceedRoundOne(Built built)
        {
            AssertRoundOneKept(built, expectedTeams: 4, expectBye: false);
            built.Competition.Entries.Should().HaveCount(5);
            var placed = built.Stage.Slots.Select(slot => slot.EntryId).ToArray();
            built.Competition.Entries.Select(entry => entry.Id).Should().Contain(id => !placed.Contains(id));
        }

        internal static void AssertCalculableNonRoot(Built built)
        {
            built.Stage.SwissSettings!.TeamCount.Should().Be(4);
            built.Stage.Slots.Should().HaveCount(4);
            built.Stage.Slots.Should().OnlyContain(slot => slot.EntryId == null);
            built.Stage.BracketPairs.Should().HaveCount(2);
            built.Stage.DirectAssignments.Should().BeEmpty();
            built.Stage.Slots.Should().OnlyContain(slot => slot.ResolutionProvenance == null);
        }

        internal static string? Mismatch(Projection left, Projection right)
        {
            if (left.Format != right.Format)
            {
                return $"format {left.Format} vs {right.Format}";
            }

            if (left.SchematicCases != right.SchematicCases)
            {
                return $"schematic {left.SchematicCases} vs {right.SchematicCases}";
            }

            if (left.OverviewSlots != right.OverviewSlots || left.OverviewPairs != right.OverviewPairs)
            {
                return $"overview {left.OverviewSlots}/{left.OverviewPairs} vs {right.OverviewSlots}/{right.OverviewPairs}";
            }

            if (left.HubTeams != right.HubTeams || left.HubSlots != right.HubSlots)
            {
                return $"hub {left.HubTeams}/{left.HubSlots} vs {right.HubTeams}/{right.HubSlots}";
            }

            if (left.PreviewReady != right.PreviewReady || left.PreviewPairs != right.PreviewPairs || left.PreviewFingerprint != right.PreviewFingerprint)
            {
                return $"preview {left.PreviewReady}/{left.PreviewPairs}/{left.PreviewFingerprint} vs {right.PreviewReady}/{right.PreviewPairs}/{right.PreviewFingerprint}";
            }

            if (!left.PreviewBlockers.SequenceEqual(right.PreviewBlockers))
            {
                return "preview blockers";
            }

            if (left.StartReason != right.StartReason)
            {
                return $"start {left.StartReason} vs {right.StartReason}";
            }

            if (left.NextRound?.Ready != right.NextRound?.Ready
                || left.NextRound?.NextRoundIndex != right.NextRound?.NextRoundIndex
                || left.NextRound?.GeneratedRoundCount != right.NextRound?.GeneratedRoundCount
                || left.NextRound?.PlannedRoundCount != right.NextRound?.PlannedRoundCount
                || !(left.NextRound?.BlockerCodes ?? []).SequenceEqual(right.NextRound?.BlockerCodes ?? []))
            {
                return $"next round {left.NextRound} vs {right.NextRound}";
            }

            if (left.DrawMetricsAbsent != right.DrawMetricsAbsent || left.DrawLaunchAbsent != right.DrawLaunchAbsent)
            {
                return "draw";
            }

            if (left.FeedDiagnostics != right.FeedDiagnostics || left.CapacityDiagnostics != right.CapacityDiagnostics)
            {
                return $"flow {left.FeedDiagnostics}/{left.CapacityDiagnostics} vs {right.FeedDiagnostics}/{right.CapacityDiagnostics}";
            }

            if (left.ConsultationSlots != right.ConsultationSlots || left.FreshnessOccupants != right.FreshnessOccupants)
            {
                return $"consultation {left.ConsultationSlots}/{left.FreshnessOccupants} vs {right.ConsultationSlots}/{right.FreshnessOccupants}";
            }

            return null;
        }

        internal static SwissRoundOneRepriseCompetition Pack(Built built) =>
        new(built.Competition, built.Stages, new Dictionary<StageId, IReadOnlyList<Match>> { [built.Stage.Id] = built.Matches });

        internal static string Fingerprint(Built built)
        {
            var stage = built.Stage;
            var slots = string.Join(",", stage.Slots.Select(slot => $"{slot.SlotKey}:{slot.EntryId}"));
            var pairs = string.Join(",", stage.BracketPairs.Select(pair => $"{pair.PairKey}:{pair.SlotAKey}:{pair.SlotBKey}"));
            var fixtures = string.Join(",", stage.Matchdays.SelectMany(matchday => matchday.Fixtures).Select(fixture => fixture.BracketPairKey));
            var byes = string.Join(",", stage.SwissByeHistory.Select(bye => $"{bye.RoundIndex}:{bye.EntryId}"));
            var composition = string.Join(",", stage.CompositionEntries.Select(entry => entry.EntryId));
            return $"{stage.Status}|{stage.SwissSettings?.TeamCount}|{slots}|{pairs}|{fixtures}|{byes}|{composition}|{stage.DirectAssignments.Count}";
        }

        internal static Projection Snapshot(Built built)
        {
            var stage = built.Stage;
            var stages = built.Stages;
            var summaries = StageStartReadinessGuard.ToSummaryRows(built.Matches);
            var structure = StructureViewAssembler.Assemble(built.Competition, stages, stages.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>());
            var hub = structure.Stages.Single(item => item.StageId == stage.Id.Value);
            var overview = StageOverviewAssembler.Assemble(stage, stage.DrawsOf(), built.Competition, stages);
            var schematic = StageSchematicAssembler.Assemble(stage, stage.DrawsOf(), built.Competition, stages, new Dictionary<StageId, StageStandingPenalties>());
            var preview = SwissNextRoundPreviewAssembler.AssemblePreview(built.Competition, stage, built.Matches, stages, new Dictionary<StageId, StageStandingPenalties>());
            var flow = CompetitionFlowAnalyzer.Analyze(built.Competition, stages, stages.DrawsByStage());
            var consultation = ConsultationAssembler.Assemble(
                built.Competition,
                stages,
                new Dictionary<StageId, IReadOnlyList<Match>> { [stage.Id] = built.Matches },
                new Dictionary<StageId, StageSchedule>(),
                new Dictionary<StageId, StageStandingPenalties>());
            var freshness = ResolutionFreshnessDetector.Evaluate(built.Competition, stages, stages.DrawsByStage(), matchSummariesByStage: null, new Dictionary<StageId, StageStandingPenalties>());
            return new Projection(
                StructureSkeleton.InferFormat(stage),
                schematic.Cases.Count,
                overview.Slots.Count,
                overview.BracketPairs.Count,
                hub.TeamCount,
                hub.SlotCount,
                hub.SwissGenerateNextRound,
                preview.Ready,
                [.. preview.BlockerCodes],
                preview.Pairs.Count,
                preview.PreviewFingerprint,
                StageStartReadinessGuard.TryGetDisabledReasonCode(stage, stage.DrawsOf(), built.Competition, summaries, stages, new Dictionary<StageId, StageStandingPenalties>()),
                StageDrawDisplay.MetricsForStage(stage, stage.DrawsOf(), stages) is null,
                StageDrawBracketLaunchClassifier.TryClassify(stage, stage.DrawsOf(), stages) is null,
                flow.Feed.Count,
                flow.Capacity.Count,
                consultation.Structure.Stages.Single(item => item.StageId == stage.Id.Value).Slots.Count,
                freshness.TryGetValue(stage.Id.Value, out var occupants) ? occupants.Count : 0);
        }
    }

    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 12, 15, 9, 0, 0, TimeSpan.Zero));

    [Fact]
    public void Ten_datasets_keep_reader_output_and_a_second_pass_is_identical()
    {
        var readyEmpty = ReadyWithoutRoundOne();
        var readyEven = ReadyWithRoundOne(participantCount: 4);
        var readyOdd = ReadyWithRoundOne(participantCount: 5);
        var runningUnplayed = RunningWithRoundOne(participantCount: 4, finishRoundOne: false, generateLaterRound: false);
        var runningLater = RunningWithRoundOne(participantCount: 4, finishRoundOne: true, generateLaterRound: true);
        var suspended = SuspendedWithRoundOne();
        var withdrawn = RoundOneWithWithdrawnTeam();
        var exceeded = RootEntriesExceedRoundOne();
        var nonRoot = NonRootWithoutTeamCount();
        var completed = CompletedWithRoundOne();
        var calculableNonRoot = NonRootWithCalculableTeamCount();

        var datasets = new[]
        {
            readyEmpty, readyEven, readyOdd, runningUnplayed, runningLater, suspended, withdrawn, exceeded, nonRoot, completed
        };

        var first = SwissRoundOneReprise.Apply([.. datasets.Append(calculableNonRoot).Select(Check.Pack)]);
        var after = datasets.ToDictionary(item => item.Stage.Id, Check.Snapshot);
        Check.AssertReadyWithoutRoundOne(readyEmpty.Stage);
        Check.AssertEvenRoundOne(readyEven);
        Check.AssertOddRoundOne(readyOdd);
        Check.AssertRoundOneKept(runningUnplayed, expectedTeams: 4, expectBye: false);
        runningUnplayed.Stage.Status.Should().Be(StageStatus.Running);
        Check.AssertRoundOneKept(runningLater, expectedTeams: 4, expectBye: false);
        runningLater.Stage.Matchdays.Should().Contain(matchday => matchday.Number == 2);
        suspended.Stage.Status.Should().Be(StageStatus.Suspended);
        Check.AssertRoundOneKept(suspended, expectedTeams: 4, expectBye: false);
        Check.AssertWithdrawnKeepsCase(withdrawn);
        Check.AssertEntriesExceedRoundOne(exceeded);
        nonRoot.Stage.SwissSettings!.TeamCount.Should().BeNull();
        nonRoot.Stage.Slots.Should().BeEmpty();
        nonRoot.Stage.BracketPairs.Should().BeEmpty();
        Check.AssertRoundOneKept(completed, expectedTeams: 4, expectBye: false);
        completed.Stage.Status.Should().Be(StageStatus.Completed);
        Check.AssertCalculableNonRoot(calculableNonRoot);

        var stateAfterFirst = datasets.Append(calculableNonRoot).Select(Check.Fingerprint).ToArray();
        var second = SwissRoundOneReprise.Apply([.. datasets.Append(calculableNonRoot).Select(Check.Pack)]);
        datasets.Append(calculableNonRoot).Select(Check.Fingerprint).Should().Equal(stateAfterFirst);
        var afterSecond = datasets.ToDictionary(item => item.Stage.Id, Check.Snapshot);
        foreach (var pair in after)
        {
            Check.Mismatch(pair.Value, afterSecond[pair.Key]).Should().BeNull(pair.Key.Value.ToString());
        }

        first.ReadyWithoutRoundOne.Should().Be(3);
        first.ReadyWithEvenRoundOne.Should().Be(3);
        first.ReadyWithOddRoundOne.Should().Be(1);
        first.RunningRoundOneUnplayed.Should().Be(1);
        first.RunningLaterRoundsPlayed.Should().Be(1);
        first.Suspended.Should().Be(1);
        first.RoundOneContainsWithdrawn.Should().Be(1);
        first.RootEntriesExceedRoundOne.Should().Be(1);
        first.NonRoot.Should().Be(2);
        first.NonRootLeftWithoutTeamCount.Should().Be(1);
        first.Completed.Should().Be(1);
        first.QualificationRelations.Should().Be(2);
        first.LeftWithoutTeamCount.Should().Be(1);
        second.Should().BeEquivalentTo(first, options => options.Excluding(report => report.Installed));
        second.Installed.Should().Be(0);
        first.Installed.Should().BeGreaterThan(0);
    }

    private Built ReadyWithoutRoundOne()
    {
        var built = CreateSwiss(participantCount: 4, roundCount: 3, start: false);
        return built;
    }

    private Built ReadyWithRoundOne(int participantCount)
    {
        var built = CreateSwiss(participantCount, roundCount: 3, start: false);
        var generated = CreateHistoricalRound(built.Competition, built.Stage, []);
        return built with { Matches = generated };
    }

    private Built RunningWithRoundOne(int participantCount, bool finishRoundOne, bool generateLaterRound)
    {
        var built = CreateSwiss(participantCount, roundCount: 3, start: false);
        var first = CreateHistoricalRound(built.Competition, built.Stage, []);
        if (finishRoundOne)
        {
            FinishAll(first);
        }

        built.Stage.Start(_clock, []);
        built.Competition.Start(_clock);
        var matches = first.ToList();
        if (!generateLaterRound) return built with { Matches = matches };
        var second = CreateHistoricalRound(built.Competition, built.Stage, matches);
        FinishAll(second);
        matches.AddRange(second);

        return built with { Matches = matches };
    }

    private Built SuspendedWithRoundOne()
    {
        var built = RunningWithRoundOne(4, finishRoundOne: false, generateLaterRound: false);
        built.Stage.Suspend(_clock);
        return built;
    }

    private Built CompletedWithRoundOne()
    {
        var built = RunningWithRoundOne(4, finishRoundOne: true, generateLaterRound: false);
        built.Stage.Complete(_clock);
        return built;
    }

    private Built RoundOneWithWithdrawnTeam()
    {
        var built = ReadyWithRoundOne(4);
        built.Competition.Start(_clock);
        var occupant = built.Matches[0].HomeEntryId!.Value;
        built.Competition.WithdrawEntry(occupant, _clock);
        return built;
    }

    private Built RootEntriesExceedRoundOne()
    {
        var built = ReadyWithRoundOne(4);
        AddEntry.Execute(built.Competition, "Extra", _clock);
        return built;
    }

    private Built NonRootWithoutTeamCount()
    {
        var built = CreateSwiss(participantCount: 4, roundCount: 3, start: false);
        var source = Stage.Create(built.Competition.Id, new StageName("Groupes"), SampleRegulations.Standard(), _clock);
        built.Competition.AddStage(source.Id, _clock);
        source.ReplaceRegulation(
            source.Regulation.WithQualificationRules(new QualificationRules(
            [
                new QualificationPath(
                    1,
                    new QualificationSource(),
                    new QualificationSelection(SelectionMode.Position, 1),
                    PathDestination.ForPopulation(built.Stage.Id))
            ])),
            _clock);
        return built with { Stages = [source, built.Stage] };
    }

    private Built NonRootWithCalculableTeamCount()
    {
        var built = CreateSwiss(participantCount: 4, roundCount: 3, start: false);
        var source = Stage.Create(built.Competition.Id, new StageName("Groupes"), SampleRegulations.Standard(), _clock);
        built.Competition.AddStage(source.Id, _clock);
        source.ReplaceRegulation(
            source.Regulation.WithQualificationRules(new QualificationRules(
            [
                new QualificationPath(
                    1,
                    new QualificationSource(),
                    new QualificationSelection(SelectionMode.Range, 1, 4),
                    PathDestination.ForPopulation(built.Stage.Id))
            ])),
            _clock);
        return built with { Stages = [source, built.Stage] };
    }

    private Built CreateSwiss(int participantCount, int roundCount, bool start)
    {
        var competition = CreateCompetition.Execute("Swiss", _clock);
        for (var index = 0; index < participantCount; index++)
        {
            AddEntry.Execute(competition, $"T{index}", _clock);
        }

        var stage = Stage.Create(competition.Id, new StageName("Swiss"), SampleRegulations.Standard(), _clock);
        stage.SetSwissSettings(new SwissSettings(roundCount));
        competition.AddStage(stage.Id, _clock);
        foreach (var entry in competition.Entries.Where(entry => entry.Status == EntryStatus.Active))
        {
            stage.AddResolvedPopulationEntry(entry.Id, _clock, ResolutionProvenance.NonVerifiee());
        }

        var composition = stage.CompositionEntries.Select(entry => entry.EntryId).ToArray();
        stage.Prepare(_clock);
        competition.Prepare(_clock);
        if (!start) return new Built(competition, stage, [stage], [], composition);
        stage.Start(_clock, []);
        competition.Start(_clock);

        return new Built(competition, stage, [stage], [], composition);
    }

    private Match[] CreateHistoricalRound(
        Competition competition,
        Stage stage,
        IReadOnlyList<Match> existing)
    {
        var participants = ChampionshipSwissPhasePlaces.ResolveCompositionRoster(competition, stage);
        var pairing = SwissNextRoundPlanning.BuildPairing(competition, stage, existing, participants, new Dictionary<StageId, StageStandingPenalties>());
        var nextNumber = stage.Matchdays.Count == 0
            ? 1
            : stage.Matchdays.Max(item => item.Number) + 1;
        var matchday = stage.AddMatchday(nextNumber, _clock);
        var created = new List<Match>();
        foreach (var pair in pairing.Pairings)
        {
            var fixture = stage.AddFixture(matchday.Id, _clock);
            var match = Match.Create(competition.Id, stage.Id, pair.HomeEntryId, pair.AwayEntryId, _clock);
            stage.AttachMatch(fixture.Id, match.Id, legIndex: 1, _clock);
            created.Add(match);
        }

        if (pairing.ByeEntryId is { } bye)
        {
            stage.RecordSwissBye(matchday.Number, bye);
        }

        return [.. created];
    }

    private void FinishAll(IReadOnlyList<Match> matches)
    {
        foreach (var match in matches)
        {
            match.Start(_clock);
            match.Finish(new MatchResult(ResultType.Played, new Score(1, 0)), _clock);
        }
    }

    private sealed record Built(
        Competition Competition,
        Stage Stage,
        IReadOnlyList<Stage> Stages,
        IReadOnlyList<Match> Matches,
        IReadOnlyList<EntryId> CompositionBefore);

    private sealed record Projection(
        StructureFormatKind? Format,
        int SchematicCases,
        int OverviewSlots,
        int OverviewPairs,
        int HubTeams,
        int HubSlots,
        SwissGenerateNextRoundReadinessDto? NextRound,
        bool PreviewReady,
        IReadOnlyList<string> PreviewBlockers,
        int PreviewPairs,
        string? PreviewFingerprint,
        string? StartReason,
        bool DrawMetricsAbsent,
        bool DrawLaunchAbsent,
        int FeedDiagnostics,
        int CapacityDiagnostics,
        int ConsultationSlots,
        int FreshnessOccupants);
}
