// -----------------------------------------------------------------------
// <copyright file="DevelopmentDraws.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using Microsoft.Extensions.DependencyInjection;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Development.Tests;

/// <summary>
/// Loads the persisted draws of stages from a DI scope.
/// </summary>
internal static class DevelopmentDraws
{
    public static Task<IReadOnlyDictionary<StageId, StageDraws>> LoadDrawsAsync(
        this IServiceScope scope,
        IEnumerable<Stage> stages) =>
        scope.ServiceProvider.GetRequiredService<IStageDrawsRepository>()
            .GetDrawsForUpdateAsync([.. stages.Select(stage => stage.Id)]);
}
