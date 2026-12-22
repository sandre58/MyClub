// -----------------------------------------------------------------------
// <copyright file="HostDrawsLoader.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using Microsoft.Extensions.DependencyInjection;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Host.Tests;

/// <summary>
/// Reloads the persisted draws of a stage in a fresh DI scope.
/// </summary>
internal static class HostDrawsLoader
{
    public static Task<StageDraws> LoadDrawsAsync(this PlayUpWebApplicationFactory factory, Guid stageId) =>
        factory.LoadDrawsAsync(new StageId(stageId));

    public static async Task<StageDraws> LoadDrawsAsync(this PlayUpWebApplicationFactory factory, StageId stageId)
    {
        using var scope = factory.Services.CreateScope();
        var stages = scope.ServiceProvider.GetRequiredService<IStageRepository>();
        return await stages.FindDrawsForUpdateAsync(stageId) ?? new StageDraws(stageId);
    }
}
