// -----------------------------------------------------------------------
// <copyright file="BracketPairSlotFeed.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Rules;

namespace MyClub.PlayUp.Domain.Stages;

/// <summary>
/// Structural feed from a prior confrontation outcome into a cup place (intra-phase tree link).
/// </summary>
public sealed record BracketPairSlotFeed(string SourcePairKey, ProgressionOutcome Outcome)
{
    /// <summary>
    /// Validates and builds a feed from a confrontation outcome.
    /// </summary>
    public static BracketPairSlotFeed FromConfrontation(string sourcePairKey, ProgressionOutcome outcome) =>
        outcome is not (ProgressionOutcome.Winner or ProgressionOutcome.Loser)
            ? throw new DomainException(
                "Bracket pair slot feeds only support Winner or Loser outcomes.",
                StageErrorCodes.InvalidConfiguration)
            : new BracketPairSlotFeed(
                BracketPair.NormalizePairKey(sourcePairKey),
                outcome);
}
