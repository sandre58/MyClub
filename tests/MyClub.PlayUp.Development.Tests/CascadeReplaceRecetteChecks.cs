// -----------------------------------------------------------------------
// <copyright file="CascadeReplaceRecetteChecks.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Application;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Application.Stages.CascadeReplace;
using MyClub.PlayUp.Development.Scenarios;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Development.Tests;

/// <summary>
/// Checks on the five <c>cascade-replace-recette</c> competitions, whatever the store (PostgreSQL or in memory):
/// each runs the product's <see cref="CascadeReplace"/> on the seeded stale state.
/// </summary>
internal static class CascadeReplaceRecetteChecks
{
    /// <summary>First place of a two-team "Finale": the league winner's place.</summary>
    private const string FirstPlace = "S1";

    private static readonly FakeClock Clock = new(new DateTimeOffset(2026, 11, 5, 18, 0, 0, TimeSpan.Zero));

    /// <summary>Runs the check that matches the competition's name.</summary>
    /// <param name="competition">Seeded competition.</param>
    /// <param name="stages">Its stages, loaded for update.</param>
    /// <param name="drawsByStage">Draws of those stages.</param>
    /// <param name="matches">Its matches, loaded for update.</param>
    public static void Check(Competition competition, IReadOnlyList<Stage> stages, IReadOnlyDictionary<StageId, StageDraws> drawsByStage, IReadOnlyList<Match> matches)
    {
        switch (competition.Name.Value)
        {
            case CascadeReplaceRecetteNames.Simple:
                Simple(competition, stages, drawsByStage, matches);
                break;
            case CascadeReplaceRecetteNames.Played:
                Played(competition, stages, drawsByStage, matches);
                break;
            case CascadeReplaceRecetteNames.Transitive:
                Transitive(competition, stages, drawsByStage, matches);
                break;
            case CascadeReplaceRecetteNames.Completed:
                Refused(competition, stages, drawsByStage, matches, ApplicationErrorCodes.CascadeReplaceCompleted);
                break;
            case CascadeReplaceRecetteNames.Direct:
                Refused(competition, stages, drawsByStage, matches, ApplicationErrorCodes.CascadeReplaceDirectAssignment);
                break;
            default:
                throw new InvalidOperationException($"Unexpected competition '{competition.Name.Value}'.");
        }
    }

    private static CascadeReplaceTarget FirstPlaceTarget(Stage stage) =>
        new(
            StructureResolutionOccupantTarget.Slot,
            stage.FindSlot(FirstPlace)!.EntryId!.Value.Value,
            FirstPlace,
            null);

    private static void Simple(Competition competition, IReadOnlyList<Stage> stages, IReadOnlyDictionary<StageId, StageDraws> drawsByStage, IReadOnlyList<Match> matches)
    {
        var cup = stages.Single(stage => stage.Name.Value == "Finale");
        var final = matches.Single(match => match.StageId.Equals(cup.Id));
        final.Status.Should().Be(MatchStatus.Scheduled);
        var before = cup.FindSlot(FirstPlace)!.EntryId!.Value;

        var result = CascadeReplace.Execute(competition, cup.Id, FirstPlaceTarget(cup), stages, drawsByStage, matches, Clock, new Dictionary<StageId, StageStandingPenalties>());

        result.PlayedMatches.Should().BeEmpty();
        final.Status.Should().Be(MatchStatus.Scheduled);
        final.HomeEntryId.Should().NotBe(before);
        cup.FindSlot(FirstPlace)!.EntryId.Should().NotBe(before);
    }

    private static void Played(Competition competition, IReadOnlyList<Stage> stages, IReadOnlyDictionary<StageId, StageDraws> drawsByStage, IReadOnlyList<Match> matches)
    {
        var cup = stages.Single(stage => stage.Name.Value == "Finale");
        var final = matches.Single(match => match.StageId.Equals(cup.Id));
        final.Status.Should().Be(MatchStatus.Finished);
        final.RecordedGoals.Should().NotBeEmpty();

        var result = CascadeReplace.Execute(competition, cup.Id, FirstPlaceTarget(cup), stages, drawsByStage, matches, Clock, new Dictionary<StageId, StageStandingPenalties>());

        result.PlayedMatches.Should().ContainSingle().Which.MatchId.Should().Be(final.Id.Value);
        final.Status.Should().Be(MatchStatus.Scheduled);
        final.Result.Should().BeNull();
        final.RecordedGoals.Should().BeEmpty();
        final.DeclaredParticipations.Should().BeEmpty();
    }

    private static void Transitive(Competition competition, IReadOnlyList<Stage> stages, IReadOnlyDictionary<StageId, StageDraws> drawsByStage, IReadOnlyList<Match> matches)
    {
        var middle = stages.Single(stage => stage.Name.Value == "Milieu");
        var final = stages.Single(stage => stage.Name.Value == "Finale");
        var stale = Inspect(competition, stages, drawsByStage, matches).Single(row =>
            row.StageId == middle.Id.Value
            && row is { Target: StructureResolutionOccupantTarget.Group, State: StructureResolutionFreshness.Perime });
        var group = middle.Groups.Single(candidate => candidate.Id.Value == stale.GroupId);
        var before = new EntryId(stale.EntryId);
        final.Slots.Select(slot => slot.EntryId).Should()
            .Contain(before, "the stale group winner went on to the final");

        CascadeReplace.Execute(
            competition,
            middle.Id,
            new CascadeReplaceTarget(StructureResolutionOccupantTarget.Group, stale.EntryId, null, stale.GroupId),
            stages,
            drawsByStage,
            matches,
            Clock,
            new Dictionary<StageId, StageStandingPenalties>());

        group.EntryIds.Should().NotContain(before).And.HaveCount(2);
        final.Slots.Select(slot => slot.EntryId).Should().NotContain(before);
        middle.CompositionEntries.Should().NotContain(entry => entry.EntryId.Equals(before));
    }

    private static void Refused(
        Competition competition,
        IReadOnlyList<Stage> stages,
        IReadOnlyDictionary<StageId, StageDraws> drawsByStage,
        IReadOnlyList<Match> matches,
        string code)
    {
        var occupant = Inspect(competition, stages, drawsByStage, matches).Single(row =>
            row is { Target: StructureResolutionOccupantTarget.Slot, SlotKey: FirstPlace });
        var act = () => CascadeReplace.Execute(
            competition,
            new StageId(occupant.StageId),
            new CascadeReplaceTarget(occupant.Target, occupant.EntryId, occupant.SlotKey, occupant.GroupId),
            stages,
            drawsByStage,
            matches,
            Clock,
            new Dictionary<StageId, StageStandingPenalties>());
        act.Should().Throw<ApplicationFailureException>().Which.Code.Should().Be(code);
    }

    private static IReadOnlyList<ResolutionOccupantAssessment> Inspect(
        Competition competition,
        IReadOnlyList<Stage> stages,
        IReadOnlyDictionary<StageId, StageDraws> drawsByStage,
        IReadOnlyList<Match> matches) =>
        ResolutionFreshnessDetector.Inspect(
            competition,
            stages,
            drawsByStage,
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
                    ]),
            new Dictionary<StageId, StageStandingPenalties>());
}
