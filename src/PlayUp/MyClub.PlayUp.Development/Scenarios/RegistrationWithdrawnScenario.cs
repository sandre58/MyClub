// -----------------------------------------------------------------------
// <copyright file="RegistrationWithdrawnScenario.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Development.Pipeline;
using MyClub.PlayUp.Development.Recipes;
using MyClub.PlayUp.Development.Runtime;

namespace MyClub.PlayUp.Development.Scenarios;

/// <summary>
/// Full roster then one withdrawal — active count below EntryRules minimum.
/// </summary>
public sealed class RegistrationWithdrawnScenario : IScenario
{
    /// <summary>Competition display name.</summary>
    public const string CompetitionName = "Championnat — forfait";

    /// <inheritdoc />
    public string Id => "registration-withdrawn";

    /// <inheritdoc />
    public string Name => "Registration withdrawn";

    /// <inheritdoc />
    public string Description => "Championship Running mid-results then 1 withdrawn (forfait) — operational problem.";

    /// <inheritdoc />
    public ScenarioCategory Category => ScenarioCategory.Operational;

    /// <inheritdoc />
    public bool AcceptsProgress => false;

    /// <inheritdoc />
    public CompetitionRecipe? Recipe => null;

    /// <inheritdoc />
    public async Task ExecuteAsync(ScenarioContext context, CancellationToken cancellationToken = default)
    {
        var seed = await CompetitionSeed.CreateReadyAsync(
                context,
                CompetitionName,
                teamCount: 8,
                StructureIntent.Championship("Championnat"),
                cancellationToken)
            .ConfigureAwait(false);
        await seed.StartAsync(cancellationToken).ConfigureAwait(false);
        await seed.PlayPercentAsync(50, cancellationToken).ConfigureAwait(false);
        await seed.WithdrawEntryAsync(registrationIndex: 0, cancellationToken).ConfigureAwait(false);
    }
}
