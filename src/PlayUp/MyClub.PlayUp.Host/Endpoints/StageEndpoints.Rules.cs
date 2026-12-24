// -----------------------------------------------------------------------
// <copyright file="StageEndpoints.Rules.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Http.Json;
using Microsoft.Extensions.Options;
using MyClub.PlayUp.Application;
using MyClub.PlayUp.Application.Pipeline;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Host.Contracts;
using MyClub.PlayUp.Host.Mapping;

namespace MyClub.PlayUp.Host.Endpoints;

/// <content>
/// Stage regulation and rule replacement routes.
/// </content>
internal static partial class StageEndpoints
{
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
                if (!Enum.TryParse<MatchGenerationFormat>(request.Format, true, out var format)
                    || !Enum.IsDefined(format))
                {
                    throw InvalidRequestBody();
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
                    .ReplaceStageSwissSettingsAsync(
                        new StageId(stageId),
                        request.RoundCount,
                        request.TeamCount,
                        cancellationToken)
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
                RequestElements.EnsureNoNull(request.Intents);
                if (request.Intents is { Count: > 0 })
                {
                    IReadOnlyList<ProgressionIntentSpec> intents =
                    [
                        .. request.Intents.Select(intent =>
                        {
                            var destinationGroupIds = intent.DestinationGroupIds is { Count: > 0 }
                                ? intent.DestinationGroupIds.Select(id => new GroupId(id)).ToArray()
                                : null;
                            return new ProgressionIntentSpec(
                                intent.IntentId,
                                intent.Order,
                                new RoundId(intent.RoundId),
                                intent.Outcome,
                                new StageId(intent.DestinationStageId),
                                intent.DestinationSlotKeys is { Count: > 0 } ? intent.DestinationSlotKeys : null,
                                DestinationGroupIds: destinationGroupIds,
                                DestinationForm: intent.DestinationForm);
                        })
                    ];
                    await executor
                        .ReplaceStageProgressionIntentsAsync(new StageId(stageId), intents, cancellationToken)
                        .ConfigureAwait(false);
                    return Results.NoContent();
                }

                await executor
                    .ReplaceStageProgressionRulesAsync(new StageId(stageId), null, cancellationToken)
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
                RequestElements.EnsureNoNull(request.Intents);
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
                    .ReplaceStageQualificationIntentsAsync(new StageId(stageId), null, cancellationToken)
                    .ConfigureAwait(false);
                return Results.NoContent();
            });

        app.MapPut(
            "/stages/{stageId:guid}/final-ranking-rules",
            async (
                Guid stageId,
                ReplaceStageFinalRankingRulesRequest request,
                UseCaseExecutor executor,
                CancellationToken cancellationToken) =>
            {
                ArgumentNullException.ThrowIfNull(request);
                RulesReplaceBodyGuard.EnsureListOrClear(request.Clear, request.Paths?.Count);
                RequestElements.EnsureNoNull(request.Paths);
                IReadOnlyList<FinalRankingPathSpec>? paths = null;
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
                                        "Final ranking path requires SourcePairKey.",
                                        ApplicationErrorCodes.InvalidStructureIntent)
                                    : new FinalRankingPathSpec(pairKey, path.Outcome, path.Rank);
                            })
                    ];
                }

                await executor
                    .ReplaceStageFinalRankingRulesAsync(new StageId(stageId), paths, cancellationToken)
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

                await executor
                    .ReplaceStageStandingRulesAsync(
                        new StageId(stageId),
                        existing => StructureRequestMapper.ToStageStandingRules(request, existing),
                        cancellationToken)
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

                    // Constraints omitted from the write contract — Application preserves
                    // any existing constraints on replace (see ReplaceStageDrawRules).
                    drawRules = StructureRequestMapper.ToDrawRules(
                        request.Mode.Value,
                        request.NumberOfSeeds,
                        request.NumberOfPots);
                }

                await executor
                    .ReplaceStageDrawRulesAsync(new StageId(stageId), drawRules, cancellationToken)
                    .ConfigureAwait(false);
                return Results.NoContent();
            });

        app.MapPut(
            "/stages/{stageId:guid}/manual-entries",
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
                    .ReplaceStageManualEntriesAsync(new StageId(stageId), entryIds, cancellationToken)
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
                    tieFormat = StructureRequestMapper.ToTieFormat(
                        request.NumberOfLegs,
                        request.HasAwayGoalsRule,
                        request.HasExtraTimeRule,
                        request.HasPenaltyShootoutRule);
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
                    tieFormat = StructureRequestMapper.ToTieFormat(
                        request.NumberOfLegs,
                        request.HasAwayGoalsRule,
                        request.HasExtraTimeRule,
                        request.HasPenaltyShootoutRule);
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
                            detail: "replaceDefault requires a default payload or explicit clear.",
                            statusCode: StatusCodes.Status400BadRequest,
                            title: "Bad Request",
                            extensions: new Dictionary<string, object?>
                            {
                                ["code"] = ApplicationErrorCodes.TieFormatRequired
                            });
                    }

                    defaultTieFormat = defaultRequest.Clear ? null : MapTieFormatRequest(defaultRequest);
                }

                RequestElements.EnsureNoNull(request.RoundEdits);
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
}
