// -----------------------------------------------------------------------
// <copyright file="CompetitionSeed.Qualification.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Rules;

namespace MyClub.PlayUp.Development.Pipeline;

public sealed partial class CompetitionSeed
{
    /// <summary>
    /// Sends the winners of the current stage's first round to the places of
    /// <paramref name="destinationStageId" /> (<c>ReplaceStageProgressionIntents</c>, Prog Auto Place).
    /// </summary>
    /// <param name="destinationStageId">Knockout stage whose places receive the winners.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public Task<CompetitionSeed> SendWinnersToAsync(
        StageId destinationStageId,
        CancellationToken cancellationToken = default) =>
        RouteAsync([(ProgressionOutcome.Winner, destinationStageId)], cancellationToken);

    /// <summary>
    /// Sends the winners of the current stage's first round into the population of
    /// <paramref name="destinationStageId" />; a draw then fills its places.
    /// </summary>
    /// <param name="destinationStageId">Stage whose population receives the winners.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public Task<CompetitionSeed> SendWinnersToPopulationAsync(
        StageId destinationStageId,
        CancellationToken cancellationToken = default) =>
        RouteToPopulationsAsync([(ProgressionOutcome.Winner, destinationStageId)], cancellationToken);

    /// <summary>
    /// Sends outcomes of the current stage's first round into destination populations
    /// (<c>ReplaceStageProgressionIntents</c>, no place keys); a draw then fills their places.
    /// </summary>
    /// <param name="routes">Outcome → destination stage, in order.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> RouteToPopulationsAsync(
        IReadOnlyList<(ProgressionOutcome Outcome, StageId Destination)> routes,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(routes);
        var source = await RequireStageAsync(cancellationToken).ConfigureAwait(false);
        Tick(TimeSpan.FromMinutes(5));
        await _useCases.ReplaceStageProgressionIntentsAsync(
                source.Id,
                [
                    .. routes.Select((route, index) => new ProgressionIntentSpec(
                        null,
                        index + 1,
                        source.Rounds[0].Id,
                        route.Outcome,
                        route.Destination))
                ],
                cancellationToken)
            .ConfigureAwait(false);
        return this;
    }

    /// <summary>
    /// Replaces the current stage's progression (<c>ReplaceStageProgressionIntents</c>): each outcome of
    /// the first round goes to a destination stage, on its first places (knockout) or into its first groups,
    /// one per first-round pair. A larger destination keeps its other places free.
    /// </summary>
    /// <param name="routes">Outcome → destination stage, in order.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> RouteAsync(
        IReadOnlyList<(ProgressionOutcome Outcome, StageId Destination)> routes,
        CancellationToken cancellationToken = default)
    {
        var source = await RequireStageAsync(cancellationToken).ConfigureAwait(false);

        // The product wants exactly one destination place (or group) per first-round pair.
        var places = source.PlaceableSlotKeys.Count;
        var pairs = places > 1 ? places / 2 : int.MaxValue;
        var intents = new List<ProgressionIntentSpec>();
        foreach (var (outcome, destinationStageId) in routes)
        {
            var destination = await _context.Stages
                                  .GetByIdReadOnlyAsync(destinationStageId, StageLoadProfile.Full, cancellationToken)
                                  .ConfigureAwait(false)
                              ?? throw new InvalidOperationException($"Stage '{destinationStageId}' not found.");
            var toGroups = destination.Groups.Count > 0;
            string[]? slotKeys = toGroups
                ? null
                : [.. destination.PlaceableSlotKeys.Order(StringComparer.Ordinal).Take(pairs)];
            GroupId[]? groupIds = toGroups ? [..destination.Groups.OrderBy(group => group.Name, StringComparer.Ordinal).Select(group => group.Id).Take(pairs)] : null;
            intents.Add(
                new ProgressionIntentSpec(
                    null,
                    intents.Count + 1,
                    source.Rounds[0].Id,
                    outcome,
                    destinationStageId,
                    slotKeys,
                    DestinationGroupIds: groupIds));
        }

        Tick(TimeSpan.FromMinutes(5));
        await _useCases.ReplaceStageProgressionIntentsAsync(source.Id, intents, cancellationToken)
            .ConfigureAwait(false);
        return this;
    }

    /// <summary>
    /// Final placement (Attribution) of the current knockout stage: winner and loser of its final pair take
    /// <paramref name="winnerRank" /> and <paramref name="loserRank" /> (<c>ReplaceStageFinalRankingRules</c>).
    /// </summary>
    /// <param name="winnerRank">Rank awarded to the winner.</param>
    /// <param name="loserRank">Rank awarded to the loser.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> AwardPlacesAsync(
        int winnerRank,
        int loserRank,
        CancellationToken cancellationToken = default)
    {
        var stage = await RequireStageAsync(cancellationToken).ConfigureAwait(false);
        var finalRound = stage.BracketPairs.Max(pair => pair.RoundNumber);
        var pairKey = stage.BracketPairs.Single(pair => pair.RoundNumber == finalRound && !pair.IsThirdPlace).PairKey;
        await _useCases.ReplaceStageFinalRankingRulesAsync(
                stage.Id,
                [
                    new FinalRankingPathSpec(pairKey, ProgressionOutcome.Winner, winnerRank),
                    new FinalRankingPathSpec(pairKey, ProgressionOutcome.Loser, loserRank)
                ],
                cancellationToken)
            .ConfigureAwait(false);
        return this;
    }

    /// <summary>
    /// Applies the progression outcome of every decided fixture of the current stage
    /// (<c>ApplyProgressionOutcome</c>): winners take their destination places.
    /// </summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> ApplyProgressionsAsync(CancellationToken cancellationToken = default)
    {
        var stage = await RequireStageAsync(cancellationToken).ConfigureAwait(false);
        var finished = (await StageMatchesAsync(cancellationToken).ConfigureAwait(false))
            .Where(match => match.Status == MatchStatus.Finished)
            .Select(match => match.Id)
            .ToHashSet();
        var decided = stage.Rounds
            .SelectMany(round => round.Fixtures)
            .Where(fixture => fixture.MatchIds.Count > 0 && fixture.MatchIds.All(finished.Contains))
            .Select(fixture => fixture.Id)
            .ToArray();
        foreach (var fixtureId in decided)
        {
            await _useCases.ApplyProgressionOutcomeAsync(stage.Id, fixtureId, cancellationToken).ConfigureAwait(false);
        }

        return this;
    }

    /// <summary>
    /// Applies progression for the first <paramref name="count" /> decided fixtures of the current stage (bracket order).
    /// </summary>
    /// <param name="count">How many decided fixtures to apply.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> ApplyDecidedProgressionsAsync(
        int count,
        CancellationToken cancellationToken = default)
    {
        if (count <= 0)
        {
            return this;
        }

        var stage = await RequireStageAsync(cancellationToken).ConfigureAwait(false);
        var finished = (await StageMatchesAsync(cancellationToken).ConfigureAwait(false))
            .Where(match => match.Status == MatchStatus.Finished)
            .Select(match => match.Id)
            .ToHashSet();
        var decided = stage.Rounds
            .OrderBy(round => round.CupTreeRoundNumber ?? int.MaxValue)
            .SelectMany(round => round.Fixtures)
            .Where(fixture => fixture.MatchIds.Count > 0 && fixture.MatchIds.All(finished.Contains))
            .Select(fixture => fixture.Id)
            .Take(count)
            .ToArray();
        foreach (var fixtureId in decided)
        {
            await _useCases.ApplyProgressionOutcomeAsync(stage.Id, fixtureId, cancellationToken).ConfigureAwait(false);
        }

        return this;
    }

    /// <summary>Top <paramref name="positionFrom" />–<paramref name="positionTo" /> of each group → destination population.</summary>
    /// <param name="destinationStageId">Destination stage.</param>
    /// <param name="positionFrom">First qualifying rank.</param>
    /// <param name="positionTo">Last qualifying rank.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public Task<CompetitionSeed> QualifyGroupsToPopulationAsync(
        StageId destinationStageId,
        int positionFrom,
        int positionTo,
        CancellationToken cancellationToken = default) =>
        ReplaceQualificationAsync(
            [QualificationIntent("qual-each", 1, positionFrom, positionTo, destinationStageId)],
            cancellationToken);

    /// <summary>
    /// Top ranks of each group, then the best teams ranked <paramref name="acrossGroupsPosition" /> across groups →
    /// destination population (<c>ReplaceStageQualificationRules</c>, EachGroup + AcrossGroups), e.g. the Euro's
    /// best thirds.
    /// </summary>
    /// <param name="destinationStageId">Destination stage whose population receives the qualifiers.</param>
    /// <param name="positionTo">Last qualifying rank of each group (from 1).</param>
    /// <param name="acrossGroupsPosition">Group rank compared across groups.</param>
    /// <param name="bestCount">How many of those qualify.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public Task<CompetitionSeed> QualifyGroupsAndBestRankedToPopulationAsync(
        StageId destinationStageId,
        int positionTo,
        int acrossGroupsPosition,
        int bestCount,
        CancellationToken cancellationToken = default) =>
        ReplaceQualificationAsync(
            [
                QualificationIntent("qual-each", 1, 1, positionTo, destinationStageId),
                QualificationIntent(
                    "qual-across",
                    2,
                    1,
                    bestCount,
                    destinationStageId,
                    sourceKind: QualificationIntentSourceKind.AcrossGroups,
                    acrossGroupsPosition: acrossGroupsPosition)
            ],
            cancellationToken);

    /// <summary>
    /// Top ranks of each group → destination places, auto placed (pair order, A then B) on apply.
    /// </summary>
    /// <param name="destinationStageId">Knockout destination stage.</param>
    /// <param name="positionFrom">First qualifying rank.</param>
    /// <param name="positionTo">Last qualifying rank.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> QualifyGroupsToPlacesAsync(
        StageId destinationStageId,
        int positionFrom,
        int positionTo,
        CancellationToken cancellationToken = default)
    {
        var keys = await PairSlotKeysAsync(destinationStageId, cancellationToken).ConfigureAwait(false);
        return await ReplaceQualificationAsync(
                [
                    QualificationIntent(
                        "qual-place",
                        1,
                        positionFrom,
                        positionTo,
                        destinationStageId,
                        [.. keys.SelectMany(pair => new[] { pair.A, pair.B })])
                ],
                cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>Top ranks of each group → destination stage form (championship / Swiss composition).</summary>
    /// <param name="destinationStageId">Destination stage.</param>
    /// <param name="positionFrom">First qualifying rank.</param>
    /// <param name="positionTo">Last qualifying rank.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public Task<CompetitionSeed> QualifyGroupsToFormAsync(
        StageId destinationStageId,
        int positionFrom,
        int positionTo,
        CancellationToken cancellationToken = default) =>
        ReplaceQualificationAsync(
            [QualificationIntent("qual-form", 1, positionFrom, positionTo, destinationStageId, destinationForm: true)],
            cancellationToken);

    /// <summary>
    /// Hybrid: group winners auto placed on side A of each destination pair, runners-up to the
    /// population (left for a Slot Draw).
    /// </summary>
    /// <param name="destinationStageId">Knockout destination stage.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> QualifyGroupsHybridAsync(
        StageId destinationStageId,
        CancellationToken cancellationToken = default)
    {
        var keys = await PairSlotKeysAsync(destinationStageId, cancellationToken).ConfigureAwait(false);
        return await ReplaceQualificationAsync(
                [
                    QualificationIntent(
                        "qual-hybrid-p1-place",
                        1,
                        1,
                        1,
                        destinationStageId,
                        [.. keys.Select(pair => pair.A)]),
                    QualificationIntent("qual-hybrid-p2-pop", 2, 2, 2, destinationStageId)
                ],
                cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Overall ranks <paramref name="positionFrom" />–<paramref name="positionTo" /> of the current stage
    /// (single table) → the first places of the destination knockout stage, auto placed on apply.
    /// </summary>
    /// <param name="destinationStageId">Knockout destination stage.</param>
    /// <param name="positionFrom">First qualifying rank.</param>
    /// <param name="positionTo">Last qualifying rank.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> QualifyOverallToPlacesAsync(
        StageId destinationStageId,
        int positionFrom,
        int positionTo,
        CancellationToken cancellationToken = default)
    {
        var keys = await PairSlotKeysAsync(destinationStageId, cancellationToken).ConfigureAwait(false);
        string[] places = [.. keys.SelectMany(pair => new[] { pair.A, pair.B }).Take(positionTo - positionFrom + 1)];
        return await ReplaceQualificationAsync(
                [
                    QualificationIntent(
                        "qual-overall",
                        1,
                        positionFrom,
                        positionTo,
                        destinationStageId,
                        places,
                        sourceKind: QualificationIntentSourceKind.Overall)
                ],
                cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Winner of the group at <paramref name="groupIndex" /> (by name) of the current stage → the first place
    /// of the destination knockout stage.
    /// </summary>
    /// <param name="destinationStageId">Knockout destination stage.</param>
    /// <param name="groupIndex">0-based source group index.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> QualifyGroupWinnerToFirstPlaceAsync(
        StageId destinationStageId,
        int groupIndex,
        CancellationToken cancellationToken = default)
    {
        var stage = await RequireStageAsync(cancellationToken).ConfigureAwait(false);
        var group = stage.Groups.OrderBy(candidate => candidate.Name, StringComparer.Ordinal).ElementAt(groupIndex);
        var keys = await PairSlotKeysAsync(destinationStageId, cancellationToken).ConfigureAwait(false);
        return await ReplaceQualificationAsync(
                [
                    QualificationIntent(
                        "qual-group-winner",
                        1,
                        1,
                        1,
                        destinationStageId,
                        [keys[0].A],
                        sourceKind: QualificationIntentSourceKind.SingleGroup,
                        groupId: group.Id.Value)
                ],
                cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Winner of each group of the current stage → a group of the destination stage: source group
    /// <c>i</c> (product group order) goes to the destination group at <paramref name="destinationGroupIndexes" />[i]
    /// (destination groups by name).
    /// </summary>
    /// <param name="destinationStageId">Groups destination stage.</param>
    /// <param name="destinationGroupIndexes">Destination group index per source group.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> QualifyGroupWinnersToGroupsAsync(
        StageId destinationStageId,
        IReadOnlyList<int> destinationGroupIndexes,
        CancellationToken cancellationToken = default)
    {
        var destination = await _context.Stages
                              .GetByIdReadOnlyAsync(destinationStageId, StageLoadProfile.Full, cancellationToken)
                              .ConfigureAwait(false)
                          ?? throw new InvalidOperationException($"Stage '{destinationStageId}' not found.");
        var groups = destination.Groups.OrderBy(group => group.Name, StringComparer.Ordinal)
            .Select(group => group.Id.Value).ToArray();
        Guid[] groupIds = [.. destinationGroupIndexes.Select(index => groups[index])];
        return await ReplaceQualificationAsync(
                [
                    QualificationIntent(
                        "qual-groups",
                        1,
                        1,
                        1,
                        destinationStageId,
                        destinationGroupIds: groupIds)
                ],
                cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Overall ranks of the current stage (single table) → the first place of each destination knockout
    /// stage, with an optional points threshold (<c>ReplaceStageQualificationIntents</c>).
    /// </summary>
    /// <param name="routes">Rank → destination stage, with its minimum points if any.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> QualifyOverallRanksAsync(
        IReadOnlyList<(int Rank, StageId Destination, int? MinimumPoints)> routes,
        CancellationToken cancellationToken = default)
    {
        var intents = new List<QualificationIntentSpec>();
        foreach (var (rank, destination, minimumPoints) in routes)
        {
            var keys = await PairSlotKeysAsync(destination, cancellationToken).ConfigureAwait(false);
            intents.Add(
                QualificationIntent(
                        $"qual-rank-{rank}",
                        intents.Count + 1,
                        rank,
                        rank,
                        destination,
                        [keys[0].A],
                        sourceKind: QualificationIntentSourceKind.Overall) with
                    {
                        MinimumPoints = minimumPoints
                    });
        }

        return await ReplaceQualificationAsync(intents, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Overall ranks <paramref name="positionFrom" />–<paramref name="positionTo" /> of the current stage →
    /// the destination stage's population (composition, no place).
    /// </summary>
    /// <param name="destinationStageId">Destination stage.</param>
    /// <param name="positionFrom">First qualifying rank.</param>
    /// <param name="positionTo">Last qualifying rank.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public Task<CompetitionSeed> QualifyOverallToPopulationAsync(
        StageId destinationStageId,
        int positionFrom,
        int positionTo,
        CancellationToken cancellationToken = default) =>
        ReplaceQualificationAsync(
            [
                QualificationIntent(
                    "qual-overall-population",
                    1,
                    positionFrom,
                    positionTo,
                    destinationStageId,
                    sourceKind: QualificationIntentSourceKind.Overall)
            ],
            cancellationToken);

    /// <summary>Applies the current stage's qualification from its standings (<c>ApplyQualification</c>).</summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> ApplyQualificationAsync(CancellationToken cancellationToken = default)
    {
        Tick(TimeSpan.FromHours(1));
        await _useCases.ApplyQualificationAsync(RequireStage(), cancellationToken).ConfigureAwait(false);
        return this;
    }

    private QualificationIntentSpec QualificationIntent(
        string key,
        int order,
        int positionFrom,
        int positionTo,
        StageId destinationStageId,
        IReadOnlyList<string>? destinationSlotKeys = null,
        bool destinationForm = false,
        QualificationIntentSourceKind sourceKind = QualificationIntentSourceKind.EachGroup,
        IReadOnlyList<Guid>? destinationGroupIds = null,
        Guid? groupId = null,
        int? acrossGroupsPosition = null) =>
        new(
            _context.Ids.Intent(key).Value,
            order,
            sourceKind,
            positionFrom,
            positionTo,
            destinationStageId.Value,
            groupId,
            acrossGroupsPosition,
            DestinationSlotKeys: destinationSlotKeys,
            DestinationGroupIds: destinationGroupIds,
            DestinationForm: destinationForm);

    private async Task<CompetitionSeed> ReplaceQualificationAsync(
        IReadOnlyList<QualificationIntentSpec> intents,
        CancellationToken cancellationToken)
    {
        Tick(TimeSpan.FromMinutes(5));
        await _useCases.ReplaceStageQualificationIntentsAsync(RequireStage(), intents, cancellationToken)
            .ConfigureAwait(false);
        return this;
    }
}
