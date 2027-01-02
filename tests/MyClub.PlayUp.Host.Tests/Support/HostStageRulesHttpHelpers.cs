// -----------------------------------------------------------------------
// <copyright file="HostStageRulesHttpHelpers.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using MyClub.PlayUp.Application;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Host.Tests.Support;

/// <summary>
/// Versions of the stored stage rules, as a replace request must send them back.
/// </summary>
internal static class HostStageRulesHttpHelpers
{
    public static async Task<string> QualificationVersionAsync(PlayUpWebApplicationFactory factory, Guid stageId) =>
        ContentVersion.Of((await LoadAsync(factory, stageId))?.Regulation.QualificationRules);

    public static async Task<string> ProgressionVersionAsync(PlayUpWebApplicationFactory factory, Guid stageId) =>
        ContentVersion.Of((await LoadAsync(factory, stageId))?.Regulation.ProgressionRules);

    public static async Task<string> FinalRankingVersionAsync(PlayUpWebApplicationFactory factory, Guid stageId) =>
        ContentVersion.Of((await LoadAsync(factory, stageId))?.Regulation.FinalRankingRules);

    public static async Task<StructureStageHubSummaryDto> ReadStageAsync(HttpClient client, Guid competitionId, Guid stageId)
    {
        var view = await client.GetFromJsonAsync<StructureViewDto>(
            $"/api/competitions/{competitionId}/structure",
            HostJson.Options);
        return view!.Stages.Single(stage => stage.StageId == stageId);
    }

    private static async Task<Stage?> LoadAsync(PlayUpWebApplicationFactory factory, Guid stageId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var stages = scope.ServiceProvider.GetRequiredService<IStageRepository>();
        return await stages.GetByIdForUpdateAsync(new StageId(stageId), CancellationToken.None);
    }
}
