// -----------------------------------------------------------------------
// <copyright file="EndpointHttpHelpers.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application;
using MyClub.PlayUp.Application.Pipeline;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Host.Contracts;

namespace MyClub.PlayUp.Host.Endpoints;

internal static class EndpointHttpHelpers
{
    internal static async Task<int> GetCompetitionMaximumTeamsAsync(
        Guid competitionId,
        UseCaseExecutor executor,
        CancellationToken cancellationToken)
    {
        var view = await executor
            .GetStructureViewAsync(new CompetitionId(competitionId), cancellationToken)
            .ConfigureAwait(false);
        return view.Regulation.MaximumTeams;
    }

    internal static async Task<IResult> ConfigureStructureHttpAsync(
        Guid competitionId,
        ConfigureStructureRequest request,
        UseCaseExecutor executor,
        CancellationToken cancellationToken)
    {
        var maximumTeams = await GetCompetitionMaximumTeamsAsync(competitionId, executor, cancellationToken)
            .ConfigureAwait(false);
        var intent = StructureRequestMapper.ToStructureIntent(request, maximumTeams);
        var (result, view) = await executor
            .ConfigureStructureAsync(new CompetitionId(competitionId), intent, cancellationToken)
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
                result.RebuildImpact.ClearedSwissSettings);
        return Results.Ok(new ConfigureStructureResponse(result.StageCreated, impact, view));
    }

    internal static CompletionMode ParseCompletionMode(string mode) => mode.Equals("Normal", StringComparison.OrdinalIgnoreCase) ? CompletionMode.Normal : mode.Equals("Administrative", StringComparison.OrdinalIgnoreCase) ? CompletionMode.Administrative : mode.Equals("Abandoned", StringComparison.OrdinalIgnoreCase) ? CompletionMode.Abandoned : throw new ApplicationFailureException($"Unknown completion mode '{mode}'. Expected Normal, Administrative, or Abandoned.", ApplicationErrorCodes.InvalidCompletionMode);

    internal static DrawResolutionKind ParseDrawKind(string kind)
    {
        if (kind.Equals("Slot", StringComparison.OrdinalIgnoreCase))
        {
            return DrawResolutionKind.Slot;
        }

        if (kind.Equals("Group", StringComparison.OrdinalIgnoreCase)
            || kind.Equals("Groups", StringComparison.OrdinalIgnoreCase))
        {
            return DrawResolutionKind.Group;
        }

        if (kind.Equals("Swiss", StringComparison.OrdinalIgnoreCase))
        {
            return DrawResolutionKind.Swiss;
        }

        throw new ApplicationFailureException(
            $"Unknown draw kind '{kind}'. Expected Slot, Group, or Swiss.",
            ApplicationErrorCodes.DrawKindNotSupported);
    }

    internal static DrawInputsIntent ParseDrawInputsIntent(string? intent)
    {
        if (string.IsNullOrWhiteSpace(intent) || intent.Equals("Default", StringComparison.OrdinalIgnoreCase))
        {
            return DrawInputsIntent.Default;
        }

        if (intent.Equals("Rerun", StringComparison.OrdinalIgnoreCase))
        {
            return DrawInputsIntent.Rerun;
        }

        if (intent.Equals("Partial", StringComparison.OrdinalIgnoreCase))
        {
            return DrawInputsIntent.Partial;
        }

        throw new BadHttpRequestException(
            $"Unknown draw inputs intent '{intent}'. Expected Default, Rerun, or Partial.");
    }
}
