// -----------------------------------------------------------------------
// <copyright file="StageEndpoints.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Text.Json;
using Microsoft.Extensions.Options;
using MyClub.PlayUp.Application;
using MyClub.PlayUp.Application.Pipeline;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Application.Stages.ApplyStageTieFormatEdits;
using MyClub.PlayUp.Application.Stages.CascadeReplace;
using MyClub.PlayUp.Application.Stages.ReleaseResolution;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Host.Contracts;

namespace MyClub.PlayUp.Host.Endpoints;

internal static class StageEndpoints
{
    public static IEndpointRouteBuilder MapStageEndpoints(this IEndpointRouteBuilder app)
    {
        MapStageStructureEndpoints(app);
        MapStageRuleEndpoints(app);
        MapStageReadAndLifecycleEndpoints(app);
        MapStageResolutionEndpoints(app);
        MapStageDrawAndScheduleEndpoints(app);
        return app;
    }

    private static void MapStageStructureEndpoints(IEndpointRouteBuilder app)
    {
        app.MapPost(
            "/stages/{stageId:guid}/rounds",
            async (
                Guid stageId,
                AddStageRoundRequest request,
                UseCaseExecutor executor,
                CancellationToken cancellationToken) =>
            {
                ArgumentNullException.ThrowIfNull(request);
                var round = await executor
                    .AddStageRoundAsync(
                        new StageId(stageId),
                        request.Name,
                        request.NumberOfLegs,
                        request.AggregateScoring,
                        cancellationToken)
                    .ConfigureAwait(false);
                return Results.Created(
                    $"/stages/{stageId}/rounds/{round.Id.Value}",
                    new AddStageRoundResponse(round.Id.Value, round.Name));
            });

        app.MapPut(
            "/stages/{stageId:guid}/cup-shape",
            async (
                Guid stageId,
                ReplaceCupShapeRequest request,
                UseCaseExecutor executor,
                CancellationToken cancellationToken) =>
            {
                ArgumentNullException.ThrowIfNull(request);
                await executor
                    .ReplaceCupShapeAsync(
                        new StageId(stageId),
                        request.RoundCount,
                        request.ThirdPlace,
                        cancellationToken)
                    .ConfigureAwait(false);
                return Results.NoContent();
            });

        app.MapPost(
            "/stages/{stageId:guid}/slots",
            async (
                Guid stageId,
                AddStageSlotRequest request,
                UseCaseExecutor executor,
                CancellationToken cancellationToken) =>
            {
                ArgumentNullException.ThrowIfNull(request);
                var slot = await executor
                    .AddStageSlotAsync(new StageId(stageId), request.SlotKey, cancellationToken)
                    .ConfigureAwait(false);
                return Results.Created(
                    $"/stages/{stageId}/slots/{Uri.EscapeDataString(slot.SlotKey)}",
                    new AddStageSlotResponse(slot.SlotKey));
            });

        app.MapPut(
            "/stages/{stageId:guid}/slots/{slotKey}/assignment",
            async (
                Guid stageId,
                string slotKey,
                HttpRequest httpRequest,
                UseCaseExecutor executor,
                CancellationToken cancellationToken) =>
            {
                var request = await ReadAssignEntryToSlotRequestAsync(httpRequest, cancellationToken)
                    .ConfigureAwait(false);
                if (request.EntryId == Guid.Empty || request.ExpectedEntryId == Guid.Empty)
                {
                    throw new ApplicationFailureException(
                        "Slot assignment ids must be non-empty.",
                        ApplicationErrorCodes.InvalidStructureIntent);
                }

                await executor
                    .AssignEntryToSlotAsync(
                        new StageId(stageId),
                        slotKey,
                        new EntryId(request.EntryId),
                        request.ExpectedEntryId is { } expected ? new EntryId(expected) : null,
                        cancellationToken)
                    .ConfigureAwait(false);
                return Results.NoContent();
            });

        app.MapDelete(
            "/stages/{stageId:guid}/slots/{slotKey}/assignment",
            async (
                Guid stageId,
                string slotKey,
                Guid? expectedEntryId,
                UseCaseExecutor executor,
                CancellationToken cancellationToken) =>
            {
                if (expectedEntryId == Guid.Empty)
                {
                    throw new ApplicationFailureException(
                        "expectedEntryId must be a non-empty guid when present.",
                        ApplicationErrorCodes.InvalidStructureIntent);
                }

                await executor
                    .ClearSlotAssignmentAsync(
                        new StageId(stageId),
                        slotKey,
                        expectedEntryId is { } expected ? new EntryId(expected) : null,
                        cancellationToken)
                    .ConfigureAwait(false);
                return Results.NoContent();
            });

        app.MapPost(
            "/stages/{stageId:guid}/rename",
            async (
                Guid stageId,
                RenameStageRequest request,
                UseCaseExecutor executor,
                CancellationToken cancellationToken) =>
            {
                ArgumentNullException.ThrowIfNull(request);
                await executor
                    .RenameStageAsync(new StageId(stageId), request.Name, cancellationToken)
                    .ConfigureAwait(false);
                return Results.NoContent();
            });

        app.MapPost(
            "/stages/{stageId:guid}/matchdays",
            async (
                Guid stageId,
                AddStageMatchdayRequest? request,
                UseCaseExecutor executor,
                CancellationToken cancellationToken) =>
            {
                var matchday = await executor
                    .AddStageMatchdayAsync(new StageId(stageId), request?.Number, cancellationToken)
                    .ConfigureAwait(false);
                return Results.Created(
                    $"/stages/{stageId}/matchdays/{matchday.Id.Value}",
                    new AddStageMatchdayResponse(matchday.Id.Value, matchday.Number));
            });

        app.MapPost(
            "/stages/{stageId:guid}/groups",
            async (
                Guid stageId,
                AddStageGroupRequest? request,
                UseCaseExecutor executor,
                CancellationToken cancellationToken) =>
            {
                var group = await executor
                    .AddStageGroupAsync(new StageId(stageId), request?.Name, cancellationToken)
                    .ConfigureAwait(false);
                return Results.Created(
                    $"/stages/{stageId}/groups/{group.Id.Value}",
                    new AddStageGroupResponse(group.Id.Value, group.Name));
            });

        app.MapPut(
            "/stages/{stageId:guid}/groups/{groupId:guid}/entries/{entryId:guid}",
            async (
                Guid stageId,
                Guid groupId,
                Guid entryId,
                UseCaseExecutor executor,
                CancellationToken cancellationToken) =>
            {
                await executor
                    .AssignEntryToGroupAsync(
                        new StageId(stageId),
                        new GroupId(groupId),
                        new EntryId(entryId),
                        cancellationToken)
                    .ConfigureAwait(false);
                return Results.NoContent();
            });

        app.MapDelete(
            "/stages/{stageId:guid}/groups/{groupId:guid}/entries/{entryId:guid}",
            async (
                Guid stageId,
                Guid groupId,
                Guid entryId,
                UseCaseExecutor executor,
                CancellationToken cancellationToken) =>
            {
                await executor
                    .ClearEntryFromGroupAsync(
                        new StageId(stageId),
                        new GroupId(groupId),
                        new EntryId(entryId),
                        cancellationToken)
                    .ConfigureAwait(false);
                return Results.NoContent();
            });

        app.MapPost(
            "/stages/{stageId:guid}/groups/{groupId:guid}/entries/{entryId:guid}/replace",
            async (
                Guid stageId,
                Guid groupId,
                Guid entryId,
                ReplaceEntryInGroupRequest? request,
                UseCaseExecutor executor,
                CancellationToken cancellationToken) =>
            {
                if (request is null || request.ReplacementEntryId == Guid.Empty)
                {
                    return Results.BadRequest(new { code = ApplicationErrorCodes.InvalidStructureIntent });
                }

                await executor
                    .ReplaceEntryInGroupAsync(
                        new StageId(stageId),
                        new GroupId(groupId),
                        new EntryId(entryId),
                        new EntryId(request.ReplacementEntryId),
                        cancellationToken)
                    .ConfigureAwait(false);
                return Results.NoContent();
            });

        app.MapPost(
            "/stages/{stageId:guid}/groups/{groupId:guid}/entries",
            async (
                Guid stageId,
                Guid groupId,
                AssignEntriesToGroupRequest? request,
                UseCaseExecutor executor,
                CancellationToken cancellationToken) =>
            {
                if (request?.EntryIds is not { Count: > 0 } entryIds
                    || entryIds.Count > AssignEntriesToGroup.MaxBatchSize
                    || entryIds.Any(id => id == Guid.Empty)
                    || entryIds.Distinct().Count() != entryIds.Count)
                {
                    return Results.BadRequest(new { code = ApplicationErrorCodes.InvalidStructureIntent });
                }

                await executor
                    .AssignEntriesToGroupAsync(
                        new StageId(stageId),
                        new GroupId(groupId),
                        [.. entryIds.Select(id => new EntryId(id))],
                        cancellationToken)
                    .ConfigureAwait(false);
                return Results.NoContent();
            });

        app.MapPut(
            "/stages/{stageId:guid}/groups/{groupId:guid}/membership",
            async (
                Guid stageId,
                Guid groupId,
                SetGroupEntriesRequest? request,
                UseCaseExecutor executor,
                CancellationToken cancellationToken) =>
            {
                if (request?.EntryIds is not { } entryIds
                    || entryIds.Count > SetGroupEntries.MaxBatchSize
                    || entryIds.Any(id => id == Guid.Empty)
                    || entryIds.Distinct().Count() != entryIds.Count || (request.ExpectedEntryIds is { } expected
                    && (expected.Count > SetGroupEntries.MaxBatchSize
                        || expected.Any(id => id == Guid.Empty)
                        || expected.Distinct().Count() != expected.Count)))
                {
                    return Results.BadRequest(new { code = ApplicationErrorCodes.InvalidStructureIntent });
                }

                await executor
                    .SetGroupEntriesAsync(
                        new StageId(stageId),
                        new GroupId(groupId),
                        [.. entryIds.Select(id => new EntryId(id))],
                        request.ExpectedEntryIds?.Select(id => new EntryId(id)).ToArray(),
                        cancellationToken)
                    .ConfigureAwait(false);
                return Results.NoContent();
            });
    }

    private static void MapStageRuleEndpoints(IEndpointRouteBuilder app)
    {
        app.MapPut(
            "/stages/{stageId:guid}/match-generation-format",
            async (
                Guid stageId,
                ReplaceStageMatchGenerationFormatRequest request,
                UseCaseExecutor executor,
                CancellationToken cancellationToken) =>
            {
                ArgumentNullException.ThrowIfNull(request);
                if (!Enum.TryParse<MatchGenerationFormat>(request.Format, ignoreCase: true, out var format)
                    || !Enum.IsDefined(format))
                {
                    return Results.BadRequest(new { code = ApplicationErrorCodes.InvalidStructureIntent });
                }

                await executor
                    .ReplaceStageMatchGenerationFormatAsync(new StageId(stageId), format, cancellationToken)
                    .ConfigureAwait(false);
                return Results.NoContent();
            });

        app.MapPut(
            "/stages/{stageId:guid}/swiss-settings",
            async (
                Guid stageId,
                ReplaceStageSwissSettingsRequest request,
                UseCaseExecutor executor,
                CancellationToken cancellationToken) =>
            {
                ArgumentNullException.ThrowIfNull(request);
                await executor
                    .ReplaceStageSwissSettingsAsync(new StageId(stageId), request.RoundCount, cancellationToken)
                    .ConfigureAwait(false);
                return Results.NoContent();
            });

        app.MapPut(
            "/stages/{stageId:guid}/progression-rules",
            async (
                Guid stageId,
                ReplaceStageProgressionRulesRequest request,
                UseCaseExecutor executor,
                CancellationToken cancellationToken) =>
            {
                ArgumentNullException.ThrowIfNull(request);
                RulesReplaceBodyGuard.EnsureListOrClear(request.Clear, request.Intents?.Count);
                if (request.Intents is { Count: > 0 })
                {
                    IReadOnlyList<ProgressionIntentSpec> intents =
                    [
                        .. request.Intents.Select(intent => new ProgressionIntentSpec(
                            intent.IntentId,
                            intent.Order,
                            new RoundId(intent.RoundId),
                            intent.Outcome,
                            new StageId(intent.DestinationStageId),
                            DestinationSlotKeys: intent.DestinationSlotKeys is { Count: > 0 } ? intent.DestinationSlotKeys : null,
                            DestinationGroupIds: intent.DestinationGroupIds is { Count: > 0 } ? intent.DestinationGroupIds.Select(id => new GroupId(id)).ToArray() : null,
                            DestinationForm: intent.DestinationForm))
                    ];
                    await executor
                        .ReplaceStageProgressionIntentsAsync(new StageId(stageId), intents, cancellationToken)
                        .ConfigureAwait(false);
                    return Results.NoContent();
                }

                await executor
                    .ReplaceStageProgressionRulesAsync(new StageId(stageId), paths: null, cancellationToken)
                    .ConfigureAwait(false);
                return Results.NoContent();
            });

        app.MapPut(
            "/stages/{stageId:guid}/qualification-rules",
            async (
                Guid stageId,
                ReplaceStageQualificationRulesRequest request,
                UseCaseExecutor executor,
                CancellationToken cancellationToken) =>
            {
                ArgumentNullException.ThrowIfNull(request);
                RulesReplaceBodyGuard.EnsureListOrClear(request.Clear, request.Intents?.Count);
                if (request.Intents is { Count: > 0 })
                {
                    IReadOnlyList<QualificationIntentSpec> intents =
                    [
                        .. request.Intents.Select(intent => new QualificationIntentSpec(
                            intent.IntentId,
                            intent.Order,
                            intent.SourceKind,
                            intent.PositionFrom,
                            intent.PositionTo,
                            intent.DestinationStageId,
                            intent.GroupId,
                            intent.AcrossGroupsPosition,
                            intent.MinimumPoints,
                            intent.DestinationSlotKeys is { Count: > 0 } ? intent.DestinationSlotKeys : null,
                            intent.DestinationGroupIds,
                            intent.DestinationForm))
                    ];
                    await executor
                        .ReplaceStageQualificationIntentsAsync(new StageId(stageId), intents, cancellationToken)
                        .ConfigureAwait(false);
                    return Results.NoContent();
                }

                await executor
                    .ReplaceStageQualificationRulesAsync(new StageId(stageId), paths: null, cancellationToken)
                    .ConfigureAwait(false);
                return Results.NoContent();
            });

        app.MapPut(
            "/stages/{stageId:guid}/placement-award-rules",
            async (
                Guid stageId,
                ReplaceStagePlacementAwardRulesRequest request,
                UseCaseExecutor executor,
                CancellationToken cancellationToken) =>
            {
                ArgumentNullException.ThrowIfNull(request);
                RulesReplaceBodyGuard.EnsureListOrClear(request.Clear, request.Paths?.Count);
                IReadOnlyList<PlacementAwardPathSpec>? paths = null;
                if (request.Paths is { Count: > 0 })
                {
                    paths =
                    [
                        .. request.Paths
                            .Select(path =>
                            {
                                var pairKey = path.SourcePairKey.Trim();
                                return string.IsNullOrEmpty(pairKey)
                                    ? throw new ApplicationFailureException(
                                        "Placement award path requires SourcePairKey.",
                                        ApplicationErrorCodes.InvalidStructureIntent)
                                    : new PlacementAwardPathSpec(pairKey, path.Outcome, path.Rank);
                            })
                    ];
                }

                await executor
                    .ReplaceStagePlacementAwardRulesAsync(new StageId(stageId), paths, cancellationToken)
                    .ConfigureAwait(false);
                return Results.NoContent();
            });

        app.MapPut(
            "/stages/{stageId:guid}/standing-rules",
            async (
                Guid stageId,
                ReplaceStageStandingRulesRequest request,
                UseCaseExecutor executor,
                CancellationToken cancellationToken) =>
            {
                ArgumentNullException.ThrowIfNull(request);
                ArgumentNullException.ThrowIfNull(request.RankingCriteria);

                var standingRules = new StandingRules(
                    new PointsPolicy(request.WinPoints, request.DrawPoints, request.LossPoints),
                    request.RankingCriteria);

                await executor
                    .ReplaceStageStandingRulesAsync(new StageId(stageId), standingRules, cancellationToken)
                    .ConfigureAwait(false);
                return Results.NoContent();
            });

        app.MapPut(
            "/stages/{stageId:guid}/match-rules",
            async (
                Guid stageId,
                ReplaceStageMatchRulesRequest request,
                UseCaseExecutor executor,
                CancellationToken cancellationToken) =>
            {
                ArgumentNullException.ThrowIfNull(request);
                var matchRules = StructureRequestMapper.ToMatchRules(request);
                await executor
                    .ReplaceStageMatchRulesAsync(new StageId(stageId), matchRules, cancellationToken)
                    .ConfigureAwait(false);
                return Results.NoContent();
            });

        app.MapPost(
            "/stages/{stageId:guid}/bind-to-competition",
            async (
                Guid stageId,
                BindStageRegulationRequest request,
                UseCaseExecutor executor,
                CancellationToken cancellationToken) =>
            {
                ArgumentNullException.ThrowIfNull(request);
                await executor
                    .BindStageRegulationAsync(new StageId(stageId), request.Scope, cancellationToken)
                    .ConfigureAwait(false);
                return Results.NoContent();
            });

        app.MapPut(
            "/stages/{stageId:guid}/draw-rules",
            async (
                Guid stageId,
                ReplaceStageDrawRulesRequest request,
                UseCaseExecutor executor,
                CancellationToken cancellationToken) =>
            {
                ArgumentNullException.ThrowIfNull(request);
                DrawRules? drawRules = null;
                if (!request.Clear)
                {
                    if (request.Mode is null)
                    {
                        throw new ApplicationFailureException(
                            "DrawRules require Mode when Clear is false.",
                            ApplicationErrorCodes.InvalidStructureIntent);
                    }

                    var seeding = request.NumberOfSeeds is null
                        ? null
                        : new SeedingRules(request.NumberOfSeeds.Value);
                    var pots = request.NumberOfPots is null
                        ? null
                        : new PotRules(request.NumberOfPots.Value);

                    // Constraints omitted from the write contract — Application preserves
                    // any existing constraints on replace (see ReplaceStageDrawRules).
                    drawRules = new DrawRules(request.Mode.Value, seeding, pots);
                }

                await executor
                    .ReplaceStageDrawRulesAsync(new StageId(stageId), drawRules, cancellationToken)
                    .ConfigureAwait(false);
                return Results.NoContent();
            });

        app.MapPut(
            "/stages/{stageId:guid}/affectation",
            async (
                Guid stageId,
                EntryIdsRequest request,
                UseCaseExecutor executor,
                CancellationToken cancellationToken) =>
            {
                ArgumentNullException.ThrowIfNull(request);
                var entryIds = request.EntryIds
                    .Select(id => new EntryId(id))
                    .ToArray();
                await executor
                    .ReplaceStageAffectationAuthoringAsync(new StageId(stageId), entryIds, cancellationToken)
                    .ConfigureAwait(false);
                return Results.NoContent();
            });

        app.MapPut(
            "/stages/{stageId:guid}/tie-format",
            async (
                Guid stageId,
                ReplaceStageDefaultTieFormatRequest request,
                UseCaseExecutor executor,
                CancellationToken cancellationToken) =>
            {
                ArgumentNullException.ThrowIfNull(request);
                TieFormat? tieFormat = null;
                if (!request.Clear)
                {
                    var aggregate = request.NumberOfLegs == TieFormat.TwoLegs;
                    tieFormat = new TieFormat(
                        request.NumberOfLegs,
                        aggregate,
                        request.HasAwayGoalsRule ? new AwayGoalsRule() : null,
                        request.HasExtraTimeRule ? new ExtraTimeRule() : null,
                        request.HasPenaltyShootoutRule ? new PenaltyShootoutRule() : null);
                }

                await executor
                    .ReplaceStageDefaultTieFormatAsync(new StageId(stageId), tieFormat, cancellationToken)
                    .ConfigureAwait(false);
                return Results.NoContent();
            });

        app.MapPut(
            "/stages/{stageId:guid}/rounds/{roundId:guid}/tie-format",
            async (
                Guid stageId,
                Guid roundId,
                ReplaceRoundTieFormatRequest request,
                UseCaseExecutor executor,
                CancellationToken cancellationToken) =>
            {
                ArgumentNullException.ThrowIfNull(request);
                TieFormat? tieFormat = null;
                if (!request.Clear)
                {
                    var aggregate = request.NumberOfLegs == TieFormat.TwoLegs;
                    tieFormat = new TieFormat(
                        request.NumberOfLegs,
                        aggregate,
                        request.HasAwayGoalsRule ? new AwayGoalsRule() : null,
                        request.HasExtraTimeRule ? new ExtraTimeRule() : null,
                        request.HasPenaltyShootoutRule ? new PenaltyShootoutRule() : null);
                }

                await executor
                    .ReplaceRoundTieFormatAsync(
                        new StageId(stageId),
                        new RoundId(roundId),
                        tieFormat,
                        cancellationToken)
                    .ConfigureAwait(false);
                return Results.NoContent();
            });

        app.MapPut(
            "/stages/{stageId:guid}/tie-format-edits",
            async (
                Guid stageId,
                ApplyStageTieFormatEditsRequest request,
                UseCaseExecutor executor,
                CancellationToken cancellationToken) =>
            {
                ArgumentNullException.ThrowIfNull(request);
                TieFormat? defaultTieFormat = null;
                if (request.ReplaceDefault)
                {
                    if (request.Default is not { } defaultRequest)
                    {
                        return Results.Problem(
                            title: "Bad Request",
                            detail: "replaceDefault requires a default payload or explicit clear.",
                            statusCode: StatusCodes.Status400BadRequest,
                            extensions: new Dictionary<string, object?>
                            {
                                ["code"] = ApplicationErrorCodes.TieFormatRequired,
                            });
                    }

                    if (defaultRequest.Clear)
                    {
                        defaultTieFormat = null;
                    }
                    else
                    {
                        defaultTieFormat = MapTieFormatRequest(defaultRequest);
                    }
                }

                var roundEdits = (request.RoundEdits ?? [])
                    .Select(edit =>
                    {
                        TieFormat? tieFormat = null;
                        if (!edit.Clear)
                        {
                            tieFormat = MapTieFormatRequest(edit);
                        }

                        return new StageTieFormatRoundEdit(
                            new RoundId(edit.RoundId),
                            tieFormat);
                    })
                    .ToArray();

                await executor
                    .ApplyStageTieFormatEditsAsync(
                        new StageId(stageId),
                        defaultTieFormat,
                        request.ReplaceDefault,
                        roundEdits,
                        cancellationToken)
                    .ConfigureAwait(false);
                return Results.NoContent();
            });
    }

    private static void MapStageReadAndLifecycleEndpoints(IEndpointRouteBuilder app)
    {
        app.MapGet(
            "/stages/{stageId:guid}",
            async (Guid stageId, UseCaseExecutor executor, CancellationToken cancellationToken) =>
            {
                var overview = await executor
                    .GetStageOverviewAsync(new StageId(stageId), cancellationToken)
                    .ConfigureAwait(false);
                return Results.Ok(overview);
            });

        app.MapGet(
            "/stages/{stageId:guid}/schematic",
            async (Guid stageId, UseCaseExecutor executor, CancellationToken cancellationToken) =>
            {
                var schematic = await executor
                    .GetStageSchematicAsync(new StageId(stageId), cancellationToken)
                    .ConfigureAwait(false);
                return Results.Ok(schematic);
            });

        app.MapGet(
            "/stages/{stageId:guid}/matches",
            async (Guid stageId, UseCaseExecutor executor, CancellationToken cancellationToken) =>
            {
                var matches = await executor
                    .ListMatchesByStageAsync(new StageId(stageId), cancellationToken)
                    .ConfigureAwait(false);
                return Results.Ok(matches);
            });

        app.MapPost(
            "/stages/{stageId:guid}/prepare",
            async (Guid stageId, UseCaseExecutor executor, CancellationToken cancellationToken) =>
            {
                await executor.PrepareStageAsync(new StageId(stageId), cancellationToken).ConfigureAwait(false);
                return Results.NoContent();
            });

        app.MapPost(
            "/stages/{stageId:guid}/start",
            async (Guid stageId, UseCaseExecutor executor, CancellationToken cancellationToken) =>
            {
                await executor.StartStageAsync(new StageId(stageId), cancellationToken).ConfigureAwait(false);
                return Results.NoContent();
            });

        app.MapPost(
            "/stages/{stageId:guid}/complete",
            async (Guid stageId, UseCaseExecutor executor, CancellationToken cancellationToken) =>
            {
                await executor.CompleteStageAsync(new StageId(stageId), cancellationToken).ConfigureAwait(false);
                return Results.NoContent();
            });

        app.MapPost(
            "/stages/{stageId:guid}/revert-to-draft",
            async (Guid stageId, UseCaseExecutor executor, CancellationToken cancellationToken) =>
            {
                await executor.RevertStageToDraftAsync(new StageId(stageId), cancellationToken).ConfigureAwait(false);
                return Results.NoContent();
            });

        app.MapPost(
            "/stages/{stageId:guid}/suspend",
            async (Guid stageId, UseCaseExecutor executor, CancellationToken cancellationToken) =>
            {
                await executor.SuspendStageAsync(new StageId(stageId), cancellationToken).ConfigureAwait(false);
                return Results.NoContent();
            });

        app.MapPost(
            "/stages/{stageId:guid}/resume",
            async (Guid stageId, UseCaseExecutor executor, CancellationToken cancellationToken) =>
            {
                await executor.ResumeStageAsync(new StageId(stageId), cancellationToken).ConfigureAwait(false);
                return Results.NoContent();
            });

        app.MapPost(
            "/stages/{stageId:guid}/revert-to-ready",
            async (Guid stageId, UseCaseExecutor executor, CancellationToken cancellationToken) =>
            {
                await executor.RevertStageToReadyAsync(new StageId(stageId), cancellationToken).ConfigureAwait(false);
                return Results.NoContent();
            });
    }

    private static void MapStageResolutionEndpoints(IEndpointRouteBuilder app)
    {
        app.MapPost(
            "/stages/{stageId:guid}/fixtures/{fixtureId:guid}/apply-progression",
            async (Guid stageId, Guid fixtureId, UseCaseExecutor executor, CancellationToken cancellationToken) =>
            {
                await executor
                    .ApplyProgressionOutcomeAsync(new StageId(stageId), new FixtureId(fixtureId), cancellationToken)
                    .ConfigureAwait(false);
                return Results.NoContent();
            });

        app.MapPost(
            "/stages/{stageId:guid}/resolution/cascade-preview",
            async (
                Guid stageId,
                CascadeReplacePreviewRequest request,
                UseCaseExecutor executor,
                CancellationToken cancellationToken) =>
            {
                var result = await executor.PreviewCascadeReplaceAsync(
                    new StageId(stageId),
                    new CascadeReplaceTarget(request.Target, request.EntryId, request.SlotKey, request.GroupId),
                    cancellationToken).ConfigureAwait(false);
                return Results.Ok(ToCascadeReplaceResponse(result));
            });

        app.MapPost(
            "/stages/{stageId:guid}/resolution/cascade-replace",
            async (
                Guid stageId,
                CascadeReplaceConfirmRequest request,
                UseCaseExecutor executor,
                CancellationToken cancellationToken) =>
            {
                var result = await executor.ConfirmCascadeReplaceAsync(
                    new StageId(stageId),
                    new CascadeReplaceTarget(request.Target, request.EntryId, request.SlotKey, request.GroupId),
                    request.VersionToken,
                    cancellationToken).ConfigureAwait(false);
                return Results.Ok(ToCascadeReplaceResponse(result));
            });

        app.MapPost(
            "/stages/{stageId:guid}/resolution/release-preview",
            async (
                Guid stageId,
                ResolutionReleasePreviewRequest request,
                UseCaseExecutor executor,
                CancellationToken cancellationToken) =>
            {
                var result = await executor.PreviewResolutionReleaseAsync(
                    new StageId(stageId),
                    new ResolutionReleaseTarget(request.Target, request.EntryId, request.SlotKey, request.GroupId),
                    cancellationToken).ConfigureAwait(false);
                return Results.Ok(ToResolutionReleaseResponse(result));
            });

        app.MapPost(
            "/stages/{stageId:guid}/resolution/release",
            async (
                Guid stageId,
                ResolutionReleaseConfirmRequest request,
                UseCaseExecutor executor,
                CancellationToken cancellationToken) =>
            {
                var result = await executor.ConfirmResolutionReleaseAsync(
                    new StageId(stageId),
                    new ResolutionReleaseTarget(request.Target, request.EntryId, request.SlotKey, request.GroupId),
                    request.VersionToken,
                    cancellationToken).ConfigureAwait(false);
                return Results.Ok(ToResolutionReleaseResponse(result));
            });

        app.MapPost(
            "/stages/{sourceId:guid}/resolution/release-definitive-preview",
            async (
                Guid sourceId,
                DefinitiveResolutionReleasePreviewRequest request,
                UseCaseExecutor executor,
                CancellationToken cancellationToken) =>
            {
                ArgumentNullException.ThrowIfNull(request);
                var result = await executor.PreviewDefinitiveResolutionReleaseAsync(
                    new StageId(sourceId),
                    request.DestinationStageId is { } destination ? new StageId(destination) : null,
                    cancellationToken).ConfigureAwait(false);
                return Results.Ok(ToDefinitiveResolutionReleaseResponse(result));
            });

        app.MapPost(
            "/stages/{sourceId:guid}/resolution/release-definitive",
            async (
                Guid sourceId,
                DefinitiveResolutionReleaseConfirmRequest request,
                UseCaseExecutor executor,
                CancellationToken cancellationToken) =>
            {
                ArgumentNullException.ThrowIfNull(request);
                if (request.Places is null || string.IsNullOrWhiteSpace(request.VersionToken))
                {
                    return InvalidReleaseBody();
                }

                var result = await executor.ConfirmDefinitiveResolutionReleaseAsync(
                    new StageId(sourceId),
                    request.DestinationStageId is { } destination ? new StageId(destination) : null,
                    request.VersionToken,
                    [
                        .. request.Places
                            .Select(place => new DefinitiveResolutionReleasePlace(
                                place.StageId,
                                place.Target,
                                place.EntryId,
                                place.SlotKey,
                                place.GroupId))
                    ],
                    cancellationToken).ConfigureAwait(false);
                return Results.Ok(ToDefinitiveResolutionReleaseResponse(result));
            });

        app.MapPost(
            "/stages/{destinationId:guid}/resolution/release-definitive-deleted-preview",
            async (
                Guid destinationId,
                UseCaseExecutor executor,
                CancellationToken cancellationToken) =>
            {
                var result = await executor.PreviewDeletedSourceDefinitiveReleaseAsync(
                    new StageId(destinationId),
                    cancellationToken).ConfigureAwait(false);
                return Results.Ok(ToDefinitiveResolutionReleaseResponse(result));
            });

        app.MapPost(
            "/stages/{destinationId:guid}/resolution/release-definitive-deleted",
            async (
                Guid destinationId,
                DeletedSourceDefinitiveReleaseConfirmRequest request,
                UseCaseExecutor executor,
                CancellationToken cancellationToken) =>
            {
                ArgumentNullException.ThrowIfNull(request);
                if (request.Places is null || string.IsNullOrWhiteSpace(request.VersionToken))
                {
                    return InvalidReleaseBody();
                }

                var result = await executor.ConfirmDeletedSourceDefinitiveReleaseAsync(
                    new StageId(destinationId),
                    request.VersionToken,
                    [
                        .. request.Places
                            .Select(place => new DefinitiveResolutionReleasePlace(
                                place.StageId,
                                place.Target,
                                place.EntryId,
                                place.SlotKey,
                                place.GroupId))
                    ],
                    cancellationToken).ConfigureAwait(false);
                return Results.Ok(ToDefinitiveResolutionReleaseResponse(result));
            });

        app.MapPost(
            "/stages/{stageId:guid}/qualification/apply",
            async (Guid stageId, UseCaseExecutor executor, CancellationToken cancellationToken) =>
            {
                var applied = await executor
                    .ApplyQualificationAsync(new StageId(stageId), cancellationToken)
                    .ConfigureAwait(false);
                return Results.Ok(new QualificationApplyResponse(
                    applied.Count,
                    [
                        .. applied.Select(instruction => new QualificationAssignmentDto(
                            instruction.StageId.Value,
                            instruction.EntryId.Value))
                    ]));
            });
    }

    private static void MapStageDrawAndScheduleEndpoints(IEndpointRouteBuilder app)
    {
        app.MapPost(
            "/stages/{stageId:guid}/draws/{drawId:guid}/publish",
            async (Guid stageId, Guid drawId, UseCaseExecutor executor, CancellationToken cancellationToken) =>
            {
                await executor
                    .PublishDrawAsync(new StageId(stageId), new DrawId(drawId), cancellationToken)
                    .ConfigureAwait(false);
                return Results.NoContent();
            });

        app.MapPost(
            "/stages/{stageId:guid}/draws/{drawId:guid}/publish-and-apply",
            async (
                Guid stageId,
                Guid drawId,
                UseCaseExecutor executor,
                CancellationToken cancellationToken) =>
            {
                await executor
                    .PublishAndApplyDrawAsync(
                        new StageId(stageId),
                        new DrawId(drawId),
                        cancellationToken)
                    .ConfigureAwait(false);
                return Results.NoContent();
            });

        app.MapPost(
            "/stages/{stageId:guid}/draws/{drawId:guid}/cancel",
            async (Guid stageId, Guid drawId, UseCaseExecutor executor, CancellationToken cancellationToken) =>
            {
                await executor
                    .CancelDrawAsync(new StageId(stageId), new DrawId(drawId), cancellationToken)
                    .ConfigureAwait(false);
                return Results.NoContent();
            });

        app.MapPost(
            "/stages/{stageId:guid}/draws/{drawId:guid}/release-aligned-placements",
            async (Guid stageId, Guid drawId, UseCaseExecutor executor, CancellationToken cancellationToken) =>
            {
                var result = await executor
                    .ReleaseDrawAlignedPlacementsAsync(
                        new StageId(stageId),
                        new DrawId(drawId),
                        cancellationToken)
                    .ConfigureAwait(false);
                return Results.Ok(result);
            });

        app.MapPost(
            "/stages/{stageId:guid}/draws/{drawId:guid}/apply",
            async (
                Guid stageId,
                Guid drawId,
                UseCaseExecutor executor,
                CancellationToken cancellationToken) =>
            {
                await executor
                    .ApplyDrawAsync(new StageId(stageId), new DrawId(drawId), cancellationToken)
                    .ConfigureAwait(false);
                return Results.NoContent();
            });

        app.MapPost(
            "/stages/{stageId:guid}/draws/{drawId:guid}/redo",
            async (
                Guid stageId,
                Guid drawId,
                UseCaseExecutor executor,
                CancellationToken cancellationToken) =>
            {
                var result = await executor
                    .RedoDrawAsync(new StageId(stageId), new DrawId(drawId), cancellationToken)
                    .ConfigureAwait(false);
                return Results.Ok(result);
            });

        app.MapPost(
            "/stages/{stageId:guid}/draws",
            async (Guid stageId, CreateDrawRequest request, UseCaseExecutor executor, CancellationToken cancellationToken) =>
            {
                var kind = EndpointHttpHelpers.ParseDrawKind(request.Kind);
                var intent = EndpointHttpHelpers.ParseDrawInputsIntent(request.Intent);
                var summary = await executor
                    .CreateDrawAsync(new StageId(stageId), kind, intent, cancellationToken)
                    .ConfigureAwait(false);
                return Results.Created($"/stages/{stageId}/draws/{summary.DrawId}", summary);
            });

        app.MapPost(
            "/stages/{stageId:guid}/draws/{drawId:guid}/inputs",
            async (
                Guid stageId,
                Guid drawId,
                ConfigureDrawInputsRequest? request,
                UseCaseExecutor executor,
                CancellationToken cancellationToken) =>
            {
                var intent = EndpointHttpHelpers.ParseDrawInputsIntent(request?.Intent);
                var summary = await executor
                    .ConfigureDrawInputsAsync(
                        new StageId(stageId),
                        new DrawId(drawId),
                        intent,
                        cancellationToken)
                    .ConfigureAwait(false);
                return Results.Ok(summary);
            });

        app.MapPut(
            "/stages/{stageId:guid}/draws/{drawId:guid}/swiss-cases/{caseKey}",
            async (
                Guid stageId,
                Guid drawId,
                string caseKey,
                AssignSwissDrawCaseRequest request,
                UseCaseExecutor executor,
                CancellationToken cancellationToken) =>
            {
                if (request.EntryId == Guid.Empty)
                {
                    throw new ApplicationFailureException(
                        "entryId must be a non-empty guid when present.",
                        ApplicationErrorCodes.InvalidStructureIntent);
                }

                if (request.ExpectedEntryId == Guid.Empty)
                {
                    throw new ApplicationFailureException(
                        "expectedEntryId must be a non-empty guid when present.",
                        ApplicationErrorCodes.InvalidStructureIntent);
                }

                await executor
                    .AssignSwissDrawCaseAsync(
                        new StageId(stageId),
                        new DrawId(drawId),
                        caseKey,
                        request.EntryId is { } entry ? new EntryId(entry) : null,
                        request.ExpectedEntryId is { } expected ? new EntryId(expected) : null,
                        cancellationToken)
                    .ConfigureAwait(false);
                return Results.NoContent();
            });

        app.MapDelete(
            "/stages/{stageId:guid}/draws/{drawId:guid}/swiss-cases/{caseKey}",
            async (
                Guid stageId,
                Guid drawId,
                string caseKey,
                Guid? expectedEntryId,
                UseCaseExecutor executor,
                CancellationToken cancellationToken) =>
            {
                if (expectedEntryId == Guid.Empty)
                {
                    throw new ApplicationFailureException(
                        "expectedEntryId must be a non-empty guid when present.",
                        ApplicationErrorCodes.InvalidStructureIntent);
                }

                await executor
                    .ClearSwissDrawCaseAsync(
                        new StageId(stageId),
                        new DrawId(drawId),
                        caseKey,
                        expectedEntryId is { } expected ? new EntryId(expected) : null,
                        cancellationToken)
                    .ConfigureAwait(false);
                return Results.NoContent();
            });

        app.MapPost(
            "/stages/{stageId:guid}/draws/{drawId:guid}/generate",
            async (Guid stageId, Guid drawId, UseCaseExecutor executor, CancellationToken cancellationToken) =>
            {
                var result = await executor
                    .GenerateDrawAsync(new StageId(stageId), new DrawId(drawId), cancellationToken)
                    .ConfigureAwait(false);
                return Results.Ok(result);
            });

        app.MapPost(
            "/stages/{stageId:guid}/matches/materialize",
            async (Guid stageId, UseCaseExecutor executor, CancellationToken cancellationToken) =>
            {
                var result = await executor
                    .MaterializeMatchesAsync(new StageId(stageId), cancellationToken)
                    .ConfigureAwait(false);
                return Results.Ok(new MaterializeMatchesResponse(
                    result.CreatedMatches.Count,
                    [.. result.AttachedMatchIds.Select(id => id.Value)],
                    result.AlreadyComplete));
            });

        app.MapPost(
            "/stages/{stageId:guid}/swiss/generate-next-round",
            async (
                Guid stageId,
                GenerateNextRoundRequest? request,
                UseCaseExecutor executor,
                CancellationToken cancellationToken) =>
            {
                var result = await executor
                    .GenerateNextRoundAsync(
                        new StageId(stageId),
                        request?.PreviewFingerprint,
                        cancellationToken)
                    .ConfigureAwait(false);
                return Results.Ok(new GenerateNextRoundResponse(
                    result.RoundIndex,
                    result.CreatedMatches.Count,
                    [.. result.CreatedMatches.Select(match => match.Id.Value)],
                    result.ByeEntryId?.Value,
                    result.AlreadyComplete));
            });

        app.MapGet(
            "/stages/{stageId:guid}/swiss/next-round-preview",
            async (Guid stageId, UseCaseExecutor executor, CancellationToken cancellationToken) =>
            {
                var preview = await executor
                    .GetSwissNextRoundPreviewAsync(new StageId(stageId), cancellationToken)
                    .ConfigureAwait(false);
                return Results.Ok(preview);
            });

        app.MapPost(
            "/stages/{stageId:guid}/matches/materialize-from-slots",
            async (
                Guid stageId,
                MaterializeCupFromOccupiedSlotsRequest request,
                UseCaseExecutor executor,
                CancellationToken cancellationToken) =>
            {
                ArgumentNullException.ThrowIfNull(request);
                var result = await executor
                    .MaterializeCupFromOccupiedSlotsAsync(
                        new StageId(stageId),
                        request.PairKeys,
                        request.PlanEntireRound,
                        cancellationToken)
                    .ConfigureAwait(false);
                return Results.Ok(new MaterializeMatchesResponse(
                    result.CreatedMatches.Count,
                    [.. result.AttachedMatchIds.Select(id => id.Value)],
                    result.AlreadyComplete));
            });

        app.MapPost(
            "/stages/{stageId:guid}/matches/dematerialize",
            async (Guid stageId, UseCaseExecutor executor, CancellationToken cancellationToken) =>
            {
                var result = await executor
                    .DematerializePhaseAsync(new StageId(stageId), cancellationToken)
                    .ConfigureAwait(false);
                return Results.Ok(new DematerializePhaseResponse(
                    result.RemovedMatchCount,
                    result.RemovedRoundNumber));
            });

        app.MapPost(
            "/stages/{stageId:guid}/schedule/generate",
            async (
                Guid stageId,
                GenerateScheduleRequest request,
                UseCaseExecutor executor,
                CancellationToken cancellationToken) =>
            {
                var proposal = await executor
                    .GenerateScheduleAsync(
                        new StageId(stageId),
                        request.HorizonStart,
                        request.HorizonEnd,
                        request.GranularityMinutes,
                        request.TimeZoneId,
                        request.TargetMatchIds,
                        request.ResourceIds,
                        request.MatchDurationMinutes,
                        cancellationToken)
                    .ConfigureAwait(false);
                return Results.Ok(proposal);
            });

        app.MapPost(
            "/stages/{stageId:guid}/schedule/apply",
            async (
                Guid stageId,
                ApplyScheduleRequest request,
                UseCaseExecutor executor,
                CancellationToken cancellationToken) =>
            {
                await executor
                    .ApplyScheduleAsync(
                        new StageId(stageId),
                        request.Assignments,
                        request.TargetMatchIds,
                        cancellationToken)
                    .ConfigureAwait(false);
                return Results.NoContent();
            });
    }

    private static CascadeReplaceResponse ToCascadeReplaceResponse(CascadeReplaceResult result) =>
        new(
            result.VersionToken,
            [
                .. result.PlayedMatches
                    .Select(match => new CascadePlayedMatchDto(
                        match.MatchId,
                        match.StageId,
                        match.HomeEntryId,
                        match.AwayEntryId,
                        match.HomeName,
                        match.AwayName,
                        match.StageName,
                        match.LegIndex))
            ],
            [
                .. result.Replacements
                    .Select(row => new CascadeReplacementDto(
                        row.StageId,
                        row.Target,
                        row.SlotKey,
                        row.GroupId,
                        row.PreviousEntryId,
                        row.EntryId))
            ]);

    private static DefinitiveResolutionReleaseResponse ToDefinitiveResolutionReleaseResponse(
        DefinitiveResolutionReleaseResult result) =>
        new(
            result.VersionToken,
            [
                .. result.Releases
                    .Select(row => new DefinitiveResolutionReleaseRowDto(
                        row.StageId,
                        row.Target,
                        row.SlotKey,
                        row.GroupId,
                        row.EntryId,
                        row.EntryName,
                        row.StageName,
                        row.PlaceLabel,
                        row.PopulationRemoved,
                        row.SideEffect))
            ],
            [
                .. result.DetachedMatches
                    .Select(match => new ResolutionReleaseDetachedMatchDto(
                        match.MatchId,
                        match.StageId,
                        match.LegIndex,
                        match.Side,
                        match.HomeEntryId,
                        match.AwayEntryId,
                        match.HomeName,
                        match.AwayName))
            ],
            [
                .. result.Exclusions
                    .Select(row => new DefinitiveResolutionReleaseExclusionDto(
                        row.StageId,
                        row.Target,
                        row.SlotKey,
                        row.GroupId,
                        row.EntryId,
                        row.EntryName,
                        row.StageName,
                        row.PlaceLabel,
                        row.Code))
            ],
            [
                .. result.AffectedOccupants
                    .Select(occupant => new ResolutionReleaseAffectedOccupantDto(
                        occupant.StageId,
                        occupant.Target,
                        occupant.SlotKey,
                        occupant.GroupId,
                        occupant.EntryId,
                        occupant.StateBefore,
                        occupant.StateAfter,
                        occupant.EntryName,
                        occupant.StageName,
                        occupant.PlaceLabel))
            ]);

    private static ResolutionReleaseResponse ToResolutionReleaseResponse(ResolutionReleaseResult result) =>
        new(
            result.VersionToken,
            [
                .. result.Releases
                    .Select(row => new ResolutionReleaseRowDto(
                        row.StageId,
                        row.Target,
                        row.SlotKey,
                        row.GroupId,
                        row.EntryId,
                        row.EntryName))
            ],
            [
                .. result.DetachedMatches
                    .Select(match => new ResolutionReleaseDetachedMatchDto(
                        match.MatchId,
                        match.StageId,
                        match.LegIndex,
                        match.Side,
                        match.HomeEntryId,
                        match.AwayEntryId,
                        match.HomeName,
                        match.AwayName))
            ],
            [
                .. result.AffectedOccupants
                    .Select(occupant => new ResolutionReleaseAffectedOccupantDto(
                        occupant.StageId,
                        occupant.Target,
                        occupant.SlotKey,
                        occupant.GroupId,
                        occupant.EntryId,
                        occupant.StateBefore,
                        occupant.StateAfter,
                        occupant.EntryName,
                        occupant.StageName,
                        occupant.PlaceLabel))
            ]);

    private static TieFormat MapTieFormatRequest(ReplaceStageDefaultTieFormatRequest request)
    {
        var aggregate = request.NumberOfLegs == TieFormat.TwoLegs;
        return new TieFormat(
            request.NumberOfLegs,
            aggregate,
            request.HasAwayGoalsRule ? new AwayGoalsRule() : null,
            request.HasExtraTimeRule ? new ExtraTimeRule() : null,
            request.HasPenaltyShootoutRule ? new PenaltyShootoutRule() : null);
    }

    private static TieFormat MapTieFormatRequest(ApplyStageTieFormatRoundEditRequest request)
    {
        var aggregate = request.NumberOfLegs == TieFormat.TwoLegs;
        return new TieFormat(
            request.NumberOfLegs,
            aggregate,
            request.HasAwayGoalsRule ? new AwayGoalsRule() : null,
            request.HasExtraTimeRule ? new ExtraTimeRule() : null,
            request.HasPenaltyShootoutRule ? new PenaltyShootoutRule() : null);
    }

    private static IResult InvalidReleaseBody() =>
        Results.BadRequest(new { code = ApplicationErrorCodes.InvalidStructureIntent });

    private static async Task<AssignEntryToSlotRequest> ReadAssignEntryToSlotRequestAsync(
        HttpRequest httpRequest,
        CancellationToken cancellationToken)
    {
        var options = httpRequest.HttpContext.RequestServices
            .GetRequiredService<IOptions<Microsoft.AspNetCore.Http.Json.JsonOptions>>()
            .Value
            .SerializerOptions;
        try
        {
            var request = await httpRequest
                .ReadFromJsonAsync<AssignEntryToSlotRequest>(options, cancellationToken)
                .ConfigureAwait(false);
            return request ?? throw new ApplicationFailureException(
                "Slot assignment requires entryId and expectedEntryId.",
                ApplicationErrorCodes.InvalidStructureIntent);
        }
        catch (JsonException)
        {
            throw new ApplicationFailureException(
                "Slot assignment requires entryId and expectedEntryId.",
                ApplicationErrorCodes.InvalidStructureIntent);
        }
    }
}
