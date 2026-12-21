// -----------------------------------------------------------------------
// <copyright file="Ligue1Template.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Development.Pipeline;
using MyClub.PlayUp.Development.Recipes;
using MyClub.PlayUp.Development.Runtime;
using MyClub.PlayUp.Domain.Common;

namespace MyClub.PlayUp.Development.Templates;

/// <summary>
/// Ligue 1 inspired championship — Double RR / PairMirror capacity demonstrator (not a real calendar).
/// </summary>
public sealed class Ligue1Template : ICompetitionTemplate
{
    /// <inheritdoc />
    public string Id => "ligue-1";

    /// <inheritdoc />
    public string Name => "Ligue 1";

    /// <inheritdoc />
    public string Description =>
        "Championship · 18 clubs (JSON) · DoubleRoundRobin / 34 matchdays (PairMirror) — capacity demo, not a real Ligue 1 calendar.";

    /// <inheritdoc />
    public CompetitionRecipe Recipe { get; } = new()
    {
        DisplayName = "Ligue 1",
        Format = RecipeFormat.Championship,
        TeamCount = 18,
        MatchGenerationFormat = MatchGenerationFormat.DoubleRoundRobin,
        StageName = "Championnat",
        TeamNames = TeamNameSource.Dataset,
        DatasetCompetitionKey = "ligue-1"
    };

    /// <inheritdoc />
    public async Task ExecuteAsync(ScenarioContext context, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        var seed = await CompetitionSeed.CreateFromRecipeAsync(context, Recipe, cancellationToken)
            .ConfigureAwait(false);
        await seed.PrepareAsync(cancellationToken).ConfigureAwait(false);
        await seed.ScheduleKickoffsAsync(cancellationToken).ConfigureAwait(false);
        await seed.StartAsync(cancellationToken).ConfigureAwait(false);
        await seed.ApplyProgressAsync(context.Progress, cancellationToken).ConfigureAwait(false);
    }
}
