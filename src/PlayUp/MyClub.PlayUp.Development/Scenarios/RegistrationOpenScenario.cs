// -----------------------------------------------------------------------
// <copyright file="RegistrationOpenScenario.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Development.Pipeline;
using MyClub.PlayUp.Development.Recipes;
using MyClub.PlayUp.Development.Runtime;
using MyClub.PlayUp.Domain.Rules;

namespace MyClub.PlayUp.Development.Scenarios;

/// <summary>
/// Championship intended for 16 teams with only 3 registered entries.
/// </summary>
public sealed class RegistrationOpenScenario : IScenario
{
    /// <inheritdoc />
    public string Id => "registration-open";

    /// <inheritdoc />
    public string Name => "Registration open";

    /// <inheritdoc />
    public string Description => "Partial registration (3/16) during construction.";

    /// <inheritdoc />
    public ScenarioCategory Category => ScenarioCategory.Construction;

    /// <inheritdoc />
    public bool AcceptsProgress => false;

    /// <inheritdoc />
    public CompetitionRecipe? Recipe { get; } = new()
    {
        DisplayName = "Inscriptions en cours",
        Format = RecipeFormat.Championship,
        TeamCount = 16
    };

    /// <inheritdoc />
    public async Task ExecuteAsync(ScenarioContext context, CancellationToken cancellationToken = default)
    {
        var seed = await CompetitionSeed.CreateAsync(context, Recipe!.DisplayName, cancellationToken)
            .ConfigureAwait(false);
        await seed.ReplaceRegulationAsync(
                current => new Regulation(
                    new EntryRules(minimumTeams: Recipe.TeamCount, maximumTeams: Recipe.TeamCount),
                    current.MatchRules,
                    current.StandingRules,
                    current.DisciplinaryRules),
                cancellationToken)
            .ConfigureAwait(false);
        await seed.AddTeamsAsync(3, cancellationToken).ConfigureAwait(false);
        await seed.AddRostersAsync(cancellationToken).ConfigureAwait(false);
    }
}
