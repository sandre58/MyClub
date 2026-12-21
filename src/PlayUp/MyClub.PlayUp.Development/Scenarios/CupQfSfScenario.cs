// -----------------------------------------------------------------------
// <copyright file="CupQfSfScenario.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Development.Pipeline;
using MyClub.PlayUp.Development.Recipes;
using MyClub.PlayUp.Development.Runtime;
using MyClub.PlayUp.Domain.Common;

namespace MyClub.PlayUp.Development.Scenarios;

/// <summary>
/// Multi-stage Cup capacity demo: QF finished → SF slots occupied (Overview from-slots).
/// </summary>
public sealed class CupQfSfScenario : IScenario
{
    /// <inheritdoc />
    public string Id => "cup-qf-sf";

    /// <inheritdoc />
    public string Name => "Cup QF → SF";

    /// <inheritdoc />
    public string Description =>
        "8 teams · QF DrawRules + Slot draw applied · Prog Auto Place winners → SF slots (WhoFeeds) — materialize-from-slots left for Overview/Stage UI.";

    /// <inheritdoc />
    public ScenarioCategory Category => ScenarioCategory.Operational;

    /// <inheritdoc />
    public bool AcceptsProgress => false;

    /// <inheritdoc />
    public CompetitionRecipe? Recipe => null;

    /// <inheritdoc />
    public async Task ExecuteAsync(ScenarioContext context, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        _ = await BuildQuarterFinalsPlayedAsync(context, "Coupe QF → SF", cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// 8 teams: QF (single leg, product Slot draw) → SF stage fed by QF winners; QF fully played and
    /// progressions applied, so the SF places are occupied and the SF stage is still Draft.
    /// </summary>
    /// <param name="context">Scenario context.</param>
    /// <param name="name">Competition display name.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The seed (focus on the QF stage) and the SF stage identity.</returns>
    internal static async Task<(CompetitionSeed Seed, StageId Semi)> BuildQuarterFinalsPlayedAsync(
        ScenarioContext context,
        string name,
        CancellationToken cancellationToken)
    {
        var seed = await CompetitionSeed.CreateAsync(context, name, cancellationToken).ConfigureAwait(false);
        await seed.AddTeamsAsync(8, cancellationToken).ConfigureAwait(false);
        await seed.AddRostersAsync(cancellationToken).ConfigureAwait(false);
        await seed.ConfigureAsync(StructureIntent.Cup(8, "Quart de finale"), cancellationToken).ConfigureAwait(false);
        await seed.UseSingleLegAsync(cancellationToken).ConfigureAwait(false);
        await seed.AssignAllEntriesAsync(cancellationToken).ConfigureAwait(false);
        var semi = await seed.AddStageAsync(StructureIntent.Cup(4, "Demi-finale"), cancellationToken)
            .ConfigureAwait(false);
        await seed.SendWinnersToAsync(semi, cancellationToken).ConfigureAwait(false);
        await seed.PrepareAsync(cancellationToken).ConfigureAwait(false);
        await seed.StartAsync(cancellationToken).ConfigureAwait(false);
        await seed.PlayPercentAsync(100, cancellationToken).ConfigureAwait(false);
        await seed.ApplyProgressionsAsync(cancellationToken).ConfigureAwait(false);
        return (seed, semi);
    }
}
