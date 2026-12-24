// -----------------------------------------------------------------------
// <copyright file="StageEndpoints.ReadAndLifecycle.cs" company="Stéphane ANDRE">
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
/// Stage reads and lifecycle transitions.
/// </content>
internal static partial class StageEndpoints
{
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
}
