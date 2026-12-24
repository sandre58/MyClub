// -----------------------------------------------------------------------
// <copyright file="EndpointHttpHelpers.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Pipeline;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Host.Contracts;
using MyClub.PlayUp.Host.Mapping;

namespace MyClub.PlayUp.Host.Endpoints;

internal static class EndpointHttpHelpers
{
    internal static async Task<IResult> ConfigureStructureHttpAsync(
        Guid competitionId,
        ConfigureStructureRequest request,
        UseCaseExecutor executor,
        CancellationToken cancellationToken)
    {
        var (result, view) = await executor
            .ConfigureStructureAsync(
                new CompetitionId(competitionId),
                maximumTeams => StructureRequestMapper.ToStructureIntent(request, maximumTeams),
                cancellationToken)
            .ConfigureAwait(false);
        var impact = result.RebuildImpact is null
            ? null
            : new StructureRebuildImpactDto(
                result.RebuildImpact.ClearedMatchdays,
                result.RebuildImpact.ClearedGroups,
                result.RebuildImpact.ClearedRounds,
                result.RebuildImpact.ClearedSlots,
                result.RebuildImpact.ClearedDirectAssignments,
                result.RebuildImpact.ClearedCompositionEntries,
                result.RebuildImpact.ClearedDrawRules,
                result.RebuildImpact.ClearedSwissSettings,
                result.RebuildImpact.RemovedQualificationPaths,
                result.RebuildImpact.RemovedProgressionPaths);
        return Results.Ok(new ConfigureStructureResponse(result.StageCreated, impact, view));
    }
}
