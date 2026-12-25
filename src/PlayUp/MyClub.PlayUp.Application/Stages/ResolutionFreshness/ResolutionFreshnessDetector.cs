// -----------------------------------------------------------------------
// <copyright file="ResolutionFreshnessDetector.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Stages;

/// <summary>
/// Replays qualification and progression selection against stored provenance.
/// Each call recomputes from the stages and match rows of that read.
/// Nothing is kept from one read to the next, and the call issues no SQL.
/// Read-only: occupants are never rewritten.
/// A qualification <c>SourcePathId</c> that matches no current path on the source stage is
/// <see cref="StructureResolutionFreshness.Perime"/> with
/// <see cref="StructureResolutionStalenessCause.RegleQualification"/>.
/// A progression <c>SourcePathId</c> that matches no current path is
/// <see cref="StructureResolutionFreshness.Indetermine"/> with
/// <see cref="StructureResolutionIndeterminacyCause.SourceAbsente"/>: a missing progression path is not a rule
/// change.
/// An unfinished progression match is <see cref="StructureResolutionIndeterminacyCause.MatchNonJoue"/>.
/// A level score is <see cref="StructureResolutionIndeterminacyCause.Egalite"/>.
/// A tied standing is <see cref="StructureResolutionIndeterminacyCause.EgaliteClassement"/>.
/// A qualification condition that no longer holds is
/// <see cref="StructureResolutionIndeterminacyCause.ConditionNonRemplie"/>.
/// A configuration exception swallowed while reading a standing or assembling a fixture is
/// <see cref="StructureResolutionIndeterminacyCause.ConfigurationInvalide"/>.
/// <see cref="StructureResolutionIndeterminacyCause.SourceAbsente"/> records
/// <see cref="ResolutionSourceAbsence"/>: the id does not parse, the stage was not loaded, or the path,
/// fixture, or round is gone. A stage missing from this call is not treated as deleted.
/// </summary>
public static partial class ResolutionFreshnessDetector
{
    /// <summary>
    /// Evaluates every provenance occupant on <paramref name="stages" />.
    /// Stages with no provenance are omitted.
    /// Recomputed on every call from <paramref name="matchSummariesByStage" />.
    /// No result is retained for a later read, and no query is added.
    /// </summary>
    /// <param name="competition">Owning competition (active entries for overall standings).</param>
    /// <param name="stages">Competition stages, including destinations that store provenance.</param>
    /// <param name="drawsByStage">Draws keyed by stage.</param>
    /// <param name="matchSummariesByStage">Match rows already loaded for the Structure overview.</param>
    /// <param name="penaltiesByStage">Standing penalties keyed by stage id (stages without penalties are absent).</param>
    /// <returns>Occupants keyed by destination stage id.</returns>
    public static IReadOnlyDictionary<Guid, IReadOnlyList<StructureResolutionOccupantDto>> Evaluate(
        Competition competition,
        IReadOnlyList<Stage> stages,
        IReadOnlyDictionary<StageId, StageDraws> drawsByStage,
        IReadOnlyDictionary<StageId, IReadOnlyList<MatchSummaryRow>>? matchSummariesByStage,
        IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage)
    {
        ArgumentNullException.ThrowIfNull(competition);
        ArgumentNullException.ThrowIfNull(stages);

        return Project(
            competition,
            stages,
            drawsByStage,
            matchSummariesByStage,
            Analyze(competition, stages, drawsByStage, matchSummariesByStage, penaltiesByStage));
    }

    /// <summary>
    /// Same evaluation as <see cref="Evaluate"/>, including the entry a fresh replay would select.
    /// </summary>
    public static IReadOnlyList<ResolutionOccupantAssessment> Inspect(
        Competition competition,
        IReadOnlyList<Stage> stages,
        IReadOnlyDictionary<StageId, StageDraws> drawsByStage,
        IReadOnlyDictionary<StageId, IReadOnlyList<MatchSummaryRow>>? matchSummariesByStage,
        IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage)
    {
        ArgumentNullException.ThrowIfNull(competition);
        ArgumentNullException.ThrowIfNull(stages);
        return AnalyzeAssessments(
            competition,
            stages,
            drawsByStage,
            matchSummariesByStage,
            penaltiesByStage);
    }

    /// <summary>
    /// Full replay for one loaded graph. Used by <see cref="ResolutionFreshnessInspection"/>.
    /// </summary>
    internal static IReadOnlyList<ResolutionOccupantAssessment> AnalyzeAssessments(
        Competition competition,
        IReadOnlyList<Stage> stages,
        IReadOnlyDictionary<StageId, StageDraws> drawsByStage,
        IReadOnlyDictionary<StageId, IReadOnlyList<MatchSummaryRow>>? matchSummariesByStage,
        IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage) =>
    [
        .. Analyze(competition, stages, drawsByStage, matchSummariesByStage, penaltiesByStage)
            .Select(occupant => occupant.ToAssessment())
    ];

    private static List<WorkingOccupant> Analyze(
        Competition competition,
        IReadOnlyList<Stage> stages,
        IReadOnlyDictionary<StageId, StageDraws> drawsByStage,
        IReadOnlyDictionary<StageId, IReadOnlyList<MatchSummaryRow>>? matchSummariesByStage,
        IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage)
    {
        var summaries = matchSummariesByStage ?? new Dictionary<StageId, IReadOnlyList<MatchSummaryRow>>();
        var occupants = Collect(stages);
        if (occupants.Count == 0)
        {
            return occupants;
        }

        var byId = stages.ToDictionary(stage => stage.Id.Value);
        var standings = new StandingCache(competition, summaries, penaltiesByStage);
        var names = competition.Entries.ToDictionary(entry => entry.Id.Value, entry => entry.DisplayName);
        var outcomes = new OutcomeCache(summaries, names);
        foreach (var occupant in occupants)
        {
            try
            {
                Assess(occupant, byId, drawsByStage, standings, outcomes);
            }
            catch (Exception ex) when (ex is DomainException or ApplicationFailureException)
            {
                MarkIndeterminate(occupant, Classify(ex));
                occupant.DependsOnStageId = null;
                occupant.UpstreamStageId = null;
                occupant.DependsOnEntryIds.Clear();
                occupant.ClearReplay();
            }
        }

        Propagate(occupants);
        return occupants;
    }

    private static List<WorkingOccupant> Collect(IReadOnlyList<Stage> stages)
    {
        var occupants = new List<WorkingOccupant>();
        foreach (var stage in stages)
        {
            foreach (var slot in stage.Slots)
            {
                if (slot.ResolutionProvenance is not { } provenance || slot.EntryId is not { } entryId)
                {
                    continue;
                }

                occupants.Add(WorkingOccupant.Create(
                    stage.Id.Value,
                    StructureResolutionOccupantTarget.Slot,
                    entryId.Value,
                    provenance,
                    slot.SlotKey,
                    null));
            }

            foreach (var entry in stage.CompositionEntries)
            {
                if (entry.ResolutionProvenance is not { } provenance)
                {
                    continue;
                }

                occupants.Add(WorkingOccupant.Create(
                    stage.Id.Value,
                    StructureResolutionOccupantTarget.Population,
                    entry.EntryId.Value,
                    provenance,
                    null,
                    null));
            }

            occupants.AddRange(stage.GroupResolutionProvenances.Select(row => WorkingOccupant.Create(
                stage.Id.Value,
                StructureResolutionOccupantTarget.Group,
                row.EntryId.Value,
                row.Provenance,
                null,
                row.GroupId.Value)));
        }

        return occupants;
    }

    private static void Propagate(List<WorkingOccupant> occupants)
    {
        var limit = occupants.Count;
        for (var pass = 0; pass < limit; pass++)
        {
            var changed = false;
            foreach (var occupant in occupants)
            {
                if (occupant.State != StructureResolutionFreshness.AJour
                    || occupant.Kind is ResolutionProvenanceKind.Direct or ResolutionProvenanceKind.Unverified
                    || occupant.DependsOnStageId is not { } sourceStageId
                    || occupant.DependsOnEntryIds.Count == 0)
                {
                    continue;
                }

                var upstreamStale = occupants.Any(other =>
                    !ReferenceEquals(other, occupant)
                    && other.StageId == sourceStageId
                    && other.State == StructureResolutionFreshness.Perime
                    && occupant.DependsOnEntryIds.Contains(other.EntryId));
                if (!upstreamStale)
                {
                    continue;
                }

                MarkStale(occupant, StructureResolutionStalenessCause.AmontPerime);
                changed = true;
            }

            if (!changed)
            {
                return;
            }
        }
    }
}
