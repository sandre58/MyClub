// -----------------------------------------------------------------------
// <copyright file="SwissCaseRoundOne.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Globalization;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.TestKit;

/// <summary>
/// Places a Swiss composition on entry-round cases and creates round 1 from those cases.
/// </summary>
public static class SwissCaseRoundOne
{
    /// <summary>
    /// Assigns composition entries to S1..SN in key order. Entries already placed are skipped.
    /// </summary>
    public static void PlaceComposition(Stage stage, IReadOnlyList<Stage> competitionStages, IClock clock)
    {
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(competitionStages);
        ArgumentNullException.ThrowIfNull(clock);

        var placed = stage.Slots
            .Select(slot => slot.EntryId)
            .Where(entryId => entryId is not null)
            .Select(entryId => entryId!.Value)
            .ToHashSet();
        var entries = stage.CompositionEntries
            .Select(entry => entry.EntryId)
            .Where(entryId => !placed.Contains(entryId))
            .ToArray();
        var slots = stage.Slots
            .Where(slot => slot.EntryId is null)
            .OrderBy(slot => int.Parse(slot.SlotKey[1..], CultureInfo.InvariantCulture))
            .ToArray();
        var count = Math.Min(entries.Length, slots.Length);
        var inboundFeeds = CompetitionInboundFeeds.For(stage, competitionStages);
        for (var index = 0; index < count; index++)
        {
            stage.AssignEntryToSlot(slots[index].SlotKey, entries[index], inboundFeeds, clock);
        }
    }

    /// <summary>
    /// Creates every round-1 confrontation from occupied cases, including the bye when N is odd.
    /// The stage must already be Ready.
    /// </summary>
    public static IReadOnlyList<Match> Materialize(
        Competition competition,
        Stage stage,
        StageDraws draws,
        IClock clock,
        IReadOnlyList<Stage> competitionStages)
    {
        ArgumentNullException.ThrowIfNull(competition);
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(competitionStages);

        return MaterializeCupFromOccupiedSlots.Execute(
            competition,
            stage,
            draws,
            null,
            [],
            clock,
            competitionStages,
            new Dictionary<StageId, StageStandingPenalties>(),
            planEntireRound: true).CreatedMatches;
    }
}
