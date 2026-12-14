// -----------------------------------------------------------------------
// <copyright file="SwissDrawLineSupport.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Stages;

/// <summary>
/// Swiss draw line lifecycle (new draft line per re-tirage or manual fork).
/// </summary>
internal static class SwissDrawLineSupport
{
    internal static IReadOnlyList<EntryId> ResolveActiveCompositionEntries(
        Competition competition,
        Stage stage) =>
        ChampionshipSwissPhasePlaces.ResolveCompositionRoster(competition, stage);

    internal static Draw CancelActiveSwissDrawIfPresent(Stage stage, IClock clock)
    {
        var active = SwissRoundOneDrawSupport.TryGetActiveSwissDraw(stage);
        if (active is null)
        {
            throw new InvalidOperationException("No active Swiss draw to cancel.");
        }

        stage.CancelDraw(active.Id, clock);
        return active;
    }

    internal static Draw CreateConfiguredSwissDraft(
        Stage stage,
        Competition competition,
        IReadOnlyList<Stage> competitionStages,
        IClock clock,
        IReadOnlyList<Match>? stageMatches = null)
    {
        var created = CreateDraw.Execute(stage, DrawResolutionKind.Swiss, clock, competitionStages, stageMatches);
        var entries = ResolveActiveCompositionEntries(competition, stage);
        ConfigureDrawInputs.Execute(
            stage,
            created.Id,
            DrawInputs.ForSwiss(entries),
            competitionStages,
            stageMatches: stageMatches);
        return created;
    }

    /// <summary>
    /// Cancels any active Swiss draw and creates a fresh configured draft (Choix 2).
    /// </summary>
    internal static Draw ReplaceWithFreshSwissDraftLine(
        Stage stage,
        Competition competition,
        IReadOnlyList<Stage> competitionStages,
        IClock clock,
        IReadOnlyList<Match>? stageMatches = null)
    {
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(competition);
        ArgumentNullException.ThrowIfNull(competitionStages);
        ArgumentNullException.ThrowIfNull(clock);

        if (SwissRoundOneDrawConsumption.HasRoundOneMaterialization(stage))
        {
            throw new ApplicationFailureException(
                "Swiss round 1 draw cannot change while round 1 exists.",
                ApplicationErrorCodes.SwissRoundOneDrawConsumed);
        }

        var active = SwissRoundOneDrawSupport.TryGetActiveSwissDraw(stage);
        if (active is not null)
        {
            stage.CancelDraw(active.Id, clock);
        }

        return CreateConfiguredSwissDraft(stage, competition, competitionStages, clock, stageMatches);
    }

    /// <summary>
    /// Forks a random draft into a new manual draft line (Q7), copying all case assignments from the source line.
    /// </summary>
    internal static Draw ReplaceRandomDraftWithManualLine(
        Stage stage,
        Competition competition,
        IReadOnlyList<Stage> competitionStages,
        IClock clock,
        IReadOnlyList<Match>? stageMatches = null)
    {
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(competition);
        ArgumentNullException.ThrowIfNull(competitionStages);
        ArgumentNullException.ThrowIfNull(clock);

        if (SwissRoundOneDrawConsumption.HasRoundOneMaterialization(stage))
        {
            throw new ApplicationFailureException(
                "Swiss round 1 draw cannot change while round 1 exists.",
                ApplicationErrorCodes.SwissRoundOneDrawConsumed);
        }

        var source = SwissRoundOneDrawSupport.TryGetActiveSwissDraw(stage);
        if (source is not { Kind: DrawResolutionKind.Swiss, Status: DrawStatus.Draft }
            || source.Resolution.State != DrawResolutionState.Resolved
            || source.Resolution.SwissMetadata?.Origin != SwissDrawOrigin.Random)
        {
            throw new InvalidOperationException(
                "ReplaceRandomDraftWithManualLine requires an active random Swiss draft with a resolved resolution.");
        }

        var copiedCases = source.Resolution.SwissCases
            .Select(assignment => new SwissDrawCaseAssignment(assignment.CaseKey, assignment.EntryId))
            .ToList();
        stage.CancelDraw(source.Id, clock);
        var newDraw = CreateConfiguredSwissDraft(stage, competition, competitionStages, clock, stageMatches);
        var metadata = SwissDrawResolutionMetadata.WithManualOrigin(clock.UtcNow);
        stage.RecordDrawResolution(
            newDraw.Id,
            DrawResolution.ResolvedSwiss(copiedCases, metadata),
            clock);
        return stage.GetDraw(newDraw.Id);
    }

    internal static void EnsureManualDraftShell(
        Stage stage,
        Draw draw,
        Competition competition,
        IClock clock)
    {
        if (draw is not { Kind: DrawResolutionKind.Swiss, Status: DrawStatus.Draft })
        {
            throw new ApplicationFailureException(
                "Swiss case edits require a draft Swiss draw.",
                ApplicationErrorCodes.DrawGenerationFailure);
        }

        if (draw.Resolution.State == DrawResolutionState.Resolved
            && draw.Resolution.SwissMetadata?.Origin == SwissDrawOrigin.Random)
        {
            throw new InvalidOperationException("Call ReplaceRandomDraftWithManualLine before editing random drafts.");
        }

        if (draw.Resolution.State == DrawResolutionState.Resolved)
        {
            return;
        }

        var entries = ResolveActiveCompositionEntries(competition, stage);
        var (cases, metadata) = SwissDrawGenerator.CreateEmptyManualShell(entries.Count, clock.UtcNow);
        stage.RecordDrawResolution(draw.Id, DrawResolution.ResolvedSwiss(cases, metadata), clock);
    }
}
