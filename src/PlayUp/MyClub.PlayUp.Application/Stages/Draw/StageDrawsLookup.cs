// -----------------------------------------------------------------------
// <copyright file="StageDrawsLookup.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Stages;

/// <summary>
/// Lookup in draws loaded for several stages.
/// </summary>
public static class StageDrawsLookup
{
    /// <summary>
    /// Gets the draws of a stage. A stage absent from the dictionary has no draw: an empty instance is returned,
    /// which is not tracked by any unit of work.
    /// </summary>
    /// <param name="drawsByStage">Draws keyed by stage identity.</param>
    /// <param name="stageId">The stage identity.</param>
    /// <returns>The draws of the stage.</returns>
    public static StageDraws For(this IReadOnlyDictionary<StageId, StageDraws> drawsByStage, StageId stageId)
    {
        ArgumentNullException.ThrowIfNull(drawsByStage);
        return drawsByStage.TryGetValue(stageId, out var draws) ? draws : new StageDraws(stageId);
    }
}
