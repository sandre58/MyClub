// -----------------------------------------------------------------------
// <copyright file="StructureIntentCupResolver.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Competitions;

/// <summary>
/// Resolves cup structure intents from HTTP parameters (mono-round bracketSize or tree fields).
/// </summary>
public static class StructureIntentCupResolver
{
    /// <summary>
    /// Builds a cup intent from optional tree or legacy bracket size parameters.
    /// </summary>
    public static StructureIntent Resolve(
        string? stageName,
        int? bracketSize,
        int? firstRoundConfrontations,
        int? roundCount,
        bool? thirdPlace,
        int? competitionMaximumTeams = null)
    {
        if (firstRoundConfrontations is not null)
        {
            var confrontations = firstRoundConfrontations.Value;
            var maxRounds = CupShape.ComputeMaxCompetitiveRoundCount(confrontations);
            var competitiveRounds = roundCount ?? maxRounds;
            var third = thirdPlace ?? false;
            return StructureIntent.CupTree(
                confrontations,
                competitiveRounds,
                third,
                stageName,
                competitionMaximumTeams);
        }

        if (bracketSize is null)
        {
            throw new ApplicationFailureException(
                "Cup format requires BracketSize (power of two, 2–64) or firstRoundConfrontations.",
                ApplicationErrorCodes.InvalidStructureIntent);
        }

        return StructureIntent.Cup(bracketSize.Value, stageName, competitionMaximumTeams);
    }
}
