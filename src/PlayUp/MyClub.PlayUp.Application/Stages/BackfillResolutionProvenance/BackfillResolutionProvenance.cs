// -----------------------------------------------------------------------
// <copyright file="BackfillResolutionProvenance.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Standings;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Qualification;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Domain.Standings;

namespace MyClub.PlayUp.Application.Stages;

/// <summary>
/// Idempotent historical backfill of resolution provenance on slots, composition, and group membership.
/// </summary>
public static class BackfillResolutionProvenance
{
    /// <summary>
    /// Backfills provenance witnesses for all stages of a competition without changing occupants.
    /// </summary>
    /// <param name="competition">Owning competition (active entries for standings).</param>
    /// <param name="competitionStages">All competition stages, already loaded for update.</param>
    /// <param name="drawsByStage">Draws keyed by stage.</param>
    /// <param name="penaltiesByStage">Standing penalties keyed by stage id (stages without penalties are absent).</param>
    /// <param name="matchesByStage">Optional matches per stage for Qual/Prog replay.</param>
    /// <returns>Aggregate counters for the run.</returns>
    public static BackfillResolutionProvenanceReport Execute(
        Competition competition,
        IReadOnlyList<Stage> competitionStages,
        IReadOnlyDictionary<StageId, StageDraws> drawsByStage,
        IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage,
        IReadOnlyDictionary<StageId, IReadOnlyList<Match>>? matchesByStage = null)
    {
        ArgumentNullException.ThrowIfNull(competition);
        ArgumentNullException.ThrowIfNull(competitionStages);

        var tracker = new Tracker();
        foreach (var stage in competitionStages.ToArray())
        {
            BackfillDirectAssignments(stage, tracker);
            BackfillOccupiedSlots(
                competition,
                stage,
                drawsByStage.For(stage.Id),
                competitionStages,
                matchesByStage,
                tracker,
                penaltiesByStage);
            BackfillCompositionEntries(
                competition,
                stage,
                competitionStages,
                matchesByStage,
                tracker,
                penaltiesByStage);
            BackfillGroupMembers(
                competition,
                stage,
                competitionStages,
                matchesByStage,
                tracker,
                penaltiesByStage);
        }

        return new BackfillResolutionProvenanceReport(
            competition.Id,
            tracker.BackfilledExact,
            tracker.NonVerifiee,
            tracker.Indeterminate,
            tracker.SkippedAlreadyPresent,
            tracker.Categories);
    }

    private static void BackfillDirectAssignments(Stage stage, Tracker tracker)
    {
        foreach (var assignment in stage.DirectAssignments)
        {
            var slot = stage.FindSlot(assignment.SlotKey);
            if (slot?.EntryId is not { } occupant || !occupant.Equals(assignment.EntryId))
            {
                continue;
            }

            tracker.WriteSlot(
                stage,
                assignment.SlotKey,
                ResolutionProvenance.Directe(assignment.SlotKey, assignment.EntryId));
        }
    }

    private static void BackfillOccupiedSlots(
        Competition competition,
        Stage stage,
        StageDraws draws,
        IReadOnlyList<Stage> competitionStages,
        IReadOnlyDictionary<StageId, IReadOnlyList<Match>>? matchesByStage,
        Tracker tracker,
        IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage)
    {
        var snapshot = SlotFeedSnapshotAssembler.Assemble(stage, draws, competitionStages);
        foreach (var slot in stage.Slots.ToArray())
        {
            if (slot.EntryId is not { } occupant)
            {
                continue;
            }

            if (stage.DirectAssignments.Any(d =>
                    string.Equals(d.SlotKey, slot.SlotKey, StringComparison.Ordinal)
                    && d.EntryId.Equals(occupant)))
            {
                continue;
            }

            var resolution = SlotFeedResolver.Resolve(snapshot, slot.SlotKey);
            var provenance = ResolveSlotProvenance(
                competition,
                stage,
                draws,
                slot.SlotKey,
                occupant,
                resolution,
                competitionStages,
                matchesByStage,
                tracker,
                penaltiesByStage);
            tracker.WriteSlot(stage, slot.SlotKey, provenance);
        }
    }

    private static ResolutionProvenance ResolveSlotProvenance(
        Competition competition,
        Stage stage,
        StageDraws draws,
        SlotKey slotKey,
        EntryId occupant,
        SlotFeedResolution resolution,
        IReadOnlyList<Stage> competitionStages,
        IReadOnlyDictionary<StageId, IReadOnlyList<Match>>? matchesByStage,
        Tracker tracker,
        IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage) =>
        resolution.Status switch
        {
            FeedResolutionStatus.Unique => ResolveUniqueFeedProvenance(
                competition,
                stage,
                draws,
                slotKey,
                occupant,
                resolution.Source!,
                competitionStages,
                matchesByStage,
                tracker,
                penaltiesByStage),
            FeedResolutionStatus.Missing
                or FeedResolutionStatus.MultipleFeeds
                or FeedResolutionStatus.InvalidFeed => ResolutionProvenance.NonVerifiee(),
            _ => ResolutionProvenance.NonVerifiee()
        };

    private static ResolutionProvenance ResolveUniqueFeedProvenance(
        Competition competition,
        Stage stage,
        StageDraws draws,
        SlotKey slotKey,
        EntryId occupant,
        FeedSource source,
        IReadOnlyList<Stage> competitionStages,
        IReadOnlyDictionary<StageId, IReadOnlyList<Match>>? matchesByStage,
        Tracker tracker,
        IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage) =>
        source switch
        {
            DirectFeedSource direct => ResolveDirectFeedProvenance(slotKey, occupant, direct.ConfiguredEntryId),
            DrawFeedSource draw => ResolveDrawFeedProvenance(stage, draws, slotKey, occupant, draw.DrawId),
            QualificationFeedSource qualification => ResolveQualificationSlotProvenance(
                competition,
                slotKey,
                occupant,
                qualification,
                competitionStages,
                matchesByStage,
                tracker,
                penaltiesByStage),
            ProgressionFeedSource progression => ResolveProgressionSlotProvenance(
                slotKey,
                occupant,
                progression,
                competitionStages,
                matchesByStage,
                tracker),
            _ => ResolutionProvenance.NonVerifiee()
        };

    private static ResolutionProvenance ResolveDirectFeedProvenance(
        SlotKey slotKey,
        EntryId occupant,
        EntryId configuredEntryId) =>
        occupant.Equals(configuredEntryId)
            ? ResolutionProvenance.Directe(slotKey, configuredEntryId)
            : ResolutionProvenance.NonVerifiee();

    private static ResolutionProvenance ResolveDrawFeedProvenance(
        Stage stage,
        StageDraws draws,
        SlotKey slotKey,
        EntryId occupant,
        DrawId drawId)
    {
        var draw = draws.GetDraw(drawId);
        if (draw.Status != DrawStatus.Published
            || draw.Resolution.State != DrawResolutionState.Resolved
            || draw.Kind != DrawResolutionKind.Slot)
        {
            return ResolutionProvenance.NonVerifiee();
        }

        var placement = draw.Resolution.SlotResults
            .FirstOrDefault(candidate =>
                string.Equals(candidate.SlotKey, slotKey.Value, StringComparison.Ordinal));
        return placement?.EntryId.Equals(occupant) == true
            ? ResolutionProvenance.Tirage(drawId, slotKey, occupant)
            : ResolutionProvenance.NonVerifiee();
    }

    private static ResolutionProvenance ResolveQualificationSlotProvenance(
        Competition competition,
        SlotKey slotKey,
        EntryId occupant,
        QualificationFeedSource feed,
        IReadOnlyList<Stage> competitionStages,
        IReadOnlyDictionary<StageId, IReadOnlyList<Match>>? matchesByStage,
        Tracker tracker,
        IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage)
    {
        var source = ResolveCanonicalStage(feed.SourceStageId, competitionStages);
        var path = FindQualificationPath(source, feed.PathOrder);
        return path is null || !string.Equals(path.Destination.SlotKey, slotKey.Value, StringComparison.Ordinal)
            ? ResolutionProvenance.NonVerifiee()
            : TryBuildQualificationProvenance(competition, source, path, occupant, matchesByStage, tracker, penaltiesByStage);
    }

    private static ResolutionProvenance ResolveProgressionSlotProvenance(SlotKey slotKey,
        EntryId occupant,
        ProgressionFeedSource feed,
        IReadOnlyList<Stage> competitionStages,
        IReadOnlyDictionary<StageId, IReadOnlyList<Match>>? matchesByStage,
        Tracker tracker)
    {
        var source = ResolveCanonicalStage(feed.SourceStageId, competitionStages);
        var path = FindProgressionPath(source, feed.SourcePairKey, feed.Outcome);
        return path is null || !string.Equals(path.Destination.SlotKey, slotKey.Value, StringComparison.Ordinal)
            ? ResolutionProvenance.NonVerifiee()
            : TryBuildProgressionProvenance(source, path, occupant, matchesByStage, tracker);
    }

    private static void BackfillCompositionEntries(
        Competition competition,
        Stage destination,
        IReadOnlyList<Stage> competitionStages,
        IReadOnlyDictionary<StageId, IReadOnlyList<Match>>? matchesByStage,
        Tracker tracker,
        IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage)
    {
        foreach (var row in destination.CompositionEntries.ToArray())
        {
            var provenance = ResolveCompositionProvenance(
                competition,
                destination,
                row.EntryId,
                competitionStages,
                matchesByStage,
                tracker,
                penaltiesByStage);
            tracker.WriteComposition(destination, row.EntryId, provenance);
        }
    }

    private static ResolutionProvenance ResolveCompositionProvenance(
        Competition competition,
        Stage destination,
        EntryId entryId,
        IReadOnlyList<Stage> competitionStages,
        IReadOnlyDictionary<StageId, IReadOnlyList<Match>>? matchesByStage,
        Tracker tracker,
        IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage)
    {
        foreach (var source in competitionStages)
        {
            if (source.Regulation.QualificationRules is { } qualificationRules)
            {
                foreach (var path in qualificationRules.Paths)
                {
                    if (!path.Destination.StageId.Equals(destination.Id)
                        || !(path.Destination.TargetsForm || path.Destination.TargetsPopulation))
                    {
                        continue;
                    }

                    if (path.Destination.TargetsForm)
                    {
                        var fingerprint = FormPathResolutionKey.FromQualification(source.Id, path);
                        var witness = destination.FormPathResolutions
                            .FirstOrDefault(resolution => resolution.PathFingerprint == fingerprint);
                        if (witness?.EntryId.Equals(entryId) != true)
                        {
                            continue;
                        }
                    }
                    else if (path.Destination.TargetsPopulation
                             && !destination.CompositionEntries.Any(entry => entry.EntryId.Equals(entryId)))
                    {
                        continue;
                    }

                    var candidate = TryBuildQualificationProvenance(
                        competition,
                        source,
                        path,
                        entryId,
                        matchesByStage,
                        tracker,
                        penaltiesByStage);
                    if (candidate.Kind != ResolutionProvenanceKind.NonVerifiee)
                    {
                        return candidate;
                    }
                }
            }

            if (source.Regulation.ProgressionRules is not { } progressionRules)
            {
                continue;
            }

            foreach (var path in progressionRules.Paths)
            {
                if (!path.Destination.StageId.Equals(destination.Id)
                    || !(path.Destination.TargetsForm || path.Destination.TargetsPopulation))
                {
                    continue;
                }

                if (path.Destination.TargetsForm)
                {
                    var fingerprint = FormPathResolutionKey.FromProgression(source.Id, path);
                    var witness = destination.FormPathResolutions
                        .FirstOrDefault(resolution => resolution.PathFingerprint == fingerprint);
                    if (witness?.EntryId.Equals(entryId) != true)
                    {
                        continue;
                    }
                }

                var candidate = TryBuildProgressionProvenance(
                    source,
                    path,
                    entryId,
                    matchesByStage,
                    tracker);
                if (candidate.Kind != ResolutionProvenanceKind.NonVerifiee)
                {
                    return candidate;
                }
            }
        }

        return ResolutionProvenance.NonVerifiee();
    }

    private static void BackfillGroupMembers(
        Competition competition,
        Stage destination,
        IReadOnlyList<Stage> competitionStages,
        IReadOnlyDictionary<StageId, IReadOnlyList<Match>>? matchesByStage,
        Tracker tracker,
        IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage)
    {
        foreach (var group in destination.Groups.ToArray())
        {
            foreach (var entryId in group.EntryIds.ToArray())
            {
                var provenance = ResolveGroupProvenance(
                    competition,
                    destination,
                    group.Id,
                    entryId,
                    competitionStages,
                    matchesByStage,
                    tracker,
                    penaltiesByStage);
                tracker.WriteGroup(destination, group.Id, entryId, provenance);
            }
        }
    }

    private static ResolutionProvenance ResolveGroupProvenance(
        Competition competition,
        Stage destination,
        GroupId groupId,
        EntryId entryId,
        IReadOnlyList<Stage> competitionStages,
        IReadOnlyDictionary<StageId, IReadOnlyList<Match>>? matchesByStage,
        Tracker tracker,
        IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage)
    {
        foreach (var source in competitionStages)
        {
            if (source.Regulation.QualificationRules is { } qualificationRules)
            {
                foreach (var path in qualificationRules.Paths)
                {
                    if (!path.Destination.StageId.Equals(destination.Id)
                        || !path.Destination.TargetsGroup
                        || path.Destination.GroupId != groupId)
                    {
                        continue;
                    }

                    var candidate = TryBuildQualificationProvenance(
                        competition,
                        source,
                        path,
                        entryId,
                        matchesByStage,
                        tracker,
                        penaltiesByStage);
                    if (candidate.Kind != ResolutionProvenanceKind.NonVerifiee)
                    {
                        return candidate;
                    }
                }
            }

            if (source.Regulation.ProgressionRules is not { } progressionRules)
            {
                continue;
            }

            foreach (var path in progressionRules.Paths)
            {
                if (!path.Destination.StageId.Equals(destination.Id)
                    || !path.Destination.TargetsGroup
                    || path.Destination.GroupId != groupId)
                {
                    continue;
                }

                var candidate = TryBuildProgressionProvenance(
                    source,
                    path,
                    entryId,
                    matchesByStage,
                    tracker);
                if (candidate.Kind != ResolutionProvenanceKind.NonVerifiee)
                {
                    return candidate;
                }
            }
        }

        return ResolutionProvenance.NonVerifiee();
    }

    private static ResolutionProvenance TryBuildQualificationProvenance(
        Competition competition,
        Stage source,
        QualificationPath path,
        EntryId expectedOccupant,
        IReadOnlyDictionary<StageId, IReadOnlyList<Match>>? matchesByStage,
        Tracker tracker,
        IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage)
    {
        if (matchesByStage is null
            || !matchesByStage.TryGetValue(source.Id, out var matches))
        {
            return ResolutionProvenance.NonVerifiee();
        }

        Standing standing;
        try
        {
            var (overall, groups) = QualificationStandingFactory.Build(competition, source, matches, penaltiesByStage);
            standing = ResolveQualificationStanding(source, path, overall, groups, matches, penaltiesByStage);
        }
        catch (Exception ex) when (ex is ApplicationFailureException or DomainException)
        {
            return ResolutionProvenance.NonVerifiee();
        }

        var selection = PathOccupantSelector.SelectQualification(path, standing);
        if (selection.Status != PathOccupantSelectionStatus.Indeterminate)
        {
            return selection.Status != PathOccupantSelectionStatus.Resolved || selection.EntryId?.Equals(expectedOccupant) != true ? ResolutionProvenance.NonVerifiee() : ResolutionProvenanceFactory.ForQualificationApply(source.Id, path, standing, selection.EntryId.Value);
        }

        tracker.RecordIndeterminate();
        return ResolutionProvenance.NonVerifiee();
    }

    private static ResolutionProvenance TryBuildProgressionProvenance(
        Stage source,
        ProgressionPath path,
        EntryId expectedOccupant,
        IReadOnlyDictionary<StageId, IReadOnlyList<Match>>? matchesByStage,
        Tracker tracker)
    {
        if (matchesByStage is null
            || !matchesByStage.TryGetValue(source.Id, out var matches)
            || !TryResolveFixtureOutcome(source, path, matches, out var outcome))
        {
            return ResolutionProvenance.NonVerifiee();
        }

        var selection = PathOccupantSelector.SelectProgression(path, outcome);
        if (selection.Status != PathOccupantSelectionStatus.Indeterminate)
        {
            return selection.EntryId?.Equals(expectedOccupant) != true
                ? ResolutionProvenance.NonVerifiee()
                : ResolutionProvenanceFactory.ForProgressionApply(source.Id, path, outcome);
        }

        tracker.RecordIndeterminate();
        return ResolutionProvenance.NonVerifiee();
    }

    private static bool TryResolveFixtureOutcome(
        Stage source,
        ProgressionPath path,
        IReadOnlyList<Match> matches,
        out FixtureOutcome outcome)
    {
        outcome = null!;
        var fixture = source.FindFixtureByBracketPairKey(path.SourcePairKey);
        if (fixture is null)
        {
            return false;
        }

        var round = source.Rounds.FirstOrDefault(candidate =>
            candidate.Fixtures.Any(f => f.Id.Equals(fixture.Id)));
        if (round is null)
        {
            return false;
        }

        var tieFormat = Stage.ResolveEffectiveTieFormat(round, source.Regulation);
        var fixtureMatches = matches.Where(match => fixture.MatchIds.Contains(match.Id)).ToArray();
        if (fixtureMatches.Length != tieFormat.NumberOfLegs)
        {
            return false;
        }

        try
        {
            var snapshot = FixtureConfrontationSnapshotAssembler.Assemble(fixture, fixtureMatches);
            outcome = FixtureOutcomeResolver.Resolve(tieFormat, snapshot);
            return true;
        }
        catch (Exception ex) when (ex is ApplicationFailureException or DomainException)
        {
            return false;
        }
    }

    private static Standing ResolveQualificationStanding(
        Stage sourceStage,
        QualificationPath path,
        Standing? overallStanding,
        IReadOnlyDictionary<GroupId, Standing> groupStandings,
        IReadOnlyList<Match> matches,
        IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage)
    {
        if (path.Source.Scope == RankingScope.AcrossGroups)
        {
            var position = path.Source.AcrossGroupsPosition
                           ?? throw new ApplicationFailureException(
                               "Across-groups qualification path is missing a position.",
                               ApplicationErrorCodes.QualificationCandidatesEmpty);
            var rules = sourceStage.Regulation.StandingRules
                        ?? throw new ApplicationFailureException(
                            "Standing rules are required for across-groups qualification.",
                            ApplicationErrorCodes.StandingRulesRequired);
            return CrossGroupStandingAssembler.Build(
                sourceStage.Groups,
                groupStandings,
                position,
                matches,
                rules,
                CalculateStanding.ToStandingPenalties(penaltiesByStage, sourceStage.Id));
        }

        if (!IsGroupScoped(path))
        {
            return overallStanding
                   ?? throw new ApplicationFailureException(
                       "No overall standing was provided for an overall qualification path.",
                       ApplicationErrorCodes.QualificationStandingMissing);
        }

        var groupId = path.Source.GroupId
                      ?? throw new ApplicationFailureException(
                          "Group-scoped qualification path is missing a group identity.",
                          ApplicationErrorCodes.QualificationGroupNotFound);
        return groupStandings.TryGetValue(groupId, out var groupStanding)
            ? groupStanding
            : throw new ApplicationFailureException(
                $"No standing was provided for qualification group '{groupId}'.",
                ApplicationErrorCodes.QualificationStandingMissing);
    }

    private static QualificationPath? FindQualificationPath(Stage source, int pathOrder) =>
        source.Regulation.QualificationRules?.Paths.FirstOrDefault(path => path.Order == pathOrder);

    private static ProgressionPath? FindProgressionPath(
        Stage source,
        PairKey sourcePairKey,
        ProgressionOutcome outcome) =>
        source.Regulation.ProgressionRules?.Paths.FirstOrDefault(path =>
            string.Equals(path.SourcePairKey, sourcePairKey.Value, StringComparison.Ordinal)
            && path.Outcome == outcome);

    private static Stage ResolveCanonicalStage(StageId stageId, IReadOnlyList<Stage> competitionStages) =>
        competitionStages.First(candidate => candidate.Id.Equals(stageId));

    private static bool IsGroupScoped(QualificationPath path) =>
        path.Source.GroupId is not null || path.Source.Scope == RankingScope.Group;

    private sealed class Tracker
    {
        private int _directe;

        private int _nonVerifieeCategory;

        private int _progression;

        private int _qualification;

        private int _tirage;

        public int BackfilledExact { get; private set; }

        public int NonVerifiee { get; private set; }

        public int Indeterminate { get; private set; }

        public int SkippedAlreadyPresent { get; private set; }

        public BackfillResolutionProvenanceCategoryCounts Categories =>
            new(_directe, _qualification, _progression, _tirage, _nonVerifieeCategory);

        public void RecordIndeterminate() => Indeterminate++;

        public void WriteSlot(Stage stage, SlotKey slotKey, ResolutionProvenance provenance)
        {
            var slot = stage.FindSlot(slotKey.Value);
            if (slot?.EntryId is null || ShouldSkipExisting(slot.ResolutionProvenanceKind))
            {
                if (slot?.ResolutionProvenanceKind is not null
                    && ShouldSkipExisting(slot.ResolutionProvenanceKind))
                {
                    SkippedAlreadyPresent++;
                }

                return;
            }

            Count(provenance);
            stage.WriteSlotResolutionProvenance(slotKey, provenance);
        }

        public void WriteComposition(Stage stage, EntryId entryId, ResolutionProvenance provenance)
        {
            var row = stage.CompositionEntries.FirstOrDefault(entry => entry.EntryId.Equals(entryId));
            if (row is null || ShouldSkipExisting(row.ResolutionProvenanceKind))
            {
                if (row?.ResolutionProvenanceKind is not null && ShouldSkipExisting(row.ResolutionProvenanceKind))
                {
                    SkippedAlreadyPresent++;
                }

                return;
            }

            Count(provenance);
            stage.WriteCompositionResolutionProvenance(entryId, provenance);
        }

        public void WriteGroup(
            Stage stage,
            GroupId groupId,
            EntryId entryId,
            ResolutionProvenance provenance)
        {
            var existing = stage.GroupResolutionProvenances.FirstOrDefault(row =>
                row.GroupId.Equals(groupId) && row.EntryId.Equals(entryId));
            if (ShouldSkipExisting(existing?.ProvenanceKind))
            {
                if (existing?.ProvenanceKind is not null)
                {
                    SkippedAlreadyPresent++;
                }

                return;
            }

            Count(provenance);
            stage.WriteGroupResolutionProvenance(groupId, entryId, provenance);
        }

        private static bool ShouldSkipExisting(ResolutionProvenanceKind? kind) =>
            kind is not null && kind != ResolutionProvenanceKind.NonVerifiee;

        private void Count(ResolutionProvenance provenance)
        {
            switch (provenance.Kind)
            {
                case ResolutionProvenanceKind.Directe:
                    _directe++;
                    BackfilledExact++;
                    break;
                case ResolutionProvenanceKind.Qualification:
                    _qualification++;
                    BackfilledExact++;
                    break;
                case ResolutionProvenanceKind.Progression:
                    _progression++;
                    BackfilledExact++;
                    break;
                case ResolutionProvenanceKind.Tirage:
                    _tirage++;
                    BackfilledExact++;
                    break;
                case ResolutionProvenanceKind.NonVerifiee:
                    _nonVerifieeCategory++;
                    NonVerifiee++;
                    break;
                default:
                    NonVerifiee++;
                    break;
            }
        }
    }
}
