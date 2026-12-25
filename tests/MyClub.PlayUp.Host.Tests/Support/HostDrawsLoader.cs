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
    extension(PlayUpWebApplicationFactory factory)
    {
        public Task<StageDraws> LoadDrawsAsync(Guid stageId) =>
            factory.LoadDrawsAsync(new StageId(stageId));

        public async Task<StageDraws> LoadDrawsAsync(StageId stageId)
        {
            using var scope = factory.Services.CreateScope();
            var stageDrawsRepository = scope.ServiceProvider.GetRequiredService<IStageDrawsRepository>();
            return await stageDrawsRepository.FindDrawsForUpdateAsync(stageId) ?? new StageDraws(stageId);
        }
    }
}
