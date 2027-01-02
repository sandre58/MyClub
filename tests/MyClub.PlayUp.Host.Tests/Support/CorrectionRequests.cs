// -----------------------------------------------------------------------
// <copyright file="CorrectionRequests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Net.Http.Json;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Host.Contracts;

namespace MyClub.PlayUp.Host.Tests;

/// <summary>
/// Builds result correction bodies from a finish-shaped score.
/// </summary>
internal static class CorrectionRequests
{
    /// <summary>
    /// An expectation for requests refused before the stored result is compared.
    /// </summary>
    public static readonly ExpectedMatchResultRequest Unread =
        new(ResultType.Played, 0, 0, ExtraTimePlayed: false, Shootout: null, Guid.NewGuid(), Guid.NewGuid());

    public static CorrectMatchResultRequest Of(FinishMatchRequest score, ExpectedMatchResultRequest expected) =>
        new(
            score.Type,
            score.HomeGoals,
            score.AwayGoals,
            expected,
            score.ExtraTimePlayed,
            score.PenaltyShootoutHomeGoals,
            score.PenaltyShootoutAwayGoals);

    /// <summary>
    /// A correction based on what the Host currently returns for the match.
    /// </summary>
    public static async Task<CorrectMatchResultRequest> OfCurrentAsync(
        HttpClient client,
        Guid matchId,
        FinishMatchRequest score) =>
        Of(score, await ReadExpectedAsync(client, matchId));

    public static async Task<ExpectedMatchResultRequest> ReadExpectedAsync(HttpClient client, Guid matchId)
    {
        var detail = await client.GetFromJsonAsync<MatchDetailDto>(
            new Uri($"/api/matches/{matchId}", UriKind.Relative),
            HostJson.Options);
        var result = detail!.Result!;

        var shootout = result.Shootout is { } score
            ? new ExpectedShootoutRequest(score.HomeGoals, score.AwayGoals)
            : null;

        return new ExpectedMatchResultRequest(
            result.Type,
            result.HomeGoals,
            result.AwayGoals,
            result.ExtraTimePlayed,
            shootout,
            detail.Home.EntryId!.Value,
            detail.Away.EntryId!.Value);
    }
}
