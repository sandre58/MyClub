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
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Domain.Standings;

namespace MyClub.PlayUp.Application.Reads;

public static partial class OverviewAssembler
{
    /// <summary>
    /// Projects CompetitionOutcome for the Completed Result surface.
    /// Includes Host <see cref="CompetitionOutcomeDto.Presentation"/> (Winner | Podium).
    /// Null when Abandoned or Administrative, no played match, no places, a full tie for first,
    /// a withdrawn Cup winner, or places that cannot conclude a presentable Result.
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

        // Administrative completion and abandonment publish no sporting result.
        if (competition.CompletionMode is CompletionMode.Abandoned or CompletionMode.Administrative)
        {
            return null;
        }

        var names = EntryDisplayNames.ToMap(competition);
        var withdrawn = WithdrawnEntryIds(competition);

        // Explicit placement awards (Cup / classification / consolation) when rules exist and fixtures are decided.
        var awardPlaces = ProjectFinalRankingPlaces(stages, matchesByStage, names);
        if (awardPlaces.Count > 0)
        {
            return ProjectAwardOutcome(awardPlaces, matchesByStage, withdrawn);
        }

        // Championship RR (and Swiss Overall): final Standing is the competition result.
        if (formatKind is not (StructureFormatKind.Championship or StructureFormatKind.Swiss)) return null;
        var standing = ProjectStandingOutcomePlaces(
            competition,
            stages,
            matchesByStage,
            penaltiesByStage,
            withdrawn);
        return standing is null ? null : TryCreateOutcome(standing, true);

        // Groups-only / Cup without FinalRankingRules → no inventable competition outcome.
    }

    /// <summary>
    /// Host presentation for Result: Podium (standing or remaining ranks 2 or 3) vs Winner (unique rank 1 only).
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
            return places.Count == 1 ? OutcomePresentationWinner : OutcomePresentationPodium;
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

    private static CompetitionOutcomeDto? ProjectAwardOutcome(
        IReadOnlyList<FinalRankingDto> awardPlaces,
        IReadOnlyDictionary<StageId, IReadOnlyList<MatchSummaryRow>> matchesByStage,
        HashSet<Guid> withdrawn)
    {
        if (!HasPlayedMatch(matchesByStage.Values.SelectMany(matches => matches)))
        {
            return null;
        }

        var originalPresentation = ResolveOutcomePresentation(awardPlaces, false);
        if (originalPresentation is null)
        {
            return null;
        }

        var winner = awardPlaces.FirstOrDefault(place => place.Rank == 1);
        if (winner is null || withdrawn.Contains(winner.EntryId))
        {
            return null;
        }

        var remaining = awardPlaces.Where(place => !withdrawn.Contains(place.EntryId)).ToArray();
        if (remaining.Length == 0)
        {
            return null;
        }

        var presentation = originalPresentation == OutcomePresentationWinner
            ? OutcomePresentationWinner
            : remaining.Any(place => place.Rank is 2 or 3)
                ? OutcomePresentationPodium
                : OutcomePresentationWinner;
        return new CompetitionOutcomeDto(remaining, presentation);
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
        IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage,
        HashSet<Guid> withdrawn)
    {
        var reference = ResolveReferenceStage(competition, stages);
        if (reference is null)
        {
            return null;
        }

        var matches = matchesByStage.TryGetValue(reference.Id, out var list) ? list : [];
        if (!HasPlayedMatch(matches))
        {
            return null;
        }

        var section = ConsultationAssembler.ProjectStandingsForStage(competition, reference, matches, penaltiesByStage);
        if (!section.Applicable)
        {
            return null;
        }

        var overall = section.Tables.FirstOrDefault(table =>
            string.Equals(table.Scope, ConsultationAssembler.ScopeOverall, StringComparison.Ordinal));
        if (overall is null || overall.Rows.Count == 0)
        {
            return null;
        }

        // Ties stay on the cached full standing of the reference phase; consultation supplies names and order.
        var standing = PhaseStandings.From(competition, reference, matches, penaltiesByStage).Overall();
        var eligible = overall.Rows.Where(row => !withdrawn.Contains(row.EntryId)).ToList();
        if (eligible.Count == 0)
        {
            return null;
        }

        var eligibleIds = eligible.Select(row => row.EntryId).ToHashSet();
        var publishCount = eligible.Count;
        var compared = Math.Min(3, eligible.Count);
        for (var index = 0; index < compared; index++)
        {
            if (index + 1 < eligible.Count &&
                AreCompletelyTied(standing, eligible[index].EntryId, eligible[index + 1].EntryId, eligibleIds))
            {
                publishCount = index;
                break;
            }
        }

        if (publishCount == 0)
        {
            return null;
        }

        return
        [
            .. eligible
                .Take(publishCount)
                .Select((row, index) => new FinalRankingDto(index + 1, row.EntryId, row.DisplayName))
        ];
    }

    private static bool AreCompletelyTied(
        Standing standing,
        Guid left,
        Guid right,
        HashSet<Guid> eligibleIds)
    {
        foreach (var group in standing.CompleteTies)
        {
            var ids = group.Select(entryId => entryId.Value).ToArray();
            if (!ids.Contains(left) || !ids.Contains(right))
            {
                continue;
            }

            return ids.Count(eligibleIds.Contains) >= 2;
        }

        return false;
    }

    private static bool HasPlayedMatch(IEnumerable<MatchSummaryRow> matches) =>
        matches.Any(match =>
            match.Status == MatchStatus.Finished &&
            match.Result?.Type == ResultType.Played &&
            match.HomeEntryId is not null &&
            match.AwayEntryId is not null);

    private static HashSet<Guid> WithdrawnEntryIds(Competition competition) =>
    [
        .. competition.Entries
            .Where(entry => entry.Status == EntryStatus.Withdrawn)
            .Select(entry => entry.Id.Value)
    ];
}
