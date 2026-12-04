// -----------------------------------------------------------------------
// <copyright file="CupFormFeedPath.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Rules;

namespace MyClub.PlayUp.Domain.Stages;

/// <summary>
/// Parsed cup form-feed provenance: intra-phase tree slot feeds.
/// </summary>
/// <param name="SourceStageId">Stage that owns the source confrontation.</param>
/// <param name="SourcePairKey">Normalized bracket pair key.</param>
/// <param name="Outcome">Winner or loser taken from the source fixture.</param>
/// <param name="DestinationSlotKey">Downstream slot key fed by the tree link.</param>
public readonly record struct CupFormFeedPathDetails(
    Guid SourceStageId,
    string SourcePairKey,
    ProgressionOutcome Outcome,
    string DestinationSlotKey);

/// <summary>
/// Parses persisted <see cref="ResolutionPathIdentifier.ForCupFormFeed"/> identifiers.
/// </summary>
public static class CupFormFeedPath
{
    /// <summary>
    /// Reads <c>C|{stage}|{pair}|{outcome}|{slot}</c>.
    /// </summary>
    public static bool TryParse(string sourcePathId, out CupFormFeedPathDetails parsed)
    {
        parsed = default;
        if (string.IsNullOrEmpty(sourcePathId)
            || sourcePathId.Length < 3
            || sourcePathId[0] != 'C'
            || sourcePathId[1] != '|')
        {
            return false;
        }

        var segments = sourcePathId.Split('|');
        if (segments.Length != 5)
        {
            return false;
        }

        if (!Guid.TryParseExact(segments[1], "N", out var stageId))
        {
            return false;
        }

        if (!Enum.TryParse(segments[3], ignoreCase: false, out ProgressionOutcome outcome)
            || outcome is not (ProgressionOutcome.Winner or ProgressionOutcome.Loser))
        {
            return false;
        }

        var pairKey = BracketPair.NormalizePairKey(segments[2]);
        var slotKey = Slot.NormalizeKey(segments[4]);
        parsed = new CupFormFeedPathDetails(stageId, pairKey, outcome, slotKey);
        return true;
    }
}
