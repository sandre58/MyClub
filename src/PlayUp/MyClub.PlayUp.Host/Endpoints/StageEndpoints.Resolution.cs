// -----------------------------------------------------------------------
// <copyright file="StageEndpoints.Resolution.cs" company="Stéphane ANDRE">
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
/// Progression, cascade replace, and resolution release routes.
/// </content>
internal static partial class StageEndpoints
{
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
                return Results.Ok(StageEndpointResponseMapper.ToCascadeReplaceResponse(result));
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
                return Results.Ok(StageEndpointResponseMapper.ToCascadeReplaceResponse(result));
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
                return Results.Ok(StageEndpointResponseMapper.ToResolutionReleaseResponse(result));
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
                return Results.Ok(StageEndpointResponseMapper.ToResolutionReleaseResponse(result));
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
                return Results.Ok(StageEndpointResponseMapper.ToDefinitiveResolutionReleaseResponse(result));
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
                    throw InvalidRequestBody();
                }

                RequestElements.EnsureNoNull(request.Places);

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
                return Results.Ok(StageEndpointResponseMapper.ToDefinitiveResolutionReleaseResponse(result));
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
                return Results.Ok(StageEndpointResponseMapper.ToDefinitiveResolutionReleaseResponse(result));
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
                    throw InvalidRequestBody();
                }

                RequestElements.EnsureNoNull(request.Places);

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
                return Results.Ok(StageEndpointResponseMapper.ToDefinitiveResolutionReleaseResponse(result));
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
}
