// -----------------------------------------------------------------------
// <copyright file="ResolutionFreshnessDetector.Assessment.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Stages;

public static partial class ResolutionFreshnessDetector
{
    private static void Assess(
        WorkingOccupant occupant,
        Dictionary<Guid, Stage> stagesById,
        IReadOnlyDictionary<StageId, StageDraws> drawsByStage,
        StandingCache standings,
        OutcomeCache outcomes)
    {
        switch (occupant.Kind)
        {
            case ResolutionProvenanceKind.Direct:
                MarkCurrent(occupant);
                return;
            case ResolutionProvenanceKind.Unverified:
                occupant.State = StructureResolutionFreshness.NonVerifiee;
                occupant.Cause = null;
                occupant.ClearGuidance();
                return;
            case ResolutionProvenanceKind.Qualification:
                AssessQualification(occupant, stagesById, standings);
                return;
            case ResolutionProvenanceKind.Progression:
                AssessProgression(occupant, stagesById, outcomes);
                return;
            case ResolutionProvenanceKind.Draw:
                AssessDraw(occupant, stagesById, drawsByStage);
                return;
            default:
                MarkIndeterminate(occupant, StructureResolutionIndeterminacyCause.Autre);
                return;
        }
    }

    /// <summary>
    /// When the source stage is found and no current qualification path matches
    /// <see cref="WorkingOccupant.SourcePathId"/>, the occupant is
    /// <see cref="StructureResolutionFreshness.Perime"/> with cause
    /// <see cref="StructureResolutionStalenessCause.RegleQualification"/>.
    /// A missing source stage stays <see cref="StructureResolutionFreshness.Indetermine"/>.
    /// </summary>
    private static void AssessQualification(
        WorkingOccupant occupant,
        Dictionary<Guid, Stage> stagesById,
        StandingCache standings)
    {
        if (!TryReadPrefixedId(occupant.SourcePathId, 'Q', out var sourceId))
        {
            MarkIndeterminate(
                occupant,
                StructureResolutionIndeterminacyCause.SourceAbsente,
                absence: ResolutionSourceAbsence.Unreadable);
            return;
        }

        if (!stagesById.TryGetValue(sourceId, out var source))
        {
            MarkIndeterminate(
                occupant,
                StructureResolutionIndeterminacyCause.SourceAbsente,
                absence: ResolutionSourceAbsence.StageNotLoaded,
                parsedSourceStageId: sourceId);
            return;
        }

        var path = FindQualificationPath(source, occupant.SourcePathId);
        if (path is null)
        {
            MarkStale(occupant, StructureResolutionStalenessCause.RegleQualification);
            RememberRuleReplacement(occupant, source, standings);
            return;
        }

        var standingRead = standings.Resolve(source, path);
        if (standingRead.ConfigurationInvalid)
        {
            RememberSource(occupant, source.Id.Value);
            MarkIndeterminate(occupant, StructureResolutionIndeterminacyCause.ConfigurationInvalide);
            return;
        }

        var standing = standingRead.Standing!;

        RememberDependencies(occupant, source.Id.Value, standingRead.ConsultedEntries);
        var storedEntry = new EntryId(occupant.EntryId);
        if (standing.Find(storedEntry) is not null
            && string.Equals(
                ResolutionUpstreamFingerprint.ForQualificationSelection(standing, storedEntry),
                occupant.Fingerprint,
                StringComparison.Ordinal))
        {
            occupant.RememberReplay(occupant.EntryId, occupant.Fingerprint);
            MarkCurrent(occupant);
            return;
        }

        var selection = PathOccupantSelector.SelectQualification(path, standing);
        if (selection.Status == PathOccupantSelectionStatus.Resolved && selection.EntryId == storedEntry)
        {
            occupant.RememberReplay(
                occupant.EntryId,
                ResolutionUpstreamFingerprint.ForQualificationSelection(standing, storedEntry));
            MarkCurrent(occupant);
            return;
        }

        if (selection is { Status: PathOccupantSelectionStatus.Resolved, EntryId: { } selected }
            && selected != storedEntry)
        {
            occupant.RememberReplay(
                selected.Value,
                ResolutionUpstreamFingerprint.ForQualificationSelection(standing, selected));
            MarkStale(occupant, StructureResolutionStalenessCause.ResultatAmont);
            return;
        }

        occupant.ClearReplay();
        MarkIndeterminate(occupant, ClassifyQualification(selection));
    }

    /// <summary>
    /// When the source stage is found and no current progression path matches
    /// <see cref="WorkingOccupant.SourcePathId"/>, the occupant is
    /// <see cref="StructureResolutionFreshness.Indetermine"/>.
    /// Unlike <see cref="AssessQualification"/>, a missing progression path is not
    /// <see cref="StructureResolutionFreshness.Perime"/> and has no rule cause.
    /// </summary>
    private static void AssessProgression(
        WorkingOccupant occupant,
        Dictionary<Guid, Stage> stagesById,
        OutcomeCache outcomes)
    {
        if (CupFormFeedPath.TryParse(occupant.SourcePathId, out var cupForm))
        {
            AssessCupFormFeed(occupant, cupForm, stagesById, outcomes);
            return;
        }

        if (!TryReadPrefixedId(occupant.SourcePathId, 'P', out var sourceId))
        {
            MarkIndeterminate(
                occupant,
                StructureResolutionIndeterminacyCause.SourceAbsente,
                absence: ResolutionSourceAbsence.Unreadable);
            return;
        }

        if (!stagesById.TryGetValue(sourceId, out var source))
        {
            MarkIndeterminate(
                occupant,
                StructureResolutionIndeterminacyCause.SourceAbsente,
                absence: ResolutionSourceAbsence.StageNotLoaded,
                parsedSourceStageId: sourceId);
            return;
        }

        var path = FindProgressionPath(source, occupant.SourcePathId);
        if (path is null)
        {
            RememberSource(occupant, source.Id.Value);
            MarkIndeterminate(
                occupant,
                StructureResolutionIndeterminacyCause.SourceAbsente,
                absence: ResolutionSourceAbsence.PathGone,
                parsedSourceStageId: source.Id.Value);
            return;
        }

        var read = outcomes.Resolve(source, path);
        if (read.Outcome is not { } outcome)
        {
            RememberSource(occupant, source.Id.Value);
            MarkIndeterminate(
                occupant,
                read.Failure ?? StructureResolutionIndeterminacyCause.Autre,
                read.MatchId,
                read.MatchLabel,
                read.Absence,
                source.Id.Value);
            return;
        }

        RememberDependencies(
            occupant,
            source.Id.Value,
            [outcome.WinnerEntryId.Value, outcome.LoserEntryId.Value]);
        var progressionFingerprint = ResolutionUpstreamFingerprint.ForProgressionOutcome(outcome, path.Outcome);
        if (string.Equals(progressionFingerprint, occupant.Fingerprint, StringComparison.Ordinal))
        {
            occupant.RememberReplay(occupant.EntryId, occupant.Fingerprint);
            MarkCurrent(occupant);
            return;
        }

        var selection = PathOccupantSelector.SelectProgression(path, outcome);
        if (selection.Status == PathOccupantSelectionStatus.Resolved &&
            selection.EntryId == new EntryId(occupant.EntryId))
        {
            occupant.RememberReplay(occupant.EntryId, progressionFingerprint);
            MarkCurrent(occupant);
            return;
        }

        if (selection is { Status: PathOccupantSelectionStatus.Resolved, EntryId: { } selected })
        {
            occupant.RememberReplay(selected.Value, progressionFingerprint);
            MarkStale(occupant, StructureResolutionStalenessCause.ResultatAmont);
            return;
        }

        occupant.ClearReplay();
        MarkIndeterminate(occupant, StructureResolutionIndeterminacyCause.Autre);
    }

    /// <summary>
    /// Replay assessment for intra-phase cup-tree slot feeds (<c>C|</c> path ids).
    /// </summary>
    private static void AssessCupFormFeed(
        WorkingOccupant occupant,
        CupFormFeedPathDetails cupForm,
        Dictionary<Guid, Stage> stagesById,
        OutcomeCache outcomes)
    {
        if (occupant.Target != StructureResolutionOccupantTarget.Slot
            || occupant.SlotKey is null
            || !string.Equals(
                SlotKey.Create(occupant.SlotKey).Value,
                cupForm.DestinationSlotKey,
                StringComparison.Ordinal))
        {
            MarkIndeterminate(
                occupant,
                StructureResolutionIndeterminacyCause.SourceAbsente,
                absence: ResolutionSourceAbsence.Unreadable);
            return;
        }

        if (!stagesById.TryGetValue(cupForm.SourceStageId, out var source))
        {
            MarkIndeterminate(
                occupant,
                StructureResolutionIndeterminacyCause.SourceAbsente,
                absence: ResolutionSourceAbsence.StageNotLoaded,
                parsedSourceStageId: cupForm.SourceStageId);
            return;
        }

        if (source.FindBracketPair(cupForm.SourcePairKey) is null)
        {
            RememberSource(occupant, source.Id.Value);
            MarkIndeterminate(
                occupant,
                StructureResolutionIndeterminacyCause.SourceAbsente,
                absence: ResolutionSourceAbsence.PathGone,
                parsedSourceStageId: source.Id.Value);
            return;
        }

        var read = outcomes.ResolvePair(source, cupForm.SourcePairKey);
        if (read.Outcome is not { } outcome)
        {
            RememberSource(occupant, source.Id.Value);
            MarkIndeterminate(
                occupant,
                read.Failure ?? StructureResolutionIndeterminacyCause.Autre,
                read.MatchId,
                read.MatchLabel,
                read.Absence,
                source.Id.Value);
            return;
        }

        var dependencyEntry = cupForm.Outcome == ProgressionOutcome.Winner
            ? outcome.WinnerEntryId.Value
            : outcome.LoserEntryId.Value;
        RememberDependencies(occupant, source.Id.Value, [dependencyEntry]);
        var fingerprint = ResolutionUpstreamFingerprint.ForProgressionOutcome(outcome, cupForm.Outcome);
        if (string.Equals(fingerprint, occupant.Fingerprint, StringComparison.Ordinal))
        {
            occupant.RememberReplay(occupant.EntryId, occupant.Fingerprint);
            MarkCurrent(occupant);
            return;
        }

        var selected = cupForm.Outcome == ProgressionOutcome.Winner
            ? outcome.WinnerEntryId
            : outcome.LoserEntryId;
        var storedEntry = new EntryId(occupant.EntryId);
        if (selected.Equals(storedEntry))
        {
            occupant.RememberReplay(occupant.EntryId, fingerprint);
            MarkCurrent(occupant);
            return;
        }

        occupant.RememberReplay(selected.Value, fingerprint);
        MarkStale(occupant, StructureResolutionStalenessCause.ResultatAmont);
    }

    private static void AssessDraw(WorkingOccupant occupant, Dictionary<Guid, Stage> stagesById, IReadOnlyDictionary<StageId, StageDraws> drawsByStage)
    {
        if (!TryReadPrefixedId(occupant.SourcePathId, 'T', out var drawId)
            || !stagesById.TryGetValue(occupant.StageId, out var stage))
        {
            MarkIndeterminate(occupant, StructureResolutionIndeterminacyCause.SourceAbsente);
            return;
        }

        var draw = drawsByStage.For(stage.Id).Draws.FirstOrDefault(candidate => candidate.Id.Value == drawId);
        if (draw?.Inputs is null)
        {
            MarkIndeterminate(occupant, StructureResolutionIndeterminacyCause.SourceAbsente);
            return;
        }

        RememberDependencies(occupant, stage.Id.Value, draw.Inputs.Entries.Select(entry => entry.Value));
        if (DrawPopulationChanged(stage, draw))
        {
            MarkStale(occupant, StructureResolutionStalenessCause.ResultatAmont);
            return;
        }

        MarkCurrent(occupant);
    }

    /// <summary>
    /// A replaced rule no longer matches the stored path. Replay the single current path
    /// that still addresses this occupant, so the cascade can write the new selection.
    /// </summary>
    private static void RememberRuleReplacement(
        WorkingOccupant occupant,
        Stage source,
        StandingCache standings)
    {
        var paths = source.Regulation.QualificationRules?.Paths;
        if (paths is null)
        {
            occupant.ClearReplay();
            return;
        }

        QualificationPath? match = null;
        foreach (var candidate in paths)
        {
            if (!Targets(candidate.Destination, occupant))
            {
                continue;
            }

            if (match is not null)
            {
                occupant.ClearReplay();
                return;
            }

            match = candidate;
        }

        if (match is null)
        {
            occupant.ClearReplay();
            return;
        }

        var standingRead = standings.Resolve(source, match);
        if (standingRead.Standing is not { } standing)
        {
            occupant.ClearReplay();
            return;
        }

        RememberDependencies(occupant, source.Id.Value, standingRead.ConsultedEntries);
        occupant.RememberPath(ResolutionPathIdentifier.ForQualification(source.Id, match));
        var selection = PathOccupantSelector.SelectQualification(match, standing);
        if (selection is { Status: PathOccupantSelectionStatus.Resolved, EntryId: { } selected })
        {
            occupant.RememberReplay(
                selected.Value,
                ResolutionUpstreamFingerprint.ForQualificationSelection(standing, selected));
            return;
        }

        occupant.ClearReplay();
    }

    private static bool Targets(PathDestination destination, WorkingOccupant occupant) =>
        destination.StageId.Value == occupant.StageId
            && occupant.Target switch
            {
                StructureResolutionOccupantTarget.Slot =>
                    destination.TargetsSlot
                    && string.Equals(destination.SlotKey, occupant.SlotKey, StringComparison.Ordinal),
                StructureResolutionOccupantTarget.Group =>
                    destination.TargetsGroup && destination.GroupId?.Value == occupant.GroupId,
                StructureResolutionOccupantTarget.Population => destination.TargetsPopulation,
                _ => false
            };

    private static QualificationPath? FindQualificationPath(Stage source, string sourcePathId)
    {
        var paths = source.Regulation.QualificationRules?.Paths;
        return paths?.FirstOrDefault(path => string.Equals(
            ResolutionPathIdentifier.ForQualification(source.Id, path),
            sourcePathId,
            StringComparison.Ordinal));
    }

    private static ProgressionPath? FindProgressionPath(Stage source, string sourcePathId)
    {
        var paths = source.Regulation.ProgressionRules?.Paths;
        return paths?.FirstOrDefault(path => string.Equals(
            ResolutionPathIdentifier.ForProgression(source.Id, path),
            sourcePathId,
            StringComparison.Ordinal));
    }

    private static bool DrawPopulationChanged(Stage stage, Draw draw)
    {
        var pool = draw.Inputs!.Entries.ToHashSet();
        var composition = stage.CompositionEntries.Select(entry => entry.EntryId).ToHashSet();
        return !pool.IsSubsetOf(composition)
            || (from extra in composition
                where !pool.Contains(extra)
                select draw.Kind == DrawResolutionKind.Group
                    ? stage.Groups.Any(@group => @group.EntryIds.Contains(extra))
                    : stage.Slots.Any(slot => slot.EntryId == extra)).Any(placed => !placed);
    }

    /// <summary>
    /// Records the phase a selection was read from.
    /// Draw propagation stays on <see cref="WorkingOccupant.DependsOnStageId"/> and does not
    /// expose that same phase as a navigation target.
    /// </summary>
    private static void RememberSource(WorkingOccupant occupant, Guid sourceStageId)
    {
        occupant.DependsOnStageId = sourceStageId;
        occupant.ParsedSourceStageId = sourceStageId;
        if (occupant.Kind != ResolutionProvenanceKind.Draw)
        {
            occupant.UpstreamStageId = sourceStageId;
        }
    }

    private static void RememberDependencies(
        WorkingOccupant occupant,
        Guid sourceStageId,
        IEnumerable<Guid> entryIds)
    {
        RememberSource(occupant, sourceStageId);
        occupant.DependsOnEntryIds.Clear();
        foreach (var entryId in entryIds)
        {
            occupant.DependsOnEntryIds.Add(entryId);
        }
    }

    private static bool TryReadPrefixedId(string sourcePathId, char prefix, out Guid id)
    {
        id = Guid.Empty;
        if (sourcePathId.Length < 3 || sourcePathId[0] != prefix || sourcePathId[1] != '|')
        {
            return false;
        }

        var separator = sourcePathId.IndexOf('|', 2, StringComparison.Ordinal);
        return separator >= 0 && Guid.TryParseExact(sourcePathId[2..separator], "N", out id);
    }

    private static StructureResolutionIndeterminacyCause ClassifyQualification(
        PathOccupantSelectionResult selection) =>
        selection.Status == PathOccupantSelectionStatus.Skipped
            ? StructureResolutionIndeterminacyCause.ConditionNonRemplie
            : selection switch
            {
                {
                    Status: PathOccupantSelectionStatus.Indeterminate,
                    Indeterminacy: PathOccupantIndeterminacyReason.Empty
                }
                    => StructureResolutionIndeterminacyCause.SelectionVide,
                {
                    Status: PathOccupantSelectionStatus.Indeterminate,
                    Indeterminacy: PathOccupantIndeterminacyReason.Ambiguous
                }
                    => StructureResolutionIndeterminacyCause.EgaliteClassement,
                _ => StructureResolutionIndeterminacyCause.Autre
            };

    private static StructureResolutionIndeterminacyCause Classify(Exception exception) =>
        exception switch
        {
            DomainException { Code: StageErrorCodes.FixtureOutcomeNotFinished } =>
                StructureResolutionIndeterminacyCause.MatchNonJoue,
            DomainException { Code: StageErrorCodes.FixtureOutcomeUndecided } =>
                StructureResolutionIndeterminacyCause.Egalite,
            _ => StructureResolutionIndeterminacyCause.ConfigurationInvalide
        };

    private static void MarkCurrent(WorkingOccupant occupant)
    {
        occupant.State = StructureResolutionFreshness.AJour;
        occupant.Cause = null;
        occupant.SourceAbsence = null;
        occupant.ClearGuidance();
    }

    private static void MarkStale(WorkingOccupant occupant, StructureResolutionStalenessCause cause)
    {
        occupant.State = StructureResolutionFreshness.Perime;
        occupant.Cause = cause;
        occupant.SourceAbsence = null;
        occupant.ClearGuidance();
    }

    private static void MarkIndeterminate(
        WorkingOccupant occupant,
        StructureResolutionIndeterminacyCause cause,
        Guid? matchId = null,
        string? matchLabel = null,
        ResolutionSourceAbsence? absence = null,
        Guid? parsedSourceStageId = null)
    {
        occupant.State = StructureResolutionFreshness.Indetermine;
        occupant.Cause = null;
        occupant.Indeterminacy = cause;
        occupant.ActionMatchId = matchId;
        occupant.ActionMatchLabel = matchLabel;
        occupant.SourceAbsence = cause == StructureResolutionIndeterminacyCause.SourceAbsente
            ? absence
            : null;
        if (parsedSourceStageId is { } parsed)
        {
            occupant.ParsedSourceStageId = parsed;
        }
    }
}
