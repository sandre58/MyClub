// -----------------------------------------------------------------------
// <copyright file="EntryRoundShape.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

namespace MyClub.PlayUp.Domain.Stages;

/// <summary>
/// Entry-round confrontations a stage already stores, plus the Swiss bye case when N is odd.
/// </summary>
/// <param name="Pairs">Pairs P1–Pk. Empty when the stage has no entry round.</param>
/// <param name="OrphanSlotKey">Last case SN when a Swiss team count is odd; otherwise null.</param>
public sealed record EntryRoundShape(IReadOnlyList<BracketPair> Pairs, string? OrphanSlotKey)
{
    /// <summary>
    /// Cup keeps the canonical classifier. Swiss reads stored pairs and treats SN as the bye case.
    /// </summary>
    public static EntryRoundShape For(Stage stage)
    {
        ArgumentNullException.ThrowIfNull(stage);
        if (!stage.IsSwiss)
        {
            return new EntryRoundShape(CupBracketTopologyClassifier.ExpectedCanonicalPairs(stage), null);
        }

        var teamCount = stage.SwissSettings?.TeamCount;
        if (teamCount is null)
        {
            return new EntryRoundShape([], null);
        }

        var expected = CupBracketTopologyClassifier.ExpectedCanonicalPairs(stage);
        var pairs = expected.Count > 0
            ? expected
            : stage.BracketPairs.Where(pair => !pair.IsThirdPlace && pair.RoundNumber == 1).ToArray();
        var orphan = teamCount.Value % 2 == 1 ? SwissEntryRound.SlotKey(teamCount.Value) : null;
        return new EntryRoundShape(pairs, orphan);
    }
}
