// -----------------------------------------------------------------------
// <copyright file="InboundQualificationSeatProjection.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Application.Standings;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Domain.Standings;

namespace MyClub.PlayUp.Application.Reads;

/// <summary>
/// Read-side qualification seat inference when apply witnesses are missing (legacy data)
/// but standings and destination composition already reflect an applied qual.
/// </summary>
internal static class InboundQualificationSeatProjection
{
    internal static EntryId? TryResolveSeat(
        QualificationPath path,
        Stage sourceStage,
        Stage destination,
        IReadOnlyDictionary<StageId, IReadOnlyList<MatchSummaryRow>>? matchSummariesByStage,
        IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage)
    {
        if (sourceStage.Status is not (StageStatus.Completed or StageStatus.Running))
        {
            return null;
        }

        if (matchSummariesByStage is null
            || !matchSummariesByStage.TryGetValue(sourceStage.Id, out var rows)
            || rows.Count == 0)
        {
            return null;
        }

        // An empty slot can never be satisfied: no need to rank anyone.
        if (path.Destination is { TargetsForm: false, TargetsPopulation: false, TargetsGroup: false }
            && destination.FindSlot(path.Destination.SlotKey)?.EntryId is null)
        {
            return null;
        }

        var matches = rows.Select(ToAttentionSlice).ToArray();

        // Witness missing on older data: the full table is what an earlier apply selected from.
        Standing standing;
        try
        {
            var standings = PhaseStandings.From(null, sourceStage, matches, penaltiesByStage);
            if (!standings.HasPlayedMatches)
            {
                return null;
            }

            standing = standings.Resolve(path);
        }
        catch (Exception exception) when (exception is DomainException or ApplicationFailureException)
        {
            return null;
        }

        QualificationInstruction? instruction;
        try
        {
            instruction = QualificationApplier.Apply(path, standing);
        }
        catch (Exception exception) when (exception is DomainException or ApplicationFailureException)
        {
            return null;
        }

        return instruction is null || DestinationSatisfaction.IsAttributedToAnotherPath(destination, sourceStage.Id, path, instruction.EntryId) ? null : DestinationSatisfaction.EvaluateQualification(destination, sourceStage.Id, path, instruction.EntryId) == DestinationSatisfaction.Kind.Satisfied || ((path.Destination.TargetsForm || path.Destination.TargetsPopulation) && destination.CompositionEntries.Any(entry => entry.EntryId.Equals(instruction.EntryId))) ? instruction.EntryId : null;
    }

    private static MatchAttentionSlice ToAttentionSlice(MatchSummaryRow row) =>
        new(
            row.Id,
            row.StageId,
            row.Status,
            row.HomeEntryId,
            row.AwayEntryId,
            row.Result);
}
