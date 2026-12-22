// -----------------------------------------------------------------------
// <copyright file="CupTreeLot3TestScaffold.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Application.Stages.CascadeReplace;
using MyClub.PlayUp.Application.Tests.Common;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;

using MyClub.PlayUp.TestKit;

namespace MyClub.PlayUp.Application.Tests.Stages;

/// <summary>
/// Shared cup-tree Lot 3 cascade test helpers.
/// </summary>
internal static class CupTreeLot3TestScaffold
{
    public static (Competition Competition, Stage Stage) ConfigureCupTree(
        IClock clock,
        int firstRoundConfrontations,
        int roundCount,
        bool thirdPlace)
    {
        var competition = CreateCompetition.Execute("CupTree-Lot3", clock);
        var configured = ConfigureStructure.Execute(
            competition,
            null,
            StructureIntent.CupTree(firstRoundConfrontations, roundCount, thirdPlace),
            clock,
            [],
            TestStageDraws.Empty);
        var stage = configured.Stage;
        stage.ReplaceRegulation(
            stage.Regulation.WithTieFormat(SampleRegulations.KnockoutTieDecidable()),
            clock);
        return (competition, stage);
    }

    public static void FillEntryRoundSlots(
        Competition competition,
        Stage stage,
        IClock clock,
        int firstRoundConfrontations,
        int skipLastSlots = 0)
    {
        var slotCount = firstRoundConfrontations * 2;
        var entries = new List<EntryId>(slotCount);
        for (var i = 0; i < slotCount; i++)
        {
            entries.Add(competition.AddEntry(TeamId.New(), $"Team {i + 1}", clock).Id);
        }

        stage.ReplaceAffectationAuthoring(entries, clock);
        for (var i = 0; i < slotCount - skipLastSlots; i++)
        {
            stage.ApplyResolvedEntry($"S{i + 1}", entries[i], clock, ResolutionProvenance.NonVerifiee());
        }
    }

    public static MaterializeCupFromOccupiedSlotsResult Track(List<Match> matches,
        MaterializeCupFromOccupiedSlotsResult result)
    {
        matches.AddRange(result.CreatedMatches);
        return result;
    }

    public static Dictionary<StageId, IReadOnlyList<MatchSummaryRow>> Summaries(IReadOnlyList<Match> matches) =>
        matches
            .GroupBy(match => match.StageId)
            .ToDictionary(
                group => group.Key,
                group => (IReadOnlyList<MatchSummaryRow>)[
                    .. group.Select(match => new MatchSummaryRow(
                        match.Id,
                        match.StageId,
                        match.Status,
                        match.HomeEntryId,
                        match.AwayEntryId,
                        match.Result,
                        match.HasObservedLive))
                ]);

    public static Match MatchForFixture(Stage stage, IReadOnlyList<Match> matches, Fixture fixture)
    {
        _ = stage;
        return matches
            .Where(match => fixture.Attachments.Any(attachment => attachment.MatchId.Equals(match.Id)))
            .OrderBy(match => fixture.Attachments.First(a => a.MatchId.Equals(match.Id)).LegIndex)
            .First();
    }

    public static (Fixture Fixture, Match PrimaryMatch) PlayAndApplyIntraPhase(
        Competition competition,
        Stage stage,
        string pairKey,
        IClock clock,
        List<Match> matches,
        IReadOnlyList<Stage> competitionStages,
        int homeGoals,
        int awayGoals,
        int legTwoHomeGoals = 0,
        int legTwoAwayGoals = 0,
        MatchResult? legOneResult = null,
        MatchResult? legTwoResult = null)
    {
        IReadOnlyList<Match> legMatches;
        if (stage.FindFixtureByBracketPairKey(pairKey) is null)
        {
            var materialized = Track(
                matches,
                MaterializeCupFromOccupiedSlots.Execute(
                    competition,
                    stage,
                    stage.DrawsOf(),
                    [pairKey],
                    matches,
                    clock,
                    competitionStages,
                    new Dictionary<StageId, StageStandingPenalties>()));
            legMatches = materialized.CreatedMatches;
        }
        else
        {
            var fixture = stage.FindFixtureByBracketPairKey(pairKey)!;
            legMatches =
            [
                .. matches
                    .Where(match => fixture.Attachments.Any(attachment => attachment.MatchId.Equals(match.Id)))
                    .OrderBy(match => fixture.Attachments.First(a => a.MatchId.Equals(match.Id)).LegIndex)
            ];
        }

        var primary = legMatches[0];
        if (legMatches.Count == 1)
        {
            if (primary.Status is MatchStatus.Scheduled)
            {
                primary.Start(clock);
                primary.Finish(
                    legOneResult ?? new MatchResult(ResultType.Played, new Score(homeGoals, awayGoals)),
                    clock);
            }
        }
        else
        {
            if (legMatches[0].Status is MatchStatus.Scheduled)
            {
                legMatches[0].Start(clock);
                legMatches[0].Finish(
                    legOneResult ?? new MatchResult(ResultType.Played, new Score(homeGoals, awayGoals)),
                    clock);
            }

            if (legMatches[1].Status is MatchStatus.Scheduled)
            {
                legMatches[1].Start(clock);
                legMatches[1].Finish(
                    legTwoResult ?? new MatchResult(ResultType.Played, new Score(legTwoHomeGoals, legTwoAwayGoals)),
                    clock);
            }
        }

        var resolvedFixture = stage.FindFixtureByBracketPairKey(pairKey)!;
        var coherence = matches.Where(row => row.StageId.Equals(stage.Id)).ToArray();
        ApplyProgressionOutcome.Execute(
            stage,
            resolvedFixture.Id,
            [.. legMatches],
            competitionStages,
            clock,
            coherence);
        return (resolvedFixture, primary);
    }

    public static void PlayAllPairsInRound(
        Competition competition,
        Stage stage,
        int roundNumber,
        IClock clock,
        List<Match> matches,
        IReadOnlyList<Stage> competitionStages,
        int homeGoals = 2,
        int awayGoals = 0)
    {
        foreach (var pairKey in stage.BracketPairs
                     .Where(pair => pair.RoundNumber == roundNumber && !pair.IsThirdPlace)
                     .Select(pair => pair.PairKey))
        {
            PlayAndApplyIntraPhase(
                competition,
                stage,
                pairKey,
                clock,
                matches,
                competitionStages,
                homeGoals,
                awayGoals);
        }
    }

    public static Stage CreatePeer(Competition competition, IClock clock, int slotCount = 3)
    {
        var peer = Stage.Create(competition.Id, new StageName("Peer"), SampleRegulations.Standard(), clock);
        competition.AddStage(peer.Id, clock);
        for (var i = 1; i <= slotCount; i++)
        {
            peer.AddSlot($"S{i}");
        }

        return peer;
    }

    public static void WireTerminalSortiesToPeer(
        Competition competition,
        Stage cup,
        Stage peer,
        IClock clock,
        params string[] destinationSlotKeys)
    {
        _ = competition;
        var terminalRoundNumber = cup.CupShape!.RoundCount;
        var terminalRound = cup.Rounds.Single(round => round.CupTreeRoundNumber == terminalRoundNumber);
        var terminalPairCount = cup.BracketPairs
            .Count(pair => pair.RoundNumber == terminalRoundNumber && !pair.IsThirdPlace);
        while (peer.Slots.Count < terminalPairCount)
        {
            peer.AddSlot($"S{peer.Slots.Count + 1}");
        }

        var slotKeys = destinationSlotKeys.Length > 0
            ? destinationSlotKeys
            : [.. peer.Slots.Take(terminalPairCount).Select(slot => slot.SlotKey)];

        ReplaceStageProgressionRules.Execute(
            cup,
            [
                new ProgressionIntentSpec(
                    null,
                    1,
                    terminalRound.Id,
                    ProgressionOutcome.Winner,
                    peer.Id,
                    slotKeys)
            ],
            clock,
            CompetitionInboundFeeds.CompetitionOwning(clock, [cup, peer]),
            [cup, peer],
            new[] { cup, peer }.DrawsByStage());
    }

    public static Round RequireRound(Stage stage, int cupTreeRoundNumber) =>
        stage.Rounds.Single(round => round.CupTreeRoundNumber == cupTreeRoundNumber);

    public static ResolutionOccupantAssessment RequireStaleSlot(
        Competition competition,
        IReadOnlyList<Stage> stages,
        IReadOnlyList<Match> matches,
        Func<ResolutionOccupantAssessment, bool>? filter = null)
    {
        filter ??= assessment =>
            assessment.SourcePathId.StartsWith("C|", StringComparison.Ordinal)
            && assessment.SlotKey?.StartsWith('T', StringComparison.Ordinal) == true;
        return ResolutionFreshnessDetector.Inspect(competition, stages, stages.DrawsByStage(), Summaries(matches), new Dictionary<StageId, StageStandingPenalties>())
            .First(assessment =>
                assessment is { State: StructureResolutionFreshness.Perime, SlotKey: not null }
                && filter(assessment));
    }

    public static CascadeReplaceTarget TargetForAssessment(ResolutionOccupantAssessment assessment) =>
        new(
            StructureResolutionOccupantTarget.Slot,
            assessment.EntryId,
            assessment.SlotKey,
            null);

    public static void MaterializeEntireEntryRound(
        Competition competition,
        Stage stage,
        IClock clock,
        List<Match> matches,
        IReadOnlyList<Stage> competitionStages) =>
        Track(
            matches,
            MaterializeCupFromOccupiedSlots.Execute(
                competition,
                stage,
                stage.DrawsOf(),
                null,
                [],
                clock,
                competitionStages,
                new Dictionary<StageId, StageStandingPenalties>(),
                planEntireRound: true));

    public static void PlayAllBracketPairsThroughRound(
        Competition competition,
        Stage stage,
        int throughRoundNumber,
        IClock clock,
        List<Match> matches,
        IReadOnlyList<Stage> competitionStages,
        int homeGoals = 2,
        int awayGoals = 0)
    {
        for (var round = 1; round <= throughRoundNumber; round++)
        {
            foreach (var pairKey in stage.BracketPairs
                         .Where(pair => pair.RoundNumber == round && !pair.IsThirdPlace)
                         .Select(pair => pair.PairKey)
                         .OrderBy(key => key, StringComparer.Ordinal))
            {
                PlayAndApplyIntraPhase(
                    competition,
                    stage,
                    pairKey,
                    clock,
                    matches,
                    competitionStages,
                    homeGoals,
                    awayGoals);
            }
        }
    }

    public static (Competition Competition, Stage Stage) ConfigureEightTeamThreeRoundCup(
        IClock clock,
        bool thirdPlace = false) =>
        ConfigureCupTree(clock, 4, 3, thirdPlace);
}
