// -----------------------------------------------------------------------
// <copyright file="UseCaseExecutor.Stages.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Scheduling;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Pipeline;

/// <content>
/// Stage lifecycle, authoring, draws, materialization, and schedule commands.
/// </content>
public sealed partial class UseCaseExecutor
{
    /// <summary>
    /// Loads a stage, runs <see cref="PrepareStage"/>, and saves changes.
    /// </summary>
    /// <param name="stageId">Stage identity.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A task that completes when the stage is prepared and persisted.</returns>
    /// <exception cref="ApplicationFailureException">Thrown when the stage does not exist.</exception>
    public async Task PrepareStageAsync(StageId stageId, CancellationToken cancellationToken = default)
    {
        var competitionId = Guid.Empty;
        await ExecuteOnStageCompetitionAsync(
            stageId,
            async innerToken =>
            {
                var stage = await stages.GetByIdForUpdateAsync(stageId, innerToken).ConfigureAwait(false)
                            ?? throw new ApplicationFailureException(
                                $"Stage '{stageId}' was not found.",
                                ApplicationErrorCodes.StageNotFound);

                var competition = await competitions.GetByIdForUpdateAsync(stage.CompetitionId, innerToken)
                                      .ConfigureAwait(false)
                                  ?? throw new ApplicationFailureException(
                                      $"Competition '{stage.CompetitionId}' was not found.",
                                      ApplicationErrorCodes.CompetitionNotFound);

                EnsureCompetitionAllowsLifecycleMutation(competition);

                var competitionStages =
                    await LoadCompetitionStagesForUpdateAsync(competition, innerToken).ConfigureAwait(false);

                if (!competitionStages.Exists(candidate => candidate.Id.Equals(stageId)))
                {
                    throw new ApplicationFailureException(
                        $"Stage '{stageId}' is not part of the competition stages list.",
                        ApplicationErrorCodes.StageNotInCompetition);
                }

                // Prefer the tracked instance from the competition list (same identity as StageIds load).
                var target = competitionStages.First(candidate => candidate.Id.Equals(stageId));
                var drawsByStage = await stages.GetDrawsForUpdateAsync(competition.StageIds, innerToken).ConfigureAwait(false);
                PrepareStage.EnsureReady(competition, target, drawsByStage, competitionStages);
                PrepareStage.Execute(target, drawsByStage, competitionStages, clock);
                await unitOfWork.SaveChangesAsync(innerToken).ConfigureAwait(false);
                competitionId = stage.CompetitionId.Value;
            },
            cancellationToken).ConfigureAwait(false);
        LogStagePrepared(logger, stageId.Value, competitionId);
    }

    /// <summary>
    /// Loads a stage, runs <see cref="StartStage"/>, and saves changes.
    /// </summary>
    /// <param name="stageId">Stage identity.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A task that completes when the stage is started and persisted.</returns>
    /// <exception cref="ApplicationFailureException">Thrown when the stage does not exist.</exception>
    public async Task StartStageAsync(StageId stageId, CancellationToken cancellationToken = default)
    {
        var competitionId = Guid.Empty;
        await ExecuteOnStageCompetitionAsync(
            stageId,
            async innerToken =>
            {
                var stage = await stages.GetByIdForUpdateAsync(stageId, innerToken).ConfigureAwait(false)
                            ?? throw new ApplicationFailureException(
                                $"Stage '{stageId}' was not found.",
                                ApplicationErrorCodes.StageNotFound);

                var competition = await competitions.GetByIdForUpdateAsync(stage.CompetitionId, innerToken)
                                      .ConfigureAwait(false)
                                  ?? throw new ApplicationFailureException(
                                      $"Competition '{stage.CompetitionId}' was not found.",
                                      ApplicationErrorCodes.CompetitionNotFound);
                EnsureCompetitionAllowsLifecycleMutation(competition);

                var stageMatches = await matches
                    .ListByStageForUpdateAsync(stageId, innerToken)
                    .ConfigureAwait(false);
                var summaries = StageStartReadinessGuard.ToSummaryRows(stageMatches);
                var competitionStages =
                    await LoadCompetitionStagesForUpdateAsync(competition, innerToken).ConfigureAwait(false);
                var penaltiesByStage = await LoadStandingPenaltiesAsync(competition, innerToken).ConfigureAwait(false);
                var draws = await LoadDrawsForUpdateAsync(stageId, innerToken).ConfigureAwait(false);
                StageStartReadinessGuard.EnsureReadyToStart(stage, draws, competition, summaries, competitionStages, penaltiesByStage);

                StartStage.Execute(
                    stage,
                    clock,
                    MaterializedParticipantSnapshots.FromMatches(stageMatches));
                await unitOfWork.SaveChangesAsync(innerToken).ConfigureAwait(false);
                competitionId = stage.CompetitionId.Value;
            },
            cancellationToken).ConfigureAwait(false);
        LogStageStarted(logger, stageId.Value, competitionId);
    }

    /// <summary>
    /// Loads a stage and its matches, runs <see cref="CompleteStage"/>, and saves changes.
    /// </summary>
    /// <param name="stageId">Stage identity.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A task that completes when the stage is completed and persisted.</returns>
    /// <exception cref="ApplicationFailureException">Thrown when the stage does not exist or completion is blocked.</exception>
    public async Task CompleteStageAsync(StageId stageId, CancellationToken cancellationToken = default)
    {
        var competitionId = Guid.Empty;
        await ExecuteOnStageCompetitionAsync(
            stageId,
            async innerToken =>
            {
                var stage = await stages.GetByIdForUpdateAsync(stageId, innerToken).ConfigureAwait(false)
                            ?? throw new ApplicationFailureException(
                                $"Stage '{stageId}' was not found.",
                                ApplicationErrorCodes.StageNotFound);

                var competition = await competitions.GetByIdForUpdateAsync(stage.CompetitionId, innerToken)
                                      .ConfigureAwait(false)
                                  ?? throw new ApplicationFailureException(
                                      $"Competition '{stage.CompetitionId}' was not found.",
                                      ApplicationErrorCodes.CompetitionNotFound);
                EnsureCompetitionAllowsLifecycleMutation(competition);

                var stageMatches =
                    await matches.ListByStageForUpdateAsync(stageId, innerToken).ConfigureAwait(false);
                IReadOnlyList<Stage>? competitionStages = null;
                IReadOnlyList<Match> otherStageMatches = [];
                IReadOnlyDictionary<StageId, StageStandingPenalties>? penaltiesByStage = null;
                if (UnfillableCupMatches.HasCandidate(StageStartReadinessGuard.ToSummaryRows(stageMatches)))
                {
                    competitionStages = await LoadCompetitionStagesForUpdateAsync(competition, innerToken)
                        .ConfigureAwait(false);
                    var otherStageIds = competitionStages
                        .Select(candidate => candidate.Id)
                        .Where(id => !id.Equals(stageId))
                        .ToArray();
                    if (otherStageIds.Length > 0)
                    {
                        var otherMatchesByStage = await matches
                            .ListByStageIdsForUpdateAsync(otherStageIds, innerToken)
                            .ConfigureAwait(false);
                        otherStageMatches = [.. otherMatchesByStage.SelectMany(pair => pair.Value)];
                    }

                    penaltiesByStage = await LoadStandingPenaltiesAsync(competition, innerToken).ConfigureAwait(false);
                }

                CompleteStage.Execute(
                    stage,
                    stageMatches,
                    clock,
                    competitionStages,
                    otherStageMatches,
                    competition,
                    penaltiesByStage);
                await unitOfWork.SaveChangesAsync(innerToken).ConfigureAwait(false);
                competitionId = stage.CompetitionId.Value;
            },
            cancellationToken).ConfigureAwait(false);
        LogStageCompleted(logger, stageId.Value, competitionId);
    }

    /// <summary>
    /// Loads a stage and reverts Ready → Draft when no matches are attached.
    /// </summary>
    public Task RevertStageToDraftAsync(StageId stageId, CancellationToken cancellationToken = default) =>
        ExecuteOnStageCompetitionAsync(
            stageId,
            async innerToken =>
            {
                var stage = await stages.GetByIdForUpdateAsync(stageId, innerToken).ConfigureAwait(false)
                            ?? throw new ApplicationFailureException(
                                $"Stage '{stageId}' was not found.",
                                ApplicationErrorCodes.StageNotFound);

                var competition = await competitions.GetByIdForUpdateAsync(stage.CompetitionId, innerToken)
                                      .ConfigureAwait(false)
                                  ?? throw new ApplicationFailureException(
                                      $"Competition '{stage.CompetitionId}' was not found.",
                                      ApplicationErrorCodes.CompetitionNotFound);
                EnsureCompetitionAllowsLifecycleMutation(competition);

                var stageMatches =
                    await matches.ListByStageForUpdateAsync(stageId, innerToken).ConfigureAwait(false);
                RevertToDraft.Execute(stage, stageMatches, clock);
                await unitOfWork.SaveChangesAsync(innerToken).ConfigureAwait(false);
            },
            cancellationToken);

    /// <summary>
    /// Loads a stage and suspends it (Running → Suspended) when no match is live.
    /// </summary>
    public Task SuspendStageAsync(StageId stageId, CancellationToken cancellationToken = default) =>
        ExecuteOnStageCompetitionAsync(
            stageId,
            async innerToken =>
            {
                var stage = await stages.GetByIdForUpdateAsync(stageId, innerToken).ConfigureAwait(false)
                            ?? throw new ApplicationFailureException(
                                $"Stage '{stageId}' was not found.",
                                ApplicationErrorCodes.StageNotFound);

                var competition = await competitions.GetByIdForUpdateAsync(stage.CompetitionId, innerToken)
                                      .ConfigureAwait(false)
                                  ?? throw new ApplicationFailureException(
                                      $"Competition '{stage.CompetitionId}' was not found.",
                                      ApplicationErrorCodes.CompetitionNotFound);
                EnsureCompetitionAllowsLifecycleMutation(competition);

                var stageMatches =
                    await matches.ListByStageForUpdateAsync(stageId, innerToken).ConfigureAwait(false);
                SuspendStage.Execute(stage, stageMatches, clock);
                await unitOfWork.SaveChangesAsync(innerToken).ConfigureAwait(false);
            },
            cancellationToken);

    /// <summary>
    /// Loads a stage and resumes it (Suspended → Running).
    /// </summary>
    public Task ResumeStageAsync(StageId stageId, CancellationToken cancellationToken = default) =>
        ExecuteOnStageCompetitionAsync(
            stageId,
            async innerToken =>
            {
                var stage = await stages.GetByIdForUpdateAsync(stageId, innerToken).ConfigureAwait(false)
                            ?? throw new ApplicationFailureException(
                                $"Stage '{stageId}' was not found.",
                                ApplicationErrorCodes.StageNotFound);

                var competition = await competitions.GetByIdForUpdateAsync(stage.CompetitionId, innerToken)
                                      .ConfigureAwait(false)
                                  ?? throw new ApplicationFailureException(
                                      $"Competition '{stage.CompetitionId}' was not found.",
                                      ApplicationErrorCodes.CompetitionNotFound);
                EnsureCompetitionAllowsLifecycleMutation(competition);

                ResumeStage.Execute(stage, clock);
                await unitOfWork.SaveChangesAsync(innerToken).ConfigureAwait(false);
            },
            cancellationToken);

    /// <summary>
    /// Loads a stage and reverts it to Ready (Running or Suspended → Ready) when allowed.
    /// </summary>
    public Task RevertStageToReadyAsync(StageId stageId, CancellationToken cancellationToken = default) =>
        ExecuteOnStageCompetitionAsync(
            stageId,
            async innerToken =>
            {
                var stage = await stages.GetByIdForUpdateAsync(stageId, innerToken).ConfigureAwait(false)
                            ?? throw new ApplicationFailureException(
                                $"Stage '{stageId}' was not found.",
                                ApplicationErrorCodes.StageNotFound);

                var competition = await competitions.GetByIdForUpdateAsync(stage.CompetitionId, innerToken)
                                      .ConfigureAwait(false)
                                  ?? throw new ApplicationFailureException(
                                      $"Competition '{stage.CompetitionId}' was not found.",
                                      ApplicationErrorCodes.CompetitionNotFound);
                EnsureCompetitionAllowsLifecycleMutation(competition);

                var stageMatches =
                    await matches.ListByStageForUpdateAsync(stageId, innerToken).ConfigureAwait(false);
                RevertToReady.Execute(stage, stageMatches, clock);
                await unitOfWork.SaveChangesAsync(innerToken).ConfigureAwait(false);
            },
            cancellationToken);

    /// <summary>
    /// Loads competition stages and fixture matches, runs <see cref="ApplyProgressionOutcome"/>, and saves once.
    /// </summary>
    /// <param name="sourceStageId">Stage that owns the fixture.</param>
    /// <param name="fixtureId">Fixture whose finished legs drive progression.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A task that completes when progression is applied and persisted.</returns>
    /// <exception cref="ApplicationFailureException">Thrown when required aggregates cannot be loaded.</exception>
    public async Task ApplyProgressionOutcomeAsync(
        StageId sourceStageId,
        FixtureId fixtureId,
        CancellationToken cancellationToken = default) =>
        await ExecuteOnStageCompetitionAsync(
            sourceStageId,
            async innerToken =>
            {
                var source = await stages.GetByIdForUpdateAsync(sourceStageId, innerToken).ConfigureAwait(false)
                             ?? throw new ApplicationFailureException(
                                 $"Stage '{sourceStageId}' was not found.",
                                 ApplicationErrorCodes.StageNotFound);

                var competition = await competitions.GetByIdForUpdateAsync(source.CompetitionId, innerToken)
                                      .ConfigureAwait(false)
                                  ?? throw new ApplicationFailureException(
                                      $"Competition '{source.CompetitionId}' was not found.",
                                      ApplicationErrorCodes.CompetitionNotFound);

                EnsureCompetitionAllowsConsequenceOperation(competition);

                var competitionStages =
                    await LoadCompetitionStagesForUpdateAsync(competition, innerToken).ConfigureAwait(false);

                if (!competitionStages.Exists(candidate => candidate.Id.Equals(sourceStageId)))
                {
                    throw new ApplicationFailureException(
                        $"Stage '{sourceStageId}' is not part of the competition stages list.",
                        ApplicationErrorCodes.StageNotInCompetition);
                }

                // Fixture lookup uses the tracked source instance (same identity as competitionStages entry).
                var trackedSource = competitionStages.First(candidate => candidate.Id.Equals(sourceStageId));
                var fixture = trackedSource.GetFixture(fixtureId);
                var matchIds = fixture.Attachments.Select(attachment => attachment.MatchId).ToArray();
                var loadedMatches = await matches.GetByIdsForUpdateAsync(matchIds, innerToken).ConfigureAwait(false);
                if (loadedMatches.Count != matchIds.Length)
                {
                    var missing = matchIds.First(id => !loadedMatches.Any(match => match.Id.Equals(id)));
                    throw new ApplicationFailureException(
                        $"Match '{missing}' was not found.",
                        ApplicationErrorCodes.MatchNotFound);
                }

                var destinationStageIds = competitionStages
                    .Select(stage => stage.Id)
                    .Where(id => !id.Equals(sourceStageId))
                    .ToArray();
                var destinationMatchesByStage = destinationStageIds.Length == 0
                    ? new Dictionary<StageId, IReadOnlyList<Match>>()
                    : await matches.ListByStageIdsForUpdateAsync(destinationStageIds, innerToken)
                        .ConfigureAwait(false);
                var destinationMatches = destinationMatchesByStage.SelectMany(pair => pair.Value).ToArray();
                var allSourceStageMatches =
                    await matches.ListByStageForUpdateAsync(sourceStageId, innerToken).ConfigureAwait(false);
                var coherenceMatches = loadedMatches
                    .Concat(allSourceStageMatches)
                    .Concat(destinationMatches)
                    .DistinctBy(match => match.Id.Value)
                    .ToArray();

                ApplyProgressionOutcome.Execute(
                    trackedSource,
                    fixtureId,
                    loadedMatches,
                    competitionStages,
                    clock,
                    coherenceMatches);
                WithdrawnEntryForfeit.SettlePlacedMatches(competition, competitionStages, coherenceMatches, clock);
                await unitOfWork.SaveChangesAsync(innerToken).ConfigureAwait(false);
            },
            cancellationToken).ConfigureAwait(false);

    /// <summary>
    /// Loads competition stages and source matches, calculates standings, applies qualification, and saves once.
    /// </summary>
    /// <param name="sourceStageId">Stage that owns qualification rules.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Applied slot assignment instructions.</returns>
    public async Task<IReadOnlyList<QualificationInstruction>> ApplyQualificationAsync(
        StageId sourceStageId,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<QualificationInstruction>? applied = null;
        await ExecuteOnStageCompetitionAsync(
            sourceStageId,
            async innerToken =>
            {
                var source = await stages.GetByIdForUpdateAsync(sourceStageId, innerToken).ConfigureAwait(false)
                             ?? throw new ApplicationFailureException(
                                 $"Stage '{sourceStageId}' was not found.",
                                 ApplicationErrorCodes.StageNotFound);

                var competition = await competitions.GetByIdForUpdateAsync(source.CompetitionId, innerToken)
                                      .ConfigureAwait(false)
                                  ?? throw new ApplicationFailureException(
                                      $"Competition '{source.CompetitionId}' was not found.",
                                      ApplicationErrorCodes.CompetitionNotFound);

                EnsureCompetitionAllowsConsequenceOperation(competition);

                var competitionStages =
                    await LoadCompetitionStagesForUpdateAsync(competition, innerToken).ConfigureAwait(false);
                if (!competitionStages.Exists(candidate => candidate.Id.Equals(sourceStageId)))
                {
                    throw new ApplicationFailureException(
                        $"Stage '{sourceStageId}' is not part of the competition stages list.",
                        ApplicationErrorCodes.StageNotInCompetition);
                }

                var canonicalSource = competitionStages.First(candidate => candidate.Id.Equals(sourceStageId));
                var penaltiesByStage = await LoadStandingPenaltiesAsync(competition, innerToken).ConfigureAwait(false);
                var stageMatches =
                    await matches.ListByStageForUpdateAsync(sourceStageId, innerToken).ConfigureAwait(false);
                var standings = PhaseStandings.From(competition, canonicalSource, stageMatches, penaltiesByStage);
                var (overall, groupStandings) = standings.ForQualification();

                var destinationStageIds = competitionStages
                    .Select(stage => stage.Id)
                    .Where(id => !id.Equals(sourceStageId))
                    .ToArray();
                var destinationMatchesByStage = destinationStageIds.Length == 0
                    ? new Dictionary<StageId, IReadOnlyList<Match>>()
                    : await matches.ListByStageIdsForUpdateAsync(destinationStageIds, innerToken)
                        .ConfigureAwait(false);
                var destinationMatches = destinationMatchesByStage.SelectMany(pair => pair.Value).ToArray();

                applied = ApplyQualification.Execute(
                    canonicalSource,
                    overall,
                    groupStandings,
                    stageMatches,
                    competitionStages,
                    penaltiesByStage,
                    clock,
                    destinationMatches,
                    standings.VacatedPathOrders());
                WithdrawnEntryForfeit.SettlePlacedMatches(competition, competitionStages, destinationMatches, clock);
                await unitOfWork.SaveChangesAsync(innerToken).ConfigureAwait(false);
            },
            cancellationToken).ConfigureAwait(false);
        return applied ?? [];
    }

    /// <summary>
    /// Adds a round (optional TieFormat) to a stage.
    /// </summary>
    public async Task<Round> AddStageRoundAsync(
        StageId stageId,
        string name,
        int? numberOfLegs,
        bool? aggregateScoring,
        CancellationToken cancellationToken = default)
    {
        Round? round = null;
        await ExecuteOnStageCompetitionAsync(
            stageId,
            async innerToken =>
            {
                var stage = await RequireStageAsync(stageId, innerToken).ConfigureAwait(false);
                var competition = await RequireCompetitionAsync(stage.CompetitionId, innerToken)
                    .ConfigureAwait(false);
                var tieFormat = AddStageRound.BuildTieFormat(numberOfLegs, aggregateScoring);
                round = AddStageRound.Execute(stage, competition, name, tieFormat, clock);
                await unitOfWork.SaveChangesAsync(innerToken).ConfigureAwait(false);
            },
            cancellationToken).ConfigureAwait(false);
        return round!;
    }

    /// <summary>
    /// Updates cup tree shape (round count and third-place) while the stage is editable.
    /// </summary>
    public async Task ReplaceCupShapeAsync(
        StageId stageId,
        int roundCount,
        bool thirdPlaceEnabled,
        CancellationToken cancellationToken = default) =>
        await ExecuteOnStageCompetitionAsync(
            stageId,
            async innerToken =>
            {
                var stage = await RequireStageAsync(stageId, innerToken).ConfigureAwait(false);
                var competition = await RequireCompetitionAsync(stage.CompetitionId, innerToken)
                    .ConfigureAwait(false);
                var competitionStages = await LoadCompetitionStagesForUpdateAsync(competition, innerToken)
                    .ConfigureAwait(false);
                ReplaceCupShape.Execute(competition, stage, roundCount, thirdPlaceEnabled, clock, competitionStages);
                await unitOfWork.SaveChangesAsync(innerToken).ConfigureAwait(false);
            },
            cancellationToken).ConfigureAwait(false);

    /// <summary>
    /// Adds a positional slot to a stage.
    /// </summary>
    public async Task<Slot> AddStageSlotAsync(
        StageId stageId,
        SlotKey slotKey,
        CancellationToken cancellationToken = default)
    {
        Slot? slot = null;
        await ExecuteOnStageCompetitionAsync(
            stageId,
            async innerToken =>
            {
                var stage = await RequireStageAsync(stageId, innerToken).ConfigureAwait(false);
                var competition = await RequireCompetitionAsync(stage.CompetitionId, innerToken)
                    .ConfigureAwait(false);
                slot = AddStageSlot.Execute(stage, competition, slotKey.Value);
                await unitOfWork.SaveChangesAsync(innerToken).ConfigureAwait(false);
            },
            cancellationToken).ConfigureAwait(false);
        return slot!;
    }

    /// <summary>
    /// Assigns an entry to a Cup slot via DirectAssignment (manual placement).
    /// Skips <c>SaveChanges</c> when the occupant is already <paramref name="entryId" />.
    /// </summary>
    /// <param name="stageId">Stage that owns the slot.</param>
    /// <param name="slotKey">Target slot key.</param>
    /// <param name="entryId">Entry to pin.</param>
    /// <param name="expectedEntryId">Resolved occupant the caller observed, or null when the slot was free.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    public async Task AssignEntryToSlotAsync(
        StageId stageId,
        SlotKey slotKey,
        EntryId entryId,
        EntryId? expectedEntryId,
        CancellationToken cancellationToken = default) =>
        await ExecuteOnStageCompetitionAsync(
            stageId,
            async innerToken =>
            {
                var stage = await RequireStageAsync(stageId, innerToken).ConfigureAwait(false);
                var competition = await RequireCompetitionAsync(stage.CompetitionId, innerToken)
                    .ConfigureAwait(false);
                EnsureCompetitionAllowsLifecycleMutation(competition);
                var competitionStages = await LoadSiblingStagesForManualAssignAsync(
                        competition,
                        innerToken)
                    .ConfigureAwait(false);
                var stageMatches = await matches.ListByStageForUpdateAsync(stageId, innerToken)
                    .ConfigureAwait(false);
                var draws = await LoadDrawsForUpdateAsync(stageId, innerToken).ConfigureAwait(false);
                var mutated = AssignEntryToSlot.Execute(
                    stage,
                    draws,
                    slotKey.Value,
                    entryId,
                    expectedEntryId,
                    competition,
                    competitionStages,
                    clock,
                    stageMatches);
                if (mutated)
                {
                    WithdrawnEntryForfeit.SettlePlacedMatches(competition, [stage], stageMatches, clock);
                    await unitOfWork.SaveChangesAsync(innerToken).ConfigureAwait(false);
                }
            },
            cancellationToken).ConfigureAwait(false);

    /// <summary>
    /// Clears a Cup DirectAssignment (and synced occupant) when present.
    /// Skips <c>SaveChanges</c> when the slot is already free or the clear does not change the occupant.
    /// </summary>
    /// <param name="stageId">Stage that owns the slot.</param>
    /// <param name="slotKey">Target slot key.</param>
    /// <param name="expectedEntryId">Resolved occupant the caller observed, or null when the slot was free.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    public async Task ClearSlotAssignmentAsync(
        StageId stageId,
        SlotKey slotKey,
        EntryId? expectedEntryId,
        CancellationToken cancellationToken = default) =>
        await ExecuteOnStageCompetitionAsync(
            stageId,
            async innerToken =>
            {
                var stage = await RequireStageAsync(stageId, innerToken).ConfigureAwait(false);
                var competition = await RequireCompetitionAsync(stage.CompetitionId, innerToken)
                    .ConfigureAwait(false);
                EnsureCompetitionAllowsLifecycleMutation(competition);
                var stageMatches = await matches.ListByStageForUpdateAsync(stageId, innerToken)
                    .ConfigureAwait(false);
                var draws = await LoadDrawsForUpdateAsync(stageId, innerToken).ConfigureAwait(false);
                var mutated = ClearSlotAssignment.Execute(stage, draws, slotKey.Value, expectedEntryId, clock, stageMatches);
                if (mutated)
                {
                    await unitOfWork.SaveChangesAsync(innerToken).ConfigureAwait(false);
                }
            },
            cancellationToken).ConfigureAwait(false);

    /// <summary>
    /// Assigns an entry to a group (manual placement).
    /// </summary>
    public async Task AssignEntryToGroupAsync(
        StageId stageId,
        GroupId groupId,
        EntryId entryId,
        CancellationToken cancellationToken = default) =>
        await ExecuteOnStageCompetitionAsync(
            stageId,
            async innerToken =>
            {
                var stage = await RequireStageAsync(stageId, innerToken).ConfigureAwait(false);
                var competition = await RequireCompetitionAsync(stage.CompetitionId, innerToken)
                    .ConfigureAwait(false);
                EnsureCompetitionAllowsLifecycleMutation(competition);

                // Assign consults sibling qualification and progression paths (reserved places).
                // Siblings are loaded only when the competition has another phase.
                var competitionStages = await LoadSiblingStagesForManualAssignAsync(
                        competition,
                        innerToken)
                    .ConfigureAwait(false);
                var stageMatches = await matches.ListByStageForUpdateAsync(stageId, innerToken)
                    .ConfigureAwait(false);
                var draws = await LoadDrawsForUpdateAsync(stageId, innerToken).ConfigureAwait(false);
                AssignEntryToGroup.Execute(
                    stage,
                    draws,
                    competition,
                    groupId,
                    entryId,
                    competitionStages,
                    stageMatches);
                await unitOfWork.SaveChangesAsync(innerToken).ConfigureAwait(false);
            },
            cancellationToken).ConfigureAwait(false);

    /// <summary>
    /// Clears manual group membership for an entry.
    /// </summary>
    public async Task ClearEntryFromGroupAsync(
        StageId stageId,
        GroupId groupId,
        EntryId entryId,
        CancellationToken cancellationToken = default) =>
        await ExecuteOnStageCompetitionAsync(
            stageId,
            async innerToken =>
            {
                var stage = await RequireStageAsync(stageId, innerToken).ConfigureAwait(false);
                var competition = await RequireCompetitionAsync(stage.CompetitionId, innerToken)
                    .ConfigureAwait(false);
                EnsureCompetitionAllowsLifecycleMutation(competition);

                // Clear does not load sibling phases. Reserved inbound feeds apply to assign only.
                var draws = await LoadDrawsForUpdateAsync(stageId, innerToken).ConfigureAwait(false);
                ClearEntryFromGroup.Execute(stage, draws, competition, groupId, entryId);
                await unitOfWork.SaveChangesAsync(innerToken).ConfigureAwait(false);
            },
            cancellationToken).ConfigureAwait(false);

    /// <summary>
    /// Replaces the team on a group seat. The seat index is kept.
    /// </summary>
    public async Task ReplaceEntryInGroupAsync(
        StageId stageId,
        GroupId groupId,
        EntryId currentEntryId,
        EntryId replacementEntryId,
        CancellationToken cancellationToken = default) =>
        await ExecuteOnStageCompetitionAsync(
            stageId,
            async innerToken =>
            {
                var stage = await RequireStageAsync(stageId, innerToken).ConfigureAwait(false);
                var competition = await RequireCompetitionAsync(stage.CompetitionId, innerToken)
                    .ConfigureAwait(false);
                EnsureCompetitionAllowsLifecycleMutation(competition);
                var stageMatches = await matches.ListByStageForUpdateAsync(stageId, innerToken)
                    .ConfigureAwait(false);
                var draws = await LoadDrawsForUpdateAsync(stageId, innerToken).ConfigureAwait(false);
                ReplaceEntryInGroup.Execute(
                    stage,
                    draws,
                    competition,
                    groupId,
                    currentEntryId,
                    replacementEntryId,
                    stageMatches);
                await unitOfWork.SaveChangesAsync(innerToken).ConfigureAwait(false);
            },
            cancellationToken).ConfigureAwait(false);

    /// <summary>
    /// Places several entries in one group, all or nothing.
    /// </summary>
    public async Task AssignEntriesToGroupAsync(
        StageId stageId,
        GroupId groupId,
        IReadOnlyList<EntryId> entryIds,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(entryIds);
        await ExecuteOnStageCompetitionAsync(
            stageId,
            async innerToken =>
            {
                var stage = await RequireStageAsync(stageId, innerToken).ConfigureAwait(false);
                var competition = await RequireCompetitionAsync(stage.CompetitionId, innerToken)
                    .ConfigureAwait(false);
                EnsureCompetitionAllowsLifecycleMutation(competition);
                var competitionStages = await LoadSiblingStagesForManualAssignAsync(
                        competition,
                        innerToken)
                    .ConfigureAwait(false);
                var stageMatches = await matches.ListByStageForUpdateAsync(stageId, innerToken)
                    .ConfigureAwait(false);
                var draws = await LoadDrawsForUpdateAsync(stageId, innerToken).ConfigureAwait(false);
                AssignEntriesToGroup.Execute(
                    stage,
                    draws,
                    competition,
                    groupId,
                    entryIds,
                    competitionStages,
                    stageMatches);
                await unitOfWork.SaveChangesAsync(innerToken).ConfigureAwait(false);
            },
            cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Atomically sets the membership of a group. Skips <c>SaveChanges</c> on a set noop.
    /// </summary>
    public async Task SetGroupEntriesAsync(
        StageId stageId,
        GroupId groupId,
        IReadOnlyList<EntryId> entryIds,
        IReadOnlyList<EntryId>? expectedEntryIds,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(entryIds);
        await ExecuteOnStageCompetitionAsync(
            stageId,
            async innerToken =>
            {
                var stage = await RequireStageAsync(stageId, innerToken).ConfigureAwait(false);
                var competition = await RequireCompetitionAsync(stage.CompetitionId, innerToken)
                    .ConfigureAwait(false);
                EnsureCompetitionAllowsLifecycleMutation(competition);
                var competitionStages = await LoadSiblingStagesForManualAssignAsync(
                        competition,
                        innerToken)
                    .ConfigureAwait(false);
                var stageMatches = await matches.ListByStageForUpdateAsync(stageId, innerToken)
                    .ConfigureAwait(false);
                var draws = await LoadDrawsForUpdateAsync(stageId, innerToken).ConfigureAwait(false);
                var mutated = SetGroupEntries.Execute(
                    stage,
                    draws,
                    competition,
                    groupId,
                    entryIds,
                    expectedEntryIds,
                    competitionStages,
                    stageMatches);
                if (mutated)
                {
                    await unitOfWork.SaveChangesAsync(innerToken).ConfigureAwait(false);
                }
            },
            cancellationToken).ConfigureAwait(false);
    }

    private Task<List<Stage>> LoadSiblingStagesForManualAssignAsync(
        Competition competition,
        CancellationToken cancellationToken) =>
        LoadCompetitionStagesForUpdateAsync(competition, cancellationToken);

    /// <summary>
    /// Renames a stage (locale).
    /// </summary>
    public async Task RenameStageAsync(
        StageId stageId,
        string name,
        CancellationToken cancellationToken = default) =>
        await ExecuteOnStageCompetitionAsync(
            stageId,
            async innerToken =>
            {
                var stage = await RequireStageAsync(stageId, innerToken).ConfigureAwait(false);
                var competition = await RequireCompetitionAsync(stage.CompetitionId, innerToken)
                    .ConfigureAwait(false);
                if (stage.Capabilities.CanRenameDisplayName)
                {
                    CompetitionStageGuard.EnsureStageRenameAllowed(competition);
                }

                RenameStage.Execute(stage, name);
                await unitOfWork.SaveChangesAsync(innerToken).ConfigureAwait(false);
            },
            cancellationToken).ConfigureAwait(false);

    /// <summary>
    /// Adds a matchday to a stage (locale).
    /// </summary>
    public async Task<Matchday> AddStageMatchdayAsync(
        StageId stageId,
        int? number,
        CancellationToken cancellationToken = default)
    {
        Matchday? matchday = null;
        await ExecuteOnStageCompetitionAsync(
            stageId,
            async innerToken =>
            {
                var stage = await RequireStageAsync(stageId, innerToken).ConfigureAwait(false);
                var competition = await RequireCompetitionAsync(stage.CompetitionId, innerToken)
                    .ConfigureAwait(false);
                matchday = AddStageMatchday.Execute(stage, competition, number, clock);
                await unitOfWork.SaveChangesAsync(innerToken).ConfigureAwait(false);
            },
            cancellationToken).ConfigureAwait(false);
        return matchday!;
    }

    /// <summary>
    /// Adds a group to a stage (locale).
    /// </summary>
    public async Task<Group> AddStageGroupAsync(
        StageId stageId,
        string? name,
        int? capacity = null,
        CancellationToken cancellationToken = default)
    {
        Group? group = null;
        await ExecuteOnStageCompetitionAsync(
            stageId,
            async innerToken =>
            {
                var stage = await RequireStageAsync(stageId, innerToken).ConfigureAwait(false);
                var competition = await RequireCompetitionAsync(stage.CompetitionId, innerToken)
                    .ConfigureAwait(false);
                group = AddStageGroup.Execute(stage, competition, name, clock, capacity);
                await unitOfWork.SaveChangesAsync(innerToken).ConfigureAwait(false);
            },
            cancellationToken).ConfigureAwait(false);
        return group!;
    }

    /// <summary>
    /// Changes one group's declared capacity.
    /// </summary>
    public async Task SetGroupCapacityAsync(
        StageId stageId,
        GroupId groupId,
        int capacity,
        CancellationToken cancellationToken = default) =>
        await ExecuteOnStageCompetitionAsync(
            stageId,
            async innerToken =>
            {
                var stage = await RequireStageAsync(stageId, innerToken).ConfigureAwait(false);
                var competition = await RequireCompetitionAsync(stage.CompetitionId, innerToken)
                    .ConfigureAwait(false);
                EnsureCompetitionAllowsLifecycleMutation(competition);
                var competitionStages = await LoadSiblingStagesForManualAssignAsync(
                        competition,
                        innerToken)
                    .ConfigureAwait(false);
                var stageMatches = await matches.ListByStageForUpdateAsync(stageId, innerToken)
                    .ConfigureAwait(false);
                var draws = await LoadDrawsForUpdateAsync(stageId, innerToken).ConfigureAwait(false);
                SetGroupCapacity.Execute(
                    stage,
                    draws,
                    competition,
                    groupId,
                    capacity,
                    competitionStages,
                    stageMatches);
                await unitOfWork.SaveChangesAsync(innerToken).ConfigureAwait(false);
            },
            cancellationToken).ConfigureAwait(false);

    /// <summary>
    /// Replaces manual entries on a stage (syncs runtime CompositionEntries by diff).
    /// </summary>
    public async Task ReplaceStageManualEntriesAsync(
        StageId stageId,
        IReadOnlyList<EntryId> entryIds,
        CancellationToken cancellationToken = default) =>
        await ExecuteOnStageCompetitionAsync(
            stageId,
            async innerToken =>
            {
                var stage = await RequireStageAsync(stageId, innerToken).ConfigureAwait(false);
                var competition = await RequireCompetitionAsync(stage.CompetitionId, innerToken)
                    .ConfigureAwait(false);
                EnsureCompetitionAllowsLifecycleMutation(competition);
                var competitionStages = await LoadCompetitionStagesForUpdateAsync(competition, innerToken)
                    .ConfigureAwait(false);
                var stageMatches = await matches.ListByStageForUpdateAsync(stageId, innerToken)
                    .ConfigureAwait(false);
                var draws = await LoadDrawsForUpdateAsync(stageId, innerToken).ConfigureAwait(false);
                ReplaceStageManualEntries.Execute(
                    stage,
                    draws,
                    competition,
                    entryIds,
                    clock,
                    competitionStages,
                    stageMatches);
                await unitOfWork.SaveChangesAsync(innerToken).ConfigureAwait(false);
            },
            cancellationToken).ConfigureAwait(false);

    /// <summary>
    /// Materializes Fixtures/Matches for the stage format (Championship / Groups).
    /// </summary>
    public async Task<MaterializeMatchesResult> MaterializeMatchesAsync(
        StageId stageId,
        CancellationToken cancellationToken = default)
    {
        MaterializeMatchesResult? result = null;
        await ExecuteOnStageCompetitionAsync(
            stageId,
            async innerToken =>
            {
                var stage = await RequireStageAsync(stageId, innerToken).ConfigureAwait(false);
                var competition = await RequireCompetitionAsync(stage.CompetitionId, innerToken)
                    .ConfigureAwait(false);
                var existing = await matches.ListByStageForUpdateAsync(stageId, innerToken).ConfigureAwait(false);
                var competitionStages =
                    await LoadCompetitionStagesForUpdateAsync(competition, innerToken).ConfigureAwait(false);
                var draws = await LoadDrawsForUpdateAsync(stageId, innerToken).ConfigureAwait(false);
                var materialized = MaterializeMatches.Execute(
                    competition,
                    stage,
                    draws,
                    existing,
                    clock,
                    competitionStages);
                WithdrawnEntryForfeit.SettlePlacedMatches(competition, [stage], materialized.CreatedMatches, clock);
                foreach (var created in materialized.CreatedMatches)
                {
                    matches.Add(created);
                }

                await unitOfWork.SaveChangesAsync(innerToken).ConfigureAwait(false);
                result = materialized;
            },
            cancellationToken).ConfigureAwait(false);
        return result ?? throw new InvalidOperationException("Match materialization did not run.");
    }

    /// <summary>
    /// Materializes Cup Fixtures/Matches from occupied bracket pairs.
    /// </summary>
    public async Task<MaterializeCupFromOccupiedSlotsResult> MaterializeCupFromOccupiedSlotsAsync(
        StageId stageId,
        IReadOnlyList<string>? pairKeys,
        bool planEntireRound = false,
        CancellationToken cancellationToken = default)
    {
        MaterializeCupFromOccupiedSlotsResult? result = null;
        await ExecuteOnStageCompetitionAsync(
            stageId,
            async innerToken =>
            {
                var stage = await RequireStageAsync(stageId, innerToken).ConfigureAwait(false);
                var competition = await RequireCompetitionAsync(stage.CompetitionId, innerToken)
                    .ConfigureAwait(false);
                var existing = await matches.ListByStageForUpdateAsync(stageId, innerToken).ConfigureAwait(false);
                var competitionStages = await LoadCompetitionStagesForUpdateAsync(competition, innerToken)
                    .ConfigureAwait(false);
                var matchSummariesByStage =
                    competition.StageIds.Count == 0
                        ? new Dictionary<StageId, IReadOnlyList<MatchSummaryRow>>()
                        : await matches
                            .ListSummaryRowsByStageIdsReadOnlyAsync(competition.StageIds, innerToken)
                            .ConfigureAwait(false);
                var penaltiesByStage = await LoadStandingPenaltiesAsync(competition, innerToken).ConfigureAwait(false);
                var draws = await LoadDrawsForUpdateAsync(stageId, innerToken).ConfigureAwait(false);
                var materialized = MaterializeCupFromOccupiedSlots.Execute(
                    competition,
                    stage,
                    draws,
                    pairKeys,
                    existing,
                    clock,
                    competitionStages,
                    penaltiesByStage,
                    matchSummariesByStage,
                    planEntireRound);
                WithdrawnEntryForfeit.SettlePlacedMatches(competition, [stage], materialized.CreatedMatches, clock);
                foreach (var created in materialized.CreatedMatches)
                {
                    matches.Add(created);
                }

                await unitOfWork.SaveChangesAsync(innerToken).ConfigureAwait(false);
                result = materialized;
            },
            cancellationToken).ConfigureAwait(false);
        return result ?? throw new InvalidOperationException("Cup materialization did not run.");
    }

    /// <summary>
    /// Removes attached materialization for the stage format (Championship / Groups / Cup / Swiss last round).
    /// </summary>
    public async Task<DematerializePhaseResult> DematerializePhaseAsync(
        StageId stageId,
        CancellationToken cancellationToken = default)
    {
        DematerializePhaseResult? result = null;
        await ExecuteOnStageCompetitionAsync(
            stageId,
            async innerToken =>
            {
                var stage = await RequireStageAsync(stageId, innerToken).ConfigureAwait(false);
                var competition = await RequireCompetitionAsync(stage.CompetitionId, innerToken)
                    .ConfigureAwait(false);
                var schedule = await stages.FindScheduleForUpdateAsync(stageId, innerToken).ConfigureAwait(false);
                var existing = await matches.ListByStageForUpdateAsync(stageId, innerToken).ConfigureAwait(false);
                var format = StructureSkeleton.InferFormat(stage)
                             ?? throw new ApplicationFailureException(
                                 "Dematerialization requires a structured stage.",
                                 ApplicationErrorCodes.DematerializationFailure);

                result = format switch
                {
                    StructureFormatKind.Championship or StructureFormatKind.Groups => new DematerializePhaseResult(
                        DematerializeChampionshipOrGroups.Execute(competition, stage, schedule, existing, matches, clock)
                            .RemovedMatchCount,
                        null),
                    StructureFormatKind.Cup => new DematerializePhaseResult(
                        DematerializeCup.Execute(competition, stage, schedule, existing, matches, clock).RemovedMatchCount,
                        null),
                    StructureFormatKind.Swiss => DematerializeSwissLastRound.Execute(
                            competition,
                            stage,
                            schedule,
                            existing,
                            matches,
                            clock) switch
                    {
                        var swiss => new DematerializePhaseResult(swiss.RemovedMatchCount, swiss.RemovedRoundNumber)
                    },
                    _ => throw new ApplicationFailureException(
                        $"Dematerialization is not supported for format '{format}'.",
                        ApplicationErrorCodes.DematerializationFailure)
                };

                await unitOfWork.SaveChangesAsync(innerToken).ConfigureAwait(false);
            },
            cancellationToken).ConfigureAwait(false);
        return result ?? throw new InvalidOperationException("Phase dematerialization did not run.");
    }

    /// <summary>
    /// Generates the next Swiss round (pairings + Matchday) while the stage is Running.
    /// </summary>
    public async Task<GenerateNextRoundResult> GenerateNextRoundAsync(
        StageId stageId,
        string? previewFingerprint = null,
        CancellationToken cancellationToken = default)
    {
        GenerateNextRoundResult? result = null;
        await ExecuteOnStageCompetitionAsync(
            stageId,
            async innerToken =>
            {
                var stage = await RequireStageAsync(stageId, innerToken).ConfigureAwait(false);
                var competition = await RequireCompetitionAsync(stage.CompetitionId, innerToken)
                    .ConfigureAwait(false);
                var existing = await matches.ListByStageForUpdateAsync(stageId, innerToken).ConfigureAwait(false);
                var competitionStages =
                    await LoadCompetitionStagesForUpdateAsync(competition, innerToken).ConfigureAwait(false);
                var penaltiesByStage = await LoadStandingPenaltiesAsync(competition, innerToken).ConfigureAwait(false);
                result = GenerateNextRound.Execute(
                    competition,
                    stage,
                    existing,
                    clock,
                    competitionStages,
                    penaltiesByStage,
                    previewFingerprint);
                foreach (var created in result.CreatedMatches)
                {
                    matches.Add(created);
                }

                await unitOfWork.SaveChangesAsync(innerToken).ConfigureAwait(false);
            },
            cancellationToken).ConfigureAwait(false);
        return result ?? throw new InvalidOperationException("Swiss next round generation did not run.");
    }

    /// <summary>
    /// Projects the next Swiss round pairings without persistence.
    /// </summary>
    public async Task<SwissNextRoundPreviewDto> GetSwissNextRoundPreviewAsync(
        StageId stageId,
        CancellationToken cancellationToken = default)
    {
        var competitionId = await stages.GetCompetitionIdReadOnlyAsync(stageId, cancellationToken)
                                .ConfigureAwait(false)
                            ?? throw new ApplicationFailureException(
                                $"Stage '{stageId}' was not found.",
                                ApplicationErrorCodes.StageNotFound);
        var competition = await competitions.GetByIdReadOnlyAsync(competitionId, cancellationToken)
                              .ConfigureAwait(false)
                          ?? throw new ApplicationFailureException(
                              $"Competition '{competitionId}' was not found.",
                              ApplicationErrorCodes.CompetitionNotFound);
        var stage = await stages.GetByIdReadOnlyAsync(stageId, StageLoadProfile.Full, cancellationToken)
                        .ConfigureAwait(false)
                    ?? throw new ApplicationFailureException(
                        $"Stage '{stageId}' was not found.",
                        ApplicationErrorCodes.StageNotFound);
        var existingByStage = await matches.ListByStageIdsReadOnlyAsync([stageId], cancellationToken)
            .ConfigureAwait(false);
        var existing = existingByStage.GetValueOrDefault(stageId) ?? [];
        var competitionStages = await LoadCompetitionStagesReadOnlyAsync(
            competition,
            StageReadCapabilities.FromProfile(StageLoadProfile.Full),
            cancellationToken).ConfigureAwait(false);
        var penaltiesByStage = await LoadStandingPenaltiesAsync(competition, cancellationToken).ConfigureAwait(false);
        return SwissNextRoundPreviewAssembler.AssemblePreview(
            competition,
            stage,
            existing,
            competitionStages,
            penaltiesByStage);
    }

    /// <summary>
    /// Generates a schedule proposal without mutating the Stage.
    /// </summary>
    public async Task<ScheduleProposalDto> GenerateScheduleAsync(
        StageId stageId,
        DateTimeOffset horizonStart,
        DateTimeOffset horizonEnd,
        int granularityMinutes,
        IReadOnlyList<Guid>? targetMatchIds,
        IReadOnlyList<Guid> resourceIds,
        int matchDurationMinutes,
        CancellationToken cancellationToken = default)
    {
        var invocation = new GenerateScheduleInvocation(
            horizonStart,
            horizonEnd,
            granularityMinutes,
            targetMatchIds,
            resourceIds,
            matchDurationMinutes);
        invocation.EnsureValidBeforeLoad();

        var stage = await stages.GetByIdReadOnlyAsync(stageId, StageLoadProfile.Full, cancellationToken)
                        .ConfigureAwait(false)
                    ?? throw new ApplicationFailureException(
                        $"Stage '{stageId}' was not found.",
                        ApplicationErrorCodes.StageNotFound);
        StagePhaseExploitationGuard.EnsureScheduleExploitation(stage);
        var loadedMatchesByStage = await matches.ListByStageIdsReadOnlyAsync([stageId], cancellationToken)
            .ConfigureAwait(false);
        var loadedMatches = loadedMatchesByStage.GetValueOrDefault(stageId) ?? [];
        var targets = GenerateScheduleTargets.Resolve(stage, loadedMatches, targetMatchIds);
        invocation.EnsureValidPlacementLimits(targets.Length);

        var matchById = loadedMatches.ToDictionary(match => match.Id);
        var placements = await LoadStagePlacementsReadOnlyAsync(stageId, cancellationToken).ConfigureAwait(false);
        MatchPlacement[] existingPlacements =
        [
            .. placements.Where(p => !matchById.TryGetValue(p.MatchId, out var match)
                                     || match.Status != MatchStatus.Cancelled)
        ];
        var (existingAssignments, existingConflicts) = ScheduleExistingPlacements.Partition(
            existingPlacements,
            targets.ToHashSet(),
            resourceIds.Select(id => new ResourceId(id)).ToHashSet(),
            horizonStart,
            horizonEnd,
            TimeSpan.FromMinutes(matchDurationMinutes));
        if (existingConflicts.Count > 0)
        {
            throw new ApplicationFailureException(
                "GenerateSchedule is blocked by existing placements of the stage.",
                ApplicationErrorCodes.ScheduleBlockedByExistingPlacement,
                existingConflicts);
        }

        var duration = new SchedulingDuration(matchDurationMinutes);
        var horizon = new Horizon(horizonStart, horizonEnd);
        var window = new TimeWindow(horizonStart, horizonEnd);
        var order = ScheduleOrderConstraints.Build(stage, targets, existingPlacements, horizon, duration.AsTimeSpan());
        if (!order.IsFeasible)
        {
            return ToScheduleProposal(SchedulingResult.NoSolution());
        }

        var resources = resourceIds
            .Select(id => new ResourceSchedulingContext(new ResourceId(id), [window]))
            .ToArray();

        SchedulingResult Search(IReadOnlyDictionary<MatchId, ResourceId[]>? preferences)
        {
            var matchContexts = order.Targets
                .Concat(existingAssignments.Select(assignment => assignment.MatchId))
                .Select(id => matchById.TryGetValue(id, out var match)
                    ? new MatchSchedulingContext(
                        id,
                        duration,
                        order.Windows.TryGetValue(id, out var allowed) ? [allowed] : null,
                        preferences?.GetValueOrDefault(id),
                        home: ToSchedulingParticipant(match.HomeEntryId),
                        away: ToSchedulingParticipant(match.AwayEntryId))
                    : throw new ApplicationFailureException(
                        $"Match '{id}' was not found for scheduling.",
                        ApplicationErrorCodes.MatchNotFound))
                .ToArray();

            return GenerateSchedule.Execute(
                new GenerateScheduleInput(
                    stage,
                    existingPlacements,
                    order.Targets,
                    horizon,
                    new TimeGranularity(granularityMinutes),
                    matchContexts,
                    resources,
                    Precedences: order.Precedences,
                    SearchBudget: ScheduleGenerationLimits.SearchBudget,
                    ExistingAssignments: existingAssignments),
                cancellationToken);
        }

        var result = Search(null);

        // The generator fills one resource before trying the next, which can exhaust the budget when ordered matches
        // leave little slack. Only then, retry with alternating resource preferences.
        if (result.Outcome == SchedulingOutcome.SearchLimitReached && order.Precedences.Count > 0)
        {
            result = Search(AlternateResources(order.Targets, order.Precedences, resourceIds));
        }

        return ToScheduleProposal(result);
    }

    private static Dictionary<MatchId, ResourceId[]> AlternateResources(
        IReadOnlyList<MatchId> targets,
        IReadOnlyList<Precedence> precedences,
        IReadOnlyList<Guid> resourceIds)
    {
        ResourceId[] resources = [.. resourceIds.Select(id => new ResourceId(id))];
        var ordered = precedences
            .SelectMany(precedence => new[] { precedence.PredecessorMatchId, precedence.SuccessorMatchId })
            .ToHashSet();
        return targets
            .Where(ordered.Contains)
            .Select((id, index) => (Id: id, Offset: index % resources.Length))
            .ToDictionary(
                item => item.Id,
                item => (ResourceId[])[.. resources.Skip(item.Offset), .. resources.Take(item.Offset)]);
    }

    /// <summary>
    /// Applies a successful schedule proposal onto Stage placements.
    /// </summary>
    public async Task ApplyScheduleAsync(
        StageId stageId,
        IReadOnlyList<ScheduleAssignmentDto> assignments,
        IReadOnlyList<Guid> targetMatchIds,
        int matchDurationMinutes = ScheduleGenerationLimits.DefaultMatchDurationMinutes,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(assignments);
        ArgumentNullException.ThrowIfNull(targetMatchIds);

        if (matchDurationMinutes is < ScheduleGenerationLimits.MinimumMatchDurationMinutes
            or > ScheduleGenerationLimits.MaximumMatchDurationMinutes)
        {
            throw new ApplicationFailureException(
                $"Match duration must be between {ScheduleGenerationLimits.MinimumMatchDurationMinutes} and {ScheduleGenerationLimits.MaximumMatchDurationMinutes} minutes.",
                ApplicationErrorCodes.ScheduleApplyFailure);
        }

        await ExecuteOnStageCompetitionAsync(
            stageId,
            async innerToken =>
            {
                var stage = await RequireStageAsync(stageId, innerToken).ConfigureAwait(false);
                await EnsureCompetitionAllowsLifecycleMutationAsync(stage.CompetitionId, innerToken)
                    .ConfigureAwait(false);
                StagePhaseExploitationGuard.EnsureScheduleExploitation(stage);
                var schedule = new Schedule(
                [
                    .. assignments.Select(a => new ScheduleAssignment(
                        new MatchId(a.MatchId),
                        new ResourceId(a.ResourceId),
                        a.Start))
                ]);
                var result = SchedulingResult.Success(schedule);
                var targets = targetMatchIds.Select(id => new MatchId(id)).ToArray();
                var stageSchedule = await stages.FindScheduleForUpdateAsync(stageId, innerToken).ConfigureAwait(false);
                var stageMatches = await matches.ListByStageForUpdateAsync(stageId, innerToken).ConfigureAwait(false);
                var conflicts = ScheduleConflicts.Find(
                    stage,
                    stageMatches,
                    stageSchedule?.Placements ?? [],
                    schedule.Assignments,
                    targets,
                    TimeSpan.FromMinutes(matchDurationMinutes));
                if (conflicts.Count > 0)
                {
                    throw new ApplicationFailureException(
                        "ApplySchedule would produce a conflicting calendar.",
                        ApplicationErrorCodes.ScheduleApplyConflict,
                        conflicts);
                }

                if (stageSchedule is null)
                {
                    stageSchedule = new StageSchedule(stageId);
                    stages.AddSchedule(stageSchedule);
                }

                ApplySchedule.Execute(stage, stageSchedule, result, targets);
                await unitOfWork.SaveChangesAsync(innerToken).ConfigureAwait(false);
            },
            cancellationToken).ConfigureAwait(false);
    }

    private async Task<(Competition Competition, List<Stage> Stages, List<Match> Matches)>
        LoadCascadeReadAsync(StageId stageId, CancellationToken cancellationToken)
    {
        var competitionId = await stages.GetCompetitionIdReadOnlyAsync(stageId, cancellationToken)
                                .ConfigureAwait(false)
                            ?? throw new ApplicationFailureException(
                                $"Stage '{stageId}' was not found.",
                                ApplicationErrorCodes.StageNotFound);
        var competition = await competitions.GetByIdReadOnlyAsync(competitionId, cancellationToken)
                              .ConfigureAwait(false)
                          ?? throw new ApplicationFailureException(
                              $"Competition '{competitionId}' was not found.",
                              ApplicationErrorCodes.CompetitionNotFound);
        var stageList = await LoadCompetitionStagesReadOnlyAsync(
            competition,
            StageReadCapabilities.FromProfile(StageLoadProfile.Full),
            cancellationToken).ConfigureAwait(false);
        var grouped = await matches.ListByStageIdsReadOnlyAsync(
            [.. stageList.Select(stage => stage.Id)],
            cancellationToken).ConfigureAwait(false);
        return (competition, stageList, [.. grouped.SelectMany(pair => pair.Value)]);
    }

    private async Task<(Competition Competition, List<Stage> Stages, List<Match> Matches)>
        LoadCascadeForUpdateAsync(StageId stageId, CancellationToken cancellationToken)
    {
        var origin = await stages.GetByIdForUpdateAsync(stageId, cancellationToken).ConfigureAwait(false)
                     ?? throw new ApplicationFailureException(
                         $"Stage '{stageId}' was not found.",
                         ApplicationErrorCodes.StageNotFound);
        var competition = await competitions.GetByIdForUpdateAsync(origin.CompetitionId, cancellationToken)
                              .ConfigureAwait(false)
                          ?? throw new ApplicationFailureException(
                              $"Competition '{origin.CompetitionId}' was not found.",
                              ApplicationErrorCodes.CompetitionNotFound);
        EnsureCompetitionAllowsConsequenceOperation(competition);
        var stageList = await LoadCompetitionStagesForUpdateAsync(competition, cancellationToken)
            .ConfigureAwait(false);
        var grouped = await matches.ListByStageIdsForUpdateAsync(
            [.. stageList.Select(stage => stage.Id)],
            cancellationToken).ConfigureAwait(false);
        return (competition, stageList, [.. grouped.SelectMany(pair => pair.Value)]);
    }
}
