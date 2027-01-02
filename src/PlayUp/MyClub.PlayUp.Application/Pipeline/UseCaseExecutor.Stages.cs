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
                var (stage, competition) = await RequireStageAndCompetitionAsync(stageId, innerToken).ConfigureAwait(false);

                EnsureCompetitionAllowsLifecycleMutation(competition);

                var competitionStages =
                    await LoadCompetitionStagesForUpdateAsync(competition, innerToken).ConfigureAwait(false);

                var target = RequireStageOfCompetition(competitionStages, stageId);
                var drawsByStage = await stageDraws.GetDrawsForUpdateAsync(competition.StageIds, innerToken).ConfigureAwait(false);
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
                var (stage, competition) = await RequireStageAndCompetitionAsync(stageId, innerToken).ConfigureAwait(false);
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
                var (stage, competition) = await RequireStageAndCompetitionAsync(stageId, innerToken).ConfigureAwait(false);
                EnsureCompetitionAllowsLifecycleMutation(competition);

                var competitionStages =
                    await LoadCompetitionStagesForUpdateAsync(competition, innerToken).ConfigureAwait(false);
                var loadedMatches = new Dictionary<StageId, IReadOnlyList<Match>>();
                foreach (var competitionStage in competitionStages)
                {
                    loadedMatches[competitionStage.Id] = await matches
                        .ListByStageForUpdateAsync(competitionStage.Id, innerToken)
                        .ConfigureAwait(false);
                }

                var stageMatches = loadedMatches.TryGetValue(stageId, out var currentMatches)
                    ? currentMatches
                    : [];
                IReadOnlyList<Match> otherStageMatches =
                [
                    .. loadedMatches
                        .Where(pair => !pair.Key.Equals(stageId))
                        .SelectMany(pair => pair.Value)
                ];
                var penaltiesByStage = await LoadStandingPenaltiesAsync(competition, innerToken).ConfigureAwait(false);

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
                var (stage, competition) = await RequireStageAndCompetitionAsync(stageId, innerToken).ConfigureAwait(false);
                EnsureCompetitionAllowsLifecycleMutation(competition);

                var stageMatches =
                    await matches.ListByStageForUpdateAsync(stageId, innerToken).ConfigureAwait(false);
                RevertToDraft.Execute(competition, stage, stageMatches, clock);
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
                var (stage, competition) = await RequireStageAndCompetitionAsync(stageId, innerToken).ConfigureAwait(false);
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
                var (stage, competition) = await RequireStageAndCompetitionAsync(stageId, innerToken).ConfigureAwait(false);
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
                var (stage, competition) = await RequireStageAndCompetitionAsync(stageId, innerToken).ConfigureAwait(false);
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
                var (_, competition) = await RequireStageAndCompetitionAsync(sourceStageId, innerToken).ConfigureAwait(false);

                EnsureCompetitionAllowsConsequenceOperation(competition);

                var competitionStages =
                    await LoadCompetitionStagesForUpdateAsync(competition, innerToken).ConfigureAwait(false);

                var trackedSource = RequireStageOfCompetition(competitionStages, sourceStageId);
                var fixture = trackedSource.GetFixture(fixtureId);
                var sourceMatches =
                    await matches.ListByStageForUpdateAsync(sourceStageId, innerToken).ConfigureAwait(false);
                var sourceMatchesById = sourceMatches.ToDictionary(match => match.Id);
                Match[] loadedMatches =
                [
                    .. fixture.Attachments.Select(attachment =>
                        sourceMatchesById.GetValueOrDefault(attachment.MatchId)
                        ?? throw MatchNotFound(attachment.MatchId))
                ];

                StageId[] destinationStageIds =
                [
                    .. competitionStages.Select(stage => stage.Id).Where(id => !id.Equals(sourceStageId))
                ];
                var destinationMatchesByStage = destinationStageIds.Length == 0
                    ? new Dictionary<StageId, IReadOnlyList<Match>>()
                    : await matches.ListByStageIdsForUpdateAsync(destinationStageIds, innerToken)
                        .ConfigureAwait(false);
                Match[] coherenceMatches =
                [
                    .. loadedMatches
                        .Concat(sourceMatches)
                        .Concat(destinationMatchesByStage.SelectMany(pair => pair.Value))
                        .DistinctBy(match => match.Id.Value)
                ];

                ProgressionReapplyGuard.EnsureAllowed(
                    trackedSource,
                    fixtureId,
                    competitionStages,
                    coherenceMatches);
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
                var (_, competition) = await RequireStageAndCompetitionAsync(sourceStageId, innerToken).ConfigureAwait(false);

                EnsureCompetitionAllowsConsequenceOperation(competition);

                var competitionStages =
                    await LoadCompetitionStagesForUpdateAsync(competition, innerToken).ConfigureAwait(false);
                var canonicalSource = RequireStageOfCompetition(competitionStages, sourceStageId);
                var penaltiesByStage = await LoadStandingPenaltiesAsync(competition, innerToken).ConfigureAwait(false);
                var stageMatches =
                    await matches.ListByStageForUpdateAsync(sourceStageId, innerToken).ConfigureAwait(false);
                if (QualificationApplyReadiness.HasIncompleteMatches(competition, canonicalSource, stageMatches))
                {
                    throw new ApplicationFailureException(
                        "Qualification cannot be applied while a source match is still open or a planned match is missing.",
                        ApplicationErrorCodes.QualificationMatchesRequired);
                }

                var standings = PhaseStandings.From(competition, canonicalSource, stageMatches, penaltiesByStage);
                QualificationReapplyGuard.EnsureAllowed(
                    competition,
                    canonicalSource,
                    competitionStages,
                    stageMatches,
                    penaltiesByStage);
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
                var (stage, competition) = await RequireStageAndCompetitionAsync(stageId, innerToken).ConfigureAwait(false);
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
                var (stage, competition) = await RequireStageAndCompetitionAsync(stageId, innerToken).ConfigureAwait(false);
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
                var (stage, competition) = await RequireStageAndCompetitionAsync(stageId, innerToken).ConfigureAwait(false);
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
                var (stage, competition) = await RequireStageAndCompetitionAsync(stageId, innerToken).ConfigureAwait(false);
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
                var (stage, competition) = await RequireStageAndCompetitionAsync(stageId, innerToken).ConfigureAwait(false);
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
                var (stage, competition) = await RequireStageAndCompetitionAsync(stageId, innerToken).ConfigureAwait(false);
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
                var (stage, competition) = await RequireStageAndCompetitionAsync(stageId, innerToken).ConfigureAwait(false);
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
                var (stage, competition) = await RequireStageAndCompetitionAsync(stageId, innerToken).ConfigureAwait(false);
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
                var (stage, competition) = await RequireStageAndCompetitionAsync(stageId, innerToken).ConfigureAwait(false);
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
                var (stage, competition) = await RequireStageAndCompetitionAsync(stageId, innerToken).ConfigureAwait(false);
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
                var (stage, competition) = await RequireStageAndCompetitionAsync(stageId, innerToken).ConfigureAwait(false);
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
                var (stage, competition) = await RequireStageAndCompetitionAsync(stageId, innerToken).ConfigureAwait(false);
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
                var (stage, competition) = await RequireStageAndCompetitionAsync(stageId, innerToken).ConfigureAwait(false);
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
                var (stage, competition) = await RequireStageAndCompetitionAsync(stageId, innerToken).ConfigureAwait(false);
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
    /// <param name="stageId">Target stage.</param>
    /// <param name="entryIds">New manual entries, in order.</param>
    /// <param name="expectedEntryIds">
    /// Manual entries the caller based the change on, compared as a set, or <see langword="null" /> for a server-side
    /// caller that holds no earlier read.
    /// </param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <exception cref="ApplicationFailureException">
    /// <see cref="ApplicationErrorCodes.ContentStale" /> when the manual entries changed and the replacement would
    /// change them again.
    /// </exception>
    public async Task ReplaceStageManualEntriesAsync(
        StageId stageId,
        IReadOnlyList<EntryId> entryIds,
        IReadOnlyList<EntryId>? expectedEntryIds = null,
        CancellationToken cancellationToken = default) =>
        await ExecuteOnStageCompetitionAsync(
            stageId,
            async innerToken =>
            {
                var (stage, competition) = await RequireStageAndCompetitionAsync(stageId, innerToken).ConfigureAwait(false);
                EnsureCompetitionAllowsLifecycleMutation(competition);
                if (expectedEntryIds is not null)
                {
                    var stored = stage.ManualEntries.Select(entry => entry.EntryId).ToHashSet();
                    if (!stored.SetEquals(expectedEntryIds))
                    {
                        // A repeated save whose content is already stored succeeds without writing.
                        if (stored.SetEquals(entryIds))
                        {
                            return;
                        }

                        throw new ApplicationFailureException(
                            "The manual entries changed since they were read.",
                            ApplicationErrorCodes.ContentStale);
                    }
                }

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
                var (stage, competition) = await RequireStageAndCompetitionAsync(stageId, innerToken).ConfigureAwait(false);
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
                var (stage, competition) = await RequireStageAndCompetitionAsync(stageId, innerToken).ConfigureAwait(false);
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
                var (stage, competition) = await RequireStageAndCompetitionAsync(stageId, innerToken).ConfigureAwait(false);
                var schedule = await stageSchedules.FindScheduleForUpdateAsync(stageId, innerToken).ConfigureAwait(false);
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
                var (stage, competition) = await RequireStageAndCompetitionAsync(stageId, innerToken).ConfigureAwait(false);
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
        var competitionId = await RequireStageCompetitionIdAsync(stageId, cancellationToken).ConfigureAwait(false);
        var competition = await RequireCompetitionReadOnlyAsync(competitionId, cancellationToken).ConfigureAwait(false);
        var competitionStages = await LoadCompetitionStagesReadOnlyAsync(
            competition,
            StageReadCapabilities.FromProfile(StageLoadProfile.Full),
            cancellationToken).ConfigureAwait(false);
        var stage = competitionStages.Find(candidate => candidate.Id.Equals(stageId)) ?? throw StageNotFound(stageId);
        var existingByStage = await matches.ListByStageIdsReadOnlyAsync([stageId], cancellationToken)
            .ConfigureAwait(false);
        var existing = existingByStage.GetValueOrDefault(stageId) ?? [];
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

        var stage = await RequireStageReadOnlyAsync(stageId, StageLoadProfile.Full, cancellationToken).ConfigureAwait(false);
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

        var result = search(null);

        // The generator fills one resource before trying the next, which can exhaust the budget when ordered matches
        // leave little slack. Only then, retry with alternating resource preferences.
        if (result.Outcome == SchedulingOutcome.SearchLimitReached && order.Precedences.Count > 0)
        {
            result = search(AlternateResources(order.Targets, order.Precedences, resourceIds));
        }

        return ToScheduleProposal(result);

        SchedulingResult search(IReadOnlyDictionary<MatchId, ResourceId[]>? preferences)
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
                var stageSchedule = await stageSchedules.FindScheduleForUpdateAsync(stageId, innerToken).ConfigureAwait(false);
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
                    stageSchedules.AddSchedule(stageSchedule);
                }

                ApplySchedule.Execute(stage, stageSchedule, result, targets);
                await unitOfWork.SaveChangesAsync(innerToken).ConfigureAwait(false);
            },
            cancellationToken).ConfigureAwait(false);
    }
}
