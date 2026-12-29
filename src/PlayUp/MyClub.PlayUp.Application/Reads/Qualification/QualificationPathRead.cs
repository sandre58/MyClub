// -----------------------------------------------------------------------
// <copyright file="QualificationPathRead.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Domain.Standings;

namespace MyClub.PlayUp.Application.Reads;

/// <summary>
/// One evaluated qualification path of a source phase.
/// </summary>
/// <param name="Source">Phase that owns the path.</param>
/// <param name="Path">Qualification path.</param>
/// <param name="Destination">Destination phase when it belongs to the competition.</param>
/// <param name="ExpectedEntryId">Team the current standing selects.</param>
/// <param name="Satisfaction">Destination satisfaction, or <see langword="null"/> when the destination is missing.</param>
/// <param name="AppliedBeforeWithdrawal">Whether an applied qualification must not be replayed after a withdrawal.</param>
internal sealed record QualificationPathRead(
    Stage Source,
    QualificationPath Path,
    Stage? Destination,
    EntryId ExpectedEntryId,
    DestinationSatisfaction.Kind? Satisfaction,
    bool AppliedBeforeWithdrawal);

/// <summary>
/// Evaluates qualification paths of a source phase with the same standings, appliers, and skips as Needs Attention.
/// </summary>
internal static class QualificationPathReads
{
    /// <summary>
    /// Collects evaluable qualification paths of <paramref name="source"/>.
    /// Empty when the source has no paths, standings cannot be built, or no match counts yet.
    /// </summary>
    internal static IReadOnlyList<QualificationPathRead> Collect(
        Competition competition,
        Stage source,
        IReadOnlyList<Stage> stages,
        IReadOnlyList<MatchAttentionSlice> matches,
        IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage)
    {
        ArgumentNullException.ThrowIfNull(competition);
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(stages);
        ArgumentNullException.ThrowIfNull(matches);
        ArgumentNullException.ThrowIfNull(penaltiesByStage);

        var paths = source.Regulation.QualificationRules?.Paths;
        if (paths is null || paths.Count == 0)
        {
            return [];
        }

        PhaseStandings standings;
        try
        {
            standings = PhaseStandings.From(competition, source, matches, penaltiesByStage);
        }
        catch (Exception exception) when (exception is DomainException or ApplicationFailureException)
        {
            return [];
        }

        // Nothing is expected from a phase before one of its matches counts.
        if (!standings.HasPlayedMatches)
        {
            return [];
        }

        var vacated = standings.VacatedPathOrders();
        var reads = new List<QualificationPathRead>();
        foreach (var path in paths)
        {
            if (vacated.Contains(path.Order))
            {
                continue;
            }

            Standing standing;
            try
            {
                standing = standings.Resolve(path);
            }
            catch (Exception exception) when (exception is DomainException or ApplicationFailureException)
            {
                continue;
            }

            QualificationInstruction? instruction;
            try
            {
                instruction = QualificationApplier.Apply(path, standing);
            }
            catch (Exception exception) when (exception is DomainException or ApplicationFailureException)
            {
                continue;
            }

            if (instruction is null)
            {
                continue;
            }

            var destination = stages.FirstOrDefault(stage => stage.Id.Equals(path.Destination.StageId));
            if (destination is null)
            {
                reads.Add(new QualificationPathRead(
                    source,
                    path,
                    Destination: null,
                    instruction.EntryId,
                    Satisfaction: null,
                    AppliedBeforeWithdrawal: false));
                continue;
            }

            // After a withdrawal the selection can move. An applied qualification is not replayed:
            // the freshness warning reports it instead of a blocking item.
            // Older data holds no provenance: the destination then matches the ranking without withdrawals.
            var appliedBeforeWithdrawal = standings.HasWithdrawnParticipant
                                          && (DestinationSatisfaction.HoldsQualificationResolution(
                                                  destination,
                                                  source.Id,
                                                  path)
                                              || (standings.SelectIgnoringWithdrawals(path) is { } earlier
                                                  && DestinationSatisfaction.EvaluateQualification(
                                                      destination,
                                                      source.Id,
                                                      path,
                                                      earlier) == DestinationSatisfaction.Kind.Satisfied));

            reads.Add(new QualificationPathRead(
                source,
                path,
                destination,
                instruction.EntryId,
                DestinationSatisfaction.EvaluateQualification(
                    destination,
                    source.Id,
                    path,
                    instruction.EntryId),
                appliedBeforeWithdrawal));
        }

        return reads;
    }
}
