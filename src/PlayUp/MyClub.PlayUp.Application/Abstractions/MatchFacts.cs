// -----------------------------------------------------------------------
// <copyright file="MatchFacts.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Matches;

namespace MyClub.PlayUp.Application.Abstractions;

/// <summary>
/// What the calculators need to know about a match, whichever way it was loaded.
/// </summary>
/// <param name="Id">Match identity.</param>
/// <param name="StageId">Owning stage.</param>
/// <param name="Status">Lifecycle status.</param>
/// <param name="HomeEntryId">Home entry when known.</param>
/// <param name="AwayEntryId">Away entry when known.</param>
/// <param name="Result">Result when finished; otherwise <see langword="null" />.</param>
public sealed record MatchFacts(
    MatchId Id,
    StageId StageId,
    MatchStatus Status,
    EntryId? HomeEntryId,
    EntryId? AwayEntryId,
    MatchResult? Result)
{
    /// <summary>Reads the facts of a loaded aggregate.</summary>
    public static MatchFacts From(Match match)
    {
        ArgumentNullException.ThrowIfNull(match);
        return new MatchFacts(match.Id, match.StageId, match.Status, match.HomeEntryId, match.AwayEntryId, match.Result);
    }

    /// <summary>Reads the facts of a summary row.</summary>
    public static MatchFacts From(MatchSummaryRow row)
    {
        ArgumentNullException.ThrowIfNull(row);
        return new MatchFacts(row.Id, row.StageId, row.Status, row.HomeEntryId, row.AwayEntryId, row.Result);
    }

    /// <summary>Reads the facts of an attention slice.</summary>
    public static MatchFacts From(MatchAttentionSlice slice)
    {
        ArgumentNullException.ThrowIfNull(slice);
        return new MatchFacts(slice.Id, slice.StageId, slice.Status, slice.HomeEntryId, slice.AwayEntryId, slice.Result);
    }
}
