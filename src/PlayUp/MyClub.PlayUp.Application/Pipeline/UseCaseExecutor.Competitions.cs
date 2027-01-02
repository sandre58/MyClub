// -----------------------------------------------------------------------
// <copyright file="UseCaseExecutor.Competitions.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Pipeline;

/// <content>
/// Competition lifecycle, entries, presentation, and regulation commands.
/// </content>
public sealed partial class UseCaseExecutor
{
    /// <summary>
    /// Prepares a competition (Draft → Ready). Domain owns preconditions.
    /// </summary>
    /// <param name="competitionId">Competition identity.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A task that completes when the competition is prepared and persisted.</returns>
    public async Task PrepareCompetitionAsync(
        CompetitionId competitionId,
        CancellationToken cancellationToken = default)
    {
        await ExecuteOnCompetitionAsync(
            competitionId,
            async innerToken =>
            {
                var competition = await RequireCompetitionAsync(competitionId, innerToken).ConfigureAwait(false);
                EnsureCompetitionAllowsLifecycleMutation(competition);
                PrepareCompetition.Execute(competition, clock);
                await unitOfWork.SaveChangesAsync(innerToken).ConfigureAwait(false);
            },
            cancellationToken).ConfigureAwait(false);
        LogCompetitionPrepared(logger, competitionId.Value);
    }

    /// <summary>
    /// Starts a competition (Ready → Running). Domain owns preconditions.
    /// </summary>
    /// <param name="competitionId">Competition identity.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A task that completes when the competition is started and persisted.</returns>
    public async Task StartCompetitionAsync(
        CompetitionId competitionId,
        CancellationToken cancellationToken = default)
    {
        await ExecuteOnCompetitionAsync(
            competitionId,
            async innerToken =>
            {
                var competition = await RequireCompetitionAsync(competitionId, innerToken).ConfigureAwait(false);
                EnsureCompetitionAllowsLifecycleMutation(competition);
                StartCompetition.Execute(competition, clock);
                await unitOfWork.SaveChangesAsync(innerToken).ConfigureAwait(false);
            },
            cancellationToken).ConfigureAwait(false);
        LogCompetitionStarted(logger, competitionId.Value);
    }

    /// <summary>
    /// Suspends a competition (Running → Suspended). Domain owns preconditions.
    /// Does not suspend stages.
    /// </summary>
    /// <param name="competitionId">Competition identity.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A task that completes when the competition is suspended and persisted.</returns>
    public async Task SuspendCompetitionAsync(
        CompetitionId competitionId,
        CancellationToken cancellationToken = default)
    {
        await ExecuteOnCompetitionAsync(
            competitionId,
            async innerToken =>
            {
                var competition = await RequireCompetitionAsync(competitionId, innerToken).ConfigureAwait(false);
                EnsureCompetitionAllowsLifecycleMutation(competition);
                SuspendCompetition.Execute(competition, clock);
                await unitOfWork.SaveChangesAsync(innerToken).ConfigureAwait(false);
            },
            cancellationToken).ConfigureAwait(false);
        LogCompetitionSuspended(logger, competitionId.Value);
    }

    /// <summary>
    /// Resumes a competition (Suspended → Running). Domain owns preconditions.
    /// Does not resume stages.
    /// </summary>
    /// <param name="competitionId">Competition identity.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A task that completes when the competition is resumed and persisted.</returns>
    public async Task ResumeCompetitionAsync(
        CompetitionId competitionId,
        CancellationToken cancellationToken = default)
    {
        await ExecuteOnCompetitionAsync(
            competitionId,
            async innerToken =>
            {
                var competition = await RequireCompetitionAsync(competitionId, innerToken).ConfigureAwait(false);
                EnsureCompetitionAllowsLifecycleMutation(competition);
                ResumeCompetition.Execute(competition, clock);
                await unitOfWork.SaveChangesAsync(innerToken).ConfigureAwait(false);
            },
            cancellationToken).ConfigureAwait(false);
        LogCompetitionResumed(logger, competitionId.Value);
    }

    /// <summary>
    /// Completes a competition (Normal gated by <see cref="CompletionAnalyzer"/>).
    /// </summary>
    /// <param name="competitionId">Competition identity.</param>
    /// <param name="mode">Completion manner.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A task that completes when the competition is completed and persisted.</returns>
    public async Task CompleteCompetitionAsync(
        CompetitionId competitionId,
        CompletionMode mode,
        CancellationToken cancellationToken = default)
    {
        await ExecuteOnCompetitionAsync(
            competitionId,
            async innerToken =>
            {
                var competition = await RequireCompetitionAsync(competitionId, innerToken).ConfigureAwait(false);
                var competitionStages =
                    await LoadCompetitionStagesForUpdateAsync(competition, innerToken).ConfigureAwait(false);
                var loadedMatches = competition.StageIds.Count == 0
                    ? new Dictionary<StageId, IReadOnlyList<Match>>()
                    : await matches.ListByStageIdsForUpdateAsync(competition.StageIds, innerToken)
                        .ConfigureAwait(false);
                var matchesByStage = competitionStages.ToDictionary(
                    stage => stage.Id,
                    stage => loadedMatches.TryGetValue(stage.Id, out var stageMatches)
                        ? stageMatches
                        : (IReadOnlyList<Match>)[]);
                var penaltiesByStage = await LoadStandingPenaltiesAsync(competition, innerToken).ConfigureAwait(false);
                var drawsByStage = await stageDraws.GetDrawsForUpdateAsync(competition.StageIds, innerToken).ConfigureAwait(false);
                var analysis = CompletionAnalyzer.Analyze(competition, competitionStages, drawsByStage, matchesByStage, penaltiesByStage);
                CompleteCompetition.Execute(
                    competition,
                    mode,
                    analysis,
                    clock,
                    competitionStages,
                    matchesByStage,
                    penaltiesByStage);
                await unitOfWork.SaveChangesAsync(innerToken).ConfigureAwait(false);
            },
            cancellationToken).ConfigureAwait(false);
        LogCompetitionCompleted(logger, competitionId.Value, mode);
    }

    /// <summary>
    /// Archives a completed competition.
    /// </summary>
    /// <param name="competitionId">Competition identity.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A task that completes when the competition is archived and persisted.</returns>
    public async Task ArchiveCompetitionAsync(
        CompetitionId competitionId,
        CancellationToken cancellationToken = default)
    {
        await ExecuteOnCompetitionAsync(
            competitionId,
            async innerToken =>
            {
                var competition = await RequireCompetitionAsync(competitionId, innerToken).ConfigureAwait(false);
                ArchiveCompetition.Execute(competition, clock);
                await unitOfWork.SaveChangesAsync(innerToken).ConfigureAwait(false);
            },
            cancellationToken).ConfigureAwait(false);
        LogCompetitionArchived(logger, competitionId.Value);
    }

    /// <summary>
    /// Deletes a competition that has not started, with everything it owns. Domain owns preconditions.
    /// Logos become unreferenced and are left to the media purge.
    /// </summary>
    /// <param name="competitionId">Competition identity.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A task that completes when the competition is deleted.</returns>
    public async Task DeleteCompetitionAsync(
        CompetitionId competitionId,
        CancellationToken cancellationToken = default)
    {
        await ExecuteOnCompetitionAsync(
            competitionId,
            async innerToken =>
            {
                var competition = await RequireCompetitionAsync(competitionId, innerToken).ConfigureAwait(false);
                var summaries = competition.StageIds.Count == 0
                    ? []
                    : await stages.ListSummariesReadOnlyAsync(competition.StageIds, innerToken).ConfigureAwait(false);
                DeleteCompetition.Execute(competition, summaries.Select(summary => summary.Status), clock);
                await competitions.DeleteAsync(competition, innerToken).ConfigureAwait(false);
                await unitOfWork.SaveChangesAsync(innerToken).ConfigureAwait(false);
            },
            cancellationToken).ConfigureAwait(false);
        LogCompetitionDeleted(logger, competitionId.Value);
    }

    /// <summary>
    /// Creates a Competition (bootstrap regulation), persists it, and returns <see cref="WorkspaceSummaryDto"/>.
    /// </summary>
    /// <param name="name">Display name.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Workspace summary for the new Draft competition.</returns>
    public async Task<WorkspaceSummaryDto> CreateCompetitionAsync(
        string name,
        CancellationToken cancellationToken = default)
    {
        var competition = CreateCompetition.Execute(
            name,
            BootstrapRegulation.Standard(),
            clock,
            identities.NewCompetitionId());
        competitions.Add(competition);
        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        LogCompetitionCreated(logger, competition.Id.Value);
        return WorkspaceSummaryAssembler.Assemble(competition);
    }

    /// <summary>
    /// Adds an entry and returns the updated <see cref="StructureViewDto"/>.
    /// </summary>
    public async Task<StructureViewDto> AddEntryAsync(
        CompetitionId competitionId,
        string displayName,
        Guid? teamId = null,
        string? shortName = null,
        Guid? logoMediaId = null,
        string? primaryColor = null,
        string? secondaryColor = null,
        CancellationToken cancellationToken = default)
    {
        Competition? loaded = null;
        await ExecuteOnCompetitionAsync(
            competitionId,
            async innerToken =>
            {
                loaded = await RequireCompetitionAsync(competitionId, innerToken).ConfigureAwait(false);
                await EnsureLogoMediaExistsAsync(logoMediaId, innerToken).ConfigureAwait(false);
                var presentation = RequestedRuleValue.Build(
                    () => new EntryPresentation(
                        string.IsNullOrWhiteSpace(shortName)
                            ? ShortName.FromDisplayName(displayName)
                            : ShortName.CreateRequired(shortName),
                        LogoMediaId.Create(logoMediaId),
                        TeamColor.Create(primaryColor),
                        TeamColor.Create(secondaryColor)));
                AddEntry.Execute(
                    loaded,
                    displayName,
                    clock,
                    teamId is null ? identities.NewTeamId() : new TeamId(teamId.Value),
                    presentation,
                    identities.NewEntryId());
                await unitOfWork.SaveChangesAsync(innerToken).ConfigureAwait(false);
            },
            cancellationToken).ConfigureAwait(false);
        return await AssembleStructureViewAsync(loaded!, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Updates competition presentation and returns the updated structure view.
    /// </summary>
    public async Task<StructureViewDto> UpdateCompetitionPresentationAsync(
        CompetitionId competitionId,
        string? shortName,
        Guid? logoMediaId,
        CancellationToken cancellationToken = default)
    {
        Competition? loaded = null;
        await ExecuteOnCompetitionAsync(
            competitionId,
            async innerToken =>
            {
                loaded = await RequireCompetitionAsync(competitionId, innerToken).ConfigureAwait(false);
                await EnsureLogoMediaExistsAsync(logoMediaId, innerToken).ConfigureAwait(false);
                UpdateCompetitionPresentation.Execute(loaded, shortName, logoMediaId, clock);
                await unitOfWork.SaveChangesAsync(innerToken).ConfigureAwait(false);
            },
            cancellationToken).ConfigureAwait(false);
        return await AssembleStructureViewAsync(loaded!, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Sets declared competition schedule and returns the updated structure view.
    /// </summary>
    public async Task<StructureViewDto> SetCompetitionScheduleAsync(
        CompetitionId competitionId,
        DateTimeOffset? scheduledStart,
        DateTimeOffset? scheduledEnd,
        CancellationToken cancellationToken = default)
    {
        Competition? loaded = null;
        await ExecuteOnCompetitionAsync(
            competitionId,
            async innerToken =>
            {
                loaded = await RequireCompetitionAsync(competitionId, innerToken).ConfigureAwait(false);
                SetCompetitionSchedule.Execute(loaded, scheduledStart, scheduledEnd, clock);
                await unitOfWork.SaveChangesAsync(innerToken).ConfigureAwait(false);
            },
            cancellationToken).ConfigureAwait(false);
        return await AssembleStructureViewAsync(loaded!, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Updates entry presentation and returns the updated structure view.
    /// </summary>
    /// <param name="competitionId">Competition identity.</param>
    /// <param name="entryId">Entry identity.</param>
    /// <param name="shortName">Required short name.</param>
    /// <param name="logoMediaId">Logo Media Guid, or null to clear.</param>
    /// <param name="primaryColor">Primary color, or null to clear.</param>
    /// <param name="secondaryColor">Secondary color, or null to clear.</param>
    /// <param name="expectedVersion">
    /// <see cref="ContentVersion" /> of the presentation the caller based the change on, or <see langword="null" />
    /// for a server-side caller that holds no earlier read.
    /// </param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <exception cref="ApplicationFailureException">
    /// <see cref="ApplicationErrorCodes.ContentStale" /> when the presentation changed since that version and the
    /// update would change it again.
    /// </exception>
    public async Task<StructureViewDto> UpdateEntryPresentationAsync(
        CompetitionId competitionId,
        EntryId entryId,
        string? shortName,
        Guid? logoMediaId,
        string? primaryColor,
        string? secondaryColor,
        string? expectedVersion = null,
        CancellationToken cancellationToken = default)
    {
        Competition? loaded = null;
        await ExecuteOnCompetitionAsync(
            competitionId,
            async innerToken =>
            {
                loaded = await RequireCompetitionAsync(competitionId, innerToken).ConfigureAwait(false);

                // A missing entry is left to the use case, which refuses it.
                var entry = loaded.Entries.FirstOrDefault(candidate => candidate.Id.Equals(entryId));
                if (expectedVersion is not null && entry is not null)
                {
                    var stored = ContentVersion.Of(
                        entry.ShortName, entry.LogoMediaId, entry.PrimaryColor, entry.SecondaryColor);
                    if (!string.Equals(expectedVersion, stored, StringComparison.Ordinal))
                    {
                        var requested = RequestedRuleValue.Build(
                            () => ContentVersion.Of(
                                ShortName.CreateRequired(shortName ?? string.Empty),
                                LogoMediaId.Create(logoMediaId),
                                TeamColor.Create(primaryColor),
                                TeamColor.Create(secondaryColor)));

                        // A repeated save whose content is already stored succeeds without writing.
                        if (requested == stored)
                        {
                            return;
                        }

                        throw new ApplicationFailureException(
                            "The entry presentation changed since it was read.",
                            ApplicationErrorCodes.ContentStale);
                    }
                }

                await EnsureLogoMediaExistsAsync(logoMediaId, innerToken).ConfigureAwait(false);
                UpdateEntryPresentation.Execute(
                    loaded,
                    entryId,
                    shortName ?? string.Empty,
                    logoMediaId,
                    primaryColor,
                    secondaryColor,
                    clock);
                await unitOfWork.SaveChangesAsync(innerToken).ConfigureAwait(false);
            },
            cancellationToken).ConfigureAwait(false);
        return await AssembleStructureViewAsync(loaded!, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Renames an entry and returns the updated structure view.
    /// </summary>
    public async Task<StructureViewDto> RenameEntryAsync(
        CompetitionId competitionId,
        EntryId entryId,
        string displayName,
        CancellationToken cancellationToken = default)
    {
        Competition? loaded = null;
        await ExecuteOnCompetitionAsync(
            competitionId,
            async innerToken =>
            {
                loaded = await RequireCompetitionAsync(competitionId, innerToken).ConfigureAwait(false);
                RenameEntry.Execute(loaded, entryId, displayName, clock);
                await unitOfWork.SaveChangesAsync(innerToken).ConfigureAwait(false);
            },
            cancellationToken).ConfigureAwait(false);
        return await AssembleStructureViewAsync(loaded!, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Withdraws an entry (forfait) and returns the updated structure view.
    /// </summary>
    public async Task<StructureViewDto> WithdrawEntryAsync(
        CompetitionId competitionId,
        EntryId entryId,
        CancellationToken cancellationToken = default)
    {
        Competition? loaded = null;
        await ExecuteOnCompetitionAsync(
            competitionId,
            async innerToken =>
            {
                loaded = await RequireCompetitionAsync(competitionId, innerToken).ConfigureAwait(false);
                var (competitionStages, competitionMatches) =
                    await LoadCompetitionStagesAndMatchesForUpdateAsync(loaded, innerToken)
                        .ConfigureAwait(false);
                WithdrawEntry.Execute(loaded, entryId, competitionStages, competitionMatches, clock);
                await unitOfWork.SaveChangesAsync(innerToken).ConfigureAwait(false);
            },
            cancellationToken).ConfigureAwait(false);
        return await AssembleStructureViewAsync(loaded!, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Hard-deletes an entry and returns the updated structure view.
    /// </summary>
    public async Task<StructureViewDto> DeleteEntryAsync(
        CompetitionId competitionId,
        EntryId entryId,
        CancellationToken cancellationToken = default)
    {
        Competition? loaded = null;
        await ExecuteOnCompetitionAsync(
            competitionId,
            async innerToken =>
            {
                loaded = await RequireCompetitionAsync(competitionId, innerToken).ConfigureAwait(false);
                var (competitionStages, competitionMatches) =
                    await LoadCompetitionStagesAndMatchesForUpdateAsync(loaded, innerToken)
                        .ConfigureAwait(false);
                var schedulesByStage = await LoadSchedulesForUpdateAsync(
                    [.. competitionStages.Select(stage => stage.Id)],
                    innerToken).ConfigureAwait(false);
                DeleteEntry.Execute(loaded, entryId, competitionStages, competitionMatches, schedulesByStage, matches, clock);
                await unitOfWork.SaveChangesAsync(innerToken).ConfigureAwait(false);
            },
            cancellationToken).ConfigureAwait(false);
        return await AssembleStructureViewAsync(loaded!, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Hard-deletes several entries atomically and returns the updated structure view.
    /// </summary>
    public async Task<StructureViewDto> DeleteEntriesAsync(
        CompetitionId competitionId,
        IReadOnlyList<EntryId> entryIds,
        CancellationToken cancellationToken = default)
    {
        Competition? loaded = null;
        await ExecuteOnCompetitionAsync(
            competitionId,
            async innerToken =>
            {
                loaded = await RequireCompetitionAsync(competitionId, innerToken).ConfigureAwait(false);
                var (competitionStages, competitionMatches) =
                    await LoadCompetitionStagesAndMatchesForUpdateAsync(loaded, innerToken)
                        .ConfigureAwait(false);
                var schedulesByStage = await LoadSchedulesForUpdateAsync(
                    [.. competitionStages.Select(stage => stage.Id)],
                    innerToken).ConfigureAwait(false);
                DeleteEntries.Execute(loaded, entryIds, competitionStages, competitionMatches, schedulesByStage, matches, clock);
                await unitOfWork.SaveChangesAsync(innerToken).ConfigureAwait(false);
            },
            cancellationToken).ConfigureAwait(false);
        return await AssembleStructureViewAsync(loaded!, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Withdraws several entries atomically and returns the updated structure view.
    /// </summary>
    public async Task<StructureViewDto> WithdrawEntriesAsync(
        CompetitionId competitionId,
        IReadOnlyList<EntryId> entryIds,
        CancellationToken cancellationToken = default)
    {
        Competition? loaded = null;
        await ExecuteOnCompetitionAsync(
            competitionId,
            async innerToken =>
            {
                loaded = await RequireCompetitionAsync(competitionId, innerToken).ConfigureAwait(false);
                var (competitionStages, competitionMatches) =
                    await LoadCompetitionStagesAndMatchesForUpdateAsync(loaded, innerToken)
                        .ConfigureAwait(false);
                WithdrawEntries.Execute(loaded, entryIds, competitionStages, competitionMatches, clock);
                await unitOfWork.SaveChangesAsync(innerToken).ConfigureAwait(false);
            },
            cancellationToken).ConfigureAwait(false);
        return await AssembleStructureViewAsync(loaded!, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Removes several declared members atomically and returns the updated structure view.
    /// </summary>
    public async Task<StructureViewDto> RemoveDeclaredMembersAsync(
        CompetitionId competitionId,
        EntryId entryId,
        IReadOnlyList<MemberId> memberIds,
        CancellationToken cancellationToken = default)
    {
        Competition? loaded = null;
        await ExecuteOnCompetitionAsync(
            competitionId,
            async innerToken =>
            {
                loaded = await RequireCompetitionAsync(competitionId, innerToken).ConfigureAwait(false);
                var competitionMatches =
                    await LoadCompetitionMatchesAsync(loaded, innerToken).ConfigureAwait(false);
                RemoveDeclaredMembers.Execute(loaded, entryId, memberIds, competitionMatches, clock);
                await unitOfWork.SaveChangesAsync(innerToken).ConfigureAwait(false);
            },
            cancellationToken).ConfigureAwait(false);
        return await AssembleStructureViewAsync(loaded!, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Adds a declared member to an entry roster and returns the updated structure view.
    /// </summary>
    public async Task<StructureViewDto> AddDeclaredMemberAsync(
        CompetitionId competitionId,
        EntryId entryId,
        string displayName,
        DeclaredMemberRole role,
        CancellationToken cancellationToken = default)
    {
        Competition? loaded = null;
        await ExecuteOnCompetitionAsync(
            competitionId,
            async innerToken =>
            {
                loaded = await RequireCompetitionAsync(competitionId, innerToken).ConfigureAwait(false);
                AddDeclaredMember.Execute(loaded, entryId, displayName, role, identities.NewMemberId(), clock);
                await unitOfWork.SaveChangesAsync(innerToken).ConfigureAwait(false);
            },
            cancellationToken).ConfigureAwait(false);
        return await AssembleStructureViewAsync(loaded!, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Adds several declared members to an entry roster atomically (one write for a whole squad) and returns the
    /// updated structure view.
    /// </summary>
    public async Task<StructureViewDto> AddDeclaredMembersAsync(
        CompetitionId competitionId,
        EntryId entryId,
        IReadOnlyList<DeclaredMemberSpec> members,
        CancellationToken cancellationToken = default)
    {
        Competition? loaded = null;
        await ExecuteOnCompetitionAsync(
            competitionId,
            async innerToken =>
            {
                loaded = await RequireCompetitionAsync(competitionId, innerToken).ConfigureAwait(false);
                AddDeclaredMembers.Execute(loaded, entryId, members, identities.NewMemberId, clock);
                await unitOfWork.SaveChangesAsync(innerToken).ConfigureAwait(false);
            },
            cancellationToken).ConfigureAwait(false);
        return await AssembleStructureViewAsync(loaded!, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Removes a declared member from an entry roster and returns the updated structure view.
    /// </summary>
    public async Task<StructureViewDto> RemoveDeclaredMemberAsync(
        CompetitionId competitionId,
        EntryId entryId,
        MemberId memberId,
        CancellationToken cancellationToken = default)
    {
        Competition? loaded = null;
        await ExecuteOnCompetitionAsync(
            competitionId,
            async innerToken =>
            {
                loaded = await RequireCompetitionAsync(competitionId, innerToken).ConfigureAwait(false);
                var competitionMatches =
                    await LoadCompetitionMatchesAsync(loaded, innerToken).ConfigureAwait(false);
                RemoveDeclaredMember.Execute(loaded, entryId, memberId, competitionMatches, clock);
                await unitOfWork.SaveChangesAsync(innerToken).ConfigureAwait(false);
            },
            cancellationToken).ConfigureAwait(false);
        return await AssembleStructureViewAsync(loaded!, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Renames a declared member and returns the updated structure view.
    /// </summary>
    public async Task<StructureViewDto> RenameDeclaredMemberAsync(
        CompetitionId competitionId,
        EntryId entryId,
        MemberId memberId,
        string displayName,
        CancellationToken cancellationToken = default)
    {
        Competition? loaded = null;
        await ExecuteOnCompetitionAsync(
            competitionId,
            async innerToken =>
            {
                loaded = await RequireCompetitionAsync(competitionId, innerToken).ConfigureAwait(false);
                RenameDeclaredMember.Execute(loaded, entryId, memberId, displayName, clock);
                await unitOfWork.SaveChangesAsync(innerToken).ConfigureAwait(false);
            },
            cancellationToken).ConfigureAwait(false);
        return await AssembleStructureViewAsync(loaded!, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Replaces competition regulation and returns the updated structure view.
    /// </summary>
    /// <param name="competitionId">Competition identity.</param>
    /// <param name="buildReplacement">
    /// Builds the replacement regulation from the current persisted regulation
    /// (so omitted disciplinary AllowedTypes can preserve existing rules).
    /// </param>
    /// <param name="expectedVersion">
    /// <see cref="ContentVersion" /> of the regulation the caller based the change on, or <see langword="null" />
    /// for a server-side caller that holds no earlier read.
    /// </param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <exception cref="ApplicationFailureException">
    /// <see cref="ApplicationErrorCodes.ContentStale" /> when the regulation changed since that version and the
    /// replacement would change it again.
    /// </exception>
    public async Task<StructureViewDto> ReplaceRegulationAsync(
        CompetitionId competitionId,
        Func<Regulation, Regulation> buildReplacement,
        string? expectedVersion = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(buildReplacement);

        Competition? loaded = null;
        await ExecuteOnCompetitionAsync(
            competitionId,
            async innerToken =>
            {
                loaded = await RequireCompetitionAsync(competitionId, innerToken).ConfigureAwait(false);
                var competitionStagesForUpdate =
                    await LoadCompetitionStagesForUpdateAsync(loaded, innerToken).ConfigureAwait(false);
                var regulation = buildReplacement(loaded.Regulation);
                if (expectedVersion is not null
                    && !string.Equals(expectedVersion, ContentVersion.Of(loaded.Regulation), StringComparison.Ordinal))
                {
                    // A repeated save whose content is already stored succeeds without writing.
                    if (ContentVersion.Of(regulation) == ContentVersion.Of(loaded.Regulation))
                    {
                        return;
                    }

                    throw new ApplicationFailureException(
                        "The competition regulation changed since it was read.",
                        ApplicationErrorCodes.ContentStale);
                }

                ReplaceRegulation.Execute(loaded, competitionStagesForUpdate, regulation, clock);
                await unitOfWork.SaveChangesAsync(innerToken).ConfigureAwait(false);
            },
            cancellationToken).ConfigureAwait(false);
        return await AssembleStructureViewAsync(loaded!, cancellationToken).ConfigureAwait(false);
    }
}
