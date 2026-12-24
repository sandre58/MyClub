// -----------------------------------------------------------------------
// <copyright file="StageEndpoints.DrawAndSchedule.cs" company="Stéphane ANDRE">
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

namespace MyClub.PlayUp.Host.Endpoints;

/// <content>
/// Draws, match materialization, and scheduling routes.
/// </content>
internal static partial class StageEndpoints
{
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
            async (
                Guid stageId,
                CreateDrawRequest request,
                UseCaseExecutor executor,
                CancellationToken cancellationToken) =>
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
                RequestElements.EnsureNoNull(request.Assignments);
                await executor
                    .ApplyScheduleAsync(
                        new StageId(stageId),
                        request.Assignments,
                        request.TargetMatchIds,
                        request.MatchDurationMinutes,
                        cancellationToken)
                    .ConfigureAwait(false);
                return Results.NoContent();
            });
    }
}
