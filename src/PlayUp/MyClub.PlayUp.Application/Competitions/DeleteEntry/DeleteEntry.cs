// -----------------------------------------------------------------------
// <copyright file="DeleteEntry.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Competitions;

/// <summary>
/// Application use case: hard-delete an entry during construction (Draft/Ready).
/// Detaches and removes matches that reference the entry, then frees the places the
/// entry occupied (slots and direct assignments) on Draft stages.
/// </summary>
public static class DeleteEntry
{
    /// <summary>
    /// Deletes matches referencing the entry, then deletes the entry.
    /// </summary>
    public static void Execute(
        Competition competition,
        EntryId entryId,
        IReadOnlyList<Stage> competitionStages,
        IReadOnlyList<Match> competitionMatches,
        IReadOnlyDictionary<StageId, StageSchedule> schedulesByStage,
        IMatchRepository matchRepository,
        IClock clock)
    {
        ArgumentNullException.ThrowIfNull(competition);
        ArgumentNullException.ThrowIfNull(competitionStages);
        ArgumentNullException.ThrowIfNull(competitionMatches);
        ArgumentNullException.ThrowIfNull(schedulesByStage);
        ArgumentNullException.ThrowIfNull(matchRepository);
        ArgumentNullException.ThrowIfNull(clock);

        _ = competition.GetEntry(entryId);
        EnsureStageMutationsRemainDraftOnly(entryId, competitionStages, competitionMatches);
        RemoveMatchesForEntry(entryId, competitionStages, competitionMatches, schedulesByStage, matchRepository, clock);
        foreach (var stage in competitionStages)
        {
            stage.RemoveCompositionEntryIfPresent(entryId, clock);
            stage.ReleasePlacesHeldByDeletedEntry(entryId, clock);
        }

        competition.DeleteEntry(entryId, clock);
    }

    /// <summary>
    /// Composition removal stays Draft-only. Detach is a match-production mutation, so
    /// <see cref="DeleteEntry"/> keeps the same Draft-only gate instead of opening Ready.
    /// </summary>
    internal static void EnsureStageMutationsRemainDraftOnly(
        EntryId entryId,
        IReadOnlyList<Stage> competitionStages,
        IReadOnlyList<Match> competitionMatches)
    {
        var stagesById = competitionStages.ToDictionary(stage => stage.Id);
        foreach (var match in competitionMatches.Where(candidate => candidate.Involves(entryId)))
        {
            if (!stagesById.TryGetValue(match.StageId, out var stage))
            {
                continue;
            }

            if (stage.FindFixtureIdContainingMatch(match.Id) is null)
            {
                continue;
            }

            EnsureDraftOnlyStageMutation(stage);
        }

        foreach (var stage in competitionStages)
        {
            if (!StageHoldsComposition(stage, entryId))
            {
                continue;
            }

            EnsureDraftOnlyStageMutation(stage);
        }
    }

    private static bool StageHoldsComposition(Stage stage, EntryId entryId) =>
        stage.ManualEntries.Any(entry => entry.EntryId.Equals(entryId))
        || stage.CompositionEntries.Any(entry => entry.EntryId.Equals(entryId))
        || stage.Groups.Any(group => group.EntryIds.Contains(entryId))
        || stage.FormPathResolutions.Any(resolution => resolution.EntryId.Equals(entryId))
        || stage.Slots.Any(slot => slot.EntryId is { } occupant && occupant.Equals(entryId))
        || stage.DirectAssignments.Any(assignment => assignment.EntryId.Equals(entryId))
        || stage.SwissByeHistory.Any(bye => bye.EntryId.Equals(entryId));

    private static void EnsureDraftOnlyStageMutation(Stage stage)
    {
        if (stage.Capabilities.CanEditStructure)
        {
            return;
        }

        throw new DomainException(
            $"Structure cannot be modified when status is '{stage.Status}'.",
            StageErrorCodes.StructureLocked);
    }

    internal static void RemoveMatchesForEntry(
        EntryId entryId,
        IReadOnlyList<Stage> competitionStages,
        IReadOnlyList<Match> competitionMatches,
        IReadOnlyDictionary<StageId, StageSchedule> schedulesByStage,
        IMatchRepository matchRepository,
        IClock clock)
    {
        var stagesById = competitionStages.ToDictionary(stage => stage.Id);
        foreach (var match in competitionMatches.Where(candidate => candidate.Involves(entryId)))
        {
            if (stagesById.TryGetValue(match.StageId, out var stage))
            {
                var fixtureId = stage.FindFixtureIdContainingMatch(match.Id);
                if (fixtureId is { } attached)
                {
                    stage.DetachMatch(attached, match.Id, clock);
                }

                if (schedulesByStage.TryGetValue(stage.Id, out var schedule))
                {
                    schedule.ClearMatchPlacements([match.Id]);
                }
            }

            matchRepository.Remove(match);
        }
    }
}
