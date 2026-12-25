// -----------------------------------------------------------------------
// <copyright file="OverviewAssembler.Outcome.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Reads;

public static partial class OverviewAssembler
{
    /// <summary>
    /// Projects CompetitionOutcome for the Completed Result surface.
    /// Includes Host <see cref="CompetitionOutcomeDto.Presentation"/> (Winner | Podium).
    /// Null when Abandoned, no places, or places that cannot conclude a presentable Result
    /// (no unique rank-1 and not a Top-3 podium case).
    /// </summary>
    internal static CompetitionOutcomeDto? BuildCompetitionOutcome(
        Competition competition,
        IReadOnlyList<Stage> stages,
        IReadOnlyDictionary<StageId, IReadOnlyList<MatchSummaryRow>> matchesByStage,
        StructureFormatKind? formatKind,
        IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage)
    {
        if (competition.Status is not (CompetitionStatus.Completed or CompetitionStatus.Archived))
        {
            return null;
        }

        // Abandoned: no final sporting result to project (G7 — Completed ≠ outcome).
        if (competition.CompletionMode == CompletionMode.Abandoned)
        {
            return null;
        }

        var names = EntryDisplayNames.ToMap(competition);

        // Explicit placement awards (Cup / classification / consolation) when rules exist and fixtures are decided.
        var awardPlaces = ProjectFinalRankingPlaces(stages, matchesByStage, names);
        if (awardPlaces.Count > 0)
        {
            return TryCreateOutcome(awardPlaces, false);
        }

        // Championship RR (and Swiss Overall): final Standing is the competition result → Podium.
        if (formatKind is not (StructureFormatKind.Championship or StructureFormatKind.Swiss)) return null;
        var standing = ProjectStandingOutcomePlaces(competition, stages, matchesByStage, penaltiesByStage);
        return standing is null ? null : TryCreateOutcome(standing, true);

        // Groups-only / Cup without FinalRankingRules → no inventable competition outcome.
    }

    /// <summary>
    /// Host presentation for Result: Podium (standing or ranks 1–3) vs Winner (unique rank 1 only).
    /// Returns null when neither mode applies — SPA silence (no fake champion).
    /// </summary>
    internal static string? ResolveOutcomePresentation(
        IReadOnlyList<FinalRankingDto> places,
        bool fromStanding)
    {
        if (places.Count == 0)
        {
            return null;
        }

        if (fromStanding)
        {
            return OutcomePresentationPodium;
        }

        var rank1Count = places.Count(place => place.Rank == 1);
        var hasRank2 = places.Any(place => place.Rank == 2);
        var hasRank3 = places.Any(place => place.Rank == 3);

        return rank1Count switch
        {
            1 when hasRank2 && hasRank3 => OutcomePresentationPodium,
            1 => OutcomePresentationWinner,
            _ => null
        };
    }

    private static CompetitionOutcomeDto? TryCreateOutcome(
        IReadOnlyList<FinalRankingDto> places,
        bool fromStanding)
    {
        var presentation = ResolveOutcomePresentation(places, fromStanding);
        return presentation is null ? null : new CompetitionOutcomeDto(places, presentation);
    }

    private static IReadOnlyList<FinalRankingDto> ProjectFinalRankingPlaces(
        IReadOnlyList<Stage> stages,
        IReadOnlyDictionary<StageId, IReadOnlyList<MatchSummaryRow>> matchesByStage,
        IReadOnlyDictionary<EntryId, string> names)
    {
        var instructions = ResolveFinalRankings.Execute(stages, matchesByStage);
        return
        [
            .. instructions.Select(instruction =>
            {
                var displayName = EntryDisplayNames.Resolve(names, instruction.EntryId) ??
                                  instruction.EntryId.Value.ToString();
                return new FinalRankingDto(instruction.Rank, instruction.EntryId.Value, displayName);
            })
        ];
    }

    private static IReadOnlyList<FinalRankingDto>? ProjectStandingOutcomePlaces(
        Competition competition,
        IReadOnlyList<Stage> stages,
        IReadOnlyDictionary<StageId, IReadOnlyList<MatchSummaryRow>> matchesByStage,
        IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage)
    {
        var reference = ResolveReferenceStage(competition, stages);
        if (reference is null)
        {
            return null;
        }

        var matches = matchesByStage.TryGetValue(reference.Id, out var list) ? list : [];
        var section = ConsultationAssembler.ProjectStandingsForStage(competition, reference, matches, penaltiesByStage);
        if (!section.Applicable)
        {
            return null;
        }

        var overall = section.Tables.FirstOrDefault(table =>
            string.Equals(table.Scope, ConsultationAssembler.ScopeOverall, StringComparison.Ordinal));
        return overall is null || overall.Rows.Count == 0
            ? null
            : [.. overall.Rows.Select(row => new FinalRankingDto(row.Position, row.EntryId, row.DisplayName))];
    }
}
