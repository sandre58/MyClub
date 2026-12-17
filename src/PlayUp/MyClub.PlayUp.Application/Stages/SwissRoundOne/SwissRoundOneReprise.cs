// -----------------------------------------------------------------------
// <copyright file="SwissRoundOneReprise.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Stages;

/// <summary>
/// Fills Swiss team count, cases, and pairs from phases that already exist.
/// Idempotent. A phase whose team count cannot be stored stays without one.
/// Qualification paths are counted and are not written onto cases.
/// </summary>
public static class SwissRoundOneReprise
{
    /// <summary>
    /// Loads every competition and applies <see cref="Apply"/> before the caller opens traffic.
    /// </summary>
    /// <param name="competitions">Competition store.</param>
    /// <param name="stages">Stage store.</param>
    /// <param name="matches">Match store.</param>
    /// <param name="unitOfWork">Unit of work saved after the pass.</param>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    /// <returns>The inventory of the pass.</returns>
    public static async Task<SwissRoundOneRepriseReport> ApplyAsync(
        ICompetitionRepository competitions,
        IStageRepository stages,
        IMatchRepository matches,
        IUnitOfWork unitOfWork,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(competitions);
        ArgumentNullException.ThrowIfNull(stages);
        ArgumentNullException.ThrowIfNull(matches);
        ArgumentNullException.ThrowIfNull(unitOfWork);

        var loaded = new List<SwissRoundOneRepriseCompetition>();
        foreach (var competition in await competitions.ListAsync(cancellationToken).ConfigureAwait(false))
        {
            if (competition.StageIds.Count == 0)
            {
                continue;
            }

            var stageList = await stages
                .GetByIdsForUpdateAsync(competition.StageIds, cancellationToken)
                .ConfigureAwait(false);
            var matchMap = await matches
                .ListByStageIdsForUpdateAsync(competition.StageIds, cancellationToken)
                .ConfigureAwait(false);
            loaded.Add(new SwissRoundOneRepriseCompetition(competition, stageList, matchMap));
        }

        var report = Apply(loaded);
        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return report;
    }

    /// <summary>
    /// Applies the pass to stages already loaded with their matches.
    /// </summary>
    /// <param name="competitions">Competitions, their stages, and their matches.</param>
    /// <returns>The inventory of the pass.</returns>
    public static SwissRoundOneRepriseReport Apply(IReadOnlyList<SwissRoundOneRepriseCompetition> competitions)
    {
        ArgumentNullException.ThrowIfNull(competitions);

        var readyWithoutRoundOne = 0;
        var readyWithEvenRoundOne = 0;
        var readyWithOddRoundOne = 0;
        var runningRoundOneUnplayed = 0;
        var runningLaterRoundsPlayed = 0;
        var suspended = 0;
        var roundOneContainsWithdrawn = 0;
        var rootEntriesExceedRoundOne = 0;
        var nonRoot = 0;
        var nonRootLeftWithoutTeamCount = 0;
        var completed = 0;
        var qualificationRelations = 0;
        var leftWithoutTeamCount = 0;
        var installed = 0;
        var directAssignmentsWithoutOccupant = 0;
        var runningCompositionSlotGaps = 0;
        var swissSlotPaths = 0;
        var orphanCupSlotPaths = 0;
        var progressionRelations = 0;

        foreach (var item in competitions)
        {
            foreach (var stage in item.Stages)
            {
                if (!stage.IsSwiss)
                {
                    continue;
                }

                var relations = CountQualificationRelations(stage, item.Stages);
                qualificationRelations += relations;
                var isRoot = StructureStageInboundTopology.IsRootComposition(stage, item.Stages);
                if (!isRoot)
                {
                    nonRoot++;
                }

                item.MatchesByStage.TryGetValue(stage.Id, out var stageMatches);
                stageMatches ??= [];
                var hadTeamCount = stage.SwissSettings?.TeamCount is not null;

                if (HasRoundOne(stage))
                {
                    var roundOne = ReadRoundOne(stage, stageMatches);
                    if (roundOne is null)
                    {
                        leftWithoutTeamCount++;
                        if (!isRoot && stage.SwissSettings?.TeamCount is null)
                        {
                            nonRootLeftWithoutTeamCount++;
                        }

                        continue;
                    }

                    CountRoundOne(stage, item.Competition, roundOne, stageMatches, isRoot, ref readyWithEvenRoundOne, ref readyWithOddRoundOne, ref runningRoundOneUnplayed, ref runningLaterRoundsPlayed, ref suspended, ref roundOneContainsWithdrawn, ref rootEntriesExceedRoundOne, ref completed);
                    if (Store(stage, roundOne.TeamCount, roundOne.Occupants, roundOne.FixtureLinks) && !hadTeamCount)
                    {
                        installed++;
                    }
                }
                else
                {
                    if (stage.Status == StageStatus.Ready)
                    {
                        readyWithoutRoundOne++;
                    }

                    var places = ChampionshipSwissPhasePlaces.ResolveLegacyPlacesN(item.Competition, stage, item.Stages);
                    if (places is not (>= SwissEntryRound.MinimumTeamCount and <= EntryRules.MaxMaximumTeams))
                    {
                        leftWithoutTeamCount++;
                        if (!isRoot)
                        {
                            nonRootLeftWithoutTeamCount++;
                        }

                        continue;
                    }

                    if (Store(stage, places.Value, occupants: null, fixtureLinks: null) && !hadTeamCount)
                    {
                        installed++;
                    }
                }

                if (stage.SwissSettings?.TeamCount is null)
                {
                    leftWithoutTeamCount++;
                    if (!isRoot)
                    {
                        nonRootLeftWithoutTeamCount++;
                    }
                }
            }

            CountReadOnlyInventory(
                item,
                ref directAssignmentsWithoutOccupant,
                ref runningCompositionSlotGaps,
                ref swissSlotPaths,
                ref orphanCupSlotPaths,
                ref progressionRelations);
        }

        return new SwissRoundOneRepriseReport(
            readyWithoutRoundOne,
            readyWithEvenRoundOne,
            readyWithOddRoundOne,
            runningRoundOneUnplayed,
            runningLaterRoundsPlayed,
            suspended,
            roundOneContainsWithdrawn,
            rootEntriesExceedRoundOne,
            nonRoot,
            nonRootLeftWithoutTeamCount,
            completed,
            qualificationRelations,
            leftWithoutTeamCount,
            installed,
            directAssignmentsWithoutOccupant,
            runningCompositionSlotGaps,
            swissSlotPaths,
            orphanCupSlotPaths,
            progressionRelations);
    }

    /// <summary>
    /// Counts existing data the pass does not rewrite: direct assignments without an occupant,
    /// running Swiss phases whose composition does not match the cases, Swiss case paths,
    /// cup paths whose case no longer exists, and progression paths toward a Swiss phase.
    /// </summary>
    private static void CountReadOnlyInventory(
        SwissRoundOneRepriseCompetition item,
        ref int directAssignmentsWithoutOccupant,
        ref int runningCompositionSlotGaps,
        ref int swissSlotPaths,
        ref int orphanCupSlotPaths,
        ref int progressionRelations)
    {
        foreach (var stage in item.Stages)
        {
            foreach (var assignment in stage.DirectAssignments)
            {
                if (stage.FindSlot(assignment.SlotKey)?.EntryId is null)
                {
                    directAssignmentsWithoutOccupant++;
                }
            }

            if (stage.IsSwiss
                && stage.Status == StageStatus.Running
                && stage.SwissSettings?.TeamCount is not null)
            {
                var composition = stage.CompositionEntries.Select(entry => entry.EntryId).ToHashSet();
                var occupants = stage.Slots
                    .Select(slot => slot.EntryId)
                    .Where(entryId => entryId is not null)
                    .Select(entryId => entryId!.Value)
                    .ToHashSet();
                if (!composition.SetEquals(occupants))
                {
                    runningCompositionSlotGaps++;
                }
            }
        }

        foreach (var source in item.Stages)
        {
            if (source.Regulation.QualificationRules is { } qualification)
            {
                foreach (var path in qualification.Paths)
                {
                    CountDestinationPath(
                        item.Stages,
                        path.Destination.StageId,
                        path.Destination.TargetsSlot,
                        path.Destination.SlotKey,
                        progression: false,
                        ref swissSlotPaths,
                        ref orphanCupSlotPaths,
                        ref progressionRelations);
                }
            }

            if (source.Regulation.ProgressionRules is { } progression)
            {
                foreach (var path in progression.Paths)
                {
                    CountDestinationPath(
                        item.Stages,
                        path.Destination.StageId,
                        path.Destination.TargetsSlot,
                        path.Destination.SlotKey,
                        progression: true,
                        ref swissSlotPaths,
                        ref orphanCupSlotPaths,
                        ref progressionRelations);
                }
            }
        }
    }

    private static void CountDestinationPath(
        IReadOnlyList<Stage> stages,
        StageId destinationId,
        bool targetsSlot,
        string? slotKey,
        bool progression,
        ref int swissSlotPaths,
        ref int orphanCupSlotPaths,
        ref int progressionRelations)
    {
        var destination = stages.FirstOrDefault(stage => stage.Id.Equals(destinationId));
        if (destination is null)
        {
            return;
        }

        if (progression && destination.IsSwiss)
        {
            progressionRelations++;
        }

        if (!targetsSlot)
        {
            return;
        }

        if (destination.IsSwiss)
        {
            swissSlotPaths++;
            return;
        }

        if (StructureSkeleton.InferFormat(destination) == StructureFormatKind.Cup
            && destination.FindSlot(slotKey) is null)
        {
            orphanCupSlotPaths++;
        }
    }

    private static void CountRoundOne(
        Stage stage,
        Competition competition,
        RoundOne roundOne,
        IReadOnlyList<Match> matches,
        bool isRoot,
        ref int readyWithEvenRoundOne,
        ref int readyWithOddRoundOne,
        ref int runningRoundOneUnplayed,
        ref int runningLaterRoundsPlayed,
        ref int suspended,
        ref int roundOneContainsWithdrawn,
        ref int rootEntriesExceedRoundOne,
        ref int completed)
    {
        if (stage.Status == StageStatus.Ready)
        {
            if (roundOne.ByeEntryId is null)
            {
                readyWithEvenRoundOne++;
            }
            else
            {
                readyWithOddRoundOne++;
            }
        }

        if (stage.Status == StageStatus.Running)
        {
            if (LaterRoundPlayed(stage, matches))
            {
                runningLaterRoundsPlayed++;
            }
            else if (roundOne.Matches.All(match => match.Status == MatchStatus.Scheduled))
            {
                runningRoundOneUnplayed++;
            }
        }

        if (stage.Status == StageStatus.Suspended)
        {
            suspended++;
        }

        if (stage.Status == StageStatus.Completed)
        {
            completed++;
        }

        if (RoundOneContainsWithdrawn(competition, roundOne))
        {
            roundOneContainsWithdrawn++;
        }

        if (isRoot && competition.Entries.Count > roundOne.TeamCount)
        {
            rootEntriesExceedRoundOne++;
        }
    }

    private static bool Store(
        Stage stage,
        int teamCount,
        IReadOnlyDictionary<string, EntryId>? occupants,
        IReadOnlyList<SwissEntryRoundFixtureLink>? fixtureLinks)
    {
        // A stored count that differs from the computed one is left unchanged.
        // Install would throw and stop the inventory before the report is written.
        if (stage.SwissSettings?.TeamCount is { } current
            && (current != teamCount || CasesMatch(stage, teamCount, occupants, fixtureLinks)))
        {
            return false;
        }

        stage.InstallSwissEntryRound(teamCount, occupants, fixtureLinks);
        return true;
    }

    private static bool CasesMatch(
        Stage stage,
        int teamCount,
        IReadOnlyDictionary<string, EntryId>? occupants,
        IReadOnlyList<SwissEntryRoundFixtureLink>? fixtureLinks)
    {
        if (stage.Slots.Count != teamCount || stage.BracketPairs.Count != SwissEntryRound.PairCount(teamCount))
        {
            return false;
        }

        if (occupants is not null)
        {
            foreach (var (slotKey, entryId) in occupants)
            {
                if (stage.FindSlot(slotKey)?.EntryId?.Equals(entryId) != true)
                {
                    return false;
                }
            }
        }

        if (fixtureLinks is null)
        {
            return true;
        }

        foreach (var link in fixtureLinks)
        {
            var fixture = stage.GetFixture(link.FixtureId);
            if (!string.Equals(fixture.BracketPairKey, link.PairKey, StringComparison.Ordinal))
            {
                return false;
            }
        }

        return true;
    }

    private static bool HasRoundOne(Stage stage) =>
        stage.Matchdays.Any(matchday => matchday.Number == 1 && matchday.Fixtures.Count > 0);

    private static RoundOne? ReadRoundOne(Stage stage, IReadOnlyList<Match> matches)
    {
        var matchday = stage.Matchdays.First(matchday => matchday.Number == 1 && matchday.Fixtures.Count > 0);
        var byId = matches.ToDictionary(match => match.Id);
        var pairs = new List<(Fixture Fixture, EntryId Home, EntryId Away, Match Match)>();
        foreach (var fixture in matchday.Fixtures)
        {
            if (fixture.MatchIds.Count == 0 || !byId.TryGetValue(fixture.MatchIds[0], out var match))
            {
                return null;
            }

            if (match.HomeEntryId is not { } home || match.AwayEntryId is not { } away)
            {
                return null;
            }

            pairs.Add((fixture, home, away, match));
        }

        var bye = stage.SwissByeHistory.FirstOrDefault(item => item.RoundIndex == 1)?.EntryId;
        var distinct = new HashSet<EntryId>();
        foreach (var pair in pairs)
        {
            if (!distinct.Add(pair.Home) || !distinct.Add(pair.Away))
            {
                return null;
            }
        }

        if (bye is { } byeEntry && !distinct.Add(byeEntry))
        {
            return null;
        }

        if (distinct.Count < SwissEntryRound.MinimumTeamCount)
        {
            return null;
        }

        var occupants = new Dictionary<string, EntryId>(StringComparer.Ordinal);
        var links = new List<SwissEntryRoundFixtureLink>(pairs.Count);
        for (var index = 0; index < pairs.Count; index++)
        {
            var pair = pairs[index];
            var pairNumber = index + 1;
            occupants[SwissEntryRound.SlotKey((pairNumber * 2) - 1)] = pair.Home;
            occupants[SwissEntryRound.SlotKey(pairNumber * 2)] = pair.Away;
            links.Add(new SwissEntryRoundFixtureLink(pair.Fixture.Id, SwissEntryRound.PairKey(pairNumber)));
        }

        if (bye is { } byeId)
        {
            occupants[SwissEntryRound.SlotKey(distinct.Count)] = byeId;
        }

        return new RoundOne(distinct.Count, bye, occupants, links, pairs.Select(pair => pair.Match).ToArray());
    }

    private static bool LaterRoundPlayed(Stage stage, IReadOnlyList<Match> matches)
    {
        var byId = matches.ToDictionary(match => match.Id);
        foreach (var matchday in stage.Matchdays)
        {
            if (matchday.Number < 2)
            {
                continue;
            }

            foreach (var fixture in matchday.Fixtures)
            {
                foreach (var matchId in fixture.MatchIds)
                {
                    if (byId.TryGetValue(matchId, out var match) && match.Status == MatchStatus.Finished)
                    {
                        return true;
                    }
                }
            }
        }

        return false;
    }

    private static bool RoundOneContainsWithdrawn(Competition competition, RoundOne roundOne)
    {
        foreach (var entryId in roundOne.Occupants.Values)
        {
            var entry = competition.Entries.FirstOrDefault(candidate => candidate.Id.Equals(entryId));
            if (entry?.Status == EntryStatus.Withdrawn)
            {
                return true;
            }
        }

        return false;
    }

    private static int CountQualificationRelations(Stage stage, IReadOnlyList<Stage> stages)
    {
        var count = 0;
        foreach (var source in stages)
        {
            if (source.Regulation.QualificationRules is not { } rules)
            {
                continue;
            }

            count += rules.Paths.Count(path => path.Destination.StageId.Equals(stage.Id));
        }

        return count;
    }

    private sealed record RoundOne(
        int TeamCount,
        EntryId? ByeEntryId,
        IReadOnlyDictionary<string, EntryId> Occupants,
        IReadOnlyList<SwissEntryRoundFixtureLink> FixtureLinks,
        IReadOnlyList<Match> Matches);
}

/// <summary>One competition graph passed to <see cref="SwissRoundOneReprise"/>.</summary>
/// <param name="Competition">The competition.</param>
/// <param name="Stages">Its stages.</param>
/// <param name="MatchesByStage">Matches keyed by stage. Missing keys mean no matches.</param>
public sealed record SwissRoundOneRepriseCompetition(
    Competition Competition,
    IReadOnlyList<Stage> Stages,
    IReadOnlyDictionary<StageId, IReadOnlyList<Match>> MatchesByStage);

/// <summary>
/// Inventory written once per pass. A stage may be counted in more than one case.
/// </summary>
/// <param name="ReadyWithoutRoundOne">Ready Swiss phases with no round-1 fixtures.</param>
/// <param name="ReadyWithEvenRoundOne">Ready phases whose round 1 has no bye.</param>
/// <param name="ReadyWithOddRoundOne">Ready phases whose round 1 has a bye.</param>
/// <param name="RunningRoundOneUnplayed">Running phases whose round-1 matches are still scheduled and no later round is finished.</param>
/// <param name="RunningLaterRoundsPlayed">Running phases with a finished match on round 2 or later.</param>
/// <param name="Suspended">Suspended Swiss phases that already have round 1.</param>
/// <param name="RoundOneContainsWithdrawn">Round 1 includes a withdrawn entry.</param>
/// <param name="RootEntriesExceedRoundOne">Root phase whose entries outnumber the round-1 teams.</param>
/// <param name="NonRoot">Swiss phases that are not a root composition.</param>
/// <param name="NonRootLeftWithoutTeamCount">Non-root phases left without a team count.</param>
/// <param name="Completed">Completed phases that already have round 1.</param>
/// <param name="QualificationRelations">Qualification paths whose destination is a Swiss phase.</param>
/// <param name="LeftWithoutTeamCount">Swiss phases still without a team count after the pass.</param>
/// <param name="Installed">Phases whose team count was stored by this pass.</param>
/// <param name="DirectAssignmentsWithoutOccupant">Direct assignments whose case has no occupant. Counted, not cleared.</param>
/// <param name="RunningCompositionSlotGaps">Running Swiss phases whose composition does not match the case occupants. Counted, not rewritten.</param>
/// <param name="SwissSlotPaths">Qualification or progression paths that target a Swiss case. Counted, not rewritten.</param>
/// <param name="OrphanCupSlotPaths">Paths that target a Cup case which does not exist. Counted, not rewritten.</param>
/// <param name="ProgressionRelations">Progression paths whose destination is a Swiss phase. Counted, not rewritten.</param>
public sealed record SwissRoundOneRepriseReport(
    int ReadyWithoutRoundOne,
    int ReadyWithEvenRoundOne,
    int ReadyWithOddRoundOne,
    int RunningRoundOneUnplayed,
    int RunningLaterRoundsPlayed,
    int Suspended,
    int RoundOneContainsWithdrawn,
    int RootEntriesExceedRoundOne,
    int NonRoot,
    int NonRootLeftWithoutTeamCount,
    int Completed,
    int QualificationRelations,
    int LeftWithoutTeamCount,
    int Installed,
    int DirectAssignmentsWithoutOccupant = 0,
    int RunningCompositionSlotGaps = 0,
    int SwissSlotPaths = 0,
    int OrphanCupSlotPaths = 0,
    int ProgressionRelations = 0);
