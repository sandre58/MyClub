// -----------------------------------------------------------------------
// <copyright file="QualificationStandingFactory.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Standings;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Domain.Standings;

namespace MyClub.PlayUp.Application.Stages;

/// <summary>
/// Builds overall / group standings required by <see cref="ApplyQualification"/> from loaded aggregates.
/// </summary>
public static class QualificationStandingFactory
{
    /// <summary>
    /// Assembles standings for the qualification paths of <paramref name="sourceStage" />.
    /// </summary>
    /// <param name="competition">Owning competition (active entries for overall).</param>
    /// <param name="sourceStage">Stage owning qualification rules.</param>
    /// <param name="matches">Matches of the source stage.</param>
    /// <param name="penaltiesByStage">Standing penalties keyed by stage id (stages without penalties are absent).</param>
    /// <returns>Overall standing (when needed) and per-group standings.</returns>
    public static (Standing? Overall, IReadOnlyDictionary<GroupId, Standing> Groups) Build(
        Competition competition,
        Stage sourceStage,
        IReadOnlyList<Match> matches,
        IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage)
    {
        ArgumentNullException.ThrowIfNull(competition);
        ArgumentNullException.ThrowIfNull(sourceStage);
        ArgumentNullException.ThrowIfNull(matches);

        var paths = sourceStage.Regulation.QualificationRules?.Paths ?? [];
        var penalties = CalculateStanding.ToStandingPenalties(penaltiesByStage, sourceStage.Id);
        var rules = sourceStage.Regulation.StandingRules
                    ?? throw new ApplicationFailureException(
                        "Standing rules are required to calculate qualification standings.",
                        ApplicationErrorCodes.StandingRulesRequired);

        var needsOverall = paths.Any(path =>
            path.Source.Scope != RankingScope.AcrossGroups && !isGroupScoped(path));
        var needsGroups = paths.Any(path =>
            isGroupScoped(path) || path.Source.Scope == RankingScope.AcrossGroups);

        Standing? overall = null;
        if (needsOverall)
        {
            var participants = competition.Entries
                .Where(entry => entry.Status == EntryStatus.Active)
                .Select(entry => entry.Id)
                .ToArray();
            if (participants.Length == 0)
            {
                participants =
                [
                    .. matches
                        .Where(match => match is { Status: MatchStatus.Finished, Result: not null })
                        .SelectMany(match =>
                            StandingMatchAssembler.StandingParticipantIds(match.HomeEntryId, match.AwayEntryId))
                        .Distinct()
                ];
            }

            overall = CalculateStanding.Execute(participants, matches, rules, penalties, StandingVenueFilter.All);
        }

        var groupStandings = new Dictionary<GroupId, Standing>();
        if (!needsGroups) return (overall, groupStandings);
        foreach (var group in sourceStage.Groups)
        {
            groupStandings[group.Id] = CalculateStanding.Execute(
                group.EntryIds,
                matches,
                rules,
                penalties,
                StandingVenueFilter.All);
        }

        return (overall, groupStandings);

        static bool isGroupScoped(QualificationPath path) =>
            path.Source.GroupId is not null || path.Source.Scope == RankingScope.Group;
    }

    /// <summary>
    /// Assembles standings from match summary rows already loaded for a read.
    /// Same participant universe and rules as <see cref="Build(Competition, Stage, IReadOnlyList{MatchSummaryRow}, IReadOnlyDictionary{StageId, StageStandingPenalties})"/>.
    /// </summary>
    public static (Standing? Overall, IReadOnlyDictionary<GroupId, Standing> Groups) Build(
        Competition competition,
        Stage sourceStage,
        IReadOnlyList<MatchSummaryRow> matches,
        IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage)
    {
        ArgumentNullException.ThrowIfNull(competition);
        ArgumentNullException.ThrowIfNull(sourceStage);
        ArgumentNullException.ThrowIfNull(matches);

        var paths = sourceStage.Regulation.QualificationRules?.Paths ?? [];
        var penalties = CalculateStanding.ToStandingPenalties(penaltiesByStage, sourceStage.Id);
        var rules = sourceStage.Regulation.StandingRules
                    ?? throw new ApplicationFailureException(
                        "Standing rules are required to calculate qualification standings.",
                        ApplicationErrorCodes.StandingRulesRequired);

        var needsOverall = paths.Any(path =>
            path.Source.Scope != RankingScope.AcrossGroups && !IsGroupScoped(path));
        var needsGroups = paths.Any(path =>
            IsGroupScoped(path) || path.Source.Scope == RankingScope.AcrossGroups);

        Standing? overall = null;
        if (needsOverall)
        {
            var participants = competition.Entries
                .Where(entry => entry.Status == EntryStatus.Active)
                .Select(entry => entry.Id)
                .ToArray();
            if (participants.Length == 0)
            {
                participants =
                [
                    .. matches
                        .Where(match => match is { Status: MatchStatus.Finished, Result: not null })
                        .SelectMany(match =>
                            StandingMatchAssembler.StandingParticipantIds(match.HomeEntryId, match.AwayEntryId))
                        .Distinct()
                ];
            }

            overall = CalculateStanding.Execute(participants, matches, rules, penalties, StandingVenueFilter.All);
        }

        var groupStandings = new Dictionary<GroupId, Standing>();
        if (!needsGroups)
        {
            return (overall, groupStandings);
        }

        foreach (var group in sourceStage.Groups)
        {
            groupStandings[group.Id] = CalculateStanding.Execute(
                group.EntryIds,
                matches,
                rules,
                penalties,
                StandingVenueFilter.All);
        }

        return (overall, groupStandings);
    }

    private static bool IsGroupScoped(QualificationPath path) =>
        path.Source.GroupId is not null || path.Source.Scope == RankingScope.Group;
}
