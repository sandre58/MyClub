// -----------------------------------------------------------------------
// <copyright file="StageEndpoints.Structure.cs" company="Stéphane ANDRE">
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
/// Structure mutations: rounds, slots, groups, cup shape.
/// </content>
internal static partial class StageEndpoints
{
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
                    .AddStageSlotAsync(new StageId(stageId), ToSlotKey(request.SlotKey), cancellationToken)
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
                if (HasBody(httpRequest) && !httpRequest.HasJsonContentType())
                {
                    return Results.Problem(statusCode: StatusCodes.Status415UnsupportedMediaType);
                }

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
                        ToSlotKey(slotKey),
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
                        ToSlotKey(slotKey),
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
                    .AddStageGroupAsync(new StageId(stageId), request?.Name, request?.Capacity, cancellationToken)
                    .ConfigureAwait(false);
                return Results.Created(
                    $"/stages/{stageId}/groups/{group.Id.Value}",
                    new AddStageGroupResponse(group.Id.Value, group.Name, group.Capacity));
            });

        app.MapPut(
            "/stages/{stageId:guid}/groups/{groupId:guid}/capacity",
            async (
                Guid stageId,
                Guid groupId,
                SetGroupCapacityRequest request,
                UseCaseExecutor executor,
                CancellationToken cancellationToken) =>
            {
                await executor
                    .SetGroupCapacityAsync(
                        new StageId(stageId),
                        new GroupId(groupId),
                        request.Capacity,
                        cancellationToken)
                    .ConfigureAwait(false);
                return Results.NoContent();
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
                    throw InvalidRequestBody();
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
                    throw InvalidRequestBody();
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
                                                                         && (expected.Count >
                                                                             SetGroupEntries.MaxBatchSize
                                                                             || expected.Any(id => id == Guid.Empty)
                                                                             || expected.Distinct().Count() !=
                                                                             expected.Count)))
                {
                    throw InvalidRequestBody();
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
}
