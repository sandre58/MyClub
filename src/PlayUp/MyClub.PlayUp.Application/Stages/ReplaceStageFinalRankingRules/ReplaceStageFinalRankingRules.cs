// -----------------------------------------------------------------------
// <copyright file="ReplaceStageFinalRankingRules.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Stages;

/// <summary>
/// Application use case: replace FinalRankingRules on a Stage (thin authoring — configuration only).
/// </summary>
public static class ReplaceStageFinalRankingRules
{
    /// <summary>
    /// Replaces placement award paths on the stage (null/empty clears rules).
    /// </summary>
    public static void Execute(
        Stage stage,
        IReadOnlyList<FinalRankingPathSpec>? paths,
        IClock clock,
        IReadOnlyList<Match>? stageMatches = null)
    {
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(clock);
        var matches = stageMatches ?? [];
        StructureOperationalExitEditGuard.Ensure(stage, matches, "Placement award rules");

        if (paths is null || paths.Count == 0)
        {
            stage.ReplaceFinalRankingRules(null, clock);
            return;
        }

        var domainPaths = new List<FinalRankingPath>(paths.Count);
        foreach (var spec in paths)
        {
            ArgumentNullException.ThrowIfNull(spec);
            if (!Enum.IsDefined(spec.Outcome))
            {
                throw new ApplicationFailureException(
                    $"Unknown placement award outcome '{spec.Outcome}'.",
                    ApplicationErrorCodes.InvalidStructureIntent);
            }

            if (string.IsNullOrWhiteSpace(spec.SourcePairKey))
            {
                throw new ApplicationFailureException(
                    "Placement award path requires SourcePairKey.",
                    ApplicationErrorCodes.InvalidStructureIntent);
            }

            domainPaths.Add(
                RequestedRuleValue.Build(() => new FinalRankingPath(spec.SourcePairKey, spec.Outcome, spec.Rank)));
        }

        var rules = RequestedRuleValue.Build(() => new FinalRankingRules(domainPaths));
        stage.ReplaceFinalRankingRules(rules, clock);
    }
}

/// <summary>
/// Application DTO for one placement award path (not a Domain VO).
/// </summary>
/// <param name="SourcePairKey">Structural source key (Cup = BracketPair.PairKey).</param>
/// <param name="Outcome">Winner or Loser.</param>
/// <param name="Rank">1-based final competition rank.</param>
public sealed record FinalRankingPathSpec(
    string SourcePairKey,
    ProgressionOutcome Outcome,
    int Rank);
