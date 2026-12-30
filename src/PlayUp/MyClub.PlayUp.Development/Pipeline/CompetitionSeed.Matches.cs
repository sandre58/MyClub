// -----------------------------------------------------------------------
// <copyright file="CompetitionSeed.Matches.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Development.Generators;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Development.Pipeline;

public sealed partial class CompetitionSeed
{
    /// <summary>
    /// From now on, the first <see cref="SheetsPerPlay"/> matches of the last matchday or round each
    /// <see cref="PlayAsync"/> call plays get a match sheet through the product: eleven starters and a bench per side (
    /// <c>AddDeclaredParticipation</c>), goals
    /// with assists and the odd own goal (<c>RecordGoal</c>), cards (<c>RecordDisciplinaryEvent</c>) and
    /// substitutions (<c>RecordSubstitution</c>). Earlier matches keep a bare result: a sheet costs about fifty
    /// use cases, one transaction each, and a sheet on every played match made the template seeds several times
    /// slower on PostgreSQL. Used by the dataset templates; QA scenarios keep bare results.
    /// </summary>
    /// <returns>This seed.</returns>
    public CompetitionSeed WithMatchSheets()
    {
        _matchSheets = true;
        return this;
    }

    /// <summary>
    /// Gives about 70 % of the current stage's matches a Saturday kickoff on one pitch, spread over the
    /// competition schedule (<c>ApplySchedule</c>).
    /// </summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> ScheduleKickoffsAsync(CancellationToken cancellationToken = default)
    {
        var competition = await RequireCompetitionAsync(cancellationToken).ConfigureAwait(false);
        var stage = await _context.Stages
                        .GetByIdReadOnlyAsync(RequireStage(), StageLoadProfile.Full, cancellationToken)
                        .ConfigureAwait(false)
                    ?? throw new InvalidOperationException("Stage not found.");
        var positions = StageMatchOrder.Positions(stage);
        MatchId[] matches =
        [
            .. (await UnplayedMatchIdsAsync(cancellationToken).ConfigureAwait(false))
            .OrderBy(positions.GetValueOrDefault)
        ];
        var start = competition.ScheduledStart ?? new DateTimeOffset(2025, 8, 16, 0, 0, 0, TimeSpan.Zero);
        var end = competition.ScheduledEnd is { } scheduledEnd && scheduledEnd > start
            ? scheduledEnd
            : start.AddMonths(9);
        var span = Math.Max(TimeSpan.FromDays(1).Ticks, (end - start).Ticks);
        var pitch = _context.Ids.Resource("pitch-1").Value;
        var assignments = new List<ScheduleAssignmentDto>();
        var pitchFreeAt = DateTimeOffset.MinValue;
        for (var index = 0; index < matches.Length; index++)
        {
            if (!_context.Entropy.Chance(70))
            {
                continue;
            }

            var day = start.AddTicks(span * index / matches.Length);
            var saturday = day.Date.AddDays(((int)DayOfWeek.Saturday - (int)day.DayOfWeek + 7) % 7);
            var time = KickoffTimes[_context.Entropy.Next(KickoffTimes.Length)];

            // One pitch, matches in sporting order: a kickoff never precedes the end of the previous one.
            var kickoff = new DateTimeOffset(saturday + time, TimeSpan.Zero);
            if (kickoff < pitchFreeAt)
            {
                kickoff = pitchFreeAt;
            }

            pitchFreeAt = kickoff.AddMinutes(ScheduleGenerationLimits.DefaultMatchDurationMinutes);
            assignments.Add(new ScheduleAssignmentDto(matches[index].Value, kickoff, pitch));
        }

        if (assignments.Count > 0)
        {
            await _useCases.ApplyScheduleAsync(
                    RequireStage(),
                    assignments,
                    [.. assignments.Select(a => a.MatchId)],
                    cancellationToken: cancellationToken)
                .ConfigureAwait(false);
        }

        return this;
    }

    /// <summary>
    /// Finishes the first <paramref name="count" /> unplayed matches of the primary stage
    /// (<c>FinishMatch</c>, deterministic scores).
    /// </summary>
    /// <param name="count">Matches to finish; capped at the unplayed count.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> PlayAsync(int count, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        var played = (await OrderedStageMatchesAsync(cancellationToken).ConfigureAwait(false))
            .Where(match => match.Match.Status != MatchStatus.Finished)
            .Take(count)
            .ToArray();
        var lastRound = played.Length > 0 ? played[^1].Round : 0;
        var sheets = 0;
        var knockout = IsCup(await RequireStageAsync(cancellationToken).ConfigureAwait(false));
        foreach (var (match, round) in played)
        {
            var matchId = match.Id;
            Tick(TimeSpan.FromHours(2));
            var (home, away) = ScoreGenerator.Create(_context.Entropy);
            if (knockout && home == away)
            {
                // A single-leg knockout tie needs a winner.
                home++;
            }

            if (_matchSheets && round == lastRound && sheets++ < SheetsPerPlay)
            {
                await FillMatchSheetAsync(matchId, home, away, cancellationToken).ConfigureAwait(false);
            }

            await _useCases.FinishMatchAsync(matchId, ResultGenerator.Played(home, away), cancellationToken)
                .ConfigureAwait(false);
        }

        return this;
    }

    /// <summary>Plays a share of the primary stage matches (0–100 %).</summary>
    /// <param name="percent">Share of all stage matches to have finished.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> PlayPercentAsync(int percent, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(percent);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(percent, 100);
        var total = (await StageMatchesAsync(cancellationToken).ConfigureAwait(false)).Count;
        var finished = total - (await UnplayedMatchIdsAsync(cancellationToken).ConfigureAwait(false)).Length;
        var target = total * percent / 100;
        return await PlayAsync(Math.Max(0, target - finished), cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Materializes the matches of the first <paramref name="pairCount" /> entry-round pairs of the
    /// current (Ready) knockout stage only (<c>MaterializeCupFromOccupiedSlots</c>).
    /// </summary>
    /// <param name="pairCount">Pairs to materialize, in pair-key order.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> MaterializePairsAsync(int pairCount,
        CancellationToken cancellationToken = default)
    {
        var stage = await RequireStageAsync(cancellationToken).ConfigureAwait(false);
        var firstRound = stage.BracketPairs.Min(pair => pair.RoundNumber);
        string[] pairKeys =
        [
            .. stage.BracketPairs
                .Where(pair => pair.RoundNumber == firstRound && !pair.IsThirdPlace)
                .Select(pair => pair.PairKey)
                .Order(StringComparer.Ordinal)
                .Take(pairCount)
        ];
        await _useCases.MaterializeCupFromOccupiedSlotsAsync(stage.Id, pairKeys, false, cancellationToken)
            .ConfigureAwait(false);
        return this;
    }

    /// <summary>
    /// Materializes every eligible entry-round pair of the current knockout stage
    /// (<c>MaterializeCupFromOccupiedSlots</c>, plan entire round).
    /// </summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> MaterializeEntryRoundAsync(CancellationToken cancellationToken = default)
    {
        var stage = await RequireStageAsync(cancellationToken).ConfigureAwait(false);
        await _useCases.MaterializeCupFromOccupiedSlotsAsync(stage.Id, null, true, cancellationToken)
            .ConfigureAwait(false);
        return this;
    }

    /// <summary>
    /// Starts and finishes 2–0 the first leg of each bracket pair on the current knockout stage.
    /// </summary>
    /// <param name="pairKeys">Bracket pair keys in play order.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> PlayBracketPairsAsync(
        IReadOnlyList<string> pairKeys,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(pairKeys);
        foreach (var pairKey in pairKeys)
        {
            var stage = await RequireStageAsync(cancellationToken).ConfigureAwait(false);
            var fixture = stage.FindFixtureByBracketPairKey(pairKey)
                          ?? throw new InvalidOperationException($"Fixture '{pairKey}' not found.");
            var matches = await StageMatchesAsync(cancellationToken).ConfigureAwait(false);
            var match = matches.First(candidate => fixture.MatchIds.Contains(candidate.Id));
            Tick(TimeSpan.FromHours(2));
            await _useCases.StartMatchAsync(match.Id, cancellationToken).ConfigureAwait(false);
            await _useCases.FinishMatchAsync(match.Id, ResultGenerator.Played(2, 0), cancellationToken)
                .ConfigureAwait(false);
        }

        return this;
    }

    /// <summary>
    /// Finishes every unplayed match of the current stage with the smaller entry id winning 2–0
    /// (<c>FinishMatch</c>). Ranking follows entry id order even when home and away are balanced.
    /// </summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> PlaySmallerEntryIdWinsAsync(
        CancellationToken cancellationToken = default)
    {
        foreach (var (match, _) in await OrderedStageMatchesAsync(cancellationToken).ConfigureAwait(false))
        {
            if (match.Status == MatchStatus.Finished
                || match.HomeEntryId is not { } home
                || match.AwayEntryId is not { } away)
            {
                continue;
            }

            var homeWins = home.Value.CompareTo(away.Value) < 0;
            Tick(TimeSpan.FromHours(2));
            await _useCases.FinishMatchAsync(
                    match.Id,
                    ResultGenerator.Played(homeWins ? 2 : 0, homeWins ? 0 : 2),
                    cancellationToken)
                .ConfigureAwait(false);
        }

        return this;
    }

    /// <summary>Finishes the next unplayed match of the current stage with an explicit score (<c>FinishMatch</c>).</summary>
    /// <param name="homeGoals">Home goals.</param>
    /// <param name="awayGoals">Away goals.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> PlayScoreAsync(
        int homeGoals,
        int awayGoals,
        CancellationToken cancellationToken = default)
    {
        var matchId = (await UnplayedMatchIdsAsync(cancellationToken).ConfigureAwait(false))[0];
        Tick(TimeSpan.FromHours(2));
        await _useCases.FinishMatchAsync(matchId, ResultGenerator.Played(homeGoals, awayGoals), cancellationToken)
            .ConfigureAwait(false);
        return this;
    }

    /// <summary>
    /// Finishes the next unplayed match of the current stage 1–0, the home side's first declared member
    /// starting and scoring (<c>AddDeclaredParticipation</c>, <c>RecordGoal</c>, <c>FinishMatch</c>).
    /// </summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> PlayWithHomeGoalAsync(CancellationToken cancellationToken = default)
    {
        var matchId = (await UnplayedMatchIdsAsync(cancellationToken).ConfigureAwait(false))[0];
        var match = await _context.Matches.GetByIdReadOnlyAsync(matchId, cancellationToken).ConfigureAwait(false)
                    ?? throw new InvalidOperationException($"Match '{matchId}' not found.");
        var entries = await EntriesInRegistrationOrderAsync(cancellationToken).ConfigureAwait(false);
        var scorer = entries.Single(entry => entry.Id == match.HomeEntryId).DeclaredMembers[0].Id;
        Tick(TimeSpan.FromHours(1));
        await _useCases.AddDeclaredParticipationAsync(
                matchId,
                scorer,
                Side.Home,
                CompositionStatus.Starter,
                9,
                cancellationToken)
            .ConfigureAwait(false);
        await _useCases.RecordGoalAsync(matchId, scorer, Side.Home, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        Tick(TimeSpan.FromHours(2));
        await _useCases.FinishMatchAsync(matchId, ResultGenerator.Played(1, 0), cancellationToken)
            .ConfigureAwait(false);
        return this;
    }

    /// <summary>
    /// Reverses the score of the finished match of the current stage that <paramref name="entryId" /> won (the first one
    /// in run-stable
    /// order) (<c>CorrectMatchResult</c>): downstream qualification occupants become stale.
    /// </summary>
    /// <param name="entryId">Entry whose match is corrected.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    /// <summary>Entry id of the winner of the first finished match of the current stage.</summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The winner.</returns>
    public async Task<EntryId> FirstFinishedMatchWinnerAsync(CancellationToken cancellationToken = default)
    {
        var match = (await OrderedStageMatchesAsync(cancellationToken).ConfigureAwait(false))
            .Select(row => row.Match)
            .First(candidate => candidate.Status == MatchStatus.Finished);
        var score = match.Result!.Score;
        if (score.HomeGoals > score.AwayGoals)
        {
            return match.HomeEntryId!.Value;
        }

        if (score.AwayGoals > score.HomeGoals)
        {
            return match.AwayEntryId!.Value;
        }

        throw new InvalidOperationException("The first finished match has no winner.");
    }

    /// <summary>
    /// Reverses the score of the finished match of the current stage that <paramref name="entryId" /> won (the first one
    /// in run-stable
    /// order) (<c>CorrectMatchResult</c>): downstream qualification occupants become stale.
    /// </summary>
    /// <param name="entryId">Entry whose match is corrected.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> ReverseResultOfAsync(EntryId entryId,
        CancellationToken cancellationToken = default)
    {
        var matches =
            (await OrderedStageMatchesAsync(cancellationToken).ConfigureAwait(false)).Select(row => row.Match);
        var match = matches.First(candidate => candidate.Status == MatchStatus.Finished
                                               && ((candidate.HomeEntryId == entryId &&
                                                    candidate.Result!.Score.HomeGoals >
                                                    candidate.Result.Score.AwayGoals)
                                                   || (candidate.AwayEntryId == entryId &&
                                                       candidate.Result!.Score.AwayGoals >
                                                       candidate.Result.Score.HomeGoals)));
        var score = match.Result!.Score;
        Tick(TimeSpan.FromHours(1));
        await _useCases.CorrectMatchResultAsync(
                match.Id,
                ResultGenerator.Played(score.AwayGoals, score.HomeGoals),
                cancellationToken)
            .ConfigureAwait(false);
        return this;
    }

    /// <summary>
    /// Corrects the first finished match of the current stage that <paramref name="entryId" /> played to
    /// <paramref name="homeGoals" />–<paramref name="awayGoals" /> (<c>CorrectMatchResult</c>).
    /// </summary>
    /// <param name="entryId">Entry whose match is corrected.</param>
    /// <param name="homeGoals">Home goals.</param>
    /// <param name="awayGoals">Away goals.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> CorrectResultOfAsync(
        EntryId entryId,
        int homeGoals,
        int awayGoals,
        CancellationToken cancellationToken = default)
    {
        var matches =
            (await OrderedStageMatchesAsync(cancellationToken).ConfigureAwait(false)).Select(row => row.Match);
        var match = matches.First(candidate => candidate.Status == MatchStatus.Finished
                                               && (candidate.HomeEntryId == entryId ||
                                                   candidate.AwayEntryId == entryId));
        Tick(TimeSpan.FromHours(1));
        await _useCases
            .CorrectMatchResultAsync(match.Id, ResultGenerator.Played(homeGoals, awayGoals), cancellationToken)
            .ConfigureAwait(false);
        return this;
    }

    /// <summary>Match sheet of a match about to finish <paramref name="homeGoals" />–<paramref name="awayGoals" />.</summary>
    private async Task FillMatchSheetAsync(
        MatchId matchId,
        int homeGoals,
        int awayGoals,
        CancellationToken cancellationToken)
    {
        var match = (await StageMatchesAsync(cancellationToken).ConfigureAwait(false))
            .Single(m => m.Id.Equals(matchId));
        var competition = await RequireCompetitionAsync(cancellationToken).ConfigureAwait(false);
        var sheet = new Dictionary<Side, (List<MemberId> Starters, List<MemberId> Bench)>();
        foreach (var (entryId, side) in new[] { (match.HomeEntryId, Side.Home), (match.AwayEntryId, Side.Away) })
        {
            var entry = competition.GetEntry(entryId!.Value);
            var players = entry.DeclaredMembers.Where(member => member.Role == DeclaredMemberRole.Player).ToList();
            _context.Entropy.Shuffle(players);
            var starters = new List<MemberId>();
            var bench = new List<MemberId>();
            foreach (var (player, index) in players.Take(SheetStarters + SheetBench)
                         .Select((player, index) => (player, index)))
            {
                var status = index < SheetStarters ? CompositionStatus.Starter : CompositionStatus.Bench;
                await _useCases.AddDeclaredParticipationAsync(
                        matchId,
                        player.Id,
                        side,
                        status,
                        SquadGenerator.ResolveJersey(entry, player),
                        cancellationToken)
                    .ConfigureAwait(false);
                (status == CompositionStatus.Starter ? starters : bench).Add(player.Id);
            }

            sheet[side] = (starters, bench);
        }

        // Substitutions are only recorded on a started match.
        await _useCases.StartMatchAsync(matchId, cancellationToken).ConfigureAwait(false);
        foreach (var (side, goals) in new[] { (Side.Home, homeGoals), (Side.Away, awayGoals) })
        {
            var credited = sheet[side].Starters;
            var opponents = sheet[side == Side.Home ? Side.Away : Side.Home].Starters;
            for (var goal = 0; goal < goals && credited.Count > 0; goal++)
            {
                if (opponents.Count > 0 && _context.Entropy.Chance(6))
                {
                    await _useCases.RecordGoalAsync(
                            matchId,
                            opponents[_context.Entropy.Next(opponents.Count)],
                            side,
                            cancellationToken: cancellationToken)
                        .ConfigureAwait(false);
                    continue;
                }

                var scorer = credited[_context.Entropy.Next(credited.Count)];
                var others = credited.Where(id => !id.Equals(scorer)).ToList();
                MemberId? assister = others.Count > 0 && _context.Entropy.Chance(55)
                    ? others[_context.Entropy.Next(others.Count)]
                    : null;
                await _useCases.RecordGoalAsync(matchId, scorer, side, assister, cancellationToken)
                    .ConfigureAwait(false);
            }
        }

        var onPitch = sheet.Values.SelectMany(side => side.Starters).ToList();
        var yellows = _context.Entropy.NextInclusive(0, 4);
        var cards = Enumerable.Range(0, yellows).Select(_ => DisciplinaryType.Yellow)
            .Concat(_context.Entropy.Chance(12) ? [DisciplinaryType.Red] : [])
            .ToList();
        foreach (var card in cards)
        {
            await _useCases.RecordDisciplinaryEventAsync(
                    matchId,
                    onPitch[_context.Entropy.Next(onPitch.Count)],
                    card,
                    cancellationToken)
                .ConfigureAwait(false);
        }

        foreach (var (side, (starters, bench)) in sheet)
        {
            var outs = starters.ToList();
            var ins = bench.ToList();
            _context.Entropy.Shuffle(outs);
            _context.Entropy.Shuffle(ins);
            var count = Math.Min(_context.Entropy.NextInclusive(0, 3), Math.Min(outs.Count, ins.Count));
            for (var index = 0; index < count; index++)
            {
                await _useCases.RecordSubstitutionAsync(matchId, outs[index], ins[index], side, cancellationToken)
                    .ConfigureAwait(false);
            }
        }
    }
}
